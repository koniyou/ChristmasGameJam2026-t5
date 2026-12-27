using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class test_script : MonoBehaviour
{
    private string micDevice;
    private AudioClip micClip;

    void Start()

    {
        Debug.Log("マイクへのアクセスを開始します");

        micDevice = Microphone.devices[0];
        micClip = Microphone.Start(micDevice, true, 10, 44100);

        Debug.Log("録音中：" + Microphone.IsRecording(micDevice));


        Debug.Log("マイク検証開始");


        foreach (string device in Microphone.devices)

        {

            Debug.Log("検出：" + device);

        }

        Debug.Log("検出数：" + Microphone.devices.Length);

    }

    void Update()

    {

        if (Microphone.devices.Length == 0)

            return;

        string device = Microphone.devices[0];

        if (Microphone.IsRecording(device))

        {

            Debug.Log("録音中");

        }

    }

}

