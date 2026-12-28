
using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class RaceManager : MonoBehaviour
{
    [SerializeField] private TrackRunner[] players;

    private TMP_Text rankText;

    private void Start()
    {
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
    }

    private void Update()
    {
        UpdateRanking();
    }

    private void UpdateRanking()
    {
        if (rankText == null) return;

        List<TrackRunner> ranking = new List<TrackRunner>(players);

        ranking.Sort((a, b) => b.Progress.CompareTo(a.Progress));
        foreach (TrackRunner player in players)
        {
            Debug.Log(
                player.name + " : " + player.Progress
            );
        }

        string result = "";

        string[] rankNames = { "1st", "2nd", "3rd" };

        for (int i = 0; i < ranking.Count; i++)
        {
            result += rankNames[i] + " : " + ranking[i].name + "\n";
        }

        rankText.text = result;
    }
}
