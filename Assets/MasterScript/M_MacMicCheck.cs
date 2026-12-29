#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
// 一時診断用。Assets/MasterScript に置いて M_Game を再生。GameObject への追加は不要。
// マイクの開始・停止、権限要求、設定の変更はしません。音声は保存・送信しません。
// 再生中、Console / Player.log を [MicCheck] で絞ってください。診断後は本ファイルを削除できます。
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;

[AddComponentMenu("")]
public sealed class M_MacMicCheck : MonoBehaviour
{
    const string Prefix = "[MicCheck] ";
    MicrophoneTester mic;
    AudioClip observed;
    float start, maxRms;
    int previousPosition, advances;
    bool reported, active, heard;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= WhenLoaded;
        SceneManager.sceneLoaded += WhenLoaded;
        Report("before scene");
    }

    static void WhenLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (MicrophoneTester tester in root.GetComponentsInChildren<MicrophoneTester>(true))
        {
            if (tester.GetComponent<M_MacMicCheck>() != null) continue;
            var check = tester.gameObject.AddComponent<M_MacMicCheck>();
            check.hideFlags = HideFlags.DontSave | HideFlags.HideInInspector;
            check.mic = tester;
        }
    }

    void LateUpdate()
    {
        if (!mic || !mic.isActiveAndEnabled) { active = false; return; }
        if (!active || !ReferenceEquals(observed, mic.InputClip))
        {
            active = true;
            observed = mic.InputClip;
            start = Time.realtimeSinceStartup;
            previousPosition = mic.Position;
            advances = 0;
            maxRms = 0;
            reported = heard = false;
            Report(gameObject.scene.name + "/" + name + " start " +
                (observed ? observed.frequency + "Hz/" + observed.channels + "ch" : "no clip"));
        }
        if (mic.Position != previousPosition)
        {
            previousPosition = mic.Position;
            advances++;
        }
        if (mic.IsReceiving) maxRms = Mathf.Max(maxRms, mic.Rms);
        float elapsed = Time.realtimeSinceStartup - start;
        if ((!reported && elapsed >= 3f) || (reported && !heard && maxRms > 0f))
        {
            Report($"{name} {elapsed:F1}s cursorChanges={advances} receiving={mic.IsReceiving} maxRMS={maxRms:G5}");
            reported = true;
            heard = maxRms > 0f;
        }
    }

#if UNITY_EDITOR_OSX
    [UnityEditor.MenuItem("Tools/Master/Check Mac Mic Permission")]
    static void CheckNow() => Report("manual");
#endif

    static void Report(string phase)
    {
        try
        {
            string host = Application.isEditor ? "Editor" : "Player";
            Debug.Log($"{Prefix}{host} Unity {Application.unityVersion} {phase} | " + MacStatus.Read());
        }
        catch (Exception ex)
        {
            Debug.LogWarning(Prefix + "診断情報を取得できませんでした " + ex.Message);
        }
    }

    // Unity 自身の AVFoundation に状態を問い合わせる。requestAccess は呼ばない。
    static class MacStatus
    {
        const string ObjC = "/usr/lib/libobjc.A.dylib";
        const string SystemLib = "/usr/lib/libSystem.B.dylib";
        const string AV = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";
        [DllImport(SystemLib)] static extern IntPtr dlopen(string path, int flags);
        [DllImport(SystemLib)] static extern IntPtr dlsym(IntPtr handle, string name);
        [DllImport(SystemLib)] static extern int sysctlbyname(string key, out int result, ref UIntPtr len, IntPtr input, UIntPtr size);
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr Send(IntPtr obj, IntPtr sel);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern IntPtr SendArg(IntPtr obj, IntPtr sel, IntPtr arg);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern byte QueryBool(IntPtr obj, IntPtr sel, IntPtr arg);
        static IntPtr framework;

        static string UsageDescription()
        {
            IntPtr bundle = Send(objc_getClass("NSBundle"), sel_registerName("mainBundle"));
            if (bundle == IntPtr.Zero) return "unknown";
            IntPtr utf8 = Marshal.StringToHGlobalAnsi("NSMicrophoneUsageDescription");
            try
            {
                IntPtr key = SendArg(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), utf8);
                if (key == IntPtr.Zero) return "unknown";
                IntPtr value = SendArg(bundle, sel_registerName("objectForInfoDictionaryKey:"), key);
                if (value == IntPtr.Zero) return "missing";
                if (QueryBool(value, sel_registerName("isKindOfClass:"), objc_getClass("NSString")) == 0)
                    return "invalid";
                IntPtr text = Send(value, sel_registerName("UTF8String"));
                return string.IsNullOrWhiteSpace(Marshal.PtrToStringAnsi(text)) ? "empty" : "present";
            }
            finally { Marshal.FreeHGlobal(utf8); }
        }

        static string Authorization()
        {
            if (framework == IntPtr.Zero) framework = dlopen(AV, 1 | 4); // RTLD_LAZY | RTLD_LOCAL
            if (framework == IntPtr.Zero) return "unknown(framework)";
            IntPtr typeAddress = dlsym(framework, "AVMediaTypeAudio");
            if (typeAddress == IntPtr.Zero) return "unknown(symbol)";
            IntPtr audio = Marshal.ReadIntPtr(typeAddress);
            IntPtr device = objc_getClass("AVCaptureDevice");
            IntPtr statusSelector = sel_registerName("authorizationStatusForMediaType:");
            if (device == IntPtr.Zero || audio == IntPtr.Zero ||
                QueryBool(device, sel_registerName("respondsToSelector:"), statusSelector) == 0)
                return "unknown(API)";
            long code = SendArg(device, statusSelector, audio).ToInt64();
            switch (code)
            {
                case 0: return "0(NotDetermined)";
                case 1: return "1(Restricted)";
                case 2: return "2(Denied)";
                case 3: return "3(Authorized)";
                default: return "unknown(" + code + ")";
            }
        }

        public static string Read()
        {
            UIntPtr size = (UIntPtr)4u;
            int result = sysctlbyname("sysctl.proc_translated", out int translated, ref size, IntPtr.Zero, UIntPtr.Zero);
            string rosetta = result != 0 ? "unknown" : (translated == 1 ? "yes" : "no");
            return "auth=" + Authorization() + " usage=" + UsageDescription() + " Rosetta=" + rosetta;
        }
    }
}
#endif
