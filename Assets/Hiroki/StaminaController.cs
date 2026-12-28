
using UnityEngine;

public class StaminaController : MonoBehaviour
{
    [Header("スタミナ設定")]
    [SerializeField, Min(1)]
    private float maxStamina = 200f;

    public float CurrentStamina { get; private set; }

    public float MaxStamina => maxStamina;

    private void Start()
    {
        CurrentStamina = maxStamina;
    }

    private void Update()
    {
        // 通常時のスタミナ消費はPlayerController側で管理する
    }

    public void ConsumeStamina(float amount)
    {
        CurrentStamina = Mathf.Max(
            0f,
            CurrentStamina - amount
        );
    }
}
