
using UnityEngine;

[RequireComponent(typeof(TrackRunner))]
[RequireComponent(typeof(StaminaController))]
public class COMController : MonoBehaviour
{
    [Header("加速・減速設定")]
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float deceleration = 20f;

    [Header("スタミナ消費設定")]
    [SerializeField] private float accelerationCost = 4f;
    [SerializeField] private float decelerationCost = 1f;
    [SerializeField] private float normalCost = 1f;

    [Header("スタミナ0のときの速度")]
    [SerializeField] private float exhaustedSpeed = 10f;

    [Header("自動操作の時間設定")]
    [SerializeField] private float accelerationTime = 3f;
    [SerializeField] private float decelerationTime = 2f;

    private TrackRunner trackRunner;
    private StaminaController staminaController;

    private float actionTimer;
    private bool isAccelerating = true;

    private void Start()
    {
        trackRunner = GetComponent<TrackRunner>();
        staminaController = GetComponent<StaminaController>();
    }

    private void Update()
    {
        if (staminaController.CurrentStamina <= 0f)
        {
            trackRunner.SetSpeed(exhaustedSpeed);
            return;
        }

        actionTimer += Time.deltaTime;

        float currentSpeed = trackRunner.CurrentSpeed;

        if (isAccelerating)
        {
            currentSpeed += acceleration * Time.deltaTime;

            staminaController.ConsumeStamina(
                accelerationCost * Time.deltaTime
            );

            if (actionTimer >= accelerationTime)
            {
                isAccelerating = false;
                actionTimer = 0f;
            }
        }
        else
        {
            currentSpeed -= deceleration * Time.deltaTime;

            staminaController.ConsumeStamina(
                decelerationCost * Time.deltaTime
            );

            if (actionTimer >= decelerationTime)
            {
                isAccelerating = true;
                actionTimer = 0f;
            }
        }

        trackRunner.SetSpeed(currentSpeed);
    }
}
