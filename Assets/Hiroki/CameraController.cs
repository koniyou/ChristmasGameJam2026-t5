
using UnityEngine;

public class CameraController : MonoBehaviour
{
    public Transform target;

    private Vector3 offset;

    void Start()
    {
        offset = target.InverseTransformPoint(transform.position);
    }

    void LateUpdate()
    {
        if (target == null) return;

        // プレイヤーの向きに合わせてカメラ位置を変更
        transform.position = target.TransformPoint(offset);

        // プレイヤーと同じ方向を向く
        transform.rotation = target.rotation;
    }
}
