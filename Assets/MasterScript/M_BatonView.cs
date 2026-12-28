using UnityEngine;
using Object=UnityEngine.Object;

// 走者の見た目だけを複製。入力、レース管理やカメラは追加しない。
public sealed class M_BatonView
{
    private readonly M_TrackRunner runner;
    private readonly Transform hand,receiverHand;
    private Vector3 passPoint;
    private readonly Transform baton,waiting;
    private readonly Animator animator;
    private float showUntil=-1;
    private static Transform FindHand(Transform root,string suffix)
    {
        foreach(var bone in root.GetComponentsInChildren<Transform>(true))
            if(bone.name.EndsWith(suffix,System.StringComparison.OrdinalIgnoreCase)) return bone;
        return null;
    }
    public M_BatonView(M_TrackRunner owner)
    {
        runner=owner;
        animator=owner.GetComponentInChildren<Animator>(true);
        if(animator && animator.transform!=owner.transform && !animator.GetComponentInChildren<Camera>(true))
        {
            hand=FindHand(animator.transform,"RightHand");
            waiting=new GameObject("Next runner").transform;
            waiting.gameObject.SetActive(false);
            var model=Object.Instantiate(animator.gameObject,waiting,false);
            foreach(var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                if(script) script.enabled=false;
            foreach(var col in model.GetComponentsInChildren<Collider>(true)) col.enabled=false;
            var idle=model.GetComponent<Animator>();
            idle.applyRootMotion=false;
            idle.speed=0;
            model.SetActive(true);
            receiverHand=FindHand(model.transform,"LeftHand");
        }
        var prop=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        prop.name="Baton";
        prop.GetComponent<Collider>().enabled=false;
        Object.Destroy(prop.GetComponent<Collider>());
        var tint=new MaterialPropertyBlock();
        tint.SetColor("_Color",new Color(1,.68f,.04f));
        tint.SetColor("_BaseColor",new Color(1,.68f,.04f));
        prop.GetComponent<Renderer>().SetPropertyBlock(tint);
        baton=prop.transform;
        baton.localScale=new Vector3(.065f,.21f,.065f);
        Draw(false,0,1);
    }
    public void Pass()
    {
        passPoint=receiverHand?receiverHand.position:baton.position;
        if(waiting) waiting.gameObject.SetActive(false);
        showUntil=Time.time+.22f;
    }
    public void Draw(bool required,float distance,int lane)
    {
        bool transfer=Time.time<showUntil;
        if(waiting)
        {
            bool show=required && distance<50 && !transfer;
            if(show && !transfer)
            {
                var point=runner.Ahead(distance,lane);
                var forward=runner.Ahead(distance+1,lane)-point;
                waiting.SetPositionAndRotation(point+forward*.88f,Quaternion.LookRotation(forward,runner.Track.transform.up));
            }
            if(waiting.gameObject.activeSelf!=show) waiting.gameObject.SetActive(show);
        }
        Vector3 grip=hand ? hand.position : runner.transform.TransformPoint(new Vector3(.38f,.5f,0));
        if(transfer && receiverHand)
            grip=Vector3.Lerp(passPoint,grip,1-(showUntil-Time.time)/.22f);
        baton.SetPositionAndRotation(grip+Vector3.up*.1f,runner.transform.rotation*Quaternion.Euler(20,0,-12));
        if(animator && runner.RaceStarted) animator.speed=runner.AtLine ? 0 : runner.CurrentSpeed*runner.Multiplier*.1f;
    }
}
