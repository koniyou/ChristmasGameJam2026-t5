using UnityEngine;
using Object=UnityEngine.Object;

// 受け手のモデルは M_SupportView に一本化。受け取った手から走者の手にバトンを移す。
public sealed class M_BatonView
{
    private readonly M_TrackRunner runner;
    private readonly Transform hand;
    private Vector3 passPoint, fromHand;
    private readonly Transform visual;
    private readonly Vector3 restPosition;
    private float lead;
    private readonly Transform baton;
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
        if (animator)
        {
            hand=FindHand(animator.transform,"RightHand");
            if (animator.transform.parent==owner.transform)
            {
                visual=animator.transform;
                restPosition=visual.localPosition;
            }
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
        Draw();
    }
    public void Pass(Vector3 receiverHand,float gap)
    {
        passPoint=runner.transform.InverseTransformPoint(receiverHand);
        fromHand=runner.transform.InverseTransformPoint(baton.position-Vector3.up*.1f);
        showUntil=Time.time+.82f;
        // 記録距離は加算せず、交代直後のモデルだけ受け手の立ち位置からつなぐ。
        lead=gap;
        if (visual) visual.localPosition=restPosition+Vector3.forward*lead;
    }
    public void Draw()
    {
        float elapsed=Time.time-showUntil+.82f;
        if (visual && lead>0)
        {
            visual.localPosition=restPosition+Vector3.forward*(lead*(1-M_Sideline.Ease(elapsed/.82f)));
            if (elapsed>=.82f) lead=0;
        }
        Vector3 grip=hand ? hand.position : runner.transform.TransformPoint(new Vector3(.38f,.5f,0));
        if (elapsed<.32f)
        {
            Vector3 contact=runner.transform.TransformPoint(passPoint);
            grip=elapsed<.12f
                ? Vector3.Lerp(runner.transform.TransformPoint(fromHand),contact,M_Sideline.Ease(elapsed/.12f))
                : Vector3.Lerp(contact,grip,M_Sideline.Ease((elapsed-.12f)/.2f));
        }
        baton.SetPositionAndRotation(grip+Vector3.up*.1f,runner.transform.rotation*Quaternion.Euler(20,0,-12));
        if(animator && runner.RaceStarted) animator.speed=runner.AtLine ? 0 : runner.CurrentSpeed*runner.Multiplier*.1f;
    }
}
