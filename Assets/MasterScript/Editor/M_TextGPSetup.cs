using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using TMPro;
using Object=UnityEngine.Object;

[CustomEditor(typeof(M_VoiceWordShooter))]
public sealed class M_VoiceInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Words は野次、Cheers は応援。上から順番に装填します。\n使える文字　"+M_TextGP.Letters+
            "\n半角 ! と 〇・◯ も使用可。スペースは詰めます。",MessageType.Info);
        DrawDefaultInspector();
        foreach(string name in new[]{"words","cheers"})
        {
            var list=serializedObject.FindProperty(name);
            int valid=0;
            for(int i=0;i<list.arraySize;i++)
            {
                string s=list.GetArrayElementAtIndex(i).stringValue;
                if(M_TextGP.Valid(s)) { valid++; continue; }
                string missing=M_TextGP.Missing(s);
                EditorGUILayout.HelpBox($"{name} [{i}]   "+(missing.Length==0?"空欄":"モデルなし　"+missing)+"　この単語は飛ばします。",MessageType.Warning);
            }
            if(valid==0) EditorGUILayout.HelpBox(name+" に使える単語がありません。発射できません。",MessageType.Error);
        }
    }
}

public static class M_TextGPSetup
{
    private const string Src="Assets/Nobe/TextGP/TextGP.fbx";
    private const string Game="Assets/MasterScenes/M_Game.unity";
    private const string Folder="Assets/MasterGlyphs";
    private const string SetPath=Folder+"/M_TextGP.asset";
    private const string AxesPath="ProjectSettings/InputManager.asset";

    [MenuItem("Tools/Master/4 - Setup TextGP and Relay")]
    public static void Setup()
    {
        try
        {
            if(!M_Install.CanProceed()) return;
            if(!File.Exists(Game)) throw new Exception("導入済みの M_Game を開けません。先に初版のマスターを導入してください。");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Src);
            if(!source) throw new Exception("FBX が見つかりません。 "+Src);
            const string addition="Assets/Nobe/TextGP/Kyuryodorobou.fbx";
            var extra=AssetDatabase.LoadAssetAtPath<GameObject>(addition);
            if(!extra) throw new Exception("FBX が見つかりません。 "+addition);
            var filters=source.GetComponentsInChildren<MeshFilter>(true)
                .Concat(extra.GetComponentsInChildren<MeshFilter>(true)).ToArray();
            var meshes=M_TextGP.Nodes.Select(n=>{
                var f=filters.FirstOrDefault(x=>x.sharedMesh && x.name==n) ??
                    filters.FirstOrDefault(x=>x.sharedMesh && x.sharedMesh.name==n);
                if(!f || f.sharedMesh.vertexCount==0) throw new Exception("モデルを確認してください。 "+n);
                return f.sharedMesh;
            }).ToArray();
            if(meshes.Distinct().Count()!=M_TextGP.Letters.Length) throw new Exception("25文字分のメッシュが揃っていません。");
            var scene=SceneManager.GetSceneByPath(Game);
            if(!scene.isLoaded) scene=EditorSceneManager.OpenScene(Game,OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var roots=scene.GetRootGameObjects();
            T[] All<T>() where T:Component => roots.SelectMany(x=>x.GetComponentsInChildren<T>(true)).ToArray();
            var voice=All<M_VoiceWordShooter>().Single();
            var gun=All<M_BallShooter>().Single();
            var runners=All<M_TrackRunner>();
            if(runners.Length!=4) throw new Exception("M_Game の走者を確認してください。4組を想定しています。");
            var gauge=All<M_StaminaUI>().Single().GetComponent<RectTransform>();
            var value=All<TMP_Text>().Single(t=>t.CompareTag("Stami"));
            M_Install.Axes(false);
            var backup="Library/MasterRelayBackup/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            Directory.CreateDirectory(backup);
            File.Copy(Game,backup+"/M_Game.unity");
            File.Copy(AxesPath,backup+"/InputManager.asset");
            var set=MakeSet(meshes);
            if(!set.Complete) throw new Exception("TextGP のプレハブまたはマテリアルを設定できません。");
            // 発射時と同じ生成経路で全字を組み立て、空のプレハブや並びの崩れを検出する。
            CheckAssembly(set);
            M_Install.Axes(true);
            var input=AssetDatabase.LoadAllAssetsAtPath(AxesPath).First();
            EditorUtility.SetDirty(input);
            AssetDatabase.SaveAssetIfDirty(input);
            if(!HasSavedAxes())
            {
                // 一部の Editor では ProjectSettings は SaveAssetIfDirty の対象外。
                string staged=backup+"/InputManager.updated.asset";
                UnityEditorInternal.InternalEditorUtility.SaveToSerializedFileAndForget(new[]{input},staged,true);
                var data=File.ReadAllText(staged);
                if(!data.Contains("InputManager:") || !HasSavedAxes(data)) throw new Exception("入力軸の永続化を確認できません。");
                File.Copy(staged,AxesPath,true);
            }
            if(!HasSavedAxes()) throw new Exception("パッドの入力設定を保存できません。");
            gun.glyphs=set;
            EditorUtility.SetDirty(gun);
            foreach(var runner in runners)
            {
                var so=new SerializedObject(runner);
                so.FindProperty("reverse").boolValue=true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var settings=new SerializedObject(voice);
            Defaults(settings,"words",new[]{"おっそ！","まだそこ？","へいへい！"},M_TextGP.DefaultWords);
            Defaults(settings,"cheers",new[]{"がんばれ！","いけいけ！","ファイト！"},M_TextGP.DefaultCheers);
            settings.ApplyModifiedPropertiesWithoutUndo();
            gauge.anchoredPosition=new Vector2(96,-12);
            gauge.sizeDelta=new Vector2(148,148);
            foreach(RectTransform t in gauge.GetComponentsInChildren<RectTransform>(true))
                if(t.name.StartsWith("Stamina_",StringComparison.Ordinal)) t.sizeDelta=gauge.sizeDelta;
            value.rectTransform.anchoredPosition=new Vector2(96,-114);
            value.rectTransform.sizeDelta=new Vector2(188,44);
            value.enableAutoSizing=false;
            value.fontSize=26;
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new Exception("M_Game を保存できません。");
            if(SceneManager.sceneCount>1) scene=EditorSceneManager.OpenScene(Game,OpenSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            Selection.activeGameObject=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<M_VoiceWordShooter>(true)).Single().gameObject;
            Debug.Log("[Master] TextGP 25文字、右回り、スタミナUI、入力軸を設定。バックアップ "+backup);
            EditorUtility.DisplayDialog("Master","設定完了。Voice の Words と Cheers で単語を変更できます。\nM_Game で再生し、Enter でキーボード参加。","閉じる");
        }
        catch(Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Master",e.Message,"閉じる");
        }
    }

    private static void CheckAssembly(M_GlyphSet set)
    {
        var row=set.CreateWord(M_TextGP.Letters,false,false);
        if(!row) throw new Exception("TextGP の単語を生成できません。");
        try
        {
            if(row.childCount!=M_TextGP.Letters.Length) throw new Exception("文字の数が一致しません。");
            float right=float.NegativeInfinity;
            for(int i=0;i<row.childCount;i++)
            {
                Bounds box=row.GetChild(i).GetComponentInChildren<MeshRenderer>().bounds;
                if(box.size.x<=0 || box.size.y<=0 || box.min.x<right-.001f)
                    throw new Exception("字形を確認してください。 "+M_TextGP.Nodes[i]);
                right=box.max.x;
            }
        }
        finally { Object.DestroyImmediate(row.gameObject); }
    }
    private static bool HasSavedAxes(string data=null)
    {
        data=data??File.ReadAllText(AxesPath);
        for(int p=1;p<=4;p++)
            foreach(var axis in new[]{"_X","_Y"})
                if(!data.Contains("MasterRelay_P"+p+axis)) return false;
        return true;
    }
    private static void Defaults(SerializedObject target,string field,string[] original,string[] defaults)
    {
        var arr=target.FindProperty(field);
        var values=Enumerable.Range(0,arr.arraySize).Select(i=>arr.GetArrayElementAtIndex(i).stringValue);
        if(!values.SequenceEqual(original)) return;
        arr.arraySize=defaults.Length;
        for(int i=0;i<defaults.Length;i++) arr.GetArrayElementAtIndex(i).stringValue=defaults[i];
    }
    private static Material Tint(string name,Color color)
    {
        string path=Folder+"/M_"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat) return mat;
        if(File.Exists(path)) throw new Exception(path+" が使用中です。");
        var shader=Shader.Find("Standard");
        if(!shader) throw new Exception("Standard シェーダーが見つかりません。");
        mat=new Material(shader){color=color};
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor",color*.45f);
        mat.SetFloat("_Glossiness",.28f);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }
    private static M_GlyphSet MakeSet(Mesh[] meshes)
    {
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets","MasterGlyphs");
        var set=AssetDatabase.LoadAssetAtPath<M_GlyphSet>(SetPath);
        if(!set)
        {
            if(File.Exists(SetPath)) throw new Exception(SetPath+" が使用中です。");
            set=ScriptableObject.CreateInstance<M_GlyphSet>();
            AssetDatabase.CreateAsset(set,SetPath);
        }
        set.heckle=Tint("Heckle",new Color(1,.36f,.065f));
        set.cheer=Tint("Cheer",new Color(.1f,1,.52f));
        set.enemy=Tint("Incoming",new Color(1,.08f,.24f));
        set.letters=new GameObject[meshes.Length];
        // 2つのFBXは元の字高が異なる。既存文字のサイズを保つためファイルごとに正規化。
        var sizes=meshes.GroupBy(m=>AssetDatabase.GetAssetPath(m)).ToDictionary(g=>g.Key,
            g=>g.Max(m=>Mathf.Max(m.bounds.size.x,m.bounds.size.y)));
        float size=sizes.Values.Min();
        if(size<=0) throw new Exception("メッシュの寸法が不正です。");
        // 元FBXは XY 面に字形が並ぶ。Unity の X 軸反転は Y 軸の半回転で戻す。
        var rot=meshes[0].bounds.center.x<0?Quaternion.Euler(0,180,0):Quaternion.identity;
        for(int i=0;i<meshes.Length;i++)
        {
            Mesh mesh=meshes[i];
            size=sizes[AssetDatabase.GetAssetPath(mesh)];
            string name="M_"+M_TextGP.Nodes[i];
            string path=Folder+"/"+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(existing)
            {
                var filter=existing.GetComponentInChildren<MeshFilter>(true);
                if(!filter || filter.sharedMesh!=mesh || !filter.GetComponent<MeshRenderer>())
                    throw new Exception(path+" の既存メッシュが異なります。");
                set.letters[i]=existing;
                continue;
            }
            if(File.Exists(path)) throw new Exception(path+" が使用中です。");
            var root=new GameObject(name);
            try
            {
                var node=new GameObject(M_TextGP.Letters[i].ToString(),typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(root.transform,false);
                node.GetComponent<MeshFilter>().sharedMesh=mesh;
                node.GetComponent<MeshRenderer>().sharedMaterial=set.heckle;
                node.transform.localRotation=rot;
                node.transform.localScale=Vector3.one/size;
                node.transform.localPosition=-(rot*(mesh.bounds.center/size));
                set.letters[i]=PrefabUtility.SaveAsPrefabAsset(root,path);
                if(!set.letters[i]) throw new Exception("保存できません。 "+path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(set);
        return set;
    }
}
