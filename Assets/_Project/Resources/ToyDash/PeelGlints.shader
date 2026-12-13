Shader "ToyDash/PeelGlints"
{
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 corner:TEXCOORD0; float2 timing:TEXCOORD1; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float strength:TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                float phase = frac(_Time.y * .62 + v.timing.x);
                float flash = pow(saturate(sin(phase * UNITY_PI)), 6);
                float angle = .42 * sin(phase * 4 + v.timing.x * 14);
                float2 axis = v.corner * float2(.72,1);
                float2 offset = float2(axis.x*cos(angle)-axis.y*sin(angle),dot(axis,float2(sin(angle),cos(angle))));
                float3 eye = UnityObjectToViewPos(v.vertex);
                eye.xy += offset * v.timing.y * (.22 + .78 * flash);
                eye.z += .035;
                o.pos = mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv = v.corner;
                o.strength = .16 + flash;
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                float2 p = abs(i.uv);
                float star = sqrt(p.x) + sqrt(p.y);
                float core = 1 - smoothstep(.83,1.01,star);
                float glow = exp(-7*dot(p,p));
                return float4((float3(1.6,1.52,1.24)*core + float3(.68,.44,.09)*glow)*i.strength,1);
            }
            ENDCG
        }
    }
}
