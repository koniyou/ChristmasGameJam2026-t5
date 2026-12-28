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
    [Header("順位画像")]
    [SerializeField] private Sprite firstSprite, secondSprite;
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
    private Image rankImage;
    private TMP_Text lapText;
    private int[] legs;
    private bool finished;
    private int lastLap, lastRank;

    private void Awake()
    {
        relay = GetComponent<M_LocalRelayManager>();
        legs = new int[players.Length];
        foreach (var r in players) nextCheckpoints[r] = 1;
        if (players.Length == 0 || players[0] != playerRunner)
            throw new System.InvalidOperationException("Players の先頭に Player を登録してください。");
        totalLaps = Mathf.Max(1, totalLaps);
    }
    private void Start()
    {
        rankImage = GameObject.FindGameObjectWithTag("rank").GetComponent<Image>();
        lapText = GameObject.FindGameObjectWithTag("rap").GetComponent<TMP_Text>();
        UpdateRanking();
    }
    public void OnPlayerCheckpoint(M_TrackRunner r, int number)
    {
        if (!Running || !r || !nextCheckpoints.TryGetValue(r, out int next) || number != next) return;
        nextCheckpoints[r] = number % 4 + 1;
        if (r == playerRunner) relay.onCheckpoint.Invoke(number);
    }
    private void LateUpdate()
    {
        if (!Running || !relay.IsPlaying || Time.deltaTime <= 0) return;
        Seconds += Time.deltaTime;
        for (int i = 0; i < players.Length; ++i)
        {
            var r = players[i];
            int now = M_Rules.Completed(r.TotalDistance, r.LapLength, totalLaps);
            while (legs[i] < now)
            {
                ++legs[i];
                if (legs[i] == totalLaps) break;
                if (i == 0) relay.PassBaton();
                else if (r.TryGetComponent<M_COMController>(out var cpu)) cpu.NextLeg();
            }
        }
        UpdateRanking();
        if (legs[0] < totalLaps) return;
        finished = true;
        relay.Finish();
        M_Flow.ResultRank = Rank;
        M_Flow.Teams = players.Length;
        M_Flow.Seconds = Seconds;
        M_Flow.ResultLaps = totalLaps;
        M_Flow.Go(resultSceneName);
    }
    private void UpdateRanking()
    {
        Rank = 1;
        float d = playerRunner.TotalDistance;
        for (int i = 1; i < players.Length; ++i)
            if (players[i].TotalDistance > d) ++Rank;
        if (lastLap == Lap && lastRank == Rank) return;
        lastLap = Lap; lastRank = Rank;
        rankImage.sprite = Rank == 1 ? firstSprite : Rank == 2 ? secondSprite : null;
        rankImage.enabled = rankImage.sprite != null;
        lapText.text = $"LAP {Lap}/{totalLaps}    {Rank} / {players.Length}";
    }
}
