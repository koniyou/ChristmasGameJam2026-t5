
using UnityEngine;

[RequireComponent(typeof(M_TrackRunner))]
[RequireComponent(typeof(M_StaminaController))]
public class M_PlayerController : MonoBehaviour
{
    [Header("左右移動設定")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("移動範囲")]
    [SerializeField] private float maxLateralOffset = 2f;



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

    private M_TrackRunner trackRunner;
    private M_StaminaController staminaController;

    private float lateralPosition;
    [SerializeField] private float maxSpeed = 14;
    [SerializeField] private float minSpeed = 6;
    public Vector2 Drive { get; set; }

    private void Start()
    {
        trackRunner = GetComponent<M_TrackRunner>();
        staminaController = GetComponent<M_StaminaController>();

        lateralPosition = trackRunner.InitialLateralOffset;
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
        float horizontal = Drive.x;

        lateralPosition +=
            horizontal * moveSpeed * Time.deltaTime;

        lateralPosition = Mathf.Clamp(
            lateralPosition,
            Mathf.Max(-maxLateralOffset, -3.66f),
            Mathf.Min(maxLateralOffset, 4.88f)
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

        if (Drive.y > .25f)
        {
            currentSpeed += acceleration * Time.deltaTime;

            staminaController.ConsumeStamina(
                accelerationCost * Time.deltaTime
            );
        }
        else if (Drive.y < -.25f)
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

        trackRunner.SetSpeed(Mathf.Clamp(currentSpeed, minSpeed, maxSpeed));
    }

}
