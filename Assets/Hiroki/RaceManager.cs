
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class RaceManager : MonoBehaviour
{
    [Header("走者")]
    [SerializeField] private TrackRunner[] players;

    [Header("ゴール設定")]
    [SerializeField] private TrackRunner playerRunner;
    [SerializeField, Min(1)] private int totalLaps = 5;
    [SerializeField] private string resultSceneName = "Result";

    [Header("順位画像")]
    [SerializeField] private Sprite firstSprite;
    [SerializeField] private Sprite secondSprite;

    private Image rankImage;
    private TMP_Text lapText;

    private Dictionary<TrackRunner, int> lastCheckpoints
        = new Dictionary<TrackRunner, int>();

    private Dictionary<TrackRunner, int> nextCheckpoints
        = new Dictionary<TrackRunner, int>();

    private Dictionary<TrackRunner, int> lapCounts
        = new Dictionary<TrackRunner, int>();

    private bool resultLoaded = false;

    private void Start()
    {
        foreach (TrackRunner player in players)
        {
            if (player != null)
            {
                lastCheckpoints[player] = 0;
                nextCheckpoints[player] = 1;
                lapCounts[player] = 1;
            }
        }

        // 順位画像を取得
        GameObject rankObject =
            GameObject.FindGameObjectWithTag("rank");

        if (rankObject != null)
        {
            rankImage = rankObject.GetComponent<Image>();
        }
        else
        {
            Debug.LogError("rankタグのImageが見つかりません。");
        }

        // 周回数テキストを取得
        GameObject lapObject =
            GameObject.FindGameObjectWithTag("rap");

        if (lapObject != null)
            lapText = lapObject.GetComponent<TMP_Text>();
    }

    private void Update()
    {
        UpdateRanking();
        UpdateLapDisplay();
    }

    private void UpdateRanking()
    {
        if (rankImage == null || playerRunner == null) return;

        List<TrackRunner> ranking = new List<TrackRunner>();

        foreach (TrackRunner player in players)
        {
            if (player != null)
                ranking.Add(player);
        }

        ranking.Sort((a, b) =>
            b.TotalDistance.CompareTo(a.TotalDistance));

        int playerRank = ranking.IndexOf(playerRunner);

        switch (playerRank)
        {
            case 0:
                rankImage.sprite = firstSprite;
                rankImage.enabled = firstSprite != null;
                break;

            case 1:
                rankImage.sprite = secondSprite;
                rankImage.enabled = secondSprite != null;
                break;

            default:
                // 3位以下は今回は画像を表示しない
                rankImage.enabled = false;
                break;
        }
    }

    public void OnPlayerCheckpoint(
        TrackRunner player,
        int checkpointNumber
    )
    {
        if (player == null) return;
        if (resultLoaded) return;
        if (!nextCheckpoints.ContainsKey(player)) return;

        if (checkpointNumber != nextCheckpoints[player])
        {
            Debug.Log(
                player.name + "：順番が違います。次は " +
                nextCheckpoints[player] + " です。"
            );
            return;
        }

        if (checkpointNumber == 4)
        {
            lapCounts[player]++;

            Debug.Log(
                player.name + "：周回数 " + lapCounts[player]
            );

            // Playerが設定した周回数を走り終えたらゴール
            if (player == playerRunner &&
                lapCounts[player] > totalLaps)
            {
                Debug.Log("Playerがゴールしました！");
                resultLoaded = true;

                SceneManager.LoadScene(resultSceneName);
                return;
            }
        }

        lastCheckpoints[player] = checkpointNumber;

        nextCheckpoints[player] =
            checkpointNumber == 4 ? 1 : checkpointNumber + 1;
    }

    private void UpdateLapDisplay()
    {
        if (lapText == null) return;

        string result = "";

        foreach (TrackRunner player in players)
        {
            if (player == null) continue;

            int currentLap = Mathf.Min(
                lapCounts[player],
                totalLaps
            );

            result += player.name
                + " : "
                + currentLap
                + " / "
                + totalLaps
                + " Lap\n";
        }

        lapText.text = result;
    }
}
