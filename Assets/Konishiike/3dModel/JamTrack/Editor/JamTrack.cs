using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System.IO;
using System.Collections.Generic;

namespace JamTrackKit {
public static class JamTrack {
    static string TrackFolder(){
        string script=AssetDatabase.GUIDToAssetPath("80d40a27d747b9c838d1497d65f02528");
        if(string.IsNullOrEmpty(script)){
            foreach(string candidate in AssetDatabase.FindAssets("JamTrack t:MonoScript")){
                string path=AssetDatabase.GUIDToAssetPath(candidate);
                if(path.EndsWith("/Editor/JamTrack.cs")){script=path;break;}
            }
        }
        return string.IsNullOrEmpty(script) ? null : Path.GetDirectoryName(Path.GetDirectoryName(script)).Replace('\\','/');
    }
    static readonly string[] Colors={"b54335","c64c39","fff9e9","498e5d","519964","253b43","f8b737"};
    static readonly string[] Names={"Brick","Clay","Ivory","Grass","Mown","Curb","Gold"};
    [MenuItem("Tools/Jam Track/400m/Oval")] static void A()=>Place("Oval400");
    [MenuItem("Tools/Jam Track/400m/Curve")] static void B()=>Place("Curve400");
    [MenuItem("Tools/Jam Track/400m/Straight")] static void C()=>Place("Straight400");
    [MenuItem("Tools/Jam Track/2m/Oval")] static void D()=>Place("Oval2m");
    [MenuItem("Tools/Jam Track/2m/Curve")] static void E()=>Place("Curve2m");
    [MenuItem("Tools/Jam Track/2m/Straight")] static void F()=>Place("Straight2m");
    [MenuItem("Tools/Jam Track/4m/Oval")] static void G()=>Place("Oval4m");
    [MenuItem("Tools/Jam Track/4m/Curve")] static void H()=>Place("Curve4m");
    [MenuItem("Tools/Jam Track/4m/Straight")] static void I()=>Place("Straight4m");
    static Material Paint(int c,string Dir){
        var rp=GraphicsSettings.currentRenderPipeline;
        string shader=!rp?"Standard":rp.GetType().Name.Contains("HDRender")?"HDRP/Lit":"Universal Render Pipeline/Lit";
        var sh=Shader.Find(shader);
        if(!sh) throw new System.Exception("Shader unavailable: "+shader);
        var path=Dir+Names[c]+"_"+sh.name.Replace('/','_')+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m)return m;
        m=new Material(sh);
        ColorUtility.TryParseHtmlString("#"+Colors[c],out var color);
        foreach(var prop in new[]{"_Color","_BaseColor"})if(m.HasProperty(prop))m.SetColor(prop,color);
        foreach(var prop in new[]{"_Glossiness","_Smoothness"})if(m.HasProperty(prop))m.SetFloat(prop,.15f);
        AssetDatabase.CreateAsset(m,path);
        return m;
    }
    static Mesh Save(string Dir,string id,List<Vector3> v,List<int[]> tris){
        string path=Dir+id+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh)return mesh;
        mesh=new Mesh{name=id};
        mesh.SetVertices(v);
        mesh.SetUVs(0,v.ConvertAll(p=>new Vector2(p.x,p.z)));
        mesh.subMeshCount=tris.Count;
        for(int s=0;s<tris.Count;s++)mesh.SetTriangles(tris[s],s);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
    static void Place(string id){
        string root=TrackFolder();
        if(string.IsNullOrEmpty(root)){
            Debug.LogError("JamTrack.cs が見つかりません。Editor フォルダを確認してください。");
            return;
        }
        string source=root+"/"+id+".bytes";
        if(!File.Exists(source)){
            Debug.LogError("JamTrack のデータが見つかりません: "+source);
            return;
        }
        string dir=root+"/Generated";
        if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder(root,"Generated");
        if(!AssetDatabase.IsValidFolder(dir)){
            Debug.LogError("生成先を作成できません: "+dir);
            return;
        }
        dir+="/";
        var mats=new List<Material>();var verts=new List<Vector3>();
        var groups=new List<int[]>();var floor=new List<int>();
        using(var br=new BinaryReader(File.OpenRead(source))){
            int count=br.ReadInt32();
            for(int k=0;k<count;k++){
                int c=br.ReadInt32(),n=br.ReadInt32();
                mats.Add(Paint(c,dir));var tri=new List<int>();
                for(int q=0;q<n;q++){
                    int i=verts.Count;
                    for(int j=0;j<4;j++)verts.Add(new Vector3(br.ReadSingle(),br.ReadSingle(),br.ReadSingle()));
                    tri.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                }
                groups.Add(tri.ToArray());
                if(c!=2 && c!=6)floor.AddRange(tri);
            }
        }
        var surface=Save(dir,id,verts,groups);
        var collision=Save(dir,id+"_Ground",verts,new List<int[]>{floor.ToArray()});
        AssetDatabase.SaveAssets();
        var go=new GameObject(id);
        go.AddComponent<MeshFilter>().sharedMesh=surface;
        go.AddComponent<MeshRenderer>().sharedMaterials=mats.ToArray();
        go.AddComponent<MeshCollider>().sharedMesh=collision;
        Undo.RegisterCreatedObjectUndo(go,"Add "+id);
        Selection.activeGameObject=go;
        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.FrameSelected();
    }
}
}
