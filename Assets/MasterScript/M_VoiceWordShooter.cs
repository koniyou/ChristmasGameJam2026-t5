using System;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// <summary>
/// MicrophoneTester と同じオブジェクトに追加する。録音は MicrophoneTester だけが行う。
/// 発射時に OnFired(string 単語, int 威力) を通知。弾の生成・命中処理は受け手で行う。
/// </summary>
[RequireComponent(typeof(MicrophoneTester)), DisallowMultipleComponent]
public sealed class M_VoiceWordShooter : MonoBehaviour
{
    public enum Phase { Loaded, Listening, Empty }
    [Serializable] public sealed class ShotEvent : UnityEvent<string, int> { }

    [Header("TextGP  /  野次と応援の装填順")]
    [SerializeField] private string[] words = (string[])M_TextGP.DefaultWords.Clone();
    [SerializeField] private string[] cheers = (string[])M_TextGP.DefaultCheers.Clone();
    [SerializeField, Min(0.01f)] private float reloadSeconds = 2f;
    [SerializeField] private bool fever;

    [Header("Voice")]
    [Tooltip("これより小さい音は無視。MicrophoneTester の表示用 Threshold とは独立")]
    [SerializeField, Range(-80f, -2f)] private float minimumDb = -40f;
    [Tooltip("この音量で威力 100。小さな声で最大になる場合は 0 に近づける")]
    [SerializeField, Range(-79f, 0f)] private float fullPowerDb = -10f;

    [Header("Test controls")]
    [SerializeField] private bool keyboardTest = true;
    [SerializeField] private bool showPanel = true;
    public ShotEvent OnFired = new ShotEvent();

    public Phase State { get; private set; } = Phase.Loaded;
    public bool IsFever => fever;
    public string LoadedWord => State == Phase.Empty ? "" : current;
    public string NextWord => State == Phase.Empty ? current : next;
    public int Power { get; private set; }
    public string LastWord { get; private set; } = "";
    public int LastPower { get; private set; }
    public int Shots { get; private set; }

    public bool Cheer { get; private set; }
    public float ReloadProgress => Mathf.Clamp01(reloadTime / Mathf.Max(.01f,reloadSeconds));

    public void Mode(bool cheer, bool auto)
    {
        if (Cheer != cheer)
        {
            // 残弾は共通。種類を変えても装填は完了しない。
            CancelVoice(); ReloadUp();
            Cheer=cheer;
        }
        SetFever(auto);
    }
    public void NewLeg()
    {
        CancelVoice(); ReloadUp();
        if (State == Phase.Empty) LoadNext();
        Mode(false, false);
    }
    private MicrophoneTester mic;
    private AudioClip source;
    private float[] samples;
    private int attackIndex, cheerIndex, cursor, framesPerBlock, framesInBlock;
    private double energy;
    private float peakDb = -100f;
    private bool voicePressed, voiceReleased, reloading;
    private float reloadTime;
    private string hint = "";
    public string Hint => hint;

    private string heckleNow="", heckleNext="", cheerNow="", cheerNext="";
    private string current => Word(Cheer);
    private string next => Preview(Cheer);
    public string Word(bool cheer) => cheer ? cheerNow : heckleNow;
    public string Preview(bool cheer) => cheer ? cheerNext : heckleNext;
    public string GetEnemyWord(ref int from)
    {
        int found=M_TextGP.Find(words,from);
        if(found<0) return "";
        from=(found+1)%words.Length;
        return M_TextGP.Normalize(words[found]);
    }
    private void Awake() { mic = GetComponent<MicrophoneTester>(); RefreshWords(); }
    private void OnValidate() { RefreshWords(); }
    private void RefreshWords()
    {
        ReadPair(words, ref attackIndex, out heckleNow, out heckleNext);
        ReadPair(cheers, ref cheerIndex, out cheerNow, out cheerNext);
    }
    private static void ReadPair(string[] table, ref int index, out string now, out string later)
    {
        index = M_TextGP.Find(table, index);
        now = index < 0 ? "" : M_TextGP.Normalize(table[index]);
        later = index < 0 ? "" : M_TextGP.Normalize(table[M_TextGP.Find(table, index + 1)]);
    }
    private void AdvanceWord()
    {
        if(Cheer) cheerIndex++; else attackIndex++;
        RefreshWords();
    }

    // ゲーム側から使う場合は Keyboard Test をオフにしてボタンの押下・解放を渡す。
    public void VoiceDown() { if (State == Phase.Loaded) voicePressed = true; }
    public void VoiceUp() { voiceReleased = true; }
    public void ReloadDown() { if (State == Phase.Empty) reloading = true; }
    public void ReloadUp() { reloading = false; reloadTime = 0f; }
    public void SetFever(bool enabledNow)
    {
        fever = enabledNow;
        if (fever && State == Phase.Empty) LoadNext();
    }

    private void LateUpdate()
    {
        if (keyboardTest) ReadKeyboard();
        Tick(Time.deltaTime);
    }

    private void Tick(float dt)
    {
        bool down = voicePressed, up = voiceReleased;
        voicePressed = voiceReleased = false;

        if (State == Phase.Empty)
        {
            if (reloading) reloadTime += dt;
            if (fever || (reloading && reloadTime >= reloadSeconds)) LoadNext();
            // 装填の長押しを発声に引き継がない。次の押下から収音。
            return;
        }

        if (State == Phase.Loaded && down)
        {
            if (string.IsNullOrWhiteSpace(LoadedWord)) { hint = "Words に単語を設定してください"; return; }
            if (!mic.IsReceiving || !mic.InputClip) { hint = "マイクの LIVE を確認"; return; }
            source = mic.InputClip;
            cursor = mic.Position;
            framesPerBlock = Mathf.Max(1, source.frequency / 50); // 20 ms ごとの実効値
            int length = framesPerBlock * source.channels;
            if (samples == null || samples.Length != length) samples = new float[length];
            framesInBlock = 0;
            energy = 0;
            peakDb = -100f;
            Power = 0;
            hint = "";
            State = Phase.Listening;
        }
        if (State != Phase.Listening) return;
        if (!mic.IsReceiving || !source || source != mic.InputClip || !ReadNewAudio())
        {
            CancelVoice();
            hint = "録音が中断しました。もう一度入力";
            return;
        }
        if (!up) return;
        if (framesInBlock > 0) MeasureBlock();
        if (Power == 0)
        {
            CancelVoice();
            hint = "音量不足。単語を残して再入力";
            return;
        }
        // 押している間の最大音量を使い、解放したフレームで一発だけ発射。
        Fire();
    }

    // 前の発射の音や、MicrophoneTester の音検出の保持時間を引き継がない。
    // GetData は固定長。端数のときも録音済みの範囲だけを加算する。
    private bool ReadNewAudio()
    {
        int left = (mic.Position - cursor + source.samples) % source.samples;
        int channels = source.channels;
        while (left > 0)
        {
            int take = Mathf.Min(left, framesPerBlock - framesInBlock);
            if (!source.GetData(samples, cursor)) return false;
            for (int i = 0; i < take * channels; i++)
                energy += (double)samples[i] * samples[i];
            cursor = (cursor + take) % source.samples;
            left -= take;
            framesInBlock += take;
            if (framesInBlock == framesPerBlock) MeasureBlock();
        }
        return true;
    }

    private void MeasureBlock()
    {
        float meanSquare = (float)(energy / (framesInBlock * source.channels));
        float db = 10f * Mathf.Log10(Mathf.Max(1e-10f, meanSquare));
        peakDb = Mathf.Max(peakDb, db);
        if (peakDb >= minimumDb)
        {
            float fraction = Mathf.InverseLerp(minimumDb, Mathf.Max(minimumDb + 1f, fullPowerDb), peakDb);
            Power = 1 + Mathf.RoundToInt(99f * fraction);
        }
        framesInBlock = 0;
        energy = 0;
    }

    private void Fire()
    {
        if (!M_TextGP.Valid(LoadedWord)) { CancelVoice(); return; }
        LastWord = LoadedWord;
        LastPower = Power;
        Shots++;
        // 撃った側の単語だけを進める。リロード時に別の種類が選ばれても順番がずれない。
        AdvanceWord();
        State = Phase.Empty;
        CancelVoice();
        if (fever) LoadNext();
        if (keyboardTest) Debug.Log($"[Voice] #{Shots} {LastWord} / {LastPower}", this);
        OnFired.Invoke(LastWord, LastPower);
    }

    private void LoadNext()
    {
        ReloadUp();
        State = Phase.Loaded;
        hint = "";
    }

    public void CancelVoice()
    {
        if (State != Phase.Empty) State = Phase.Loaded;
        source = null;
        voicePressed = voiceReleased = false;
        Power = 0;
        peakDb = -100f;
        hint = "";
    }

    private void OnDisable() { CancelVoice(); ReloadUp(); }
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) { CancelVoice(); ReloadUp(); }
    }

    private void ReadKeyboard()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.fKey.wasPressedThisFrame) SetFever(!fever);
        if (kb.rKey.wasPressedThisFrame) ReloadDown();
        if (kb.rKey.wasReleasedThisFrame) ReloadUp();
        if (kb.spaceKey.wasPressedThisFrame) VoiceDown();
        if (kb.spaceKey.wasReleasedThisFrame) VoiceUp();
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F)) SetFever(!fever);
        if (Input.GetKeyDown(KeyCode.R)) ReloadDown();
        if (Input.GetKeyUp(KeyCode.R)) ReloadUp();
        if (Input.GetKeyDown(KeyCode.Space)) VoiceDown();
        if (Input.GetKeyUp(KeyCode.Space)) VoiceUp();
#endif
    }

    private string Prompt()
    {
        if (hint.Length > 0) return hint;
        if (State == Phase.Empty) return $"リロード長押し   {reloadTime:F1} / {reloadSeconds:F1} 秒";
        if (State == Phase.Listening) return "発声中　離すと発射";
        return "長押しで発声　離すと発射";
    }

    private void OnGUI()
    {
        if (!showPanel) return;
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        float scale = Mathf.Min(1.3f, Mathf.Min(Screen.width / 370f, Screen.height / 452f));
        float x = Screen.width / scale - 358f, y = Screen.height / scale - 184f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.color = new Color(0.04f, 0.06f, 0.11f, 0.96f);
        GUI.DrawTexture(new Rect(x, y, 348, 174), Texture2D.whiteTexture);
        GUI.color = fever ? Color.yellow : Color.white;
        GUI.Label(new Rect(x+14, y+8, 320, 22), $"{(fever ? "FEVER" : "NORMAL")}     装填  {LoadedWord}     NEXT  {NextWord}");
        GUI.color = Color.white;
        GUI.Label(new Rect(x+14, y+34, 320, 22), Prompt());
        GUI.Label(new Rect(x+14, y+60, 320, 22), $"POWER   {Power} / 100      MAX   {peakDb:F1} dBFS");
        GUI.color = new Color(0.21f, 0.25f, 0.33f);
        GUI.DrawTexture(new Rect(x+14, y+86, 320, 8), Texture2D.whiteTexture);
        GUI.color = fever ? Color.yellow : Color.cyan;
        if (Power > 0) GUI.DrawTexture(new Rect(x+14, y+86, Power * 3.2f, 8), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x+14, y+104, 320, 22), $"発射数  {Shots}     前回  {LastWord}     威力  {LastPower}");
        if (keyboardTest) GUI.Label(new Rect(x+14, y+136, 325, 24), "SPACE 入力・発射    R 装填    F フィーバー");
        GUI.color = oldColor;
        GUI.matrix = oldMatrix;
    }
}
