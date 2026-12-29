using UnityEngine;

public class M_StaminaController : MonoBehaviour
{
    [Header("スタミナ設定")]
    [SerializeField, Min(1)]
    private float maxStamina = 200f;

    [Header("自然回復・疲弊設定")]
    [Tooltip("通常走行・減速時の毎秒回復量（各 Controller の normalCost / decelerationCost と相殺されます）")]
    [SerializeField, Min(0f)]
    private float regenPerSecond = 3f;

    [Tooltip("スタミナ0で疲弊状態になり、最大値のこの%以上に回復すると解除されます")]
    [SerializeField, Range(1f, 100f)]
    private float exhaustedRecoverPercent = 20f;

    public float CurrentStamina { get; private set; }
    public float MaxStamina => maxStamina;
    public float RegenPerSecond => regenPerSecond;
    public bool IsExhausted { get; private set; }

    private float RecoverThreshold => MaxStamina * (exhaustedRecoverPercent * .01f);

    private void Awake()
    {
        CurrentStamina = maxStamina;
        IsExhausted = false;
    }

    // バトン交代・区間開始などの強制設定用。0以下なら疲弊、正値なら解除。
    public void RestorePercent(float percent)
    {
        CurrentStamina = MaxStamina * Mathf.Clamp01(percent * .01f);
        IsExhausted = CurrentStamina <= 0f;
    }

    public float RemainingPercent => MaxStamina > 0f ? CurrentStamina / MaxStamina * 100f : 0f;

    public void RecoverStamina(float amount)
    {
        if (amount <= 0f) return;

        CurrentStamina = Mathf.Min(
            MaxStamina,
            CurrentStamina + amount
        );

        if (IsExhausted && CurrentStamina >= RecoverThreshold)
        {
            IsExhausted = false;
        }
    }

    public void ConsumeStamina(float amount)
    {
        if (amount <= 0f) return;

        CurrentStamina = Mathf.Max(
            0f,
            CurrentStamina - amount
        );

        if (CurrentStamina <= 0f)
        {
            IsExhausted = true;
        }
    }
}
