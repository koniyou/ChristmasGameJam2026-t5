using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class StaminaUI : MonoBehaviour
{
    [SerializeField] private StaminaController stamina;
    [SerializeField] private Slider staminaSlider;

    private Image fillImage;
    private TMP_Text staminaText;

    private void Start()
    {
        staminaSlider.minValue = 0f;
        staminaSlider.maxValue = stamina.MaxStamina;

        fillImage = staminaSlider.fillRect.GetComponent<Image>();

        // Stamiタグのオブジェクトを取得
        GameObject textObject = GameObject.FindGameObjectWithTag("Stami");

        if (textObject != null)
        {
            staminaText = textObject.GetComponent<TMP_Text>();
        }
        else
        {
            Debug.LogError("Stamiタグのオブジェクトが見つかりません。");
        }
    }

    private void Update()
    {
        staminaSlider.value = stamina.CurrentStamina;

        // 数字を表示
        if (staminaText != null)
        {
            staminaText.text =
                Mathf.CeilToInt(stamina.CurrentStamina)
                + " / "
                + Mathf.CeilToInt(stamina.MaxStamina);
        }

        float ratio = stamina.CurrentStamina / stamina.MaxStamina;

        if (ratio > 0.5f)
            fillImage.color = Color.green;
        else if (ratio > 0.25f)
            fillImage.color = Color.yellow;
        else
            fillImage.color = Color.red;
    }
}