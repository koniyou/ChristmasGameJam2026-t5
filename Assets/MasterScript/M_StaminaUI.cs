
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class M_StaminaUI : MonoBehaviour
{
    [Header("スタミナ")]
    [SerializeField] private M_StaminaController stamina;

    [Header("ゲージ")]
    [SerializeField] private Image fillImage;

    [Header("色の設定")]
    [SerializeField] private Color highColor = Color.green;
    [SerializeField] private Color middleColor = Color.yellow;
    [SerializeField] private Color lowColor = Color.red;

    private TMP_Text staminaText;

    private void Start()
    {
        GameObject textObject =
            GameObject.FindGameObjectWithTag("Stami");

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
        if (stamina == null || fillImage == null) return;
        if (stamina.MaxStamina <= 0) return;

        float ratio = Mathf.Clamp01(
            stamina.CurrentStamina / stamina.MaxStamina
        );

        // ゲージの表示量だけを変更する
        fillImage.fillAmount = ratio;

        // 数値表示
        if (staminaText != null)
        {
            staminaText.text =
                Mathf.CeilToInt(stamina.CurrentStamina)
                + " / "
                + Mathf.CeilToInt(stamina.MaxStamina);
        }

        // 色の変更
        if (ratio >= 0.5f)
        {
            fillImage.color = Color.Lerp(
                middleColor,
                highColor,
                (ratio - 0.5f) / 0.5f
            );
        }
        else
        {
            fillImage.color = Color.Lerp(
                lowColor,
                middleColor,
                ratio / 0.5f
            );
        }
    }
}
