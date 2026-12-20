Shader "ToyDash/ExpressSteam"
{
    Properties { _MainTex ("Flow noise", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            struct Input { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.tint = v.color;
                o.tint.a *= smoothstep(.6, 2.4, -UnityObjectToViewPos(v.vertex).z);
                return o;
            }

            // Continuous value noise from a small, repeating two-channel lattice.
            float2 flow(float2 p)
            {
                float2 f = frac(p);
                float2 uv = floor(p) + f*f*(3-2*f) + .5;
                return tex2D(_MainTex, uv * _MainTex_TexelSize.xy).rg - .5;
            }

            half4 frag(Output i):SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float t = _Time.y;
                float2 wind = float2(.33, -.85) * t;
                float2 curl = flow(p * 1.75 + wind);
                float2 q = p + .34 * curl;
                float2 folds = flow(q * 3.7 - wind * .69);
                float2 fine = flow((q + .13 * folds) * 8.5 + wind * 1.6);
                float detail = flow(q * 19 + fine * .85 - wind).x;
                float density = .94 - dot(q,q) + .65 * folds.x + .38 * fine.y + .21 * detail;
                float edge = 1 - smoothstep(.57, 1, dot(p,p));
                float alpha = saturate(1.26 * edge * smoothstep(.02, 1.12, density) * i.tint.a);
                float light = saturate(.65 + .36 * p.y + .37 * folds.y + .18 * fine.x - .2 * density);
                // Warm stack light keeps dense vapour distinct under the blue night grade.
                return half4(i.tint.rgb * lerp(half3(.82,.81,.78), half3(1.42,1.30,1.04), light), alpha);
            }
            ENDCG
        }
    }
}
