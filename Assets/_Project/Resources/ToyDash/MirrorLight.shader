Shader "ToyDash/MirrorLight"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float4 color:COLOR; };
            V vert(appdata_full v) { V o; o.pos=UnityObjectToClipPos(v.vertex); o.color=v.color; return o; }
            float4 frag(V i):SV_Target { return i.color; }
            ENDCG
        }
    }
}
