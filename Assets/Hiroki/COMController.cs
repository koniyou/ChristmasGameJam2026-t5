using UnityEngine;

public class COMController : MonoBehaviour
{
    [Header("移動設定")]
    public float moveSpeed = 5f;

    [Header("旋回設定")]
    public float rotationSpeed = 60f;

    private float groundHeight;

    void Start()
    {
        groundHeight = transform.position.y;
    }

    void Update()
    {
        // 前進
        transform.Translate(
            Vector3.forward * moveSpeed * Time.deltaTime
        );

        // 高さを固定
        transform.position = new Vector3(
            transform.position.x,
            groundHeight,
            transform.position.z
        );

        // 旋回
        transform.Rotate(
            Vector3.up * rotationSpeed * Time.deltaTime
        );
    }
}