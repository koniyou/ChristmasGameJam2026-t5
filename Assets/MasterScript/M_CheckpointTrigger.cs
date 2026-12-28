using UnityEngine;

public class M_CheckpointTrigger : MonoBehaviour
{
    [SerializeField, Range(1, 4)]
    private int checkpointNumber = 1;

    private M_RaceManager raceManager;

    private void Start()
    {
        raceManager = FindObjectOfType<M_RaceManager>();

        if (raceManager == null)
        {
            Debug.LogError("M_RaceManager が見つかりません。");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        M_TrackRunner player = other.GetComponentInParent<M_TrackRunner>();

        if (player == null || raceManager == null)
        {
            return;
        }

        raceManager.OnPlayerCheckpoint(player, checkpointNumber);
    }
}