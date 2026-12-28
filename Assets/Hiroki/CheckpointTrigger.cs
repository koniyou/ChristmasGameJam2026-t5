using UnityEngine;

public class CheckpointTrigger : MonoBehaviour
{
    [SerializeField, Range(1, 4)]
    private int checkpointNumber = 1;

    private RaceManager raceManager;

    private void Start()
    {
        raceManager = FindObjectOfType<RaceManager>();

        if (raceManager == null)
        {
            Debug.LogError("RaceManager が見つかりません。");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TrackRunner player = other.GetComponentInParent<TrackRunner>();

        if (player == null || raceManager == null)
        {
            return;
        }

        raceManager.OnPlayerCheckpoint(player, checkpointNumber);
    }
}