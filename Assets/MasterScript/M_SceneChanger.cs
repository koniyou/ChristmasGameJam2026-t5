// Hiroki/SceneChanger.cs のマスター版。二画面のプレイヤーと表示設定を保持。
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class M_Flow
{
    public static int ResultRank, ResultLaps, Teams;
    public static float Seconds;
    public static int[] ByPlace;
    public static readonly KeyCode[] Confirm=new KeyCode[2];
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
        ByPlace=null;
        Confirm[0]=Confirm[1]=KeyCode.None;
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
    [Header("画面素材（未指定時は仮のロゴとボタン）")]
    public Sprite titleLogo, startButton, settingsButton, returnButton;
    public string titleText="ヤジリレー！！";
    public string teamName="チーム翔";
    [Range(.3f,2.5f)] public float holdSeconds=.85f;
    [Header("運動場")]
    public GameObject school,tree,megaphone,runner,podium,confetti;
    public AnimationClip run,win,clap;
    [Header("タイトル専用　校庭")]
    public Mesh trackMesh;
    public Material[] trackMaterials;
    public Material lawn,foliage;
    public GameObject gym;
    [Range(3f,11f)] public float titleSpeed=6.4f;
    public Shader artShader;
    [Header("赤・青・緑・黄の順")]
    public Color[] colors={new Color(1,.11f,.12f),new Color(.08f,.37f,1),new Color(.05f,.73f,.33f),new Color(1,.77f,.03f)};
    [Range(20,180)] public int confettiRate=70;
    private bool title,options,dual,armed,mouseHeld;
    private int selected;
    private float held,vertical;
    private Camera main,mirror;
    private M_MenuHud primary,second;
    private M_Festival festival;
    private Font font;
    private M_RelayAudio sound;
    public bool IsTitle => title;
    public bool Options => options;
    public bool Dual => dual;
    public int Selection => selected;
    public float Hold => Mathf.Clamp01(held/Mathf.Max(.2f,holdSeconds));
    public int MyPlace => Mathf.Clamp(M_Flow.ResultRank,1,4);
    public Color TeamColor(int team) => colors!=null && team<colors.Length ? colors[team] : Color.red;
    public int TeamAt(int place)
    {
        var order=M_Flow.ByPlace;
        if (order!=null && order.Length==4) return Mathf.Clamp(order[place-1],0,3);
        // リザルト単体の再生と T での確認用。
        if (place==MyPlace) return 0;
        int slot=place==1 ? MyPlace : place;
        return slot==2 ? 1 : slot==3 ? 3 : 2;
    }
    private void Start()
    {
        title=SceneManager.GetActiveScene().name=="M_Title";
        main=Camera.main;
        var canvas=FindObjectOfType<Canvas>();
        if (!main || !canvas) { Debug.LogError("[Master] Main Camera / Canvas が必要です。",this);return; }
        // 旧版のシーンを開いた場合もボタンを重ねない。
        foreach (var b in canvas.GetComponentsInChildren<Button>(true)) b.gameObject.SetActive(false);
        font=MasterRelay.M_RelayHud.MakeFont();
        sound=M_RelayAudio.Begin(gameObject,null,title);
        festival=new M_Festival(this,main);
        primary=new M_MenuHud(this,canvas,font,true);
#if UNITY_EDITOR
        ShowSecond(M_Flow.PreviewTwo==true);
#else
        ShowSecond(!M_Flow.ForceSplit);
#endif
        Display.onDisplaysUpdated+=Refresh;
    }
    private void Refresh()
    {
#if !UNITY_EDITOR
        if(!switching) ShowSecond(!M_Flow.ForceSplit);
#endif
    }
#if !UNITY_EDITOR
    private bool switching;
#endif
    private void ShowSecond(bool enabledNow)
    {
#if UNITY_EDITOR
        M_Flow.PreviewTwo=enabledNow;
#else
        enabledNow &= Display.displays.Length>1;
        if (enabledNow)
        {
            try
            {
                switching=true;
                var d=Display.displays[1];
                if(!d.active) d.Activate();
                enabledNow=d.active;
            }
            catch(System.Exception err) { enabledNow=false; Debug.LogWarning(err.Message); }
            finally { switching=false; }
        }
#endif
        dual=enabledNow;
        if(dual && !mirror)
        {
            mirror=new GameObject("Display 2").AddComponent<Camera>();
            mirror.CopyFrom(main);
            mirror.transform.SetPositionAndRotation(main.transform.position,main.transform.rotation);
            mirror.targetDisplay=1;
            mirror.ResetAspect();
            var go=new GameObject("Display 2 HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            Canvas screen=go.GetComponent<Canvas>();
            screen.targetDisplay=1;
            second=new M_MenuHud(this,screen,font,false);
        }
        if(mirror) mirror.enabled=dual;
        if(second!=null) second.Show(dual);
    }
    private void ToggleDisplay()
    {
#if UNITY_EDITOR
        M_Flow.ForceSplit=false;
#else
        M_Flow.ForceSplit=dual;
#endif
        ShowSecond(!dual);
    }
    public void Point(int index)
    {
        if(!title || selected==index) return;
        selected=index;
        sound?.Select();
    }
    public void MouseHold(bool pressed) { mouseHeld=pressed; }
    public void Click(int index,bool keyboard=false)
    {
        if(!title) return;
        if(options || index==1) sound?.Confirm(false);
        if(options)
        {
            if(index==0) ToggleDisplay();
            if(index==1) M_Flow.Swapped=!M_Flow.Swapped;
            if(index==2) { options=false; selected=1; }
        }
        else if (index==1) { options=true;selected=0; }
        else { M_Flow.Keyboard=keyboard; ChangeScene(); }
    }
    private static bool ReturnHeld()
    {
        if (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)) return true;
        bool mapped=false;
        foreach(var key in M_Flow.Confirm)
        {
            if(key==KeyCode.None) continue;
            mapped=true;
            if(Input.GetKey(key)) return true;
        }
        return !mapped && (Input.GetKey(KeyCode.JoystickButton0) || Input.GetKey(KeyCode.JoystickButton1));
    }
    private void Update()
    {
        if(primary==null) return;
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(options){Click(2);return;}
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
            return;
        }
        if(Input.GetKeyDown(KeyCode.F2)) ToggleDisplay();
        if(Input.GetKeyDown(KeyCode.T)) { if(title) M_Flow.Keyboard=false; ChangeScene(); return; }
        if(title)
        {
            float v=Input.GetAxisRaw("Vertical");
            if(Mathf.Abs(v)>.52f && Mathf.Abs(vertical)<.52f)
            {
                int count=options?3:2;
                Point((selected+count+(v>0?-1:1))%count);
            }
            vertical=v;
            bool enter=Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if(enter || Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetKeyDown(KeyCode.JoystickButton1))
                Click(selected,enter);
        }
        else
        {
            // ゴール直前の長押しではタイトルに戻らない。
            bool down=mouseHeld || ReturnHeld();
            if(!down) armed=true;
            held=armed && down ? held+Time.unscaledDeltaTime : 0;
            if(Hold>=1) {ChangeScene();return;}
        }
        float clock=Time.timeSinceLevelLoad;
        festival.Step(clock);
        Fit(main);
        if(dual)
        {
            mirror.transform.SetPositionAndRotation(main.transform.position,main.transform.rotation);
            Fit(mirror);
        }
        primary.Draw(clock);
        if(dual) second.Draw(clock);
    }
    private static void Fit(Camera c)
    {
        float expand=Mathf.Max(1f,(16f/9f)/Mathf.Max(.1f,c.aspect));
        if(c.orthographic) c.orthographicSize=4.5f*expand;
        else c.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(expand*Mathf.Tan(M_TitleTrack.Fov*.5f*Mathf.Deg2Rad));
    }
    private void OnApplicationFocus(bool active)
    {
        if(!active){mouseHeld=armed=false;held=0;}
    }
    private void OnDestroy()
    {
        Display.onDisplaysUpdated-=Refresh;
        festival?.Dispose();
        if(font && font.hideFlags==HideFlags.DontSave) Destroy(font);
    }
    public void ChangeScene()
    {
        sound?.Confirm(true);
        M_Flow.Go(sceneName);
    }
}
