
using UnityEngine;

[RequireComponent(typeof(TrackRunner))]
[RequireComponent(typeof(StaminaController))]
public class PlayerController : MonoBehaviour
{
    [Header("左右移動設定")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("移動範囲")]
    [SerializeField] private float maxLateralOffset = 2f;

    [Header("初期位置")]
    [SerializeField] private float centerPosition = 0f;

    [Header("加速・減速設定")]
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float deceleration = 20f;

    [Header("スタミナ消費設定")]
    [SerializeField] private float accelerationCost = 4f;
    [SerializeField] private float decelerationCost = 1f;
    [SerializeField] private float normalCost = 1f;

    [Header("スタミナ0のときの速度")]
    [SerializeField] private float exhaustedSpeed = 10f;
    [Header("通常速度")]
    [SerializeField] private float normalSpeed = 10f;

    private TrackRunner trackRunner;
    private StaminaController staminaController;

    private float lateralPosition;

    private void Start()
    {
        trackRunner = GetComponent<TrackRunner>();
        staminaController = GetComponent<StaminaController>();

        lateralPosition = 0f;
        trackRunner.SetLateralOffset(lateralPosition);
    }

    private void Update()
    {
        if (trackRunner == null || !trackRunner.RaceStarted)
        {
            return;
        }

        MoveSideways();
        ControlSpeed();
    }
    // 左右移動
    private void MoveSideways()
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

    // 加速・減速

    private void ControlSpeed()
    {
        if (staminaController.CurrentStamina <= 0f)
        {
            trackRunner.SetSpeed(exhaustedSpeed);
            return;
        }

        float currentSpeed = trackRunner.CurrentSpeed;

        if (Input.GetKey(KeyCode.W))
        {
            currentSpeed += acceleration * Time.deltaTime;

            staminaController.ConsumeStamina(
                accelerationCost * Time.deltaTime
            );
        }
        else if (Input.GetKey(KeyCode.S))
        {
            currentSpeed -= deceleration * Time.deltaTime;

            staminaController.ConsumeStamina(
                decelerationCost * Time.deltaTime
            );
        }
        else
        {
            currentSpeed = normalSpeed;

            staminaController.ConsumeStamina(
                normalCost * Time.deltaTime
            );
        }

        trackRunner.SetSpeed(currentSpeed);
    }

}
