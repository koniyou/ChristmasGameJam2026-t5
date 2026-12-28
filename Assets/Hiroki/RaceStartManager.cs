
using System.Collections;
using UnityEngine;
using TMPro;

public class RaceStartManager : MonoBehaviour
{
    [Header("走者の表示")]
    [SerializeField] private GameObject[] runnerObjects;

    [Header("カウントダウン表示")]
    [SerializeField] private TMP_Text countdownText;

    [Header("走者")]
    [SerializeField] private TrackRunner[] runners;

    [Header("アニメーション")]
    [SerializeField] private Animator[] animators;

    [Header("カウントダウン時間")]
    [SerializeField] private float interval = 1f;

    private void Start()
    {
        // 全員を表示して初期位置へ配置
        foreach (TrackRunner runner in runners)
        {
            if (runner != null)
            {
                runner.gameObject.SetActive(true);
                runner.SetInitialPosition();
            }
        }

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
        string[] messages = { "3", "2", "1", "GO!" };

        foreach (string message in messages)
        {
            countdownText.text = message;

            if (message == "GO!")
            {
                // 全員の走行を開始
                foreach (TrackRunner runner in runners)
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
                yield break;
            }

            yield return new WaitForSeconds(interval);
        }
    }
}
