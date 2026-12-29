
using System.Collections;
using UnityEngine;
using TMPro;

public class M_RaceStartManager : MonoBehaviour
{
    [Header("走者の表示")]
    [SerializeField] private GameObject[] runnerObjects;

    [Header("カウントダウン表示")]
    [SerializeField] private TMP_Text countdownText;

    [Header("走者")]
    [SerializeField] private M_TrackRunner[] runners;

    [Header("アニメーション")]
    [SerializeField] private Animator[] animators;

    [Header("カウントダウン時間")]
    [SerializeField] private float interval = 1f;

    private void Start()
    {
        // 全員を表示して初期位置へ配置
        foreach (M_TrackRunner runner in runners)
        {
            if (runner != null)
            {
                runner.gameObject.SetActive(true);
                runner.SetInitialPosition();
            }
        }

        foreach (var obj in runnerObjects)
            if (obj) obj.SetActive(true);

        // アニメーションを停止
        foreach (Animator anim in animators)
        {
            if (anim != null)
            {
                anim.speed = 0f;
            }
        }

        StartCoroutine(Countdown());
    }

    private IEnumerator Countdown()
    {
        var relay = FindObjectOfType<MasterRelay.M_LocalRelayManager>();
        while (relay && !relay.IsPlaying) yield return null;
        if(relay) relay.Sound?.OnMarks();
        string[] messages = { "3", "2", "1", "GO!" };

        foreach (string message in messages)
        {
            countdownText.text = message;
            if (relay) relay.Countdown = message;

            if (message == "GO!")
            {
                if(relay) relay.Sound?.Go();
                // 全員の走行を開始
                foreach (M_TrackRunner runner in runners)
                {
                    if (runner != null)
                    {
                        runner.StartRace();
                    }
                }

                // アニメーションを再生
                foreach (Animator anim in animators)
                {
                    if (anim != null)
                    {
                        anim.speed = 1f;
                    }
                }

                yield return new WaitForSeconds(interval);

                countdownText.text = "";
                if (relay) relay.Countdown = "";
                yield break;
            }

            yield return new WaitForSeconds(interval);
        }
    }
}
