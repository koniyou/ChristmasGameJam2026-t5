using UnityEngine;

/// <summary>固定位置から走者を見守るカメラ。Game 画面をクリックして操作開始、Esc で解除。</summary>
[DisallowMultipleComponent]
public sealed class TrackCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("追いかける走者。未指定でも手動操作は可能")]
    [SerializeField] private Transform target;
    [Tooltip("対象の原点から注視点までの高さ（ワールド座標の Y 方向、m）")]
    [SerializeField] private float targetHeight = 0.5f;

    [Header("Trackpad")]
    [Tooltip("指の移動に対する回転感度。プロジェクトの Mouse X / Y を使用")]
    [SerializeField, Min(0.01f)] private float sensitivity = 1.5f;
    [SerializeField] private bool invertY;
    [Tooltip("水平から見上げ・見下ろしできる最大角度（度）")]
    [SerializeField, Range(5f, 89f)] private float pitchLimit = 80f;

    [Header("Auto Follow")]
    [Tooltip("最後に指を動かしてから自動追従が始まるまでの秒数")]
    [SerializeField, Min(0f)] private float returnDelay = 0.5f;
    [Tooltip("大きくするほどゆっくり対象へ向き直る（秒）")]
    [SerializeField, Min(0.05f)] private float smoothTime = 0.65f;
    [Tooltip("自動追従の最高回転速度（度/秒）。手動操作には影響しない")]
    [SerializeField, Min(1f)] private float maxTurnSpeed = 100f;
    [Tooltip("画面中央からこの角度以内は追従しない（度）。0 で中央まで戻る")]
    [SerializeField, Range(0f, 20f)] private float deadZone = 3f;

    // x が左右の角度、y が上下の角度。Unity の X 軸回転は下向きが正。
    private Vector2 angles;
    private Vector2 velocity;
    private float wait;
    private bool hasCursor;

    private void OnEnable()
    {
        Vector3 rotation = transform.eulerAngles;
        angles = new Vector2(rotation.y, Mathf.DeltaAngle(0f, rotation.x));
        velocity = Vector2.zero;
        wait = 0f;
    }

    private void LateUpdate()
    {
        Vector2 input = ReadTrackpad();
        if (Time.deltaTime <= 0f) return;

        Vector3 direction = target
            ? target.position + Vector3.up * targetHeight - transform.position
            : Vector3.zero;
        UpdateAngles(input, direction, Time.deltaTime);
        transform.rotation = Quaternion.Euler(angles.y, angles.x, 0f);
    }

    private void UpdateAngles(Vector2 input, Vector3 direction, float dt)
    {
        if (input.sqrMagnitude > 0.0001f)
        {
            // 入力はすでに1フレーム分の移動量。deltaTime は掛けない。
            angles.x += input.x * sensitivity;
            angles.y += input.y * sensitivity * (invertY ? 1f : -1f);
            velocity = Vector2.zero;
            wait = returnDelay;
        }
        else if (wait > 0f)
        {
            wait -= dt;
        }
        else if (direction.sqrMagnitude > 0.000001f)
        {
            float horizontal = Mathf.Sqrt(direction.x * direction.x + direction.z * direction.z);
            float yaw = horizontal > 0.0001f
                ? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg
                : angles.x;
            float pitch = -Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg;

            // 0度をまたぐときも近い側へ回り、中央に少し遊びを残す。
            Vector2 error = new Vector2(Mathf.DeltaAngle(angles.x, yaw),
                Mathf.Clamp(pitch, -pitchLimit, pitchLimit) - angles.y);
            Vector2 correction = Vector2.MoveTowards(error, Vector2.zero, deadZone);
            if (correction.sqrMagnitude > 0f)
                angles = Vector2.SmoothDamp(angles, angles + correction, ref velocity,
                    smoothTime, maxTurnSpeed, dt);
            else
                velocity = Vector2.zero;
        }
        else
        {
            velocity = Vector2.zero;
        }

        angles.x = Mathf.Repeat(angles.x, 360f);
        angles.y = Mathf.Clamp(angles.y, -pitchLimit, pitchLimit);
    }

    private Vector2 ReadTrackpad()
    {
        if (!Application.isFocused || Input.GetKeyDown(KeyCode.Escape))
        {
            ReleaseCursor();
            return Vector2.zero;
        }

        if (!hasCursor || Cursor.lockState != CursorLockMode.Locked)
        {
            // クリック後は押し続けなくてよい。ロックした瞬間の移動量は無視する。
            if (Input.GetMouseButtonDown(0))
            {
                Cursor.lockState = CursorLockMode.Locked;
                hasCursor = true;
            }
            return Vector2.zero;
        }
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) ReleaseCursor();
    }

    private void OnDisable() => ReleaseCursor();

    private void ReleaseCursor()
    {
        if (hasCursor && Cursor.lockState == CursorLockMode.Locked)
            Cursor.lockState = CursorLockMode.None;
        hasCursor = false;
    }
}
