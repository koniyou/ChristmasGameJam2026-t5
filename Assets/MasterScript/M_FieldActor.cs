using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object=UnityEngine.Object;

// Master Race の既存モデルを複製。トラックの走者の操作や Animator を付け替えない。
public sealed class M_FieldActor : IDisposable
{
    private readonly Transform pivot, model, head, hips, spine;
    private readonly Transform[] bones;
    private readonly Vector3[] restPos, posePos;
    private readonly Vector3 lip;
    private readonly Quaternion[] restRot, poseRot;
    private readonly Limb[] arms=new Limb[2], legs=new Limb[2];
    private readonly Renderer[] renderers;
    private readonly float height, clipLength;
    private readonly AnimationClipPlayable clip;
    private PlayableGraph graph;
    private readonly bool rigged;
    private bool visible=true;
    // RunnerGP の左右の脚は同寸。アニメ中も変化しない大腿と下腿の合計から同じ身長を求める。
    public static float RunnerHeight(Transform runner,float fallback)
    {
        Transform thigh=null,knee=null,ankle=null;
        foreach(var t in runner.GetComponentsInChildren<Transform>(true))
        {
            if(t.name.EndsWith("LeftUpLeg",StringComparison.Ordinal)) thigh=t;
            if(t.name.EndsWith("LeftLeg",StringComparison.Ordinal)) knee=t;
            if(t.name.EndsWith("LeftFoot",StringComparison.Ordinal)) ankle=t;
        }
        if(!thigh || !knee || !ankle) return fallback;
        float length=Vector3.Distance(thigh.position,knee.position)+Vector3.Distance(knee.position,ankle.position);
        float estimate=length*(18.99f/7.642f);
        return estimate>=1f && estimate<=2.5f ? estimate : fallback;
    }
    public Transform Root => pivot;
    // RunnerGP の口メッシュ Mouse の中心を、頭ボーンに対する位置として保持。
    public Vector3 Mouth => head ? head.TransformPoint(lip) : pivot.TransformPoint(lip);

    private sealed class Limb
    {
        public Transform upper,lower,tip;
        public bool Valid => upper && lower && tip;

        // 二関節の長さを保つ。膝を前に、肘を外側に曲げる。
        public void Reach(Vector3 goal,Vector3 bend)
        {
            if(!Valid) return;
            Vector3 start=upper.position;
            float a=Vector3.Distance(start,lower.position), b=Vector3.Distance(lower.position,tip.position);
            if(a<.0001f || b<.0001f || (goal-start).sqrMagnitude<.000001f) return;
            float d=Mathf.Clamp((goal-start).magnitude,Mathf.Abs(a-b)+.00001f,a+b-.00001f);
            Vector3 axis=(goal-start).normalized;
            float along=(a*a-b*b+d*d)/(2*d);
            Vector3 mid=axis*along+Vector3.ProjectOnPlane(bend,axis).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(lower.position-start,mid)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(tip.position-lower.position,start+axis*d-lower.position)*lower.rotation;
        }
    }

    public M_FieldActor(GameObject source,AnimationClip breathing,float h,string name,Color? team=null)
    {
        height=h;
        pivot=new GameObject(name).transform;
        model=Object.Instantiate(source,pivot,false).transform;
        model.localPosition=Vector3.zero;
        renderers=model.GetComponentsInChildren<Renderer>(true);
        foreach(var col in model.GetComponentsInChildren<Collider>(true)) col.enabled=false;
        foreach(var script in model.GetComponentsInChildren<MonoBehaviour>(true)) if(script) script.enabled=false;
        foreach(var r in renderers)
        {
            if(r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen=true;
            if(!team.HasValue || !(r.name.StartsWith("Taski",StringComparison.OrdinalIgnoreCase) ||
                r.name.Equals("Shirt",StringComparison.OrdinalIgnoreCase))) continue;
            var block=new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_Color",team.Value);
            block.SetColor("_BaseColor",team.Value);
            r.SetPropertyBlock(block);
        }
        var animator=model.GetComponentInChildren<Animator>(true);
        if(!animator && breathing) animator=model.gameObject.AddComponent<Animator>();
        if(animator)
        {
            animator.runtimeAnimatorController=null;
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            animator.enabled=breathing!=null;
        }
        bones=model.GetComponentsInChildren<Transform>(true);
        Transform Bone(string suffix)
        {
            foreach(var t in bones)
                if(t.name.Equals(suffix,StringComparison.OrdinalIgnoreCase) ||
                    t.name.EndsWith(":"+suffix,StringComparison.OrdinalIgnoreCase) ||
                    t.name.EndsWith("_"+suffix,StringComparison.Ordinal)) return t;
            return null;
        }
        hips=Bone("Hips"); head=Bone("Head"); spine=Bone("Spine");
        var top=Bone("HeadTop_End");
        for(int i=0;i<2;i++)
        {
            var side=i==0?"Left":"Right";
            legs[i]=new Limb{upper=Bone(side+"UpLeg"),lower=Bone(side+"Leg"),tip=Bone(side+"Foot")};
            arms[i]=new Limb{upper=Bone(side+"Arm"),lower=Bone(side+"ForeArm"),tip=Bone(side+"Hand")};
        }
        rigged=hips && head && legs[0].Valid && legs[1].Valid;
        float size=top?top.position.y-pivot.position.y:0;
        if(size<.001f && head) size=(head.position.y-pivot.position.y)/.76f;
        if(size<.001f && renderers.Length>0)
        {
            Bounds b=renderers[0].bounds;
            foreach(var r in renderers) b.Encapsulate(r.bounds);
            size=b.size.y;
        }
        if(size>.0001f) model.localScale*=height/size;
        Vector3 mouth=new Vector3(0,.778f,.119f)*height;
        lip=head ? head.InverseTransformPoint(pivot.TransformPoint(mouth)) : mouth;
        restPos=new Vector3[bones.Length]; restRot=new Quaternion[bones.Length];
        posePos=new Vector3[bones.Length]; poseRot=new Quaternion[bones.Length];
        Save(restPos,restRot);
        if(breathing && animator)
        {
            graph=PlayableGraph.Create(name+" / Breath");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            clip=AnimationClipPlayable.Create(graph,breathing);
            clip.SetDuration(double.PositiveInfinity);
            clipLength=Mathf.Max(.01f,breathing.length);
            var output=AnimationPlayableOutput.Create(graph,"Runner",animator);
            output.SetSourcePlayable(clip);
            graph.Play();
        }
    }
    private void Save(Vector3[] pos,Quaternion[] rot)
    {
        for(int i=0;i<bones.Length;i++) { pos[i]=bones[i].localPosition;rot[i]=bones[i].localRotation; }
    }
    private void Restore()
    {
        for(int i=0;i<bones.Length;i++) bones[i].SetLocalPositionAndRotation(restPos[i],restRot[i]);
    }
    public void Show(bool show)
    {
        if(visible==show) return;
        visible=show;
        foreach(var r in renderers) r.enabled=show;
    }
    public void Place(Vector3 position,Quaternion rotation) => pivot.SetPositionAndRotation(position,rotation);

    // 位相は右足と左足を半歩ずらし、足首を接地中は後ろへ、遊脚中は上・前へ動かす。
    public void Pose(float clock,float walk,float stridePhase,float fatigue,float call=0)
    {
        Restore();
        if(!graph.IsValid()) fatigue=0;
        if(rigged && fatigue<1)
        {
            float bob=.006f*Mathf.Sin(clock*3.2f) + walk*(.018f*Mathf.Abs(Mathf.Sin(stridePhase))-.025f);
            hips.position+=pivot.up*(height*bob);
            if(spine) spine.rotation=Quaternion.AngleAxis(walk*9+call*5,pivot.right)*spine.rotation;
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                float phase=stridePhase+i*Mathf.PI;
                float swing=Mathf.Sin(phase)*walk;
                float lift=Mathf.Max(0,Mathf.Cos(phase))*walk;
                var leg=legs[i];
                Quaternion ankle=leg.tip.rotation;
                Vector3 foot=pivot.TransformPoint(new Vector3(.065f*sign,.058f+.069f*lift,.15f*swing)*height);
                leg.Reach(foot,pivot.forward);
                leg.tip.rotation=Quaternion.AngleAxis(lift*16,pivot.right)*ankle;
                var arm=arms[i];
                Vector3 hand=pivot.TransformPoint(new Vector3(.132f*sign,.416f,.048f-.15f*swing)*height);
                Vector3 raised=Mouth+pivot.right*(height*.075f*sign)-pivot.up*(height*.025f);
                arm.Reach(Vector3.Lerp(hand,raised,call),pivot.right*sign-pivot.up*.45f-pivot.forward*.7f);
            }
        }
        if(fatigue>0 && graph.IsValid())
        {
            if(fatigue<1) Save(posePos,poseRot);
            clip.SetTime(Mathf.Repeat(clock,clipLength));
            graph.Evaluate(0);
            if(fatigue<1)
                for(int i=0;i<bones.Length;i++)
                    bones[i].SetLocalPositionAndRotation(Vector3.Lerp(posePos[i],bones[i].localPosition,fatigue),
                        Quaternion.Slerp(poseRot[i],bones[i].localRotation,fatigue));
        }
        if(rigged)
        {
            // 接地している足を地面の高さに補正する。
            float low=Mathf.Min(legs[0].tip.position.y,legs[1].tip.position.y);
            model.position+=Vector3.up*(pivot.position.y+.053f*height-low);
        }
    }
    public Vector3 ReceivingHand => arms[0].tip ? arms[0].tip.position : pivot.TransformPoint(new Vector3(-.24f,.48f,-.2f)*height);

    public void LookBack(float clock, float speed, float stride, float reach)
    {
        Pose(clock,Mathf.Clamp01(speed/6f),stride,0);
        // 腰と足は進行方向。上体から左肩越しに振り向いて、左手を後方に出す。
        if (spine) spine.rotation=Quaternion.AngleAxis(-48f,pivot.up)*spine.rotation;
        if (head) head.rotation=Quaternion.AngleAxis(-65f,pivot.up)*head.rotation;
        if (!arms[0].Valid) return;
        var hand=pivot.TransformPoint(new Vector3(-.11f,.46f,-.29f)*height);
        arms[0].Reach(Vector3.Lerp(arms[0].tip.position,hand,reach),-pivot.right-pivot.up);
    }

    public void Dispose()
    {
        if(graph.IsValid()) graph.Destroy();
        if(pivot) Object.Destroy(pivot.gameObject);
    }
}
