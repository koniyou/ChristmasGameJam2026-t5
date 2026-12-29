// Hiroki/RaceManager.cs のマスター版。距離を基準にし、ゲートを取り逃しても周回が止まらない。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using MasterRelay;

[DefaultExecutionOrder(180)]
public sealed class M_RaceManager : MonoBehaviour
{
    [Header("走者")]
    [SerializeField] private M_TrackRunner[] players;
    [SerializeField] private M_TrackRunner playerRunner;
    [SerializeField, Min(1)] private int totalLaps = 6;
    [SerializeField] private string resultSceneName = "M_Result";
    [Header("バトン交換")]
    [Range(1,8)] public int exchangeLane=1;
    [Min(2)] public float exchangeZone=18;
    [Min(.05f)] public float tolerance=.55f;
    public float DistanceToPass => Mathf.Max(0, playerRunner.StopAt-playerRunner.TotalDistance);
    [Tooltip("一人称で内野から直線へ移動し始める位置。0.75 は第3・第4コーナーの中間")]
    [Range(.5f,.95f)] public float receiveStart = .75f;
    [Tooltip("ホーム直線の手前から指定レーンに合流する距離（m）")]
    [Min(0f)] public float mergeMetres=12f;
    [Range(4f,14f)] public float receiverPace=8.5f;
    [Range(1f,3f)] public float handReach=1.85f;
    private bool passedThisLap;
    private readonly M_RunUp approach=new M_RunUp();
    public M_RunUp Approach => approach;
    public bool NeedsPass => Lap<totalLaps && Running && !passedThisLap;
    public bool Relocating => NeedsPass && approach.Active && !approach.Moving;
    public bool Receiving => NeedsPass && approach.Moving;
    private float MoveStart => Mathf.Max(playerRunner.HomeStraight+.1f,(1f-receiveStart)*playerRunner.LapLength);
    public float Travel => Mathf.InverseLerp(MoveStart,playerRunner.HomeStraight,DistanceToPass);
    public float ReceiverGap => approach.Gap(DistanceToPass);
    public bool CanPass => Receiving && DistanceToPass<=exchangeZone && playerRunner.InLane(exchangeLane)
        && approach.Reachable(DistanceToPass,handReach);
    private readonly M_Exchange exchange = new M_Exchange();
    private M_BatonView baton;
    [Header("順位画像")]
    [Tooltip("順位が変わった時の回転時間（秒）")]
    [Range(.15f, 1f)] public float rankSpinSeconds = .42f;
    [Header("コース上の位置。1周を 0〜1 で指定")]
    [Range(0, 1)] public float feverStart = .40f;
    [Range(0, 1)] public float feverEnd = .60f;
    [Range(0, 1)] public float cheerStart = .89f;

    public M_TrackRunner[] Players => players;
    public M_TrackRunner Runner => playerRunner;
    public int Lap => Mathf.Min(legs[0] + 1, totalLaps);
    public int Laps => totalLaps;
    public string ResultScene => resultSceneName;
    public int Rank { get; private set; } = 1;
    public float Seconds { get; private set; }
    public bool Running => !finished && playerRunner && playerRunner.RaceStarted;
    public M_Rules.Section Section => M_Rules.Area(playerRunner.Progress, feverStart, feverEnd, cheerStart);

    private readonly Dictionary<M_TrackRunner,int> nextCheckpoints = new Dictionary<M_TrackRunner,int>();
    private M_LocalRelayManager relay;
    private M_RankDisplay rankDisplay;
    private TMP_Text lapText;
    private int[] legs;
    private float[] finishAt;
    private bool finished;
    private int lastLap, lastRank;

    private void Awake()
    {
        relay = GetComponent<M_LocalRelayManager>();
        legs = new int[players.Length];
        finishAt = new float[players.Length];
        for(int i=0;i<players.Length;i++) finishAt[i]=float.PositiveInfinity;
        foreach (var r in players) nextCheckpoints[r] = 1;
        if (players.Length == 0 || players[0] != playerRunner)
            throw new System.InvalidOperationException("Players の先頭に Player を登録してください。");
        totalLaps = Mathf.Max(1, totalLaps);
    }
    private void Start()
    {
        exchangeLane=Mathf.Clamp(exchangeLane,1,playerRunner.LaneCount);
        for(int i=0;i<players.Length;i++)
        {
            players[i].StopAt=i==0?players[i].LapLength:totalLaps*players[i].LapLength;
            for(int k=0;k<i;k++)
                foreach(var a in players[i].GetComponentsInChildren<Collider>(true))
                    foreach(var b in players[k].GetComponentsInChildren<Collider>(true))
                        Physics.IgnoreCollision(a,b,true);
        }
        baton=new M_BatonView(playerRunner);
        var art = Resources.Load<M_RelaySprites>("M_RelaySprites");
        if (!art) Debug.LogError("[Master] Resources/M_RelaySprites.asset がありません。", this);
        else if (art.reticle) relay.reticle = art.reticle;
        var rankImage = GameObject.FindGameObjectWithTag("rank").GetComponent<Image>();
        rankDisplay = new M_RankDisplay(rankImage, art);
        lapText = GameObject.FindGameObjectWithTag("rap").GetComponent<TMP_Text>();
        UpdateRanking();
    }
    [Header("追い抜き")]
    [Range(0,2)] public float laneGap=1.05f;

    // 全員が動く前の距離を使う。接触ダメージなしで前走者に合わせる。
    public void PrepareLanes()
    {
        for (int i=0;i<players.Length;i++)
        {
            var r=players[i];
            bool needs=i==0 ? NeedsPass : legs[i]<totalLaps-1;
            float left=(legs[i]+1)*r.LapLength-r.TotalDistance;
            float toStraight=left-r.HomeStraight;
            int lane=i==0 ? exchangeLane : r.HomeLane==exchangeLane ? playerRunner.HomeLane : r.HomeLane;
            r.ApproachLane(needs && toStraight<=mergeMetres ? lane : 0,toStraight);
        }
        foreach(var r in players)
        {
            r.TrafficLimit=float.PositiveInfinity;
            if(laneGap<=0 || r.AtLine) continue;
            foreach(var front in players)
            {
                if(front==r || front.AtLine || front.CurrentLane!=r.CurrentLane) continue;
                float gap=front.TotalDistance-r.TotalDistance;
                if(gap<=0 || gap>laneGap+4) continue;
                float limit=M_Rules.SafeStep(gap,laneGap,front.CurrentSpeed*front.Multiplier*Time.deltaTime);
                r.TrafficLimit=Mathf.Min(r.TrafficLimit,limit);
            }
        }
    }
    public void CancelExchange() { exchange.Reset(); }
    public void AdvanceReceiver(float input,float dt)
    {
        if (!NeedsPass) return;
        float left=DistanceToPass;
        if (!approach.Active && left>MoveStart) return;
        approach.Step(left, playerRunner.HomeStraight, input, dt, receiverPace);
        if (!approach.Moving) return;
        // 走者が受け手を突き抜けないよう、手の届く距離からは二人で並走する。
        playerRunner.TrafficLimit=Mathf.Min(playerRunner.TrafficLimit,Mathf.Max(0,left-approach.Left));
    }
    public void BatonInput(bool give,bool receive)
    {
        exchange.Tick(Seconds,CanPass,playerRunner.InLane(exchangeLane),give,receive,tolerance);
    }
    public string ExchangeHint(bool support,string button)
    {
        if (!NeedsPass) return "";
        if (!CanPass)
        {
            if (Relocating && support) return $"受け渡し地点へ移動中    直線まで {Mathf.Max(0,DistanceToPass-playerRunner.HomeStraight):0} m";
            if (!Receiving) return playerRunner.FixedLane!=0 ? $"{exchangeLane} レーンに合流中" : "";
            string lane=$"{exchangeLane} レーン固定";
            if (!support) return lane + $"    受け手まで {ReceiverGap:0.0} m";
            return lane + $"    味方まで {ReceiverGap:0.0} m    " +
                (approach.Left<=0 ? "味方を待とう" : "上下で速度調整");
        }
        if (exchange.Missed) return "タイミングを合わせて  " + button + "  を押し直そう";
        if (support ? exchange.Received : exchange.Gave) return "入力 OK！  相手の入力待ち";
        return button + (support ? "  バトンを受け取る！" : "  バトンを渡す！") + "    2人でタイミングを合わせよう";
    }

    public void OnPlayerCheckpoint(M_TrackRunner r, int number)
    {
        if (r && r.Clockwise && number<4) number=4-number;
        if (!Running || !r || !nextCheckpoints.TryGetValue(r, out int next) || number != next) return;
        nextCheckpoints[r] = number % 4 + 1;
        if (r == playerRunner) relay.onCheckpoint.Invoke(number);
    }
    private void LateUpdate()
    {
        if (!Running || !relay.IsPlaying || Time.deltaTime <= 0) return;
        Seconds += Time.deltaTime;
        baton.Draw();
        if (Receiving && exchange.Matched)
        {
            // 受け渡しはその場で成立。周回数と走行距離は実際にラインを越えるまで進めない。
            passedThisLap=true;
            exchange.Reset();
            playerRunner.ApproachLane(0,0);
            baton.Pass(relay.ReceiverHand,ReceiverGap);
            relay.driver.TakeBaton(approach.Speed);
            approach.Reset();
            relay.PassBaton();
        }
        relay.FollowNewRunner();
        for (int i = 0; i < players.Length; ++i)
        {
            var r = players[i];
            if(i==0 && (!r.AtLine || NeedsPass)) continue;
            int now=i==0 ? legs[0]+1 : r.AtLine?totalLaps:M_Rules.Completed(r.TotalDistance,r.LapLength,totalLaps);
            while (legs[i] < now)
            {
                ++legs[i];
                if (legs[i] == totalLaps)
                {
                    finishAt[i]=Seconds-r.FinishLead;
                    break;
                }
                if (i == 0)
                {
                    passedThisLap=false;
                    r.BeginLeg(legs[0]+1);
                }
                else if (r.TryGetComponent<M_COMController>(out var cpu)) cpu.NextLeg();
            }
        }
        UpdateRanking();
        if (legs[0] < totalLaps) return;
        finished = true;
        relay.Finish();
        M_Flow.ResultRank = Rank;
        // 先着済みはゴール時刻、走行中はその時点の距離で並べる。
        M_Flow.ByPlace=new int[players.Length];
        for (int i=0;i<players.Length;i++) M_Flow.ByPlace[PlaceOf(i)-1]=i;
        M_Flow.Teams = players.Length;
        M_Flow.Seconds = Seconds;
        M_Flow.ResultLaps = totalLaps;
        M_Flow.Go(resultSceneName);
    }
    // 表示、COMの狙い、表彰台で共用する。完全同着では登録順で一意にする。
    public int PlaceOf(int team)
    {
        int rank=1;
        for(int i=0;i<players.Length;i++)
        {
            if(i==team) continue;
            int order=finishAt[i].CompareTo(finishAt[team]);
            if (order==0) order=players[team].TotalDistance.CompareTo(players[i].TotalDistance);
            if (order<0 || (order==0 && i<team)) ++rank;
        }
        return rank;
    }
    private void UpdateRanking()
    {
        Rank=PlaceOf(0);
        rankDisplay.Draw(Rank, Time.deltaTime, rankSpinSeconds);
        if (lastLap == Lap && lastRank == Rank) return;
        lastLap = Lap; lastRank = Rank;
        lapText.text = $"LAP {Lap}/{totalLaps}    {Rank} / {players.Length}";
    }
}
