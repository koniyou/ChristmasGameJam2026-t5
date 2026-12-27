using System.Collections;
using System.Collections.Generic;
using UnityEditor.PackageManager.UI;
using UnityEngine;
using UnityEngine.iOS;

public class microphone_test : MonoBehaviour
{

    private string device;
    private string micDevice;
    private AudioClip micClip;
    AudioClip MicrophoneClip;
    void Start()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.Log("マイク検出不可");
            return;
        }

        device = Microphone.devices[0];
        Debug.Log("マイク検出開始");

        Debug.Log("successed microphone" + device);

        MicrophoneClip = Microphone.Start(device, true, 10, 44100);

        if (MicrophoneClip == null)

        {

            Debug.LogError("録音開始失敗");

            return;

        }
        Debug.Log("録音開始：" + Microphone.IsRecording(device));
    }


    // Update is called once per frame
    void Update()
    {
        if (MicrophoneClip == null)
        {
            return;
        }

        if (!Microphone.IsRecording(device))
        {
            return;
        }

        int position = Microphone.GetPosition(device);

        if (position < 128)
        {
            return;
        }

        float[] samples = new float[128];

        MicrophoneClip.GetData(samples, Microphone.GetPosition(null) - samples.Length);

        float volume = 0;

        foreach (float sample in samples)
        {
            //sample変数が存在する間、絶対値をマイフレーム分加算する。
            volume += Mathf.Abs(sample);
        }

        volume /= samples.Length;

        if (volume > 0)
        {
            Color myColor = new Color(1f, 0f, 0f);
        }

        Debug.Log("マイク音量" + volume);
    }

    void OnDestroy()
    {
        if (!string.IsNullOrEmpty(device))
        {
            Microphone.End(null);
        }
    }
}
