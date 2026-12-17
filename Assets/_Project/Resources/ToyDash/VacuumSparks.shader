Shader "ToyDash/VacuumSparks"
{
    Properties { [HideInInspector] _DstBlend("Destination blend", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+3" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha [_DstBlend]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            V vert(appdata_full v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy*2-1;
                o.tint=v.color;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half hot=saturate(1-dot(i.uv,i.uv));
                return half4(i.tint.rgb+hot*hot*.54,i.tint.a*hot);
            }
            ENDCG
        }
    }
}
