using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// このクラスは初回 Import 時にもコンパイルできるよう、生成する型には依存しない。
public static class M_Install
{
    const string Root = "Assets/MasterScript/";
    const string Data = Root + "Editor/M_Master.bytes";
    const string Pending = "T5.Master.OpenTitle";
    const string Menu = "Tools/Master/";
    static readonly string[] Scenes = { "Assets/MasterScenes/M_Title.unity", "Assets/MasterScenes/M_Game.unity", "Assets/MasterScenes/M_Result.unity" };
    static readonly Encoding Utf8 = new UTF8Encoding(false);
    static string Digest(byte[] data)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }
    static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    // 読み取り元を確認してメモリ上で複製を構築する。元のファイルは読み取り専用。
    public static Dictionary<string,byte[]> Prepare(string project, string recipe)
    {
        var output = new Dictionary<string,byte[]>();
        using (var f = new BinaryReader(File.OpenRead(recipe),Utf8))
        {
            Require(f.ReadInt32()==20261229,"このバージョンのデータではありません。");
            int n = f.ReadInt32();
            Require(n>0 && n<150,"ファイル数が正しくありません。");
            for (int i=0; i<n; ++i)
            {
                string path = f.ReadString(), source = f.ReadString(), hash = f.ReadString();
                Require((path.StartsWith(Root,StringComparison.Ordinal) ||
                         path.StartsWith("Assets/MasterScenes/",StringComparison.Ordinal) ||
                         path=="Assets/MasterScenes.meta") &&
                        !path.Contains("..") && !path.Contains("\\") &&
                        (path.EndsWith(".cs") || path.EndsWith(".unity") || path.EndsWith(".meta") || path.EndsWith(".txt")),
                        "不正な出力先です。");
                byte[] original = Array.Empty<byte>();
                if (source.Length>0)
                {
                    Require(source.StartsWith("Assets/",StringComparison.Ordinal) && !source.Contains("..") && !source.Contains("\\"),
                        "不正な参照元です。");
                    original = Utf8.GetBytes(File.ReadAllText(Path.Combine(project,source),Utf8).Replace("\r\n","\n"));
                }
                using (var body = new MemoryStream())
                {
                    int blocks=f.ReadInt32();
                    for (int b=0; b<blocks; b++)
                    {
                        int pos=f.ReadInt32(), len=f.ReadInt32();
                        if (pos<0) body.Write(f.ReadBytes(len),0,len);
                        else
                        {
                            Require(pos<=original.Length-len,"参照元が更新されています。 " + source);
                            body.Write(original,pos,len);
                        }
                    }
                    byte[] bytes = body.ToArray();
                    Require(Digest(bytes)==hash,"複製結果が一致しません。原本は変更しません。参照元 " + source);
                    output.Add(path,bytes);
                }
            }
        }
        return output;
    }

    static void Error(Exception ex)
    {
        Debug.LogException(ex);
        EditorUtility.DisplayDialog("Master",ex.Message,"閉じる");
    }
    internal static bool CanProceed()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !BuildPipeline.isBuildingPlayer,"再生・コンパイル・ビルドの完了後に実行してください。");
        for (int i=0; i<SceneManager.sceneCount; ++i)
        {
            if (!SceneManager.GetSceneAt(i).isDirty) continue;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            for (int j=0; j<SceneManager.sceneCount; ++j)
                Require(!SceneManager.GetSceneAt(j).isDirty,"未保存のシーンを保存してから実行してください。");
            break;
        }
        return true;
    }

    // FBX 内部の local file ID はインポーター依存。実際にロードしたサブアセットの ID を使う。
    static void ResolveModels(Dictionary<string,byte[]> files)
    {
        const string folder="Assets/Konishiike/FBX/";
        string game=Utf8.GetString(files[Scenes[1]]);
        const string body=folder+"RunnerGP_v02@Mutant Breathing Idle.fbx";
        var assets=new Dictionary<string,Object>{
            {"megaphone",AssetDatabase.LoadAssetAtPath<GameObject>(folder+"MegaphoneGP.fbx")},
            {"breathingModel",AssetDatabase.LoadAssetAtPath<GameObject>(body)},
            {"breathingClip",AssetDatabase.LoadAllAssetsAtPath(body).OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview__",StringComparison.OrdinalIgnoreCase))}
        };
        foreach(var entry in assets)
        {
            string value="{fileID: 0}";
            if(entry.Value && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(entry.Value,out string guid,out long id))
                value="{fileID: "+id+", guid: "+guid+", type: 3}";
            else Debug.LogWarning("[Master] モデルを読み込めません。UIのみで続行 " + entry.Key);
            game=System.Text.RegularExpressions.Regex.Replace(game,"(?m)^  "+entry.Key+": .*$","  "+entry.Key+": "+value);
        }
        files[Scenes[1]]=Utf8.GetBytes(game);
    }

    [MenuItem(Menu+"1 - Install and Open Title")]
    static void Install()
    {
        try
        {
            if (!CanProceed()) return;
            int missing = Axes(false);
            if (Scenes.All(File.Exists) && File.Exists(Root+"M_RaceManager.cs"))
            {
                if (missing>0) Axes(true);
                OpenTitle(); return;
            }
            var files = Prepare(Directory.GetCurrentDirectory(),Data);
            ResolveModels(files);
            var pending = new Dictionary<string,byte[]>();
            foreach (var item in files)
            {
                if (!File.Exists(item.Key)) pending.Add(item.Key,item.Value);
                else Require(File.ReadAllBytes(item.Key).SequenceEqual(item.Value),"既存ファイルを保護して停止しました。 " + item.Key);
            }
            if (!EditorUtility.DisplayDialog("Master",
                "4組・6周のマスターシーンと M_ スクリプトを追加します。\n" +
                "元のシーン・スクリプト・Build Settings はそのままです。\n" +
                "InputManager.asset にはパッド用の専用軸を " + missing + " 件追加します。","作成する","キャンセル")) return;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var item in pending)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(item.Key));
                    using (var stream = new FileStream(item.Key,FileMode.CreateNew,FileAccess.Write))
                        stream.Write(item.Value,0,item.Value.Length);
                }
                if (missing>0) Axes(true);
                SessionState.SetBool(Pending,true);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();
            Debug.Log("[Master] 追加完了。コンパイル後に M_Title を開きます。");
        }
        catch (Exception ex) { Error(ex); }
    }
    [InitializeOnLoadMethod]
    static void Resume()
    {
        if (SessionState.GetBool(Pending,false)) EditorApplication.delayCall += AfterCompile;
        else if (File.Exists(Scenes[1]) && File.Exists(Root+"M_PadLayout.cs"))
            EditorApplication.delayCall += PreparePadAxes;
    }
    static void AfterCompile()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AfterCompile; return;
        }
        SessionState.EraseBool(Pending);
        try { if (CanProceed()) OpenTitle(); }
        catch (Exception e) { Error(e); }
    }
    static void OpenTitle()
    {
        EditorSceneManager.OpenScene(Scenes[0],OpenSceneMode.Single);
        Debug.Log("[Master] 再生 → Enter でキーボード2人用、START ボタンでパッド参加画面へ。");
    }

    [MenuItem(Menu+"2 - Check Scenes")]
    static void Check()
    {
        try
        {
            if (!CanProceed()) return;
            ValidateScenes();
            EditorUtility.DisplayDialog("Master","3シーンと入力軸の参照チェックが完了しました。","閉じる");
        }
        catch (Exception e) {Error(e);}
    }

    static void ValidateScenes()
    {
        Require(Scenes.All(File.Exists),"先に 1 - Install and Open Title を実行してください。");
        Require(Axes(false)==0,"入力軸が足りません。Tools > Master > 5 を実行してください。");
        var sound = Resources.Load<M_SoundBank>("M_SoundBank");
        Require(sound && sound.Complete,"M_SoundBank の音源参照を確認してください。");
        var sprites = Resources.Load<M_RelaySprites>("M_RelaySprites");
        Require(sprites && sprites.first && sprites.second && (sprites.third || sprites.thirdPng) &&
            (sprites.fourth || sprites.fourthPng) && sprites.reticle,
            "順位画像とレティクルの参照を確認してください。3rd.png と 4th.png は Assets/Hiroki にあります。");
        for (int i=0; i<Scenes.Length; i++)
        {
            var scene = SceneManager.GetSceneByPath(Scenes[i]);
            bool added = !scene.isLoaded;
            if (added) scene = EditorSceneManager.OpenScene(Scenes[i],OpenSceneMode.Additive);
            try
            {
                var list = scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                Require(list.All(c=>c!=null),Scenes[i]+" に Missing Script があります。");
                if (i!=1)
                {
                    var transition = list.Single(c=>c.GetType().Name=="M_SceneChanger");
                    Require(Property(new SerializedObject(transition),"sceneName").stringValue==(i==0?"M_Game":"M_Title"),
                        Scenes[i]+" の次のシーンを確認してください。");
                    var stage=(M_SceneChanger)transition;
                    Require(stage.school && stage.tree && stage.runner && stage.artShader && !ShaderUtil.ShaderHasError(stage.artShader),
                        Scenes[i]+" の校舎・木・走者・背景シェーダーを確認してください。");
                    if(i==0)
                    {
                        Require(stage.titleLogo && stage.startButton && stage.run && stage.megaphone,
                            "タイトルの画像、走りモーション、メガホンを確認してください。");
                        Require(stage.trackMesh && stage.lawn && stage.foliage && stage.gym &&
                            stage.trackMaterials!=null && stage.trackMaterials.Length==stage.trackMesh.subMeshCount &&
                            stage.trackMaterials.All(m=>m),"タイトルの校庭とマテリアルを確認してください。");
                    }
                    else Require(stage.win && stage.clap && stage.podium && stage.confetti &&
                        stage.confetti.GetComponentInChildren<ParticleSystem>(true),
                        "リザルトの表彰台・モーション・紙吹雪を確認してください。");
                    continue;
                }
                Require(list.Count(c=>c.GetType().Name=="M_TrackRunner")==4,"走者数が4組ではありません。");
                var relay=new SerializedObject(list.Single(c=>c.GetType().Name=="M_LocalRelayManager"));
                foreach (var key in new[]{"runner","runnerCamera","supportCamera","voice","driver","raceCanvas","stamina","reticle"})
                    Require(Property(relay,key).objectReferenceValue!=null,"参照なし " + key);
                var art=Property(relay,"breathArt");
                Require(art.arraySize==7 && Enumerable.Range(0,7).All(j=>art.GetArrayElementAtIndex(j).objectReferenceValue!=null),"深呼吸UIの画像を確認してください。");
                var gun=list.OfType<M_BallShooter>().Single();
                Require(gun.glyphs && gun.glyphs.Complete,"Tools > Master > 4 で TextGP を設定してください。");
                Require(list.OfType<M_TrackRunner>().All(r=>r.Clockwise),"走者の Reverse 設定を確認してください。");
                var voice=new SerializedObject(list.OfType<M_VoiceWordShooter>().Single());
                foreach(string n in new[]{"words","cheers"})
                {
                    var entries=Property(voice,n);
                    Require(Enumerable.Range(0,entries.arraySize).Any(j=>M_TextGP.Valid(entries.GetArrayElementAtIndex(j).stringValue)),
                        "Voice の "+n+" に使える単語を設定してください。");
                }
                var race = new SerializedObject(list.Single(c=>c.GetType().Name=="M_RaceManager"));
                Require(Property(race,"players").arraySize==4 &&
                        Property(race,"resultSceneName").stringValue=="M_Result","順位とシーン遷移設定を確認してください。");
                Require(list.Count(c=>c.GetType().Name=="MicrophoneTester")==1,"マイクが1台ではありません。");
                Require(scene.GetRootGameObjects().Sum(x=>x.GetComponentsInChildren<AudioListener>(true).Length)==1,
                    "AudioListener を1個にしてください。");
            }
            finally { if(added) EditorSceneManager.CloseScene(scene,true); }
        }
    }

    [MenuItem(Menu+"3 - Build and Run Mac")]
    static void BuildMac()
    {
        try
        {
            if (!CanProceed()) return;
            ValidateScenes();
            Require(EditorUserBuildSettings.activeBuildTarget==BuildTarget.StandaloneOSX,"Build Settings で macOS に切り替えてください。");
            string dest=EditorUtility.SaveFilePanel("新しいアプリの保存先","","RelayMaster","app");
            if (string.IsNullOrEmpty(dest)) return;
            Require(!File.Exists(dest) && !Directory.Exists(dest) &&
                !Path.GetFullPath(dest).StartsWith(Application.dataPath+"/",StringComparison.OrdinalIgnoreCase),
                "Assets 外の新しい .app を指定してください。");
            string prev=PlayerSettings.iOS.microphoneUsageDescription;
            bool temp=string.IsNullOrWhiteSpace(prev);
            try
            {
                if(temp) PlayerSettings.iOS.microphoneUsageDescription="声の大きさをゲーム内の野次や応援の強さに使います。";
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=Scenes,locationPathName=dest,target=BuildTarget.StandaloneOSX,options=BuildOptions.AutoRunPlayer});
                Require(report!=null && report.summary.result==BuildResult.Succeeded,"ビルド未完了です。Console を確認してください。");
            }
            finally { if(temp) PlayerSettings.iOS.microphoneUsageDescription=prev ?? ""; }
        }
        catch(Exception e){Error(e);}
    }
    static SerializedProperty Property(SerializedObject so,string key) =>
        so.FindProperty(key) ?? throw new InvalidOperationException("項目が見つかりません。 " + key);

    // 既存の軸は変更せず、初回だけ PS のトリガーと十字用に不足分を追記。
    [MenuItem(Menu+"5 - Prepare PS Controls")]
    static void PreparePadAxes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        try
        {
            int missing = Axes(false);
            if (missing == 0) return;
            Axes(true);
            Debug.Log("[Master] PS 用の入力軸を " + missing + " 件追加しました。");
        }
        catch (Exception ex)
        {
            Debug.LogError("[Master] パッド入力の準備に失敗。Tools > Master > 5 を確認してください。 " + ex.Message);
        }
    }

    internal static int Axes(bool apply)
    {
        var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset").FirstOrDefault();
        if (!asset) throw new InvalidOperationException("InputManager.asset を開けません。");
        var settings = new SerializedObject(asset);
        var axes = Property(settings, "m_Axes");
        int count = 0;
        for (int port = 1; port <= MasterRelay.M_RelayInput.MaxPorts; port++)
        for (int axis = 0; axis < MasterRelay.M_RelayInput.AxisCount; axis++)
        {
            string name = MasterRelay.M_RelayInput.Axis(port, axis);
            int found = 0;
            for (int j = 0; j < axes.arraySize; ++j)
            {
                var old = axes.GetArrayElementAtIndex(j);
                if (old.FindPropertyRelative("m_Name").stringValue != name) continue;
                if (++found > 1 || old.FindPropertyRelative("type").intValue != 2 ||
                    old.FindPropertyRelative("axis").intValue != axis ||
                    old.FindPropertyRelative("joyNum").intValue != port)
                    throw new InvalidOperationException(name + " が別の割り当てで使用されています。");
            }
            if (found > 0) continue;
            ++count;
            if (!apply) continue;
            axes.arraySize++;
            var next = axes.GetArrayElementAtIndex(axes.arraySize - 1);
            next.FindPropertyRelative("m_Name").stringValue = name;
            foreach (string key in new[] { "descriptiveName", "descriptiveNegativeName", "negativeButton",
                "positiveButton", "altNegativeButton", "altPositiveButton" })
                next.FindPropertyRelative(key).stringValue = "";
            next.FindPropertyRelative("gravity").floatValue = 0;
            next.FindPropertyRelative("dead").floatValue = axis < 2 ? .18f : 0f;
            next.FindPropertyRelative("sensitivity").floatValue = 1;
            next.FindPropertyRelative("snap").boolValue = false;
            next.FindPropertyRelative("invert").boolValue = false;
            next.FindPropertyRelative("type").intValue = 2;
            next.FindPropertyRelative("axis").intValue = axis;
            next.FindPropertyRelative("joyNum").intValue = port;
        }
        if (apply && count > 0)
        {
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(asset);
            if (Axes(false) > 0) throw new InvalidOperationException("入力軸を保存できません。");
        }
        return count;

    }

}
