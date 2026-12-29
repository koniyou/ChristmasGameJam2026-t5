using UnityEngine;
using System.Collections.Generic;
using Object = UnityEngine.Object;

// M_Game の Oval400 の実寸。レーンの中心線と同じ円弧をたどるタイトル専用のカメラ。
internal sealed class M_TitleTrack : System.IDisposable
{
    const float Half=42.194695f, Inner=36.5f, Lane=1.22f, Radius=Inner+Lane*.5f;
    const float Bend=Mathf.PI*Radius, Side=Half*2+Bend;
    public const float Fov=32f;
    private readonly Camera cam;
    private readonly M_SceneChanger scene;
    private readonly M_CeremonyActor[] pack=new M_CeremonyActor[4];
    private readonly Transform[] shadows=new Transform[4];
    private readonly float[] lead={0,-2.36f,.32f,-1.48f};
    private readonly List<Mesh> meshes=new List<Mesh>();
    private readonly Material paint;
    private readonly Transform scenery;

    public M_TitleTrack(M_SceneChanger owner,Camera camera)
    {
        scene=owner; cam=camera;
        cam.orthographic=false;
        cam.fieldOfView=Fov;
        cam.nearClipPlane=.075f;
        cam.farClipPlane=340;
        cam.clearFlags=CameraClearFlags.Skybox;
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=new Color(.74f,.87f,.98f);
        RenderSettings.fogStartDistance=18f;
        RenderSettings.fogEndDistance=124;
        scenery=new GameObject("Title / School grounds").transform;
        paint=new Material(scene.artShader);
        var track=MeshObject("Oval400",scene.trackMesh,scene.trackMaterials);
        track.localPosition=Vector3.zero;
        var lawn=GameObject.CreatePrimitive(PrimitiveType.Plane);
        lawn.name="Outer lawn";
        lawn.transform.SetParent(scenery,false);
        lawn.transform.localScale=new Vector3(48,1,48);
        lawn.transform.localPosition=Vector3.down*.035f;
        lawn.GetComponent<Collider>().enabled=false;
        lawn.GetComponent<MeshRenderer>().sharedMaterial=scene.lawn;
        // 最初は校舎正面。直線と両コーナーの奥に校庭の建物を並べる。
        Building(scene.school,new Vector3(69,0,13),-90,63);
        Building(scene.school,new Vector3(-69,0,-13),90,63);
        Building(scene.gym,new Vector3(1,0,-108),0,36);
        Building(scene.gym,new Vector3(-1,0,108),180,36);
        for(int i=0;i<54;i++)
        {
            Vector3 foot=Sample(i*2*Side/54,16+i%3,out _);
            Building(scene.tree,foot,137*i,3.4f+.48f*(i%4));
        }
        Flags();
        var shade=Shadow();
        for(int i=0;i<pack.Length;i++)
        {
            shadows[i]=MeshObject("Contact shadow",shade, new[]{paint});
            pack[i]=new M_CeremonyActor(scene.runner,scene.run,Vector3.zero,0,1.78f,
                scene.TeamColor(i),.117f*i,"Title / Lane "+(i+1));
        }
        Step(0);
    }

    private Transform MeshObject(string label,Mesh mesh,Material[] materials)
    {
        var obj=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
        obj.transform.SetParent(scenery,false);
        obj.GetComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterials=materials;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return obj.transform;
    }
    private void Building(GameObject model,Vector3 position,float yaw,float span)
    {
        if(!model) return;
        var t=Object.Instantiate(model,scenery).transform;
        t.rotation=Quaternion.Euler(0,yaw,0)*t.rotation;
        Bounds box=M_Festival.Box(t);
        t.localScale*=span/Mathf.Max(.001f,box.size.x,box.size.z);
        box=M_Festival.Box(t);
        t.position+=position-new Vector3(box.center.x,box.min.y,box.center.z);
        if(model==scene.tree && scene.foliage)
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=scene.foliage;
    }

    // 周回する全選手・カメラの基準距離を共有。外側はコーナーで半径だけを増やす。
    internal static Vector3 Sample(float meters,float offset,out Vector3 heading)
    {
        float d=Mathf.Repeat(meters,Side*2);
        float sign=d<Side?1:-1;
        if(sign<0) d-=Side;
        float r=Radius+offset;
        if(d<Half*2)
        {
            heading=Vector3.back*sign;
            return new Vector3(r,0,Half-d)*sign;
        }
        float a=(d-Half*2)/Radius;
        float x=Mathf.Cos(a),z=Mathf.Sin(a);
        heading=new Vector3(-z,0,-x)*sign;
        return new Vector3(r*x,0,-Half-r*z)*sign;
    }
    public void Step(float t)
    {
        float meters=Half-5f+t*scene.titleSpeed;
        Vector3 leadPos=Sample(meters,0,out var forward);
        Vector3 outward=Vector3.Cross(forward,Vector3.up);
        // 選手を左側に寄せて右側のロゴ、START と重ならないようにする。
        Vector3 eye=leadPos-outward*4.8f+forward*(3.75f+.14f*Mathf.Sin(t*.44f))+Vector3.up*1.02f;
        Vector3 look=leadPos+Vector3.up*1.14f-eye;
        cam.transform.SetPositionAndRotation(eye,Quaternion.AngleAxis(13,Vector3.up)*Quaternion.LookRotation(look));
        for(int i=0;i<pack.Length;i++)
        {
            float offset=lead[i]+(i==0?0:.13f*Mathf.Sin(t*.86f+2.4f*i));
            var pos=Sample(meters+offset,i*Lane,out var dir);
            var facing=Quaternion.LookRotation(dir);
            pack[i].Run(t*scene.titleSpeed/6.4f,pos+Vector3.up*.01f,facing);
            shadows[i].SetPositionAndRotation(pos+Vector3.up*.014f,facing);
        }
    }

    private Mesh Shadow()
    {
        const int steps=20;
        var mesh=new Mesh{name="Footprint"};
        var points=new Vector3[steps+1];
        var colors=new Color32[points.Length];
        var ix=new int[steps*3];
        for(int i=0;i<=steps;i++)
        {
            float a=i*2*Mathf.PI/steps;
            points[i]=i==0?Vector3.zero:new Vector3(.27f*Mathf.Cos(a),0,.47f*Mathf.Sin(a));
            colors[i]=new Color32(138,55,47,255);
            if(i<steps) {ix[i*3+1]=i+1;ix[i*3+2]=(i+1)%steps+1;}
        }
        mesh.vertices=points;mesh.colors32=colors;mesh.triangles=ix;
        meshes.Add(mesh);
        return mesh;
    }

    // 校庭を囲む万国旗は一本のメッシュにまとめる。
    private void Flags()
    {
        var points=new List<Vector3>();
        var colors=new List<Color32>();
        var ix=new List<int>();
        Color32[] flags={new Color32(246,60,59,255),new Color32(255,253,227,255),
            new Color32(0,161,210,255),new Color32(255,194,12,255),new Color32(33,185,115,255)};
        Color32 cord=new Color32(71,86,107,255);
        void Add(Vector3 p,Color32 tint){points.Add(p);colors.Add(tint);}
        void Strip(Vector3 a,Vector3 b,Vector3 up)
        {
            int n=points.Count;
            Add(a,cord);Add(a+up,cord);Add(b,cord);Add(b+up,cord);
            ix.Add(n);ix.Add(n+1);ix.Add(n+2);ix.Add(n+1);ix.Add(n+2);ix.Add(n+3);
        }
        const int segments=36, count=segments*14;
        Vector3 Point(int i)
        {
            float x=(i%14)/14f;
            return Sample(2*Side*i/count,12,out _)+Vector3.up*(4.55f-3.1f*x*(1-x));
        }
        for(int j=0;j<count;j++)
        {
            var a=Point(j); var b=Point(j+1);
            Strip(a,b,Vector3.up*.028f);
            if(j%14==0) Strip(a,new Vector3(a.x,0,a.z),(b-a).normalized*.083f);
            int n=points.Count;
            var c=flags[j%flags.Length];
            Add(Vector3.Lerp(a,b,.1f),c);Add(Vector3.Lerp(a,b,.9f),c);
            Add((a+b)*.5f-Vector3.up*.61f,c);
            ix.Add(n);ix.Add(n+1);ix.Add(n+2);
        }
        Mesh m=new Mesh{name="Sports day flags"};
        m.SetVertices(points);m.SetColors(colors);m.SetTriangles(ix,0);
        meshes.Add(m);MeshObject("Pennants",m,new[]{paint});
    }
    public void Dispose()
    {
        foreach(var actor in pack) actor?.Dispose();
        foreach(var m in meshes) Object.Destroy(m);
        if(paint) Object.Destroy(paint);
        if(scenery) Object.Destroy(scenery.gameObject);
    }
}
