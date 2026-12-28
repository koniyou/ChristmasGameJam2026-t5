
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class TrackRunner : MonoBehaviour
{
    [Tooltip("シーンに配置した JamTrack の Oval を指定")]
    [SerializeField] private MeshFilter track;

    [SerializeField, Range(1, 8)] private int lane = 1;
    [SerializeField, Min(0)] private float speed = 5f;
    [SerializeField] private bool reverse;
    [SerializeField] private float heightOffset = 0.01f;
    [SerializeField] private float yawOffset;
    [SerializeField] private float startOffset;
    [SerializeField] private float lateralOffset;

    private CharacterController controller;

    private float halfStraight;
    private float innerRadius;
    private float laneWidth;
    private float distance;
    private int laneCount;
    private float startDistance;

    public float Progress { get; private set; }

    private void Start()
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

        float scale = track.transform.TransformVector(Vector3.right).magnitude;

        if (scale < 0.00001f ||
            track.transform.TransformVector(Vector3.forward).sqrMagnitude < 1e-10f)
        {
            Debug.LogError("トラックの X・Z の Scale を 0 以外にしてください。", this);
            enabled = false;
            return;
        }

        distance = -1.955f +
            (reverse ? -startOffset : startOffset) / scale;

        Advance(0f);
        startDistance = distance;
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
        if (track)
        {
            Advance(Mathf.Max(0f, speed) * Time.deltaTime);
        }
    }

    private void Advance(float metres)
    {
        lane = Mathf.Clamp(lane, 1, laneCount);

        float radius =
            innerRadius + (lane - 0.5f) * laneWidth + lateralOffset;

        float arc = Mathf.PI * radius;
        float halfLap = arc + 2f * halfStraight;

        Transform t = track.transform;
        float direction = reverse ? -1f : 1f;

        Vector3 tangent;
        Sample(distance, radius, arc, halfLap, out tangent);

        float scale = t.TransformVector(tangent).magnitude;
        if (scale < 0.00001f) return;

        distance = Mathf.Repeat(
            distance + direction * metres / scale,
            2f * halfLap
        );

        Vector3 point = Sample(distance, radius, arc, halfLap, out tangent);

        Vector3 forward = t.TransformVector(tangent) * direction;

        Quaternion rotation = Quaternion.LookRotation(forward, t.up);

        Vector3 targetPosition =
            t.TransformPoint(point) + t.up * heightOffset;

        // Transformを直接移動せず、衝突判定を通して移動
        controller.Move(targetPosition - transform.position);

        transform.rotation =
            rotation * Quaternion.Euler(0f, yawOffset, 0f);

        float lapLength = 2f * (Mathf.PI * radius + halfStraight);

        Progress = Mathf.Repeat(
            direction * (distance - startDistance),
            lapLength
        ) / lapLength;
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
