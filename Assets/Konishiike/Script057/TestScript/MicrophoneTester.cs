using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Unity 2022.3 / macOS・Windows 用。空の GameObject に付けて再生する。
/// 2 秒の循環バッファを使い、スピーカー再生、ファイル保存、外部送信は行わない。
/// </summary>
[DisallowMultipleComponent]
public sealed class MicrophoneTester : MonoBehaviour
{
    [Tooltip("空欄なら OS の既定のマイク。Game 画面の一覧ボタンまたは Next mic でも変更可能")]
    [SerializeField] private string deviceName = "";
    [Tooltip("0 は Unity の出力周波数を使用。必要に応じて 44100 / 48000 などを指定")]
    [SerializeField, Min(0)] private int sampleRate = 0;
    [Tooltip("音ありと判定する音量。無音時より高く、話した時より低い値に設定")]
    [SerializeField, Range(-80f, -1f)] private float thresholdDb = -40f;
    [Tooltip("短い音や声の切れ目で判定がちらつくのを防ぐ秒数")]
    [SerializeField, Range(0f, 0.5f)] private float holdSeconds = 0.12f;
    [SerializeField] private bool showPanel = true;

    public bool IsReceiving { get; private set; } // 録音位置が進み、データを読めている（無音も含む）
    public bool IsAllZero => IsReceiving && zeroSeconds >= 2f;
    public bool HasSound { get; private set; }    // 声以外の音にも反応
    public int Input01 => HasSound ? 1 : 0;
    public float Rms { get; private set; }        // 波形の実効値
    public float DbFS { get; private set; } = -100f;
    public float Volume01 { get; private set; }   // -80 ～ 0 dBFS を 0 ～ 1 に換算
    public AudioClip InputClip { get; private set; }
    public int Position { get; private set; }     // 循環バッファの書き込み位置（フレーム単位）

    private string activeDevice;
    private int selectedIndex = -1;
    private string[] cachedDevices = Array.Empty<string>();
    private string status = "Stopped";
    private string deviceSummary = "Devices: (none)";
    private string capsSummary = "";
    private float[] buffer;
    private int windowFrames;
    private float lastMoveTime, lastLoudTime, lastNonZeroTime, zeroSeconds;
    private float peakValue;
    private bool ownsMic, cursorStalled, loggedAllZero;
    private Vector2 deviceScroll;

    private void OnEnable() => StartMic();
    private void OnDisable() => StopMic();

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) return;
        RefreshDevices();
        if (ownsMic && cursorStalled)
        {
            Debug.Log("[Mic] Focus regained after stall. Restarting microphone.", this);
            StartMic();
        }
    }

    public void SelectDevice(string rawDevice)
    {
        deviceName = rawDevice ?? "";
        StartMic();
    }

    private void RefreshDevices()
    {
        try
        {
            cachedDevices = Microphone.devices ?? Array.Empty<string>();
        }
        catch (Exception ex)
        {
            cachedDevices = Array.Empty<string>();
            Debug.LogWarning("[Mic] Failed to query devices: " + ex.Message, this);
        }

        if (cachedDevices.Length == 0)
        {
            deviceSummary = "Devices: (none)";
            return;
        }

        var sb = new StringBuilder();
        sb.Append("Devices (").Append(cachedDevices.Length).Append("): ");
        for (int i = 0; i < cachedDevices.Length; i++)
        {
            if (i > 0) sb.Append(" | ");
            string raw = cachedDevices[i];
            string clean = StripFormatChars(raw);
            sb.Append('[').Append(i).Append("] ").Append(clean);
            if (clean != raw) sb.Append(" (+invisible char)");
            if (IsLikelyController(clean)) sb.Append(" [PAD?]");
        }
        deviceSummary = sb.ToString();
    }

    public void StartMic()
    {
        StopMic();
        RefreshDevices();
        string requested = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName;
        selectedIndex = -1;
        activeDevice = null;

        try
        {
            string selectedLabel;
            if (requested != null)
            {
                int matched = FindDeviceIndex(cachedDevices, requested);
                if (matched < 0)
                {
                    Fail("Mic not found: " + StripFormatChars(requested) + ". Pick from list.");
                    return;
                }
                selectedIndex = matched;
                activeDevice = cachedDevices[matched];
                selectedLabel = $"[{selectedIndex}] {StripFormatChars(activeDevice)}";
            }
            else
            {
                selectedLabel = "System default (OS既定)";
            }

            Debug.Log("[Mic] " + deviceSummary + " / OutputRate=" + AudioSettings.outputSampleRate +
                      " Hz / Selected=" + selectedLabel, this);

            if (cachedDevices.Length == 0)
            {
                Fail("No mic found. Check OS input / permission.");
                return;
            }
            if (Microphone.IsRecording(activeDevice))
            {
                Fail("Mic already in use by Unity. Stop other recorder.");
                return;
            }

            Microphone.GetDeviceCaps(activeDevice, out int min, out int max);
            capsSummary = $"Caps {min}..{max} Hz";

            List<int> candidates = BuildSampleRateCandidates(min, max);
            AudioClip started = null;
            int usedHz = 0;
            foreach (int hz in candidates)
            {
                started = Microphone.Start(activeDevice, true, 2, hz);
                if (started)
                {
                    usedHz = hz;
                    break;
                }
                Debug.LogWarning("[Mic] Microphone.Start returned null at " + hz + " Hz.", this);
            }

            if (!started)
            {
                Fail("Start failed (" + capsSummary + "). Check permission / device / Hz.");
                return;
            }

            if (started.samples <= 0 || started.frequency <= 0 || started.channels <= 0)
            {
                Destroy(started);
                Fail("Invalid AudioClip returned. Check device / Hz.");
                return;
            }

            InputClip = started;
            ownsMic = true;
            cursorStalled = false;
            loggedAllZero = false;
            windowFrames = Mathf.Clamp(InputClip.frequency / 20, 1, InputClip.samples); // 直近 50 ms
            buffer = new float[windowFrames * InputClip.channels];
            float now = Time.realtimeSinceStartup;
            lastMoveTime = now;
            lastNonZeroTime = now;
            zeroSeconds = 0f;
            status = "Starting... Allow microphone access if asked.";
            Debug.Log("[Mic] Started " + selectedLabel + " / req " + usedHz +
                      " Hz -> actual " + InputClip.frequency + " Hz / " + InputClip.channels +
                      " ch / " + InputClip.samples + " samples / " + capsSummary, this);
        }
        catch (Exception ex) { Fail("Start error. See Console.", ex); }
    }

    private List<int> BuildSampleRateCandidates(int min, int max)
    {
        var list = new List<int>(3);
        int preferred = sampleRate > 0 ? sampleRate : AudioSettings.outputSampleRate;
        AddCandidate(list, preferred > 0 ? preferred : 48000, min, max);
        AddCandidate(list, 48000, min, max);
        AddCandidate(list, 44100, min, max);
        return list;
    }

    private static void AddCandidate(List<int> list, int hz, int min, int max)
    {
        if (hz <= 0) return;
        if (min > 0) hz = Mathf.Max(hz, min);
        if (max > 0) hz = Mathf.Min(hz, max);
        if (!list.Contains(hz)) list.Add(hz);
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
        cursorStalled = false;
        loggedAllZero = false;
        zeroSeconds = 0f;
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
        Rms = Volume01 = peakValue = 0f;
        DbFS = -100f;
        lastLoudTime = float.NegativeInfinity;
    }

    private void Update()
    {
        if (!ownsMic) return;
        if (!InputClip) { Fail("Clip lost. Press Restart."); return; }
        try
        {
            int totalSamples = InputClip.samples;
            if (totalSamples <= 0 || InputClip.channels <= 0 || InputClip.frequency <= 0)
            {
                Fail("Clip format invalid. Press Restart.");
                return;
            }

            int rawPos = Microphone.GetPosition(activeDevice);
            float now = Time.realtimeSinceStartup;
            if (rawPos < 0)
            {
                if (now - lastMoveTime > 0.5f)
                {
                    ClearLevels();
                    cursorStalled = true;
                    status = "No cursor (pos<0). Check mic / permission.";
                }
                return;
            }

            int pos = rawPos % totalSamples;
            if (pos == Position)
            {
                if (now - lastMoveTime > 0.5f)
                {
                    ClearLevels();
                    cursorStalled = true;
                    status = "No cursor movement. Check mic / permission.";
                }
                return;
            }

            cursorStalled = false;
            Position = pos;
            lastMoveTime = now;
            // GetData のオフセットはチャンネル数を掛けない。末尾から先頭への読み越しに対応。
            int first = (pos - windowFrames + totalSamples) % totalSamples;
            if (!InputClip.GetData(buffer, first)) { Fail("GetData failed. See Console."); return; }

            double sum = 0;
            float peak = 0f;
            for (int i = 0; i < buffer.Length; ++i)
            {
                float sample = buffer[i];
                sum += (double)sample * sample;
                float abs = Mathf.Abs(sample);
                if (abs > peak) peak = abs;
            }

            peakValue = peak;
            Rms = Mathf.Sqrt((float)(sum / buffer.Length));
            DbFS = 20f * Mathf.Log10(Mathf.Max(Rms, 0.00001f));
            Volume01 = Mathf.Clamp01((DbFS + 80f) / 80f);
            if (DbFS >= thresholdDb) lastLoudTime = now;
            HasSound = now - lastLoudTime <= holdSeconds;
            IsReceiving = true;

            if (Rms == 0f)
            {
                zeroSeconds = now - lastNonZeroTime;
                status = $"Reading / all samples zero ({zeroSeconds:F1}s). Try selecting another mic below.";
                if (!loggedAllZero && zeroSeconds >= 2f)
                {
                    loggedAllZero = true;
                    string label = activeDevice == null
                        ? "System default (OS既定)"
                        : $"[{selectedIndex}] {StripFormatChars(activeDevice)}";
                    Debug.LogWarning("[Mic] All samples have been 0 for >=2s on " + label +
                        " (" + InputClip.frequency + " Hz, " + InputClip.channels + " ch, " + capsSummary +
                        "). Check macOS Sound Input, Mic Mode (Standard), Audio MIDI mute, or select another mic. " +
                        deviceSummary, this);
                }
            }
            else
            {
                lastNonZeroTime = now;
                zeroSeconds = 0f;
                loggedAllZero = false;
                status = "Reading audio";
            }
        }
        catch (Exception ex) { Fail("Read error. See Console.", ex); }
    }

    private void NextMic()
    {
        RefreshDevices();
        if (cachedDevices.Length == 0)
        {
            SelectDevice("");
            return;
        }
        int index = activeDevice == null ? -1 : FindDeviceIndex(cachedDevices, activeDevice);
        string next = index + 1 < cachedDevices.Length ? cachedDevices[index + 1] : "";
        SelectDevice(next);
    }

    private static int FindDeviceIndex(string[] devices, string target)
    {
        if (devices == null || string.IsNullOrEmpty(target)) return -1;
        for (int i = 0; i < devices.Length; i++)
            if (string.Equals(devices[i], target, StringComparison.Ordinal)) return i;

        string cleanTarget = StripFormatChars(target);
        for (int i = 0; i < devices.Length; i++)
            if (string.Equals(StripFormatChars(devices[i]), cleanTarget, StringComparison.Ordinal)) return i;

        return -1;
    }

    private static string StripFormatChars(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        StringBuilder sb = null;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.GetUnicodeCategory(c) == UnicodeCategory.Format)
            {
                if (sb == null) sb = new StringBuilder(value, 0, i, value.Length);
                continue;
            }
            if (sb != null) sb.Append(c);
        }
        return sb == null ? value : sb.ToString();
    }

    private static bool IsLikelyController(string cleanName)
    {
        return cleanName.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0 ||
               cleanName.IndexOf("Wireless Controller", StringComparison.OrdinalIgnoreCase) >= 0 ||
               cleanName.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void OnGUI()
    {
        if (!showPanel) return;
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        Color oldBg = GUI.backgroundColor;
        Color oldContent = GUI.contentColor;
        int oldDepth = GUI.depth;

        float scale = Mathf.Min(1.3f, Mathf.Min(Screen.width / 460f, Screen.height / 450f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -100;

        Fill(new Rect(10, 10, 440, 430), new Color(0.055f, 0.08f, 0.13f, 0.97f));
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 18, 270, 24), "MIC INPUT   /   " + (IsReceiving ? (IsAllZero ? "LIVE (ZERO)" : "LIVE") : "IDLE"));
        GUI.color = HasSound ? Color.green : Color.white;
        GUI.Label(new Rect(314, 18, 120, 24), "INPUT   " + Input01);
        GUI.color = Color.white;

        string currentLabel = activeDevice == null
            ? "System default (OS既定)"
            : $"[{selectedIndex}] {StripFormatChars(activeDevice)}";
        GUI.Label(new Rect(24, 42, 412, 22), currentLabel);
        GUI.Label(new Rect(24, 64, 412, 22), status);
        if (InputClip)
            GUI.Label(new Rect(24, 86, 412, 22),
                $"{InputClip.frequency} Hz  {InputClip.channels} ch  Cursor {Position}/{InputClip.samples}  Out {AudioSettings.outputSampleRate}");

        Fill(new Rect(24, 112, 410, 14), new Color(0.18f, 0.23f, 0.31f));
        Fill(new Rect(24, 112, 410 * Volume01, 14), new Color(0.2f, 0.85f, 0.68f));
        Fill(new Rect(24 + (thresholdDb + 80f) / 80f * 410, 108, 2, 22), Color.yellow);
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 132, 412, 22), $"{DbFS:F1} dBFS   Vol {Volume01:F3}   RMS {Rms:F5}   Peak {peakValue:F5}");
        GUI.Label(new Rect(24, 154, 412, 22), $"Zero {zeroSeconds:F1}s   {capsSummary}");
        GUI.Label(new Rect(24, 178, 158, 22), $"Threshold {thresholdDb:F0} dB");
        thresholdDb = GUI.HorizontalSlider(new Rect(180, 184, 254, 20), thresholdDb, -80f, -1f);

        bool doNext = GUI.Button(new Rect(24, 204, 100, 32), "Next mic");
        bool doRestart = GUI.Button(new Rect(128, 204, 100, 32), "Restart");
        bool doRefresh = GUI.Button(new Rect(232, 204, 100, 32), "Refresh");
        bool doStop = GUI.Button(new Rect(336, 204, 100, 32), "Stop");

        GUI.Label(new Rect(24, 244, 412, 20), $"Devices ({cachedDevices.Length}) - click to switch directly:");
        int rowCount = 1 + cachedDevices.Length;
        Rect viewRect = new Rect(24, 266, 412, 164);
        Rect contentRect = new Rect(0, 0, 392, rowCount * 26);

        string pendingRaw = null;
        bool pendingSelect = false;

        deviceScroll = GUI.BeginScrollView(viewRect, deviceScroll, contentRect);
        GUI.backgroundColor = activeDevice == null ? (IsAllZero ? Color.yellow : new Color(0.35f, 0.95f, 0.7f)) : Color.white;
        if (GUI.Button(new Rect(0, 0, 392, 24), "System default (OS既定)"))
        {
            pendingSelect = true;
            pendingRaw = "";
        }
        for (int i = 0; i < cachedDevices.Length; i++)
        {
            string raw = cachedDevices[i];
            string clean = StripFormatChars(raw);
            bool isCurrent = activeDevice != null && string.Equals(activeDevice, raw, StringComparison.Ordinal);
            GUI.backgroundColor = isCurrent ? (IsAllZero ? Color.yellow : new Color(0.35f, 0.95f, 0.7f)) : Color.white;
            string tag = IsLikelyController(clean) ? "  [PAD?]" : "";
            if (GUI.Button(new Rect(0, (i + 1) * 26, 392, 24), $"[{i}] {clean}{tag}"))
            {
                pendingSelect = true;
                pendingRaw = raw;
            }
        }
        GUI.EndScrollView();

        GUI.backgroundColor = oldBg;
        GUI.contentColor = oldContent;
        GUI.depth = oldDepth;
        GUI.color = oldColor;
        GUI.matrix = oldMatrix;

        if (doNext) NextMic();
        else if (doRestart) StartMic();
        else if (doRefresh) RefreshDevices();
        else if (doStop) StopMic();
        else if (pendingSelect) SelectDevice(pendingRaw);
    }

    private static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }
}
