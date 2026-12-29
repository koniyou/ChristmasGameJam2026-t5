// Hiroki/SceneChanger.cs のマスター版。既存ボタンの ChangeScene 呼び出しをそのまま使用。
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public static class M_Flow
{
    public static int ResultRank, ResultLaps, Teams;
    public static float Seconds;
    public static bool Keyboard, Swapped, ForceSplit;
#if UNITY_EDITOR
    // 再生セッション中だけ、タイトル／ゲーム／リザルトで同じ表示方法を使う。
    public static bool? PreviewTwo;
#endif
    private static bool loading;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
#if UNITY_EDITOR
        PreviewTwo=null;
#endif
        ResultRank = ResultLaps = Teams = 0;
        Seconds = 0;
        Keyboard = Swapped = ForceSplit = loading = false;
        SceneManager.sceneLoaded -= Loaded;
    }
    private static void Loaded(Scene s, LoadSceneMode m)
    {
        loading = false;
        SceneManager.sceneLoaded -= Loaded;
    }
    public static void Go(string scene)
    {
        if (loading) return;
        if (string.IsNullOrWhiteSpace(scene)) { Debug.LogError("次のシーン名が未設定です。"); return; }
        loading = true;
        SceneManager.sceneLoaded += Loaded;
        Time.timeScale = 1;
        try
        {
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/MasterScenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene);
        }
        catch { SceneManager.sceneLoaded -= Loaded; loading = false; throw; }
    }
}
public sealed class M_SceneChanger : MonoBehaviour
{
    [SerializeField] private string sceneName;
    private bool title;
    private Canvas screen, copy;
    private Camera mirror;
    private void Start()
    {
        title = SceneManager.GetActiveScene().name == "M_Title";
        var button = FindObjectOfType<Button>();
        if (!button) return;
        var text = button.GetComponentInChildren<TMP_Text>();
        if (text) text.text = title ? "START" : "TITLE";
        var rect = button.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(230, 60);
        rect.anchoredPosition = new Vector2(0, -76);
        var canvas = button.GetComponentInParent<Canvas>();
        var label = new GameObject("Master Result", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(canvas.transform, false);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = 38;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(790, 184);
        label.rectTransform.anchoredPosition = new Vector2(0, 66);
        label.gameObject.AddComponent<Shadow>();
        label.text = title ? "RELAY\n4 TEAMS    /    6 LAPS" :
            M_Flow.ResultRank == 0 ? "RESULT" :
            $"RESULT     {M_Flow.ResultRank} / {M_Flow.Teams}\n{M_Flow.ResultLaps} LAPS     {(int)M_Flow.Seconds/60:00}:{M_Flow.Seconds%60:00.00}";
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1100, 660);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
        screen=canvas;
#if UNITY_EDITOR
        ShowSecond(M_Flow.PreviewTwo==true);
#else
        if (Display.displays.Length > 1 && !M_Flow.ForceSplit)
        {
            var second=Display.displays[1];
            if (!second.active) second.Activate();
            ShowSecond(second.active);
        }
#endif
    }
    private void ShowSecond(bool visible)
    {
        if (!screen || !Camera.main) return;
        if (visible && !mirror)
        {
            mirror=new GameObject("Second Screen").AddComponent<Camera>();
            mirror.CopyFrom(Camera.main);
            mirror.transform.SetPositionAndRotation(Camera.main.transform.position,Camera.main.transform.rotation);
            mirror.targetDisplay=1;
            mirror.ResetAspect();
            copy=Instantiate(screen);
            copy.targetDisplay=1;
            copy.GetComponentInChildren<Button>().interactable=false;
        }
        if (mirror) mirror.enabled=visible;
        if (copy) copy.gameObject.SetActive(visible);
    }
    private void Update()
    {
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F2))
        {
            M_Flow.PreviewTwo=M_Flow.PreviewTwo!=true;
            ShowSecond(M_Flow.PreviewTwo==true);
        }
#endif
        if (Input.GetKeyDown(KeyCode.Escape))
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
            return;
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            M_Flow.Keyboard = title;
            ChangeScene(); return;
        }
        if (Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.JoystickButton0) ||
            Input.GetKeyDown(KeyCode.JoystickButton1)) ChangeScene();
    }
    public void ChangeScene() { M_Flow.Go(sceneName); }
}
