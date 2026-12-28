using System;
using UnityEngine;

/// <summary>
/// Unity 2022.3 / macOS・Windows 用。空の GameObject に付けて再生する。
/// 2 秒の循環バッファを使い、スピーカー再生、ファイル保存、外部送信は行わない。
/// </summary>
[DisallowMultipleComponent]
public sealed class MicrophoneTester : MonoBehaviour
{
    [Tooltip("空欄なら OS の既定のマイク。Game 画面の Next mic でも変更可能")]
    [SerializeField] private string deviceName = "";
    [Tooltip("0 は Unity の出力周波数を使用。必要に応じて 44100 / 48000 などを指定")]
    [SerializeField, Min(0)] private int sampleRate = 0;
    [Tooltip("音ありと判定する音量。無音時より高く、話した時より低い値に設定")]
    [SerializeField, Range(-80f, -1f)] private float thresholdDb = -40f;
    [Tooltip("短い音や声の切れ目で判定がちらつくのを防ぐ秒数")]
    [SerializeField, Range(0f, 0.5f)] private float holdSeconds = 0.12f;
    [SerializeField] private bool showPanel = true;

    public bool IsReceiving { get; private set; } // 録音位置が進み、データを読めている（無音も含む）
    public bool HasSound { get; private set; }    // 声以外の音にも反応
    public int Input01 => HasSound ? 1 : 0;
    public float Rms { get; private set; }        // 波形の実効値
    public float DbFS { get; private set; } = -100f;
    public float Volume01 { get; private set; }   // -80 ～ 0 dBFS を 0 ～ 1 に換算
    public AudioClip InputClip { get; private set; }
    public int Position { get; private set; }     // 循環バッファの書き込み位置（フレーム単位）

    private string activeDevice;
    private string status = "Stopped";
    private float[] buffer;
    private int windowFrames;
    private float lastMoveTime, lastLoudTime;
    private bool ownsMic;

    private void OnEnable() => StartMic();
    private void OnDisable() => StopMic();

    public void StartMic()
    {
        StopMic();
        activeDevice = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName;
        try
        {
            string[] devices = Microphone.devices;
            if (devices.Length == 0) { Fail("No mic found. Check OS input / permission."); return; }
            if (activeDevice != null && Array.IndexOf(devices, activeDevice) < 0)
            {
                Fail("Mic not found. Try Next mic.");
                return;
            }
            if (Microphone.IsRecording(activeDevice))
            {
                Fail("Mic already in use by Unity. Stop other recorder.");
                return;
            }

            int hz = sampleRate > 0 ? sampleRate : AudioSettings.outputSampleRate;
            if (hz <= 0) hz = 48000;
            Microphone.GetDeviceCaps(activeDevice, out int min, out int max);
            if (min > 0) hz = Mathf.Max(hz, min);
            if (max > 0) hz = Mathf.Min(hz, max);

            InputClip = Microphone.Start(activeDevice, true, 2, hz);
            if (!InputClip) { Fail("Start failed. Check permission / device / Hz."); return; }
            ownsMic = true;
            windowFrames = Mathf.Max(1, InputClip.frequency / 20); // 直近 50 ms
            buffer = new float[windowFrames * InputClip.channels];
            lastMoveTime = Time.realtimeSinceStartup;
            status = "Starting... Allow microphone access if asked.";
            Debug.Log("[Mic] " + (activeDevice ?? "System default") + " / " +
                      InputClip.frequency + " Hz / " + InputClip.channels + " ch", this);
        }
        catch (Exception ex) { Fail("Start error. See Console.", ex); }
    }

    public void StopMic()
    {
        if (ownsMic)
        {
            ownsMic = false;
            try { Microphone.End(activeDevice); }
            catch (Exception ex) { Debug.LogWarning("[Mic] " + ex.Message, this); }
        }
        if (InputClip) Destroy(InputClip);
        InputClip = null;
        buffer = null;
        Position = 0;
        ClearLevels();
        status = "Stopped";
    }

    private void Fail(string message, Exception ex = null)
    {
        StopMic();
        status = message;
        Debug.LogWarning("[Mic] " + message + (ex == null ? "" : " " + ex), this);
    }

    private void ClearLevels()
    {
        IsReceiving = HasSound = false;
        Rms = Volume01 = 0f;
        DbFS = -100f;
        lastLoudTime = float.NegativeInfinity;
    }

    private void Update()
    {
        if (!ownsMic) return;
        if (!InputClip) { Fail("Clip lost. Press Restart."); return; }
        try
        {
            int pos = Microphone.GetPosition(activeDevice);
            float now = Time.realtimeSinceStartup;
            if (pos < 0 || pos == Position)
            {
                if (now - lastMoveTime > 0.5f)
                {
                    ClearLevels();
                    status = "No cursor movement. Check mic / permission.";
                }
                return;
            }

            Position = pos;
            lastMoveTime = now;
            // GetData のオフセットはチャンネル数を掛けない。末尾から先頭への読み越しに対応。
            int first = (pos - windowFrames + InputClip.samples) % InputClip.samples;
            if (!InputClip.GetData(buffer, first)) { Fail("GetData failed. See Console."); return; }

            double sum = 0;
            for (int i = 0; i < buffer.Length; ++i)
                sum += (double)buffer[i] * buffer[i];

            Rms = Mathf.Sqrt((float)(sum / buffer.Length));
            DbFS = 20f * Mathf.Log10(Mathf.Max(Rms, 0.00001f));
            Volume01 = Mathf.Clamp01((DbFS + 80f) / 80f);
            if (DbFS >= thresholdDb) lastLoudTime = now;
            HasSound = now - lastLoudTime <= holdSeconds;
            IsReceiving = true;
            status = Rms == 0f ? "Reading / all samples zero. Check mute or input." : "Reading audio";
        }
        catch (Exception ex) { Fail("Read error. See Console.", ex); }
    }

    private void NextMic()
    {
        string[] devices = Microphone.devices;
        int index = Array.IndexOf(devices, deviceName);
        deviceName = index + 1 < devices.Length ? devices[index + 1] : "";
        StartMic();
    }

    private void OnGUI()
    {
        if (!showPanel) return;
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        int oldDepth = GUI.depth;
        float scale = Mathf.Min(1.3f, Mathf.Min(Screen.width / 420f, Screen.height / 272f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -100;
        Fill(new Rect(10, 10, 400, 252), new Color(0.055f, 0.08f, 0.13f, 0.97f));
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 18, 250, 24), "MIC INPUT   /   " + (IsReceiving ? "LIVE" : "IDLE"));
        GUI.color = HasSound ? Color.green : Color.white;
        GUI.Label(new Rect(290, 18, 110, 24), "INPUT   " + Input01);
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 42, 370, 23), activeDevice ?? "System default");
        GUI.Label(new Rect(24, 65, 370, 23), status);
        if (InputClip)
            GUI.Label(new Rect(24, 88, 370, 22), $"{InputClip.frequency} Hz    {InputClip.channels} ch    Cursor   {Position} / {InputClip.samples}");

        Fill(new Rect(24, 117, 370, 14), new Color(0.18f, 0.23f, 0.31f));
        Fill(new Rect(24, 117, 370 * Volume01, 14), new Color(0.2f, 0.85f, 0.68f));
        Fill(new Rect(24 + (thresholdDb + 80f) / 80f * 370, 113, 2, 22), Color.yellow);
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 138, 370, 23), $"{DbFS:F1} dBFS     Volume {Volume01:F3}     RMS {Rms:F5}");
        GUI.Label(new Rect(24, 164, 158, 23), $"Threshold {thresholdDb:F0} dB");
        thresholdDb = GUI.HorizontalSlider(new Rect(180, 170, 214, 20), thresholdDb, -80f, -1f);
        if (GUI.Button(new Rect(24, 206, 120, 36), "Next mic")) NextMic();
        if (GUI.Button(new Rect(151, 206, 119, 36), "Restart")) StartMic();
        if (GUI.Button(new Rect(277, 206, 117, 36), "Stop")) StopMic();
        GUI.depth = oldDepth;
        GUI.color = oldColor;
        GUI.matrix = oldMatrix;
    }

    private static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }
}
