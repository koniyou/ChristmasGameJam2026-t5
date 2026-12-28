using UnityEngine;
using MasterRelay;

// カメラの更新は M_LocalRelayManager から1回だけ行う。移動中も相方の走行は継続。
[DefaultExecutionOrder(-230)]
public sealed class M_SupportView : MonoBehaviour
{
    [Header("既存のモデル")]
    public GameObject megaphone, breathingModel;
    public AnimationClip breathingClip;
    public bool showMegaphone = true, showBody = true;
    [Header("一人称メガホン")]
    [Tooltip("カメラから見た吹き口の位置（m）。X は左右、Y は上下、Z は手前から奥")]
    public Vector3 mouthOffset=new Vector3(.005f,-.144f,.12f);
    [Tooltip("正面を基準にした傾き。X 正で下、Y 正で右")]
    public Vector3 megaphoneAngles=new Vector3(1.25f,7f,0);
    [Range(.15f,.55f)] public float megaphoneLength=.34f;
    [Header("発声中のランプ")]
    public Color lampColor=new Color(1,.075f,.028f);
    [Range(0,8)] public float lampIntensity=2.2f;
    [Range(.03f,.5f)] public float lampRange=.18f;
    [Range(0,10)] public float lensEmission=3.5f;
    [Header("キャラクター")]
    public bool matchRunnerHeight=true;
    [Tooltip("Match Runner Height がオフの場合、または脚の長さが取得できない場合の身長")]
    [Range(1,2.5f)] public float modelHeight = 1.75f;
    public float Height { get; private set; }
    [Header("バトンを渡した後")]
    [Tooltip("Oval400 原点からの移動先。X がゴール側、Y が高さ、Z が直線方向")]
    public Vector3 restPoint = new Vector3(6,0,0);
    [Min(.1f)] public float walkSeconds=2;
    [Min(.05f)] public float frameSeconds=.62f;
    [Min(.05f)] public float returnSeconds=.82f;
    [Range(.6f,3)] public float stepsPerSecond=2.5f;
    [Header("深呼吸の構図")]
    [Range(0,360)] public float bodyYaw=90;
    [Range(-60,60)] public float turnToCamera=-25;
    [Range(.2f,.5f)] public float screenX=.30f;
    [Tooltip("走者の中心からカメラまでの距離（m）。0 は従来の自動調整。大きいほど遠く、小さいほど近くなります")]
    [Min(0)] public float breathCameraDistance=0;
    [Tooltip("Breath Camera Distance が 0 の場合の身長の表示割合")]
    [Range(.44f,.78f)] public float screenHeight=.68f;
    [Range(30,65)] public float breathFov=40;
    [Range(-10,15)] public float lookUp=4;
    public Vector3 eyeOffset=new Vector3(0,.04f,.16f);

    private readonly M_Sideline seq=new M_Sideline();
    public bool Playing => seq.Playing;
    public bool Active => seq.Active;
    public bool Walking => seq.State==M_Sideline.Phase.Walk;
    public float GaugeOpacity => Playing ? M_Sideline.Ease(seq.Elapsed/.22f) : 0;
    private M_LocalRelayManager relay;
    private Camera view;
    private Transform track;
    private M_FieldActor actor;
    private GameObject cone;
    private M_MegaphoneView prop;
    private Vector3 departure,travelForward;
    private float normalFov,breathClock,previousEase;
    private Frame first,leaving;
    private Vector3 Mark => track.TransformPoint(restPoint);
    private Quaternion BodyFacing => track.rotation*Quaternion.Euler(0,bodyYaw+turnToCamera,0);
    public Vector3 Eye => Mark+track.up*(Height*.855f)+BodyFacing*eyeOffset;

    private struct Frame
    {
        public Vector3 position;
        public Quaternion rotation;
        public float fov;
        public Frame(Camera c):this(c.transform.position,c.transform.rotation,c.fieldOfView) {}
        public Frame(Vector3 p,Quaternion q,float f){position=p;rotation=q;fov=f;}
        public static Frame Mix(Frame a,Frame b,float t)
        {
            return new Frame(Vector3.Lerp(a.position,b.position,t),Quaternion.Slerp(a.rotation,b.rotation,t),
                Mathf.Lerp(a.fov,b.fov,t));
        }
    }

    private void Start()
    {
        relay=GetComponent<M_LocalRelayManager>();
        view=relay.supportCamera;
        track=relay.runner.Track.transform;
        Height=matchRunnerHeight?M_FieldActor.RunnerHeight(relay.runner.transform,modelHeight):modelHeight;
        normalFov=view.fieldOfView;
        view.transform.position=Eye;
        if(megaphone && showMegaphone)
        {
            cone=Instantiate(megaphone,view.transform,false);
            cone.name="Megaphone";
            prop=cone.AddComponent<M_MegaphoneView>();
            prop.Setup(this,relay.voice,view);
        }
        if(showBody && breathingModel)
        {
            actor=new M_FieldActor(breathingModel,breathingClip,Height,"走り終わった走者");
            actor.Place(Mark,BodyFacing);
            actor.Show(false);
        }
        else Debug.LogWarning("[Master] Show Body と Breathing Model を確認してください。");
    }

    public void Begin(bool afterPass)
    {
        seq.Start(afterPass,walkSeconds,frameSeconds,returnSeconds);
        first=new Frame(afterPass ? relay.runnerCamera : view);
        var runner=relay.runner.transform;
        Vector3 ground=runner.position-track.up*Vector3.Dot(runner.position-track.position,track.up);
        departure=ground-track.right*.32f;
        travelForward=Vector3.ProjectOnPlane(runner.forward,track.up).normalized;
        breathClock=0;
        if(cone) cone.SetActive(false);
        Draw(first.rotation);
    }
    public void Step(float dt)
    {
        seq.Advance(dt);
        if(Playing) breathClock=seq.Elapsed;
        else if(seq.State==M_Sideline.Phase.Return) breathClock+=dt;
    }
    public void Recover()
    {
        leaving=new Frame(view);
        previousEase=0;
        seq.Recover();
    }

    private Vector3 WalkPoint(float t)
    {
        float u=.22f*t+.78f*M_Sideline.Ease(t), v=1-u;
        Vector3 p1=departure+travelForward*3.1f-track.right*2.9f;
        Vector3 p2=Mark+track.right*7+travelForward*.9f;
        return departure*(v*v*v)+p1*(3*v*v*u)+p2*(3*v*u*u)+Mark*(u*u*u);
    }
    private Frame Follow(float t)
    {
        Vector3 feet=WalkPoint(t);
        Quaternion from=Quaternion.LookRotation(travelForward,track.up);
        var heading=Quaternion.Slerp(from,Quaternion.LookRotation(-track.right,track.up),M_Sideline.Ease(t/.43f));
        Vector3 position=feet+track.up*(Height*.88f)-heading*Vector3.forward*3.35f;
        var aim=Quaternion.LookRotation(feet+track.up*(Height*.53f)-position,track.up);
        return Frame.Mix(first,new Frame(position,aim,49),M_Sideline.Ease(t/.24f));
    }
    // 画面左に走者、奥に校舎。左右分割でも人物の中心を同じ割合の位置に保つ。
    private Frame Composition()
    {
        float slope=Mathf.Tan(lookUp*Mathf.Deg2Rad);
        Quaternion look=Quaternion.LookRotation(-track.right+track.up*slope,track.up);
        float half=Mathf.Tan(breathFov*Mathf.Deg2Rad*.5f);
        float distance=Height*.84f/(2*half*screenHeight);
        float aspect=Mathf.Clamp(view.aspect,.4f,3);
        Vector3 center=Mark+track.up*(Height*.425f);
        Vector3 offset=new Vector3((2*screenX-1)*distance*half*aspect,.02f*distance*half,distance);
        // 同じ視線上を前後させ、画角と画面内での走者の中心位置を保つ。
        if(breathCameraDistance>0)
            offset=offset.normalized*Mathf.Max(.4f,breathCameraDistance);
        return new Frame(center-look*offset,look,breathFov);
    }
    private void Animate(Vector3 p,Quaternion q,float walk,float phase,float fatigue,bool visible)
    {
        if(actor==null) return;
        actor.Show(visible);
        if(!visible) return;
        actor.Place(p,q);
        actor.Pose(breathClock,walk,phase,fatigue);
    }
    private void Apply(Frame f)
    {
        view.transform.SetPositionAndRotation(f.position,f.rotation);
        view.fieldOfView=f.fov;
    }
    public void Draw(Quaternion aim)
    {
        if(!view) return;
        if(Walking)
        {
            float t=seq.Elapsed/seq.WalkSeconds;
            float pace=1-M_Sideline.Ease((t-.83f)/.17f);
            Vector3 tangent=WalkPoint(Mathf.Min(1,t+.01f))-WalkPoint(Mathf.Max(0,t-.01f));
            Quaternion q=Quaternion.LookRotation(tangent.sqrMagnitude>.00001f?tangent:-track.right,track.up);
            q=Quaternion.Slerp(Quaternion.LookRotation(travelForward,track.up),q,M_Sideline.Ease(t/.17f));
            q=Quaternion.Slerp(q,BodyFacing,M_Sideline.Ease((t-.82f)/.18f));
            Animate(WalkPoint(t),q,pace,seq.Elapsed*stepsPerSecond*Mathf.PI,0,true);
            Apply(Follow(t));
        }
        else if(Playing)
        {
            float blend=M_Sideline.Ease(seq.Elapsed/seq.FrameSeconds);
            var source=seq.FromTrack?Follow(1):first;
            var f=Frame.Mix(source,Composition(),blend);
            Animate(Mark,BodyFacing,0,0,blend,seq.FromTrack || blend>.23f);
            Apply(f);
        }
        else if(Active)
        {
            float t=M_Sideline.Ease(seq.Elapsed/seq.ReturnSeconds);
            var f=Frame.Mix(leaving,new Frame(Eye,aim,normalFov),t);
            // 肩を回り込んで目線へ。移動する標的への回転も前フレームからつなぐ。
            f.position+=(track.up*.51f+track.forward*.54f)*Mathf.Sin(t*Mathf.PI);
            f.rotation=Quaternion.Slerp(view.transform.rotation,aim,(t-previousEase)/Mathf.Max(.0001f,1-previousEase));
            previousEase=t;
            Animate(Mark,BodyFacing,0,0,1-M_Sideline.Ease(t/.76f),t<.84f);
            Apply(f);
        }
        else
        {
            actor?.Show(false);
            Apply(new Frame(Eye,aim,normalFov));
        }
        DrawCone();
    }

    private void DrawCone()
    {
        if(!cone) return;
        float visible=Active ? (seq.State==M_Sideline.Phase.Return?M_Sideline.Ease((previousEase-.74f)/.26f):0) : 1;
        if(cone.activeSelf!=(visible>0)) cone.SetActive(visible>0);
        if(visible<=0) return;
        if(prop) prop.Position(visible);
    }
    private void OnDestroy()
    {
        actor?.Dispose();
        if(cone) Destroy(cone);
    }
}
