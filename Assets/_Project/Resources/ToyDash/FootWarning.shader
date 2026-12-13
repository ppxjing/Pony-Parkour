Shader "ToyDash/FootWarning"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        ZWrite Off
        ZTest LEqual
        Offset -1, -1
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4x4 _WorldToTarget;
            float _Progress;
            struct Projected
            {
                float4 position : SV_POSITION;
                float3 local : TEXCOORD0;
                float up : TEXCOORD1;
            };
            Projected vert(appdata_base v)
            {
                Projected o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.local = mul(_WorldToTarget, mul(unity_ObjectToWorld, v.vertex)).xyz;
                o.up = UnityObjectToWorldNormal(v.normal).y;
                return o;
            }
            half4 frag(Projected i) : SV_Target
            {
                clip(i.up - .55);
                clip(1.55 - abs(i.local.y));
                float r = length(i.local.xz);
                float aa = max(.005, fwidth(r));
                float edge = 1 - smoothstep(1-aa, 1+aa, r);
                float border = smoothstep(.91-aa, .91+aa, r);
                float fill = 1 - smoothstep(_Progress-.04, _Progress+.04, r);
                float pulse = .5 + .5*cos(_Progress*18.85);
                half3 tint = lerp(half3(.88,.012,.025),half3(1,.12,.035),border);
                return half4(tint, edge * lerp(.28 + fill*.28 + pulse*.09, .95, border));
            }
            ENDCG
        }
    }
}
