
using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(M_TrackRunner))]
[RequireComponent(typeof(M_StaminaController))]
public class M_COMController : MonoBehaviour
{
    private enum RunState
    {
        Normal,
        Overtaking,
        Defending
    }

    [Header("速度設定")]
    [SerializeField] private float normalSpeed = 10f;
    [SerializeField] private float maxSpeed = 13f;
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float deceleration = 20f;

    [Header("ライバルとの距離")]
    [SerializeField] private float catchUpDistance = 20f;
    [SerializeField] private float defendDistance = 8f;
    [SerializeField] private float overtakeLeadDistance = 3f;

    [Header("スタミナ設定")]
    [SerializeField] private float normalCost = 1f;
    [SerializeField] private float boostCost = 4f;
    [SerializeField] private float exhaustedSpeed = 10f;

    [Header("走行位置")]
    [SerializeField] private float laneSpeed = 6f;

    private M_TrackRunner trackRunner;
    private M_StaminaController staminaController;
    private M_TrackRunner[] rivals;

    private RunState currentState = RunState.Normal;
    private M_TrackRunner targetRival;

    private int passingLane;

    private void Start()
    {
        trackRunner = GetComponent<M_TrackRunner>();
        staminaController = GetComponent<M_StaminaController>();

        M_TrackRunner[] allRunners = FindObjectsOfType<M_TrackRunner>();

        List<M_TrackRunner> rivalList = new List<M_TrackRunner>();

        foreach (M_TrackRunner runner in allRunners)
        {
            if (runner != trackRunner)
            {
                rivalList.Add(runner);
            }
        }

        rivals = rivalList.ToArray();

        trackRunner.SetSpeed(normalSpeed);
    }

    private void Update()
    {
        if (trackRunner == null || !trackRunner.RaceStarted)
        {
            return;
        }
        if(Time.deltaTime<=0) return;
        if(trackRunner.AtLine)
        {
            if(TryGetComponent<CharacterController>(out var c) && c.enabled)
            {
                var animator=GetComponentInChildren<Animator>();
                if(animator) animator.speed=0;
            }
            enabled=false;
            return;
        }
        if (passingLane==0) passingLane=trackRunner.HomeLane;

        if (staminaController.CurrentStamina <= 0f)
        {
            currentState = RunState.Normal;
            targetRival = null;
            trackRunner.Steer(trackRunner.HomeLane,laneSpeed);
            trackRunner.SetSpeed(exhaustedSpeed);
            return;
        }

        // 通常時は追い抜く相手を探す
        if (currentState == RunState.Normal)
        {
            FindTarget();
        }

        // 追い抜き中の相手を確認
        if (currentState == RunState.Overtaking)
        {
            if (targetRival == null ||
                trackRunner.TotalDistance >=
                targetRival.TotalDistance + overtakeLeadDistance)
            {
                currentState = RunState.Normal;
                targetRival = null;
            }
        }

        // 防御対象が遠ざかったら通常に戻る
        if (currentState == RunState.Defending)
        {
            if (targetRival == null ||
                trackRunner.TotalDistance -
                targetRival.TotalDistance > defendDistance)
            {
                currentState = RunState.Normal;
                targetRival = null;
            }
        }

        bool passing = currentState==RunState.Overtaking && targetRival;
        if (!passing) passingLane=trackRunner.HomeLane;
        else if (targetRival.CurrentLane==trackRunner.HomeLane && passingLane==trackRunner.HomeLane)
        {
            int home = trackRunner.HomeLane;
            passingLane=home<trackRunner.LaneCount ? home+1 : home-1;
        }
        trackRunner.Steer(passingLane,laneSpeed);

        float targetSpeed = normalSpeed;
        float cost = normalCost;

        if (currentState == RunState.Overtaking ||
            currentState == RunState.Defending)
        {
            targetSpeed = maxSpeed;
            cost = boostCost;
        }

        float changeRate = targetSpeed > trackRunner.CurrentSpeed
            ? acceleration
            : deceleration;

        float speed = Mathf.MoveTowards(
            trackRunner.CurrentSpeed,
            targetSpeed,
            changeRate * Time.deltaTime
        );

        trackRunner.SetSpeed(speed);
        staminaController.ConsumeStamina(cost * Time.deltaTime);
    }


    public void NextLeg()
    {
        passingLane = trackRunner.HomeLane;
        currentState = RunState.Normal;
        targetRival = null;
        staminaController.RestorePercent(100);
        trackRunner.SetSpeed(normalSpeed);
    }
    private void FindTarget()
    {
        float nearestGap = float.MaxValue;
        M_TrackRunner nearestRival = null;

        foreach (M_TrackRunner rival in rivals)
        {
            if (rival == null)
            {
                continue;
            }

            float gap =
                rival.TotalDistance - trackRunner.TotalDistance;

            // COM2はCOMが近くにいるとき、すぐには追い抜かない
            if (CompareTag("COM2") && rival.CompareTag("COM"))
            {
                if (Mathf.Abs(gap) < 5f)
                {
                    continue;
                }
            }

            // 前方にいるライバルを探す
            if (gap > 0f && gap <= catchUpDistance)
            {
                if (gap < nearestGap)
                {
                    nearestGap = gap;
                    nearestRival = rival;
                }
            }
        }

        if (nearestRival != null)
        {
            targetRival = nearestRival;
            currentState = RunState.Overtaking;
        }
    }

}
