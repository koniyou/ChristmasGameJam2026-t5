
using UnityEngine;

public class CameraController_2 : MonoBehaviour
{
    [Header("カメラ設定")]
    public Transform playerCamera;
    public float mouseSensitivity = 200f;

    public float moveSpeed = 5f;

    private float xRotation = 0f;
    private float yRotation = 0f;

    void Start()
    {
        // マウスカーソルを画面中央に固定
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Vector3 rotation = transform.localEulerAngles;

        xRotation = rotation.x;
        yRotation = rotation.y;

        if (xRotation > 180f)
            xRotation -= 360f;

        if (yRotation > 180f)
            yRotation -= 360f;
    }

    void Update()
    {

        float rotateSpeed = 100f;
        // マウス入力を取得
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        float horizontal = 0f;
        float vertical = 0f;

        if (Input.GetKey(KeyCode.A))
            horizontal = -1f;

        if (Input.GetKey(KeyCode.D))
            horizontal = 1f;

        if (Input.GetKey(KeyCode.W))
            vertical = 1f;

        if (Input.GetKey(KeyCode.S))
            vertical = -1f;


        // 上下の回転
        xRotation -= mouseY;

        yRotation += mouseX;
        transform.rotation = Quaternion.Euler(xRotation, yRotation, 0f);

        yRotation += horizontal * rotateSpeed * Time.deltaTime;
        xRotation -= vertical * rotateSpeed * Time.deltaTime;

        transform.rotation = Quaternion.Euler(
            xRotation,
            yRotation,
            0f
        );

        // Escでカーソル解除
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
