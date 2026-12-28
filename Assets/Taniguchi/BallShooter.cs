
using UnityEngine;

public class BallShooter : MonoBehaviour
{
    [Header("発射設定")]
    public GameObject ballPrefab;
    public float shootPower = 20f;
    public float spawnDistance = 1f;

    private GameObject currentBall;

    void Update()
    {
        // スペースキーで発射
        if (Input.GetKeyDown(KeyCode.Space))
        {
            Shoot();
        }
    }

    void Shoot()
    {

        if (currentBall != null)
        {
            return;
        }

        Transform cam = Camera.main.transform;


        Vector3 spawnPosition =
            cam.position + cam.forward * spawnDistance;

        GameObject ball = Instantiate(
            ballPrefab,
            spawnPosition,
            Quaternion.identity
        );


        Rigidbody rb = ball.GetComponent<Rigidbody>();

        rb.AddForce(
            cam.forward * shootPower * 100f,
            ForceMode.Impulse
        );
    }
}
