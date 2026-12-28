using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using MasterRelay;

// 野次の一人称表示。モデル参照がないときもタイミングゲージと入力は使用可能。
[DefaultExecutionOrder(-230)]
public sealed class M_SupportView : MonoBehaviour
{
    public GameObject megaphone, breathingModel;
    public AnimationClip breathingClip;
    public bool showMegaphone = true, showBody = true;
    public Vector3 propAngles = new Vector3(0,-24,0);
    public Vector2 propAnchor = new Vector2(.8f,.34f);
    [Range(.05f,.42f)] public float propWidth = .23f;
    [Range(1,2.5f)] public float modelHeight = 1.75f;
    [Range(0,360)] public float bodyYaw = 90;
    public Vector3 eyeOffset = new Vector3(0,.04f,.16f);
    private M_LocalRelayManager relay;
    private Camera view;
    private GameObject cone, body;
    private Transform head;
    private Vector3 origin, propCenter;
    private Quaternion initialRotation;
    private float propSpan;
    private bool previous;
    private PlayableGraph graph;

    private void Start()
    {
        relay = GetComponent<M_LocalRelayManager>();
        view = relay.supportCamera;
        origin = view.transform.position;
        if (megaphone && showMegaphone)
        {
            cone = Instantiate(megaphone,view.transform,false);
            cone.name = "Megaphone";
            initialRotation = cone.transform.localRotation;
            if (BoundsOf(cone,out Bounds b))
            {
                propCenter = cone.transform.InverseTransformPoint(b.center);
                propSpan = Mathf.Max(b.size.x,b.size.y,b.size.z) / Mathf.Max(.0001f,cone.transform.localScale.x);
            }
            else { Destroy(cone); cone = null; }
        }
        if (!showBody || !breathingModel || !breathingClip) return;
        body = Instantiate(breathingModel);
        body.name = "Breathing runner";
        foreach (Transform bone in body.GetComponentsInChildren<Transform>(true))
            if (bone.name.EndsWith("Head", System.StringComparison.OrdinalIgnoreCase)) { head = bone; break; }
        if (!head || !BoundsOf(body,out Bounds bounds)) { Destroy(body); body = null; return; }
        body.transform.localScale *= modelHeight / Mathf.Max(.01f,bounds.size.y);
        body.transform.rotation = Quaternion.Euler(0,bodyYaw,0) * body.transform.rotation;
        BoundsOf(body,out bounds);
        var ground = relay.runner.Track.transform;
        Vector3 feet = origin - ground.up * Vector3.Dot(origin-ground.position,ground.up);
        body.transform.position += feet - new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        Animator animator = body.GetComponentInChildren<Animator>();
        if (!animator) animator = body.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("Master breathing");
        var output = AnimationPlayableOutput.Create(graph,"Body",animator);
        var clip = AnimationClipPlayable.Create(graph,breathingClip);
        clip.SetDuration(double.PositiveInfinity);
        output.SetSourcePlayable(clip);
        body.SetActive(false);
    }
    private static bool BoundsOf(GameObject go, out Bounds b)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        b = default;
        if (renderers.Length == 0) return false;
        b = renderers[0].bounds;
        for (int i=1;i<renderers.Length;i++) b.Encapsulate(renderers[i].bounds);
        return b.size.sqrMagnitude > 1e-8f;
    }

    private void LateUpdate()
    {
        bool breathing = relay.Breathing;
        if (cone)
        {
            if (cone.activeSelf == breathing) cone.SetActive(!breathing);
            if (!breathing)
            {
                const float depth = .72f;
                float span = 2f*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f)*Mathf.Min(view.aspect,1);
                cone.transform.localRotation = Quaternion.Euler(propAngles) * initialRotation;
                cone.transform.localScale = Vector3.one * (propWidth * span / Mathf.Max(.0001f,propSpan));
                Vector3 center = view.ViewportToWorldPoint(new Vector3(propAnchor.x,propAnchor.y,depth));
                cone.transform.position += center - cone.transform.TransformPoint(propCenter);
            }
        }
        if (body)
        {
            if (breathing != previous)
            {
                body.SetActive(breathing);
                if (breathing)
                {
                    graph.GetRootPlayable(0).SetTime(0);
                    graph.Play();
                    graph.Evaluate(0);
                }
                else { graph.Stop(); view.transform.position = origin; }
            }
            if (breathing)
            {
                var clip = graph.GetRootPlayable(0);
                if (clip.GetTime() >= breathingClip.length) clip.SetTime(0);
                view.transform.position = head.position + Quaternion.Euler(0,bodyYaw,0)*eyeOffset;
                view.transform.rotation = Quaternion.Euler(72,bodyYaw,0);
            }
        }
        previous = breathing;
    }
    private void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        if (body) Destroy(body);
        if (cone) Destroy(cone);
    }
}
