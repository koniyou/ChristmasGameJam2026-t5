using UnityEngine;

[RequireComponent(typeof(M_TrackRunner))]
[RequireComponent(typeof(M_StaminaController))]
public class M_PlayerController : MonoBehaviour
{
    [Header("左右移動設定")]
    [SerializeField] private float moveSpeed = 5f;

    [Min(.12f)] public float repeatSeconds = .29f;
    [Min(0f)] public float changeCost = 1.5f;
    public int LaneGoal { get; private set; }
    private int direction;
    private float repeatAt;
    [Header("加速・減速設定")]
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float deceleration = 20f;

    [Header("スタミナ消費設定")]
    [SerializeField] private float accelerationCost = 4f;
    [SerializeField] private float decelerationCost = 1f;
    [SerializeField] private float normalCost = 1f;

    [Header("スタミナ0（疲弊）のときの速度")]
    [Tooltip("既存シーンでは 10 が保存されている場合があるため、Inspector で normalSpeed より低く設定してください")]
    [SerializeField] private float exhaustedSpeed = 7.5f;
    [Tooltip("疲弊時の加速幅（基本速度からの上昇分）。通常より小さく設定")]
    [SerializeField, Min(0f)] private float exhaustedBoostWidth = 1.5f;
    [Tooltip("減速幅を据え置いた際の最低速度の下限（停止防止）")]
    [SerializeField, Min(0.1f)] private float exhaustedMinSpeedFloor = 1f;

    [Header("通常速度")]
    [SerializeField] private float normalSpeed = 10f;

    private M_TrackRunner trackRunner;
    private M_StaminaController staminaController;

    [SerializeField] private float maxSpeed = 14;
    [SerializeField] private float minSpeed = 6;
    public Vector2 Drive { get; set; }

    private float coastUntil;

    public void TakeBaton(float approachSpeed)
    {
        if (!trackRunner) return;
        LaneGoal = trackRunner.CurrentLane;
        direction = 0;
        trackRunner.SetSpeed(Mathf.Clamp(approachSpeed, minSpeed, maxSpeed));
        coastUntil = Time.time + .65f;
    }

    private void Start()
    {
        trackRunner = GetComponent<M_TrackRunner>();
        staminaController = GetComponent<M_StaminaController>();

        LaneGoal = trackRunner.HomeLane;
    }

    private void Update()
    {
        if (trackRunner == null || !trackRunner.RaceStarted)
        {
            return;
        }

        if (Time.deltaTime <= 0) return;
        MoveSideways();
        if (!trackRunner.AtLine) ControlSpeed();
    }

    // 左右移動
    private void MoveSideways()
    {
        if (trackRunner.FixedLane != 0)
        {
            LaneGoal = trackRunner.FixedLane;
            direction = 0;
            return;
        }
        int step = M_Exchange.LaneStep(Drive.x, trackRunner.Clockwise);
        if (step != 0 && (direction != step || Time.time >= repeatAt))
        {
            int next = Mathf.Clamp(LaneGoal + step, 1, trackRunner.LaneCount);
            if (next != LaneGoal && !trackRunner.AtLine) staminaController.ConsumeStamina(changeCost);
            LaneGoal = next;
            repeatAt = Time.time + repeatSeconds;
        }
        direction = step;
        trackRunner.Steer(LaneGoal, moveSpeed);
    }

    private void ControlSpeed()
    {
        bool exhausted = staminaController.IsExhausted;
        float baseSpeed = exhausted ? exhaustedSpeed : normalSpeed;
        float normalBrakeWidth = Mathf.Max(0f, normalSpeed - minSpeed);
        float targetMax = exhausted ? exhaustedSpeed + exhaustedBoostWidth : maxSpeed;
        float targetMin = exhausted
            ? Mathf.Max(Mathf.Min(exhaustedMinSpeedFloor, exhaustedSpeed), exhaustedSpeed - normalBrakeWidth)
            : minSpeed;

        float currentSpeed = trackRunner.CurrentSpeed;
        float targetSpeed;
        float rate;
        float cost;
        bool allowRegen;

        if (Drive.y > .25f)
        {
            targetSpeed = targetMax;
            rate = currentSpeed <= targetSpeed ? acceleration : deceleration;
            cost = accelerationCost;
            allowRegen = false;
        }
        else if (Drive.y < -.25f)
        {
            targetSpeed = targetMin;
            rate = currentSpeed >= targetSpeed ? deceleration : acceleration;
            cost = decelerationCost;
            allowRegen = true;
        }
        else
        {
            targetSpeed = baseSpeed;
            rate = Time.time < coastUntil
                ? 6f
                : (currentSpeed < targetSpeed ? acceleration : deceleration);
            cost = normalCost;
            allowRegen = true;
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * Time.deltaTime);
        trackRunner.SetSpeed(currentSpeed);

        float netDelta = (allowRegen ? staminaController.RegenPerSecond : 0f) - cost;
        if (netDelta >= 0f) staminaController.RecoverStamina(netDelta * Time.deltaTime);
        else staminaController.ConsumeStamina(-netDelta * Time.deltaTime);
    }
}
