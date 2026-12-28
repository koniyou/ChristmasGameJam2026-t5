
using UnityEngine;

[RequireComponent(typeof(TrackRunner))]
public class PlayerController : MonoBehaviour
{
    [Header("左右移動設定")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("移動範囲")]
    [SerializeField] private float maxLateralOffset = 2f;

    private TrackRunner trackRunner;
    private float lateralPosition;

    private void Start()
    {
        trackRunner = GetComponent<TrackRunner>();
        lateralPosition = 0f;

        trackRunner.SetLateralOffset(lateralPosition);
    }

    private void Update()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");

        lateralPosition +=
            horizontal * moveSpeed * Time.deltaTime;

        lateralPosition = Mathf.Clamp(
            lateralPosition,
            -maxLateralOffset,
            maxLateralOffset
        );

        trackRunner.SetLateralOffset(lateralPosition);
    }
}
