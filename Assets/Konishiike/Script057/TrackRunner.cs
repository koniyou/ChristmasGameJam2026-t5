using UnityEngine;

[DisallowMultipleComponent]
public sealed class TrackRunner : MonoBehaviour
{
    [Tooltip("シーンに配置した JamTrack の Oval を指定")]
    [SerializeField] private MeshFilter track;
    [Tooltip("内側から数えたレーン番号。上限はトラックに合わせて補正")]
    [SerializeField, Range(1, 8)] private int lane = 1;
    [Tooltip("移動速度（m/s）。0 で一時停止")]
    [SerializeField, Min(0)] private float speed = 5f;
    [SerializeField] private bool reverse;
    [Tooltip("路面からオブジェクトの原点までの高さ（m）")]
    [SerializeField] private float heightOffset = 0.01f;
    [Tooltip("モデルの正面が +Z 以外の場合の向き補正（度）")]
    [SerializeField] private float yawOffset;
    [Tooltip("白線から進行方向にずらす初期距離（m）")]
    [SerializeField] private float startOffset;

    private float halfStraight, innerRadius, laneWidth, distance;
    private int laneCount;

    private void Start()
    {
        if (!track || !track.sharedMesh || track.transform.IsChildOf(transform))
        {
            Debug.LogError("Track に走者とは別の Oval を指定してください。", this);
            enabled = false;
            return;
        }

        // JamTrack の生成メッシュ。Hierarchy 上の名前は変更可能。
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

        float scale = track.transform.TransformVector(Vector3.right).magnitude;
        if (scale < 0.00001f || track.transform.TransformVector(Vector3.forward).sqrMagnitude < 1e-10f)
        {
            Debug.LogError("トラックの X・Z の Scale を 0 以外にしてください。", this);
            enabled = false;
            return;
        }
        // 右側の直線と上側の半円の接点が距離 0。白線の中心はそこから 1.955 m 手前。
        distance = -1.955f + (reverse ? -startOffset : startOffset) / scale;
        Advance(0f);
    }

    private void SetDimensions(float half, float inner, float width, int count)
    {
        halfStraight = half;
        innerRadius = inner;
        laneWidth = width;
        laneCount = count;
    }

    private void Update()
    {
        if (track) Advance(Mathf.Max(0f, speed) * Time.deltaTime);
    }

    private void Advance(float metres)
    {
        lane = Mathf.Clamp(lane, 1, laneCount);
        float radius = innerRadius + (lane - 0.5f) * laneWidth;
        float arc = Mathf.PI * radius;
        float halfLap = arc + 2f * halfStraight;
        Transform t = track.transform;
        float direction = reverse ? -1f : 1f;
        Vector3 tangent;
        Sample(distance, radius, arc, halfLap, out tangent);
        float scale = t.TransformVector(tangent).magnitude;
        if (scale < 0.00001f) return;
        distance = Mathf.Repeat(distance + direction * metres / scale, 2f * halfLap);
        Vector3 point = Sample(distance, radius, arc, halfLap, out tangent);
        Vector3 forward = t.TransformVector(tangent) * direction;
        Quaternion rotation = Quaternion.LookRotation(forward, t.up);
        transform.SetPositionAndRotation(t.TransformPoint(point) + t.up * heightOffset,
            rotation * Quaternion.Euler(0f, yawOffset, 0f));
    }

    // 後半は前半を原点の周りに180度回転した形。
    private Vector3 Sample(float d, float radius, float arc, float halfLap, out Vector3 tangent)
    {
        d = Mathf.Repeat(d, 2f * halfLap);
        float side = d < halfLap ? 1f : -1f;
        if (side < 0f) d -= halfLap;
        if (d < arc)
        {
            float angle = d / radius;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            tangent = side * new Vector3(-z, 0f, x);
            return side * new Vector3(radius * x, 0f, halfStraight + radius * z);
        }
        tangent = side * Vector3.back;
        return side * new Vector3(-radius, 0f, halfStraight - (d - arc));
    }
}
