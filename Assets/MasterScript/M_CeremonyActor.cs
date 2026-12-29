using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object=UnityEngine.Object;

// 既存 FBX の import 設定を変えず、隣り合う2区間を重ねてモーションの末尾から先頭へつなぐ。
internal sealed class M_CeremonyActor : IDisposable
{
    private readonly Transform root,hips,left,right;
    private Vector3 mark;
    private readonly float phase,period,blend,height;
    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable a,b;
    public M_CeremonyActor(GameObject prefab,AnimationClip motion,Vector3 position,float yaw,
        float size,Color color,float offset,string label)
    {
        root=Object.Instantiate(prefab).transform;
        root.name=label;
        mark=position;
        phase=offset;
        height=size;
        root.SetPositionAndRotation(mark,Quaternion.Euler(0,yaw,0));
        foreach(var c in root.GetComponentsInChildren<Collider>(true)) c.enabled=false;
        foreach(var script in root.GetComponentsInChildren<MonoBehaviour>(true)) if(script) script.enabled=false;
        foreach(var part in root.GetComponentsInChildren<Renderer>(true))
        {
            if(part is SkinnedMeshRenderer skin) skin.updateWhenOffscreen=true;
            if(part.name.StartsWith("Taski",StringComparison.OrdinalIgnoreCase)) M_Festival.Tint(part,color);
            if(part.name=="Shirt") M_Festival.Tint(part,new Color(1,.99f,.94f));
        }
        Transform top=null;
        foreach(var t in root.GetComponentsInChildren<Transform>(true))
        {
            if(t.name.EndsWith("Hips")) hips=t;
            if(t.name.EndsWith("LeftFoot")) left=t;
            if(t.name.EndsWith("RightFoot")) right=t;
            if(t.name.EndsWith("HeadTop_End")) top=t;
        }
        float raw=top?top.position.y-mark.y:0;
        if(raw<.01f) raw=M_Festival.Box(root).size.y;
        root.localScale*=size/Mathf.Max(.001f,raw);
        if(!motion) { Debug.LogError("[Master] Motion が未設定です。"+label);return; }
        var animator=root.GetComponentInChildren<Animator>(true);
        if(!animator) animator=root.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController=null;
        animator.enabled=true;
        animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion=false;
        graph=PlayableGraph.Create(label);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer=AnimationMixerPlayable.Create(graph,2);
        a=AnimationClipPlayable.Create(graph,motion);
        b=AnimationClipPlayable.Create(graph,motion);
        a.SetDuration(double.PositiveInfinity);b.SetDuration(double.PositiveInfinity);
        graph.Connect(a,0,mixer,0);graph.Connect(b,0,mixer,1);
        AnimationPlayableOutput.Create(graph,"Runner",animator).SetSourcePlayable(mixer);
        blend=motion.isLooping?0:Mathf.Min(.17f,motion.length*.13f);
        period=Mathf.Max(.01f,motion.length-blend);
        graph.Play();
        Step(0);
    }
    public void Run(float t,Vector3 position,Quaternion heading)
    {
        mark=position;
        root.SetPositionAndRotation(mark,heading);
        Step(t);
    }
    public void Step(float t)
    {
        if(!graph.IsValid()) return;
        float time=Mathf.Repeat(t+phase,period);
        float w=blend<=0?1:M_Sideline.Ease(time/blend);
        a.SetTime(time);
        b.SetTime(period+Mathf.Min(time,blend));
        mixer.SetInputWeight(0,w);mixer.SetInputWeight(1,1-w);
        root.position=mark;
        graph.Evaluate(0);
        // 横方向のルート移動だけを吸収。喜んで跳び上がったときの高さは残す。
        Vector3 delta=Vector3.zero;
        if(hips) delta=Vector3.ProjectOnPlane(mark-hips.position,Vector3.up);
        if(left && right)
        {
            float floor=Mathf.Min(left.position.y,right.position.y)-height*.05f;
            delta.y=Mathf.Max(0,mark.y-floor);
        }
        root.position=mark+delta;
    }
    public void Dispose()
    {
        if(graph.IsValid()) graph.Destroy();
        if(root) Object.Destroy(root.gameObject);
    }
}
