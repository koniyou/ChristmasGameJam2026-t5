using System.Collections.Generic;
using UnityEngine;
using MasterRelay;

// BallShooter のマスター版。弾道は発射時に確定する。移動中の走者との相対変位で判定。
[DefaultExecutionOrder(100)]
public sealed class M_BallShooter : MonoBehaviour
{
    [Header("TextGP")]
    public M_GlyphSet glyphs;
    [Header("発射設定")]
    [Min(0)] public float spawnDistance = 1f;
    [Min(1)] public float shootPower = 90f;
    [Min(.01f)] public float sphereRadius = 1.7f;
    [Min(1)] public float rayLength = 150;
    [Range(0, .8f)] public float maxSlow = .30f, maxBoost = .25f;
    [Min(.05f)] public float seconds = 2.5f;
    [Header("スタミナ変動（最大スタミナに対する%）")]
    [Tooltip("威力100の応援が命中したときの回復量（最大スタミナ比）")]
    [Range(0f, 100f)] public float maxStaminaRecoverPercent = 20f;
    [Tooltip("威力100の野次が命中したときの減少量（最大スタミナ比）")]
    [Range(0f, 100f)] public float maxStaminaDamagePercent = 15f;
    [Tooltip("COMの野次が命中したときの基準減少量（enemyPower 比例、最大スタミナ比）")]
    [Range(0f, 100f)] public float enemyMaxStaminaDamagePercent = 15f;
    [Header("COMからの野次")]
    public bool enemyEnabled = true;
    [Tooltip("未指定なら M_SupportView の RunnerGP を複製します")]
    public GameObject callerModel;
    [Range(1, 2.5f)] public float callerHeight = 1.75f;
    [Tooltip("Oval400 のローカル座標。COM1、2、3 の野次役の立ち位置")]
    public Vector3[] callerPositions = { M_ComCallers.DefaultPosition(0), M_ComCallers.DefaultPosition(1), M_ComCallers.DefaultPosition(2) };
    [Range(.1f, .8f)] public float callPreparation = .30f;
    private M_ComCallers callers;
    private int pending = -1, targetTeam = -1, preferredRank = 1;
    private float releaseAt;
    [Min(2)] public float enemyInterval = 5.5f;
    [Min(.4f)] public float warningSeconds = 1.2f;
    [Range(.15f, 1.2f)] public float enemyRadius = .78f;
    [Range(1, 100)] public int enemyPower = 65;
    public bool Ready { get; private set; }
    public string Alert => incoming > 0 ? $"野次が来る！  あと {incoming:0.0} 秒    レーン移動か減速で回避" :
        Time.time < noticeUntil ? notice : "";

    private sealed class Shot
    {
        public Transform obj;
        public Vector3 start, end;
        public int power;
        public bool cheer, enemy, teamOnly;
        public float age, duration;
        public int born, target;
    }
    private readonly List<Shot> balls = new List<Shot>();
    private Vector3[] last;
    private bool hasLast;
    private M_LocalRelayManager relay;
    private M_RaceManager race;
    private float nextAttack, incoming, noticeUntil;
    private string notice;
    private int enemyIndex;

    private void Awake()
    {
        relay = GetComponent<M_LocalRelayManager>();
        race = GetComponent<M_RaceManager>();
        Ready = glyphs && glyphs.Complete;
        if (!Ready) Debug.LogError("[Master] Tools > Master > 4 で TextGP を登録してください。", this);
        last = new Vector3[race.Players.Length];
        hasLast = false;
    }

    private void Start()
    {
        var view = GetComponent<M_SupportView>();
        GameObject source = callerModel ? callerModel : view ? view.breathingModel : null;
        float h = !callerModel && view && view.matchRunnerHeight && view.Height > 0 ? view.Height : callerHeight;
        callers = new M_ComCallers(source, race.Players, callerPositions, h);
        if (enemyEnabled && callers.Count == 0)
            Debug.LogError("[Master] COM野次役がありません。Caller Model または Breathing Model を指定してください。", this);
    }
    private void OnDestroy()
    {
        foreach (var s in balls) if (s.obj) Destroy(s.obj.gameObject);
        balls.Clear();
        callers?.Dispose();
    }

    public bool Shoot(string word, int power, Camera cam)
    {
        if (!Ready || !race.Running || !cam || power < 1) return false;
        if (relay.Receiving && !relay.voice.Cheer) return false;
        Ray ray = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0));
        float begin = Mathf.Clamp(spawnDistance, 0, rayLength - .1f);
        Vector3 start = relay.Receiving ? relay.ReceiverMouth : ray.GetPoint(begin);
        Vector3 direction = ray.direction;
        float speed = Mathf.Max(1f, shootPower);
        // カメラは走者の現在位置に合わせる。追尾完了時だけ発射方向に移動分を加味。
        // 発射後の弾道は固定し、横切った別の走者にも命中する。
        var target = relay.LockedRunner;
        if (relay.Receiving && target)
        {
            Vector3 toRunner = target.transform.position + Vector3.up * relay.targetHeight - start;
            if (toRunner.sqrMagnitude > .001f) direction = toRunner.normalized;
        }
        if (target && !target.AtLine)
        {
            Vector3 line = target.transform.position + Vector3.up * relay.targetHeight - start;
            for (int i = 0; i < 2; i++)
            {
                float lead = target.CurrentSpeed * target.Multiplier * line.magnitude / speed;
                line = target.Ahead(Mathf.Min(lead, Mathf.Max(0, target.StopAt - target.TotalDistance)))
                       + Vector3.up * relay.targetHeight - start;
            }
            if (line.sqrMagnitude > .001f) direction = line.normalized;
        }
        float distance = rayLength - begin;
        return Launch(word, power, relay.voice.Cheer, false, start, start + direction * distance, distance / speed);
    }

    private bool Launch(string word, int power, bool cheer, bool enemy, Vector3 start, Vector3 end, float duration, int target = -1)
    {
        var obj = glyphs.CreateWord(word, cheer, enemy);
        if (!obj) return false;
        var s = new Shot
        {
            obj = obj,
            start = start,
            end = end,
            duration = Mathf.Max(.01f, duration),
            power = power,
            cheer = cheer,
            enemy = enemy,
            target = target,
            teamOnly = !enemy && relay.Receiving,
            born = Time.frameCount
        };
        Pose(s, start);
        balls.Add(s);
        if (!enemy || target == 0) relay.Sound?.Throw(enemy);
        return true;
    }
    private void Pose(Shot s, Vector3 position)
    {
        var cam = s.enemy ? relay.runnerCamera : relay.supportCamera;
        s.obj.SetPositionAndRotation(position, cam.transform.rotation);
        // COM同士の投擲はカメラから遠くても巨大化させない。
        float span = 2 * Vector3.Distance(position, cam.transform.position) * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
        float unit = Mathf.Min(.105f, .68f * cam.aspect / Mathf.Max(1, s.obj.childCount));
        float size = Mathf.Clamp(span * unit, .04f, 2.5f);
        if (s.enemy && s.target > 0) size = Mathf.Min(size, .72f);
        if (s.enemy) size = Mathf.Lerp(.09f, size, M_Sideline.Ease(s.age / .23f));
        s.obj.localScale = Vector3.one * size;
    }
    private bool CanTarget(int i)
    {
        var r = race.Players[i];
        return race.PlaceOf(i) <= 2 && !r.AtLine && r.Progress >= .09f &&
            r.Progress < Mathf.Min(.86f, race.cheerStart) && (1f - r.Progress) * r.LapLength >= 28f;
    }
    private int PickTarget()
    {
        int other = -1;
        for (int i = 0; i < race.Players.Length; i++)
        {
            if (!CanTarget(i)) continue;
            if (race.PlaceOf(i) == preferredRank) return i;
            other = i;
        }
        return other;
    }
    private Vector3 Predict(int index)
    {
        var r = race.Players[index];
        return r.Ahead(r.CurrentSpeed * r.Multiplier * warningSeconds) + Vector3.up * relay.targetHeight;
    }
    private void TryAttack()
    {
        if (callers == null || callers.Count == 0) return;
        // 予備動作中に3位以下に落ちた場合も、改めて対象と投げ手を選ぶ。
        if (!enemyEnabled || !Ready || (pending >= 0 && !CanTarget(targetTeam))) pending = -1;
        if (enemyEnabled && Ready && pending < 0 && race.Seconds >= nextAttack)
        {
            targetTeam = PickTarget();
            if (targetTeam >= 0)
            {
                var tr = race.Players[targetTeam].transform;
                pending = callers.Prepare(tr.position, tr.forward, Predict(targetTeam), race.Seconds, targetTeam);
                releaseAt = race.Seconds + callPreparation;
            }
        }
        callers.Face(pending >= 0 ? Predict(targetTeam) : Center(0), race.Seconds);
        if (pending < 0 || race.Seconds < releaseAt) return;
        Vector3 start = callers.Mouth(pending);
        pending = -1;
        nextAttack = race.Seconds + Mathf.Max(warningSeconds + 1, enemyInterval) - callPreparation;
        string word = relay.voice.GetEnemyWord(ref enemyIndex);
        if (!Launch(word, enemyPower, false, true, start, Predict(targetTeam), warningSeconds, targetTeam)) return;
        preferredRank = 3 - race.PlaceOf(targetTeam);
        if (targetTeam == 0) incoming = warningSeconds;
    }
    private Vector3 Center(int i) => race.Players[i].transform.position + Vector3.up * relay.targetHeight;

    private void LateUpdate()
    {
        if (!race.Running || !relay.IsPlaying || Time.deltaTime <= 0)
        {
            hasLast = false;
            return;
        }
        if (!hasLast)
        {
            for (int i = 0; i < last.Length; i++) last[i] = Center(i);
            hasLast = true;
        }
        TryAttack();
        for (int j = balls.Count - 1; j >= 0; j--)
        {
            Shot s = balls[j];
            if (s.born == Time.frameCount) continue;
            float dt = Mathf.Min(Time.deltaTime, s.duration - s.age);
            s.age += dt;
            if (s.enemy && s.target == 0) incoming = Mathf.Max(0, s.duration - s.age);
            Vector3 from = s.obj.position, to = Vector3.Lerp(s.start, s.end, s.age / s.duration);
            if (s.enemy)
            {
                float u = s.age / s.duration;
                float arc = Mathf.Min(3.5f, (s.end - s.start).magnitude * .12f);
                to += Vector3.up * (4 * u * (1 - u) * arc);
            }
            float radius = s.enemy ? enemyRadius : sphereRadius;
            float best = float.PositiveInfinity;
            M_TrackRunner hit = null;
            for (int i = 0; i < race.Players.Length; i++)
            {
                // 交換中の応援は途中で相手が横切っても味方だけに効く。
                if (s.teamOnly && i != 0) continue;
                if (s.enemy && (i != s.target || race.PlaceOf(i) > 2 || race.Players[i].AtLine)) continue;
                Vector3 current = Vector3.Lerp(last[i], Center(i), dt / Time.deltaTime);
                Vector3 a = from - last[i], b = to - current;
                float miss = M_Impact.MissSquared(a.x, a.y, a.z, b.x, b.y, b.z);
                if (miss > radius * radius || miss >= best) continue;
                best = miss;
                hit = race.Players[i];
            }
            Pose(s, to);
            if (!hit && s.age < s.duration - .00001f) continue;
            if (hit)
            {
                hit.SetEffect(M_Rules.Factor(s.cheer, s.power, maxBoost, maxSlow), seconds);
                if (hit.TryGetComponent<M_StaminaController>(out var hitStamina))
                {
                    float staminaPower = Mathf.Clamp(s.power, 1, 100) * .01f;
                    if (s.cheer)
                    {
                        float amount = hitStamina.MaxStamina * (maxStaminaRecoverPercent * staminaPower) * .01f;
                        hitStamina.RecoverStamina(amount);
                    }
                    else
                    {
                        float maxPercent = s.enemy ? enemyMaxStaminaDamagePercent : maxStaminaDamagePercent;
                        float amount = hitStamina.MaxStamina * (maxPercent * staminaPower) * .01f;
                        hitStamina.ConsumeStamina(amount);
                    }
                }
                if (!s.enemy || s.target == 0)
                {
                    relay.Sound?.Hit();
                    relay.Hit(hit, s.cheer, s.enemy);
                }
            }
            if (s.enemy && s.target == 0)
            {
                incoming = 0;
                if (!hit) relay.Sound?.Dodge();
                notice = hit ? "野次が命中！  減速中" : "回避成功！";
                noticeUntil = Time.time + 1.25f;
            }
            Destroy(s.obj.gameObject);
            balls.RemoveAt(j);
        }
        for (int i = 0; i < last.Length; i++) last[i] = Center(i);
    }
    public void Clear()
    {
        foreach (var s in balls) if (s.obj) Destroy(s.obj.gameObject);
        balls.Clear();
        incoming = noticeUntil = 0;
        pending = -1;
        hasLast = false;
        nextAttack = race.Seconds + 2;
    }
}
