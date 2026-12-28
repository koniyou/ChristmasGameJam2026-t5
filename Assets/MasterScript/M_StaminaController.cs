
using UnityEngine;

public class M_StaminaController : MonoBehaviour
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

    public void RestorePercent(float percent)
    {
        CurrentStamina = MaxStamina * Mathf.Clamp01(percent * .01f);
    }
    public float RemainingPercent => CurrentStamina / MaxStamina * 100f;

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
