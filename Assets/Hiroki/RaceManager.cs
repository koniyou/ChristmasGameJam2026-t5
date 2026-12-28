
using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class RaceManager : MonoBehaviour
{
    [SerializeField] private TrackRunner[] players;

    private TMP_Text rankText;
    private TMP_Text lapText;
    // Playerごとの最後のチェックポイント番号
    private Dictionary<TrackRunner, int> lastCheckpoints
        = new Dictionary<TrackRunner, int>();
    // 次に通過すべきチェックポイント番号
    private Dictionary<TrackRunner, int> nextCheckpoints
        = new Dictionary<TrackRunner, int>();
    // Playerごとの周回数
    private Dictionary<TrackRunner, int> lapCounts
        = new Dictionary<TrackRunner, int>();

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
        GameObject rankObject = GameObject.FindGameObjectWithTag("rank");

        if (rankObject == null)
        {
            Debug.LogError("rankタグのオブジェクトが見つかりません。");
            return;
        }

        rankText = rankObject.GetComponent<TMP_Text>();

        if (rankText == null)
        {
            Debug.LogError("rankオブジェクトにTMP_Textがありません。");
        }
        GameObject lapObject = GameObject.FindGameObjectWithTag("rap");

        if (lapObject == null)
        {
            Debug.LogError("rapタグのオブジェクトが見つかりません。");
            return;
        }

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
            {
                ranking.Add(player);
            }
        }

        ranking.Sort((a, b) =>
        {
            // 周回数が多いPlayerを上位にする
            int lapComparison =
                lapCounts[b].CompareTo(lapCounts[a]);

            if (lapComparison != 0)
            {
                return lapComparison;
            }

            // 同じ周回数なら進行度で比較
            return b.Progress.CompareTo(a.Progress);
        });

        string result = "";

        string[] rankNames = { "1st", "2nd", "3rd" };

        for (int i = 0; i < ranking.Count; i++)
        {
            TrackRunner player = ranking[i];

            result += rankNames[i] + " : "
                + player.name
                + "  / Lap : "
                + lapCounts[player]
                + "\n";
        }

        rankText.text = result;
    }

    public void OnPlayerCheckpoint(
        TrackRunner player,
        int checkpointNumber
    )
    {
        if (player == null) return;

        if (!nextCheckpoints.ContainsKey(player)) return;

        if (checkpointNumber != nextCheckpoints[player])
        {
            Debug.Log(
                player.name +
                "：接触した番号=" + checkpointNumber +
                " / 次の番号=" + nextCheckpoints[player]
            );
            Debug.Log(
                player.name + "：順番が違います。次は " +
                nextCheckpoints[player] + " です。"
            );

            return;
        }

        // チェックポイント4を通過したら周回数を増やす
        if (checkpointNumber == 4)
        {
            lapCounts[player]++;

            Debug.Log(
                player.name + "：周回数 " + lapCounts[player]
            );

            // 6周目でゴール
            if (lapCounts[player] == 6)
            {
                Debug.Log(player.name + " がゴールしました！");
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

            result += player.name
                + " : "
                + lapCounts[player]
                + " / 6 Lap\n";
        }

        lapText.text = result;
    }
}
