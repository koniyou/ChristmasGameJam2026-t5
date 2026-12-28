
using UnityEngine;
using System.Collections.Generic;

public class BallShooter : MonoBehaviour
{
    [Header("発射設定")]
    public GameObject ballPrefab;
    public float shootPower = 20f;
    public float spawnDistance = 1f;

    [Header("判定範囲")]
    public float rangeWidth = 3f;
    public float rangeHeight = 3f;


    [Header("Gizmo設定")]

    public Color gizmoColor = Color.green;
    public float rayLength = 5f;
    public float sphereRadius = 0.2f;

    public float rangeOffsetY = -1f;

    private GameObject currentBall;

    private List<GameObject> balls = new List<GameObject>();

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            Shoot();
        }

        CheckBallDistance();
    }

    void Shoot()
    {
        // メインカメラを取得
        Camera cam = Camera.main;

        // 画面中央からRayを飛ばす
        Ray ray = cam.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        // 球が存在している場合は発射しない
        /*if (currentBall != null)
        {
            return;
        }
        */

        Vector3 spawnPosition =
            ray.origin + ray.direction * spawnDistance;

        Debug.Log("ボール生成位置：" + spawnPosition);

        currentBall = Instantiate(
            ballPrefab,
            spawnPosition,
            Quaternion.identity
        );

        balls.Add(currentBall);

        // Rayと同じ方向に発射
        Rigidbody rb = currentBall.GetComponent<Rigidbody>();

        rb.AddForce(
            ray.direction * shootPower * 100f,
            ForceMode.Impulse
        );
    }


    void CheckBallDistance()
    {
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            if (balls[i] == null)
            {
                balls.RemoveAt(i);
                continue;
            }

            Vector3 localPos =
                transform.InverseTransformPoint(
                balls[i].transform.position
                );

            bool outsideRange =
                        localPos.x < -rangeWidth / 2f ||
                        localPos.x > rangeWidth / 2f ||
                        localPos.y < rangeOffsetY - rangeHeight / 2f ||
                        localPos.y > rangeOffsetY + rangeHeight / 2f ||
                        localPos.z < 0f ||
                        localPos.z > rayLength;

            if (outsideRange)
            {
                Destroy(balls[i]);
                balls.RemoveAt(i);
            }
        }
    }


    void OnDrawGizmos()
    {
        // Gizmoの色
        Gizmos.color = Color.red;

        // カメラのTransformを基準にする
        Matrix4x4 oldMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;


        // 範囲の中心
        Vector3 center =
            new Vector3(
                0f,
                rangeOffsetY,
                rayLength / 2f
            );

        // 範囲の大きさ
        Vector3 size = new Vector3(
            rangeWidth,
            rangeHeight,
            rayLength
        );

        Gizmos.DrawWireCube(Vector3.zero, size);

        Gizmos.matrix = oldMatrix;

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position + transform.forward * spawnDistance,
            0.3f
        );
    }
}
