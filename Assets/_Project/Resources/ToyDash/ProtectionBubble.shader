Shader "ToyDash/Protection Bubble"
{
    Properties
    {
        _Tint ("Shell Tint", Color) = (0.30, 0.85, 1.0, 1)
        _Rim ("Rainbow Rim", Color) = (0.88, 0.47, 1.0, 1)
        _Refraction ("Refraction", Range(0, 0.06)) = 0.023
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        GrabPass { "_ToyDashBubbleBackground" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _ToyDashBubbleBackground;
            float _Prism;
            fixed4 _Tint, _Rim;
            float _Refraction;
            float4 _Dent; // world-space contact normal and amplitude

            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 position : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 shell : TEXCOORD2;
                float4 background : TEXCOORD3;
            };

            Surface Vert(appdata_base input)
            {
                Surface output;
                float alignment = saturate(dot(UnityObjectToWorldNormal(input.normal), _Dent.xyz));
                float dent = _Dent.w * pow(alignment, 12);
                input.vertex.xyz -= input.normal * dent;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.position = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.shell = input.normal;
                output.background = ComputeGrabScreenPos(output.clip);
                return output;
            }

            fixed4 Frag(Surface input) : SV_Target
            {
                float3 normal = normalize(input.normal);
                float3 eye = normalize(_WorldSpaceCameraPos - input.position);
                float facing = saturate(dot(normal, eye));
                float rim = pow(1.0 - facing, 2.65);
                float3 n = mul((float3x3)UNITY_MATRIX_V, normal);
                float flow = sin(normal.y * 7 + _Time.y) + sin(normal.x * 5 - normal.z * 4 - _Time.y * .7);
                float phase = 26 * facing + flow * 2.8 + n.y * 7;
                float3 film = .64 + .36 * cos(phase + float3(0, 2.094, 4.189));
                float3 color = lerp(_Tint.rgb, film, .94) + rim * .34;
                float3 bands = .56 + .44 * cos(n.y * 10 + _Time.y * 4 + float3(0,2.094,4.189));
                color = lerp(color, bands + .19 * rim, _Prism);
                float2 spot = n.xy - float2(-.48,.64);
                float2 streak = float2(dot(spot,float2(.8,.6)),dot(spot,float2(-.6,.8)));
                float glint = exp(-dot(streak * float2(4,19), streak * float2(4,19)));
                glint += .85 * pow(saturate(dot(n, normalize(float3(.52,-.64,.55)))), 155);
                float flash = _Dent.w * 8 * pow(saturate(dot(normal,_Dent.xyz)), 8);
                color = lerp(color, 1.3, saturate(glint + flash));
                float2 uv = input.background.xy / input.background.w;
                float2 viewNormal = mul((float3x3)UNITY_MATRIX_V, normal).xy;
                #if UNITY_UV_STARTS_AT_TOP
                    viewNormal.y = -viewNormal.y;
                #endif
                float2 offset = viewNormal * _Refraction * (.05 + rim * .95);
                float3 refracted;
                refracted.r = tex2D(_ToyDashBubbleBackground, uv + offset * 1.23).r;
                refracted.g = tex2D(_ToyDashBubbleBackground, uv + offset).g;
                refracted.b = tex2D(_ToyDashBubbleBackground, uv + offset * 0.77).b;
                float tint = saturate(.015 + rim * (1.12 + .85 * _Prism) + glint + flash);
                return fixed4(lerp(refracted, color, tint), saturate(.12 + 1.8 * tint));
            }
            ENDCG
        }
    }
}
