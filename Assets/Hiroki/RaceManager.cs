
using UnityEngine;
using UnityEngine.SceneManagement;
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

    private TMP_Text rankText;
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

        GameObject rankObject =
            GameObject.FindGameObjectWithTag("rank");

        if (rankObject != null)
            rankText = rankObject.GetComponent<TMP_Text>();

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
        if (rankText == null) return;

        List<TrackRunner> ranking = new List<TrackRunner>();

        foreach (TrackRunner player in players)
        {
            if (player != null)
                ranking.Add(player);
        }

        ranking.Sort((a, b) =>
            b.TotalDistance.CompareTo(a.TotalDistance));

        string result = "";

        string[] rankNames = { "1st", "2nd", "3rd" };

        for (int i = 0; i < ranking.Count; i++)
        {
            string rank = i < rankNames.Length
                ? rankNames[i]
                : (i + 1) + "th";

            result += rank + " : " + ranking[i].name + "\n";
        }

        rankText.text = result;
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
