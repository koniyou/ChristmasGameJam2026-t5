
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class M_TrackRunner : MonoBehaviour
{
    [Tooltip("シーンに配置した JamTrack の Oval を指定")]
    [SerializeField] private MeshFilter track;

    [Header("レーン設定")]
    [SerializeField, Range(1, 8)] private int lane = 1;
    [SerializeField, Range(1, 8)] private int centerLane = 4;

    [Header("走行設定")]
    [SerializeField, Min(0)] private float speed = 5f;
    [SerializeField] private bool reverse = true;
    [SerializeField] private float heightOffset = 0.01f;
    [SerializeField] private float yawOffset;
    [SerializeField] private float startOffset;

    [Header("左右移動")]
    [SerializeField] private float lateralOffset;

    private CharacterController controller;

    private float halfStraight;
    private float innerRadius;
    private float laneWidth;
    private float distance;
    private int laneCount;

    private float initialLateralOffset;
    private bool raceStarted = false;

    public float Progress { get; private set; }

    // スタートからの累積走行距離
    public float TotalDistance { get; private set; }
    public float LapLength { get; private set; }
    public MeshFilter Track => track;
    public float Multiplier => Time.time < effectUntil ? multiplier : 1f;
    private float effectUntil, multiplier = 1;
    public void SetEffect(float factor, float seconds)
    {
        multiplier = Mathf.Clamp(factor, .35f, 2f);
        effectUntil = Time.time + Mathf.Max(0, seconds);
    }

    // 現在の走行速度
    public float CurrentSpeed => speed;
    public bool Clockwise => reverse;
    public int HomeLane => lane;
    public int LaneCount => laneCount;
    public int CurrentLane => Mathf.Clamp(Mathf.RoundToInt(centerLane + lateralOffset / laneWidth),1,laneCount);
    public bool InLane(int number) => Mathf.Abs(lateralOffset - Offset(number)) < .18f;
    public float TrafficLimit { get; set; } = float.PositiveInfinity;
    public bool Following { get; private set; }
    public float FinishLead { get; private set; }
    public float StopAt { get; set; } = float.PositiveInfinity;
    public void BeginLeg(int nextLap)
    {
        StopAt=nextLap*LapLength;
        Progress=0;
    }
    public float HomeStraight => Mathf.Max(0f,halfStraight * track.transform.TransformVector(Vector3.right).magnitude + startOffset);
    public int FixedLane { get; private set; }
    private float toStraight;
    public void ApproachLane(int number, float metresToStraight)
    {
        FixedLane = number;
        toStraight = Mathf.Max(0f,metresToStraight);
    }
    public Vector3 GroundAhead(float metres,int onLane) => Ahead(metres,onLane)-track.transform.up*heightOffset;
    public bool AtLine => TotalDistance >= StopAt - .0005f;
    private float Offset(int number) => (Mathf.Clamp(number,1,laneCount)-centerLane)*laneWidth;
    public void Steer(int number,float rate)
    {
        if (FixedLane != 0) return;
        lateralOffset = Mathf.MoveTowards(lateralOffset,Offset(number),Mathf.Max(.1f,rate)*Time.deltaTime);
    }

    // 発射時点で一度だけ着弾候補を求める。発射後の移動を追跡しない。
    public Vector3 Ahead(float metres,int onLane=0)
    {
        float radius = innerRadius + (centerLane - .5f) * laneWidth;
        float arc = Mathf.PI * radius;
        float scale = Mathf.Max(.0001f,track.transform.TransformVector(Vector3.right).magnitude);
        var point = Sample(distance + (reverse?-1:1)*metres/scale,radius,arc,arc+2*halfStraight,out Vector3 tangent);
        point += Vector3.Cross(Vector3.up,tangent).normalized*(onLane>0?Offset(onLane):lateralOffset);
        return track.transform.TransformPoint(point)+track.transform.up*heightOffset;
    }

    // Laneで設定した初期位置
    public float InitialLateralOffset => initialLateralOffset;
    public bool RaceStarted => raceStarted;

    // 走行速度を変更する
    public void SetSpeed(float newSpeed)
    {
        speed = Mathf.Max(0f, newSpeed);
    }
    // レース開始
    public void StartRace()
    {
        raceStarted = true;
    }
    // レース開始前に初期位置へ配置
    public void SetInitialPosition()
    {
        if (track == null || !track.sharedMesh)
        {
            return;
        }

        // CharacterControllerを取得
        if (controller == null)
        {
            controller = GetComponent<CharacterController>();
        }

        Advance(0f);

    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (!track || !track.sharedMesh ||
            track.transform.IsChildOf(transform))
        {
            Debug.LogError("Track に走者とは別の Oval を指定してください。", this);
            enabled = false;
            return;
        }

        switch (track.sharedMesh.name)
        {
            case "Oval2m":
                SetDimensions(5f, 4f, 1f, 2);
                break;

            case "Oval4m":
                SetDimensions(10f, 8f, 1f, 4);
                break;

            case "Oval400":
                SetDimensions(42.194695f, 36.5f, 1.22f, 8);
                break;

            default:
                Debug.LogError("Oval2m / Oval4m / Oval400 のいずれかを指定してください。", this);
                enabled = false;
                return;
        }

        // レーン番号を補正
        lane = Mathf.Clamp(lane, 1, laneCount);
        centerLane = Mathf.Clamp(centerLane, 1, laneCount);

        // Laneで指定した初期位置をLane4基準に変換
        initialLateralOffset = (lane - centerLane) * laneWidth;
        lateralOffset = initialLateralOffset;

        float scale = track.transform.TransformVector(Vector3.right).magnitude;

        if (scale < 0.00001f ||
            track.transform.TransformVector(Vector3.forward).sqrMagnitude < 1e-10f)
        {
            Debug.LogError("トラックの X・Z の Scale を 0 以外にしてください。", this);
            enabled = false;
            return;
        }

        // 4番のゲートと同じ右直線中央を起点にする。
        float mid = innerRadius + (centerLane - 0.5f) * laneWidth;
        LapLength = (2f * Mathf.PI * mid + 4f * halfStraight) * scale;
        distance = -halfStraight +
            (reverse ? -startOffset : startOffset) / scale;
    }

    private void SetDimensions(float half, float inner, float width, int count)
    {
        halfStraight = half;
        innerRadius = inner;
        laneWidth = width;
        laneCount = count;
    }

    // PlayerControllerから左右位置を受け取る
    public void SetLateralOffset(float offset)
    {
        lateralOffset = offset;
    }


    private void Update()
    {
        if (track && raceStarted)
        {
            float delta = Mathf.Max(0f,speed) * Multiplier * Time.deltaTime;
            Following=delta>TrafficLimit;
            delta=Mathf.Min(delta,TrafficLimit);
            float remaining=Mathf.Max(0,StopAt-TotalDistance);
            FinishLead=delta>remaining && delta>0 ? (1-remaining/delta)*Time.deltaTime : 0;
            if (FixedLane != 0)
            {
                // 直線の少し手前から滑らかに合流し、直線の入口でレーン中心に一致。
                float t = toStraight <= delta ? 1f : delta / toStraight;
                lateralOffset = Mathf.Lerp(lateralOffset,Offset(FixedLane),t);
            }
            Advance(Mathf.Min(delta, remaining));
        }
    }


    private void Advance(float metres)
    {
        // 左右移動の中心となるレーンの半径
        float radius =
            innerRadius + (centerLane - 0.5f) * laneWidth;

        float arc = Mathf.PI * radius;
        float halfLap = arc + 2f * halfStraight;

        Transform t = track.transform;
        float direction = reverse ? -1f : 1f;

        Vector3 tangent;
        float scale = t.TransformVector(Vector3.right).magnitude;
        if (scale < 0.00001f) return;
        TotalDistance = Mathf.Min(StopAt, TotalDistance + metres);
        // M_Game の Oval は XZ 等倍。毎フレーム同じ基準線からサンプルし、周ごとの位置ずれを防ぐ。
        float progressMetres=AtLine ? 0 : Mathf.Repeat(TotalDistance,LapLength);
        distance = -halfStraight + direction * (startOffset + progressMetres) / scale;

        // 基本の走行位置
        Vector3 point = Sample(
            distance,
            radius,
            arc,
            halfLap,
            out tangent
        );

        // コースに対する横方向
        Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;

        // 左右移動を位置にだけ反映
        point += right * lateralOffset;

        Vector3 forward = t.TransformVector(tangent) * direction;

        Quaternion rotation = Quaternion.LookRotation(forward, t.up);

        Vector3 targetPosition =
            t.TransformPoint(point) + t.up * heightOffset;

        if (raceStarted) controller.Move(targetPosition - transform.position);
        else
        {
            controller.enabled = false;
            transform.position = targetPosition;
            controller.enabled = true;
        }

        transform.rotation =
            rotation * Quaternion.Euler(0f, yawOffset, 0f);

        Progress = AtLine ? 1f : Mathf.Repeat(TotalDistance / LapLength, 1f);
    }

    private Vector3 Sample(
        float d,
        float radius,
        float arc,
        float halfLap,
        out Vector3 tangent)
    {
        d = Mathf.Repeat(d, 2f * halfLap);

        float side = d < halfLap ? 1f : -1f;

        if (side < 0f)
        {
            d -= halfLap;
        }

        if (d < arc)
        {
            float angle = d / radius;

            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);

            tangent = side * new Vector3(-z, 0f, x);

            return side * new Vector3(
                radius * x,
                0f,
                halfStraight + radius * z
            );
        }

        tangent = side * Vector3.back;

        return side * new Vector3(
            -radius,
            0f,
            halfStraight - (d - arc)
        );
    }
}
