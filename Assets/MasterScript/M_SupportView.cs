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
    public Vector3 mouthOffset=new Vector3(0f,-.147f,.35f);
    [Tooltip("正面を基準にした傾き。X 正で下、Y 正で右")]
    public Vector3 megaphoneAngles=new Vector3(17f,0f,0f);
    [Range(.15f,.55f)] public float megaphoneLength=.16f;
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
    [Header("バトンを受け取る側")]
    [Range(.15f,1.8f)] public float receiveBlendSeconds=.85f;
    [Range(2.5f,6f)] public float receiveCameraDistance=3.8f;
    [Range(.2f,1.2f)] public float turnForwardSeconds=.52f;
    private Frame receiveFrom;
    private Vector3 orbitOffset, orbitFocus;
    private float receiveTime, orbitStart=-10f, orbitFov, baseRunnerFov;
    private bool receivingView;
    public Vector3 ReceiverHand => actor != null ? actor.ReceivingHand : relay.runner.transform.position+Vector3.up*.4f;
    public Vector3 ReceiverMouth => actor != null ? actor.Mouth : view.transform.position;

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
    private Vector3 EyeHeight => track.up*(Height*.855f)+BodyFacing*eyeOffset;
    private bool InTransit => relay.Race && relay.Race.Relocating;
    private bool hideOwnBody;
    private Vector3 ReadyPoint => relay.runner.GroundAhead(relay.Race.ReceiverGap,relay.Race.exchangeLane);
    // 距離に合わせて移動し、相方の加減速や一時停止があっても直線の入口で合流する。
    private Vector3 TravelPoint => Vector3.Lerp(Mark,ReadyPoint,M_Sideline.Ease(relay.Race.Travel));
    public Vector3 Eye => (InTransit ? TravelPoint : Mark)+EyeHeight;
    public void EndBreath() { seq.EndForExchange(); }

    // 内野から移動する姿は走者に見せ、本人のカメラが頭の中にある間だけ非表示にする。
    private void OnEnable() { Camera.onPreCull+=BeforeView; Camera.onPostRender+=AfterView; }
    private void OnDisable() { Camera.onPreCull-=BeforeView; Camera.onPostRender-=AfterView; }
    private void BeforeView(Camera c) { if (hideOwnBody && c==view) actor?.Show(false); }
    private void AfterView(Camera c) { if (hideOwnBody && c==view) actor?.Show(true); }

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
        if (receivingView && afterPass)
        {
            // 交代直前の後方カメラを新しい走者のローカル座標に保存。
            Transform body=relay.runner.transform;
            orbitOffset=body.InverseTransformPoint(view.transform.position);
            orbitFocus=body.InverseTransformPoint(view.transform.position+view.transform.forward*receiveCameraDistance);
            orbitStart=Time.time;
            orbitFov=view.fieldOfView;
            baseRunnerFov=relay.runnerCamera.fieldOfView;
        }
        receivingView=false;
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
    public void BeginReceive()
    {
        receiveFrom=new Frame(view);
        receiveTime=Time.time;
        receivingView=true;
        seq.EndForExchange();
        if (cone) cone.SetActive(false);
    }

    public void DrawReceive()
    {
        var race=relay.Race;
        var run=race.Approach;
        float gap=race.ReceiverGap;
        Vector3 foot=relay.runner.GroundAhead(gap,race.exchangeLane);
        Vector3 up=track.up;
        Vector3 forward=(relay.runner.GroundAhead(gap+1f,race.exchangeLane)-foot).normalized;
        var incoming=relay.runner.transform.position+up*relay.targetHeight;
        float near=1f-Mathf.InverseLerp(1f,6f,gap);
        if (actor!=null)
        {
            actor.Show(true);
            actor.Place(foot,Quaternion.LookRotation(forward,up));
            actor.LookBack(Time.time,run.Speed,run.Stride*2f*Mathf.PI,near);
        }
        // 前方から味方の方を見る。近づいたときは横へ回り込んで二人が重ならないようにする。
        Vector3 back=Vector3.ProjectOnPlane(incoming-foot,up).normalized;
        if (back.sqrMagnitude<.001f) back=-forward;
        float side=Mathf.Clamp(view.aspect,.6f,1.25f);
        Vector3 offset=Vector3.Cross(up,back)*(side*(.9f+near*1.35f));
        Vector3 position=foot-back*(receiveCameraDistance-near*.75f)+offset+up*(Height*.94f+.55f*near);
        Vector3 center=Vector3.Lerp(incoming,foot+up*(.54f*Height),near*.42f);
        var goal=new Frame(position,Quaternion.LookRotation(center-position,up),52);
        float t=M_Sideline.Ease((Time.time-receiveTime)/Mathf.Max(.1f,receiveBlendSeconds));
        Frame f=Frame.Mix(receiveFrom,goal,t);
        f.position+=up*(1.1f*Mathf.Sin(t*Mathf.PI));
        hideOwnBody=(f.position-(foot+EyeHeight)).sqrMagnitude<.55f*.55f;
        Apply(f);
    }

    // 通常の追従カメラの LateUpdate が終わってから、視点を走者の背後へ回す。
    public void FollowNewRunner()
    {
        if (orbitStart<0) return;
        Camera cam=relay.runnerCamera;
        float t=M_Sideline.Ease((Time.time-orbitStart)/Mathf.Max(.1f,turnForwardSeconds));
        if (t>=1f) { cam.fieldOfView=baseRunnerFov; orbitStart=-10f; return; }
        var body=relay.runner.transform;
        Vector3 end=body.InverseTransformPoint(cam.transform.position);
        Vector3 endFocus=body.InverseTransformPoint(cam.transform.position+cam.transform.forward*3.3f);
        // 水平方向の角度と半径を別々に補間し、向きが正反対でも走者を突き抜けないようにする。
        float from=Mathf.Atan2(orbitOffset.x,orbitOffset.z)*Mathf.Rad2Deg;
        float to=Mathf.Atan2(end.x,end.z)*Mathf.Rad2Deg;
        float angle=Mathf.LerpAngle(from,to,t)*Mathf.Deg2Rad;
        float radius=Mathf.Lerp(Vector3.ProjectOnPlane(orbitOffset,Vector3.up).magnitude,
            Vector3.ProjectOnPlane(end,Vector3.up).magnitude,t);
        Vector3 p=new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);
        p.y=Mathf.Lerp(orbitOffset.y,end.y,t)+Mathf.Sin(Mathf.PI*t)*.52f;
        Vector3 point=body.TransformPoint(p);
        Vector3 focus=body.TransformPoint(Vector3.Lerp(orbitFocus,endFocus,t));
        cam.transform.SetPositionAndRotation(point,Quaternion.LookRotation(focus-point,body.up));
        cam.fieldOfView=Mathf.Lerp(orbitFov,baseRunnerFov,t);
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
        hideOwnBody=false;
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
        else if(InTransit)
        {
            Vector3 foot=TravelPoint;
            Vector3 path=ReadyPoint-Mark;
            float progress=relay.Race.Travel;
            if(path.sqrMagnitude>.001f)
            {
                Vector3 forward=relay.runner.GroundAhead(relay.Race.ReceiverGap+1,relay.Race.exchangeLane)-ReadyPoint;
                var turn=Quaternion.Slerp(Quaternion.LookRotation(path,track.up),Quaternion.LookRotation(forward,track.up),
                    M_Sideline.Ease((progress-.8f)/.2f));
                float walk=Mathf.Clamp01(progress*(1-progress)*9f);
                Animate(foot,turn,walk,(foot-Mark).magnitude*1.57f,0,true);
                hideOwnBody=true;
            }
            Apply(new Frame(foot+EyeHeight,aim,normalFov));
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
