Shader "MasterRelay/Festival"
{
    SubShader
    {
        Tags { "Queue"="Geometry-10" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 vertex: POSITION; fixed4 color: COLOR; };
            struct Out { float4 vertex: SV_POSITION; fixed4 color: COLOR; };
            Out vert(V v)
            {
                Out o;
                o.vertex=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.color.rgb=GammaToLinearSpace(o.color.rgb);
                #endif
                return o;
            }
            fixed4 frag(Out i): SV_Target { return i.color; }
            ENDCG
        }
    }
}
