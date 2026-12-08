Shader "ToyDash/UI/RoundCardOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Card atlas", 2D) = "white" {}
        _BorderColor ("Selected border", Vector) = (0.20,0.72,0.16,1)
        _AtlasRect ("Card UV bounds", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _AtlasRect;
            fixed4 _BorderColor;
            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 uv = (input.uv - _AtlasRect.xy) / _AtlasRect.zw;
                float2 halfSize = float2(313, 161.5);
                float radius = 44;
                float2 q = abs((uv * 2 - 1) * halfSize) - halfSize + radius;
                float distance = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                float aa = max(fwidth(distance), 0.5);
                fixed4 art = tex2D(_MainTex, input.uv);
                art.rgb = lerp(_BorderColor.rgb, art.rgb, smoothstep(6-aa, 6+aa, -distance));
                art.a *= 1 - smoothstep(-aa, aa, distance);
                return art;
            }
            ENDCG
        }
    }
}
