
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

    private GameObject currentBall;

    private List<GameObject> balls = new List<GameObject>();

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            Shoot();
        }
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

        currentBall = Instantiate(
            ballPrefab,
            spawnPosition,
            Quaternion.identity
        );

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

            float distance = Vector3.Distance(
                transform.position,
                balls[i].transform.position
            );

            if (distance > rayLength)
            {
                Destroy(balls[i]);
                balls.RemoveAt(i);
            }
        }
    }

    bool IsOutsideRange(GameObject block)
    {
        Vector3 localPosition =
            transform.InverseTransformPoint(block.transform.position);

        if (localPosition.z < 0 || localPosition.z > rayLength)
            return true;

        if (Mathf.Abs(localPosition.x) > rangeWidth / 2f)
            return true;

        if (Mathf.Abs(localPosition.y) > rangeHeight / 2f)
            return true;

        return false;
    }

    void CheckBlockDistance()
    {
        GameObject[] blocks = GameObject.FindGameObjectsWithTag("Block");

        foreach (GameObject block in blocks)
        {
            if (IsOutsideRange(block))
            {
                Destroy(block);
            }
        }
    }


    void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.DrawWireCube(new Vector3(0, 0, rangeWidth / 2f), new Vector3(rangeWidth, rangeHeight, rayLength));
    }
}
