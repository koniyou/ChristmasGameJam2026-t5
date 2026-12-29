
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

    [Header("スタミナ0のときの速度")]
    [SerializeField] private float exhaustedSpeed = 10f;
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
        LaneGoal=trackRunner.CurrentLane;
        direction=0;
        trackRunner.SetSpeed(Mathf.Clamp(approachSpeed,minSpeed,maxSpeed));
        coastUntil=Time.time+.65f;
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

        if(Time.deltaTime<=0) return;
        MoveSideways();
        if (!trackRunner.AtLine) ControlSpeed();
    }
    // 左右移動
    private void MoveSideways()
    {
        if (trackRunner.FixedLane != 0)
        {
            LaneGoal=trackRunner.FixedLane;
            direction=0;
            return;
        }
        int step = M_Exchange.LaneStep(Drive.x,trackRunner.Clockwise);
        if (step != 0 && (direction != step || Time.time >= repeatAt))
        {
            int next = Mathf.Clamp(LaneGoal + step,1,trackRunner.LaneCount);
            if (next != LaneGoal && !trackRunner.AtLine) staminaController.ConsumeStamina(changeCost);
            LaneGoal = next;
            repeatAt = Time.time + repeatSeconds;
        }
        direction = step;
        trackRunner.Steer(LaneGoal,moveSpeed);
    }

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
            currentSpeed = Time.time < coastUntil
                ? Mathf.MoveTowards(currentSpeed,normalSpeed,6f*Time.deltaTime) : normalSpeed;

            staminaController.ConsumeStamina(
                normalCost * Time.deltaTime
            );
        }

        trackRunner.SetSpeed(Mathf.Clamp(currentSpeed, minSpeed, maxSpeed));
    }

}
