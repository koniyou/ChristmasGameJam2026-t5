using UnityEngine;
using UnityEngine.Rendering;

// マスターのカメラに複製した MegaphoneGP だけを操作。FBX と共有マテリアルは変更しない。
[DefaultExecutionOrder(260)]
public sealed class M_MegaphoneView : MonoBehaviour
{
    private M_SupportView settings;
    private M_VoiceWordShooter voice;
    private Camera view;
    private Renderer lens;
    private Material[] normalMaterials, glowingMaterials;
    private Material redLens;
    private Light beacon;
    private Quaternion align;
    private Vector3 mouth;
    private float length;
    private bool lit;

    private Vector3 LocalPoint(MeshFilter filter,Vector3 p) =>
        transform.InverseTransformPoint(filter.transform.TransformPoint(p));

    public void Setup(M_SupportView options,M_VoiceWordShooter input,Camera camera)
    {
        settings=options;
        voice=input;
        view=camera;
        MeshFilter shell=null,cap=null;
        foreach(var part in GetComponentsInChildren<MeshFilter>(true))
        {
            if(!part.sharedMesh) continue;
            if(part.name=="pCylinder1" || part.sharedMesh.name=="pCylinder1") shell=part;
            if(part.name=="pCylinder2" || part.sharedMesh.name=="pCylinder2") cap=part;
        }
        if(!shell || !cap)
        {
            Debug.LogWarning("[Master] MegaphoneGP の本体とランプが見つかりません。",this);
            gameObject.SetActive(false);
            return;
        }
        foreach(var r in GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode=ShadowCastingMode.Off;
        Bounds b=shell.sharedMesh.bounds;
        Vector3 center=LocalPoint(shell,b.center);
        Vector3 toward=LocalPoint(shell,b.center+Vector3.right*b.extents.x)-center;
        Vector3 above=LocalPoint(cap,cap.sharedMesh.bounds.center)-center;
        // 長軸がX。ランプの付いている側が拡声口なので、インポート時のX反転にも対応。
        if(Vector3.Dot(toward,above)<0) toward=-toward;
        length=toward.magnitude*2;
        mouth=center-toward;
        align=Quaternion.Inverse(Quaternion.LookRotation(toward,Vector3.ProjectOnPlane(above,toward)));
        Position(1);

        lens=cap.GetComponent<Renderer>();
        if(!lens) return;
        normalMaterials=lens.sharedMaterials;
        // pCylinder2 は黒い台座と赤いレンズ。FBX 内のマテリアル名を優先。
        int slot=normalMaterials.Length>1 ? 1 : 0;
        for(int i=0;i<normalMaterials.Length;i++)
            if(normalMaterials[i] && normalMaterials[i].name.StartsWith("lambert4",System.StringComparison.OrdinalIgnoreCase)) slot=i;
        if(slot>=normalMaterials.Length || !normalMaterials[slot]) return;
        redLens=new Material(normalMaterials[slot]) {name="Master / Recording",hideFlags=HideFlags.DontSave};
        redLens.EnableKeyword("_EMISSION");
        glowingMaterials=(Material[])normalMaterials.Clone();
        glowingMaterials[slot]=redLens;
        // レンズの少し上から、本体の手前側にも赤い光が落ちるようにする。
        Bounds capBounds=cap.sharedMesh.bounds;
        var lightObject=new GameObject("Recording light");
        lightObject.transform.SetParent(transform,false);
        lightObject.transform.localPosition=LocalPoint(cap,capBounds.center)
            +Quaternion.Inverse(align)*(new Vector3(0,.078f,-.063f)*length);
        beacon=lightObject.AddComponent<Light>();
        beacon.enabled=false;
        beacon.type=LightType.Point;
        beacon.shadows=LightShadows.None;
        beacon.renderMode=LightRenderMode.ForcePixel;
        beacon.cullingMask=1<<lens.gameObject.layer;
    }

    public void Position(float visible)
    {
        if(length<=.00001f) return;
        // 吹き口を目線の下に固定し、筒が手前から画面中央の奥へ伸びる向きにする。
        float scale=settings.megaphoneLength/length;
        Vector3 grip=settings.mouthOffset;
        grip.z=Mathf.Max(view.nearClipPlane+.025f,grip.z);
        grip.y-=(1-visible)*.40f;
        Quaternion facing=Quaternion.Euler(settings.megaphoneAngles)*align;
        transform.localRotation=facing;
        transform.localScale=Vector3.one*scale;
        transform.localPosition=grip-facing*(mouth*scale);
    }

    // VoiceWordShooter の LateUpdate の後に、同じフレームの実際の収音状態を反映する。
    private void LateUpdate()
    {
        bool active=settings && settings.isActiveAndEnabled && !settings.Active &&
            voice && voice.isActiveAndEnabled && voice.State==M_VoiceWordShooter.Phase.Listening;
        SetLit(active);
    }
    private void SetLit(bool active)
    {
        if(!beacon || !lens || !redLens) return;
        if(active)
        {
            Color color=settings.lampColor;
            if(redLens.HasProperty("_Color")) redLens.SetColor("_Color",color);
            if(redLens.HasProperty("_BaseColor")) redLens.SetColor("_BaseColor",color);
            if(redLens.HasProperty("_EmissionColor")) redLens.SetColor("_EmissionColor",color*settings.lensEmission);
            beacon.color=color;
            beacon.range=settings.lampRange;
            beacon.intensity=settings.lampIntensity;
        }
        if(lit==active) return;
        lit=active;
        lens.sharedMaterials=active ? glowingMaterials : normalMaterials;
        beacon.enabled=active;
    }
    private void OnDisable() { SetLit(false); }
    private void OnDestroy()
    {
        SetLit(false);
        if(redLens) Destroy(redLens);
        if(beacon) Destroy(beacon.gameObject);
    }
}
