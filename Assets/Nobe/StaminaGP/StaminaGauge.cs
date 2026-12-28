using UnityEngine;
using UnityEngine.UI;

public class StaminaGauge : MonoBehaviour
{
    public Image fillImage; // 白い中身のImageをセット
    [Range(0f, 1f)] public float stamina = 1f; // 0〜1で残量テスト可能

    void Update()
    {
        if (fillImage == null) return;

        fillImage.fillAmount = stamina;

        if (stamina > 0.5f)
            fillImage.color = Color.green;  // 満タン〜半分：緑
        else if (stamina > 0.25f)
            fillImage.color = Color.yellow; // 中くらい：黄
        else
            fillImage.color = Color.red;    // 少ない：赤
    }
}