using UnityEngine;

public class COMController : MonoBehaviour
{
    [Header("移動設定")]
    public float moveSpeed = 5f;

    [Header("旋回設定")]
    public float rotationSpeed = 60f;

    private Rigidbody rb;
    private float groundHeight;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        groundHeight = rb.position.y;
    }

    void FixedUpdate()
    {
        // 先に旋回
        Quaternion nextRotation =
            rb.rotation * Quaternion.Euler(
                0f,
                rotationSpeed * Time.fixedDeltaTime,
                0f
            );

        rb.MoveRotation(nextRotation);

        // 旋回後の向きに合わせて前進
        Vector3 moveDirection = nextRotation * Vector3.forward;

        Vector3 nextPosition =
            rb.position + moveDirection * moveSpeed * Time.fixedDeltaTime;

        // 高さを固定
        nextPosition.y = groundHeight;

        rb.MovePosition(nextPosition);
    }
}