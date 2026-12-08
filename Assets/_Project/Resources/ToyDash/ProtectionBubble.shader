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
            fixed4 _Tint, _Rim;
            float _Refraction;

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
                float rim = pow(1.0 - saturate(dot(normal, eye)), 2.1);
                float shimmer = 0.5 + 0.5 * sin(dot(normalize(input.shell), float3(5, 7, 3)) + _Time.y * 0.75);
                float broad = pow(saturate(dot(normal, normalize(eye + float3(-0.48, 0.55, 0)))), 34);
                float glint = saturate((broad - 0.22) * 1.1);
                float3 color = lerp(_Tint.rgb, _Rim.rgb, shimmer * (0.4 + rim * 0.6));
                color = lerp(color, float3(1, 1, 1), glint * 0.8);
                float2 uv = input.background.xy / input.background.w;
                float2 viewNormal = mul((float3x3)UNITY_MATRIX_V, normal).xy;
                #if UNITY_UV_STARTS_AT_TOP
                    viewNormal.y = -viewNormal.y;
                #endif
                float2 offset = viewNormal * _Refraction * (0.35 + rim * 0.65);
                float3 refracted;
                refracted.r = tex2D(_ToyDashBubbleBackground, uv + offset * 1.23).r;
                refracted.g = tex2D(_ToyDashBubbleBackground, uv + offset).g;
                refracted.b = tex2D(_ToyDashBubbleBackground, uv + offset * 0.77).b;
                float tint = saturate(0.04 + rim * 0.72 + glint * 0.45);
                return fixed4(lerp(refracted, color, tint), _Tint.a);
            }
            ENDCG
        }
    }
}
