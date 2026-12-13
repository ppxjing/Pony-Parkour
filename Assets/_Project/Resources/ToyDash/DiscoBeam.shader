Shader "ToyDash/DiscoBeam"
{
    Properties { _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                v.vertex.x *= 0.1 + v.texcoord.y;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float edge = saturate(1 - abs(i.uv.x * 2 - 1));
                return half4(_Color.rgb, edge * edge * (1 - i.uv.y) * .72);
            }
            ENDCG
        }
    }
}
