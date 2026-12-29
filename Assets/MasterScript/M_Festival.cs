using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// 画面の基準は16×9。手前から走者・表彰台、観客、校舎、トラック背景の順。
internal sealed class M_Festival : System.IDisposable
{
    private readonly M_SceneChanger scene;
    private readonly M_MenuScenery sceneArt;
    private readonly M_TitleTrack track;
    private readonly List<M_CeremonyActor> actors=new List<M_CeremonyActor>();
    private readonly Camera camera;
    private Transform horn;
    private bool hornReady;
    private Quaternion facing;
    private Vector3 hornCenter;
    private const float Tilt=6;
    // カメラ前方の16:9基準面。CanvasScaler の Expand と同じ倍率でメガホンを配置。
    private const float HornDepth=1.4f;
    private static float Unit => 2f*HornDepth*Mathf.Tan(M_TitleTrack.Fov*.5f*Mathf.Deg2Rad)/9;
    public M_Festival(M_SceneChanger owner,Camera main)
    {
        scene=owner;
        camera=main;
        camera.orthographic=true;
        camera.orthographicSize=4.5f;
        camera.transform.rotation=Quaternion.Euler(Tilt,0,0);
        camera.transform.position=-camera.transform.forward*24;
        camera.nearClipPlane=.1f;camera.farClipPlane=120;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.32f,.73f,1f);
        RenderSettings.fog=false;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.77f,.80f,.89f);
        foreach(var light in Object.FindObjectsOfType<Light>())
        {
            if(light.type!=LightType.Directional) continue;
            light.transform.rotation=Quaternion.Euler(39,27,0);
            light.color=new Color(1,.958f,.872f);
            light.intensity=1.06f; light.shadows=LightShadows.None;
        }
        if(scene.IsTitle)
        {
            if(!scene.trackMesh || !scene.artShader || !scene.runner || !scene.run)
            {
                Debug.LogError("[Master] M_Title の校庭・走者が未設定です。更新版シーンを確認してください。");
                return;
            }
            track=new M_TitleTrack(scene,camera);
            Opening();
            return;
        }
        sceneArt=new M_MenuScenery(camera,scene.artShader);
        Campus();
        sceneArt.Shadows();
        Awards();
    }
    // カメラを少し見下ろしにしても画面上の配置を一定にする。
    private static Vector3 At(float x,float y,float depth)
    {
        float r=Tilt*Mathf.Deg2Rad;
        return new Vector3(x,(y-Mathf.Sin(r)*depth)/Mathf.Cos(r),depth);
    }
    internal static Bounds Box(Transform root)
    {
        var all=root.GetComponentsInChildren<Renderer>(true);
        if(all.Length==0) return new Bounds(root.position,Vector3.one);
        var bounds=all[0].bounds;
        for(int i=1;i<all.Length;i++) bounds.Encapsulate(all[i].bounds);
        return bounds;
    }
    internal static void Tint(Renderer renderer,Color color)
    {
        var props=new MaterialPropertyBlock();
        renderer.GetPropertyBlock(props);
        props.SetColor("_Color",color);
        props.SetColor("_BaseColor",color);
        renderer.SetPropertyBlock(props);
    }
    private static Transform Prop(GameObject prefab,Vector3 position,float yaw,float width)
    {
        var root=Object.Instantiate(prefab).transform;
        root.rotation=Quaternion.Euler(0,yaw,0)*root.rotation;
        root.localScale*=width/Mathf.Max(.001f,Box(root).size.x);
        Bounds bounds=Box(root);
        root.position+=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        return root;
    }
    private void Campus()
    {
        const float horizon=-1.26f;
        if(scene.school) Prop(scene.school,At(2.65f,horizon,17),184f,9.4f);
        if(!scene.tree) return;
        var xs=new[]{-7.68f,-6.5f,-4.93f,-3.55f,-1.78f,4.9f,6.7f,7.8f};
        for(int i=0;i<xs.Length;i++)
            Prop(scene.tree,At(xs[i],horizon,12-i*.15f),i*71f,.8f+(i%3)*.12f);
    }
    private void Person(int team,AnimationClip motion,float x,float feet,float z,float yaw,float height,float phase,string name)
    {
        if(scene.runner) actors.Add(new M_CeremonyActor(scene.runner,motion,At(x,feet,z),yaw,
            height,scene.TeamColor(team),phase,name));
    }
    private void Opening()
    {
        if(!scene.megaphone) return;
        horn=Object.Instantiate(scene.megaphone).transform;
        var parts=horn.GetComponentsInChildren<MeshFilter>(true);
        MeshFilter shell=null,light=null;
        foreach(var f in parts)
        {
            if(f.sharedMesh && f.sharedMesh.name=="pCylinder1") shell=f;
            if(f.sharedMesh && f.sharedMesh.name=="pCylinder2") light=f;
        }
        if(!shell || !light){ Debug.LogWarning("[Master] MegaphoneGP の構造が異なります。");return; }
        var bounds=shell.sharedMesh.bounds;
        Vector3 center=shell.transform.TransformPoint(bounds.center);
        Vector3 above=light.transform.TransformPoint(light.sharedMesh.bounds.center)-center;
        Vector3 axis=shell.transform.TransformVector(Vector3.right*bounds.extents.x);
        if(Vector3.Dot(axis,above)<0) axis=-axis;
        // 拡声口を左手前に向け、上の赤いランプを見せる。
        facing=Quaternion.LookRotation(new Vector3(-1,.34f,-.56f),Vector3.up)*
            Quaternion.Inverse(Quaternion.LookRotation(axis,Vector3.ProjectOnPlane(above,axis)))*horn.rotation;
        hornReady=true;
        hornCenter=horn.InverseTransformPoint(center);
        horn.localScale*=Unit*1.16f/Mathf.Max(.001f,axis.magnitude);
        Tint(shell.GetComponent<Renderer>(),new Color(1,.69f,.045f));
        Tint(light.GetComponent<Renderer>(),new Color(1,.08f,.02f));
        Step(0);
    }
    private void Awards()
    {
        // PodiumGP の正面は +Z。各段の天面は下端から 63.32、49.33、35.34 cm。
        const float mid=-.81f, floor=-3.69f, width=7.62f, height=1.95f;
        if(scene.podium)
        {
            var t=Prop(scene.podium,At(mid,floor,0),180,width);
            t.localScale=Vector3.Scale(t.localScale,new Vector3(1,height/Box(t).size.y,1));
            t.position+=Vector3.up*(At(mid,floor,0).y-Box(t).min.y);
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>())
            {
                var filter=r.GetComponent<MeshFilter>();
                string n=filter && filter.sharedMesh?filter.sharedMesh.name:r.name;
                Tint(r,n=="typeMesh1"?new Color(1,.65f,.025f):
                    n=="typeMesh2"?new Color(.06f,.33f,1):n=="typeMesh3"?new Color(.93f,.31f,.084f):
                    new Color(1,.965f,.91f));
            }
        }
        for(int place=1;place<=4;place++)
        {
            int team=scene.TeamAt(place);
            float x=place==4?4.18f:mid+(place==2?-width/3:place==3?width/3:0);
            float y=floor+height*(place==1?1f:place==2?.779f:place==3?.558f:0)*Mathf.Cos(Tilt*Mathf.Deg2Rad);
            for(int p=0;p<2;p++)
            {
                int side=p==0?-1:1;
                float facingY=place==4?-137:place==3?-161:place==2?161:180;
                Person(team,place==1?scene.win:scene.clap,x+side*(place==4?.54f:.595f),y,0,
                    facingY+side*5,place==1?2.78f:2.58f,.32f*place+.25f*p,
                    place+"位 / "+(team==0?scene.teamName:"COM "+team)+" / "+(p+1));
            }
        }
        Shower();
    }
    private void Shower()
    {
        if(!scene.confetti) {Debug.LogError("[Master] EF_kamihubuki が未設定です。");return;}
        var go=Object.Instantiate(scene.confetti,At(0,5.42f,4.2f),Quaternion.identity);
        go.name="EF_kamihubuki / ループ";
        foreach(var system in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            system.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=system.main;
            main.loop=true;main.prewarm=false;main.playOnAwake=true;
            main.duration=7;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            main.startLifetime=new ParticleSystem.MinMaxCurve(4.7f,6.4f);
            main.maxParticles=Mathf.Max(main.maxParticles,scene.confettiRate*7);
            main.startSpeed=0;
            main.gravityModifier=0;
            main.startSize=new ParticleSystem.MinMaxCurve(.053f,.125f);
            var shape=system.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Box;
            shape.rotation=Vector3.zero;shape.scale=new Vector3(18,.48f,1.4f);
            var emission=system.emission;emission.enabled=true;emission.rateOverTime=scene.confettiRate;
            var velocity=system.velocityOverLifetime;velocity.enabled=true;
            velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=new ParticleSystem.MinMaxCurve(-.56f,.56f);
            velocity.y=new ParticleSystem.MinMaxCurve(-2.7f,-1.78f);
            velocity.z=new ParticleSystem.MinMaxCurve(-.16f,.16f);
            var noise=system.noise;noise.enabled=true;noise.strength=.34f;noise.frequency=.72f;
            var limit=system.limitVelocityOverLifetime;limit.enabled=false;
            // 開幕フレームから紙吹雪を入れる。一度だけ先送りし、以後は同じ個体を再生。
            system.Simulate(4.7f,false,true,true);
            system.Play(false);
        }
    }
    public void Step(float t)
    {
        track?.Step(t);
        foreach(var actor in actors) actor.Step(t);
        if(!horn || !hornReady) return;
        float pulse=Mathf.Repeat(t*.29f+.31f,.52f);
        float bounce=.14f*Mathf.Max(0,1-pulse*12);
        var view=camera.transform;
        horn.rotation=view.rotation*Quaternion.Euler(0,0,-bounce*37)*facing;
        horn.position=view.TransformPoint(new Vector3((6.38f+bounce)*Unit,-3.03f*Unit,HornDepth))
            -horn.TransformVector(hornCenter);
    }
    public void Dispose()
    {
        foreach(var actor in actors) actor.Dispose();
        track?.Dispose();
        sceneArt?.Dispose();
    }
}
