
using UnityEngine;
using System.Collections;

public class MicrophoneCheck : MonoBehaviour
{
    private string micName;
    private AudioClip micClip;

    private IEnumerator Start()
    {
        Debug.Log("マイク数：" + Microphone.devices.Length);

        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("マイクが見つかりません。");
            yield break;
        }

        micName = Microphone.devices[0];

        Debug.Log("使用マイク：" + micName);

        micClip = Microphone.Start(
            micName,
            true,
            10,
            44100
        );

        // 録音開始を待つ
        float timeout = 5f;

        while (Microphone.GetPosition(micName) <= 0 && timeout > 0)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (Microphone.GetPosition(micName) <= 0)
        {
            Debug.LogError("録音が開始されませんでした。");
            yield break;
        }

        Debug.Log("録音開始成功！");
    }

    private void Update()
    {
        if (micClip == null || string.IsNullOrEmpty(micName))
            return;

        int position = Microphone.GetPosition(micName);

        if (position <= 0)
            return;

        float[] samples = new float[256];

        int startPosition = position - samples.Length;

        if (startPosition < 0)
            return;

        micClip.GetData(samples, startPosition);

        float volume = 0f;

        foreach (float sample in samples)
        {
            volume += Mathf.Abs(sample);
        }

        volume /= samples.Length;

        Debug.Log("マイク音量：" + volume.ToString("F4"));
    }

    private void OnDestroy()
    {
        if (!string.IsNullOrEmpty(micName) &&
            Microphone.IsRecording(micName))
        {
            Microphone.End(micName);
        }
    }
}
