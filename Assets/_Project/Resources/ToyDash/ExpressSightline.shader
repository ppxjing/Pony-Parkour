Shader "ToyDash/ExpressSightline"
{
    Properties
    {
        _Color ("Paint", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0.12
        _Glossiness ("Smoothness", Range(0,1)) = 0.63
        _EmissionColor ("Glow", Color) = (0,0,0,0)
        [HideInInspector] _Rider ("Player centre", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        struct Input { float3 worldPos; float4 screenPos; };
        fixed4 _Color, _EmissionColor;
        half _Metallic, _Glossiness;
        float4 _Rider;
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 ray = _Rider.xyz - _WorldSpaceCameraPos;
            float3 offset = IN.worldPos - _WorldSpaceCameraPos;
            float depth = saturate(dot(offset,ray) / max(dot(ray,ray), 0.001));
            float radial = length(offset - depth * ray);
            float visible = smoothstep(0.85, 3.6, length(offset));
            visible *= 1 - smoothstep(24, 31, distance(IN.worldPos, _Rider.xyz));
            // Leave the shepherdess silhouette clear even in a low, lengthwise view.
            visible *= smoothstep(0.85, 1.65, radial);
            // Same screen-space threshold for every carriage, so overlapping body,
            // windows and wheels never build up into an opaque stack.
            float2 pixel = floor(IN.screenPos.xy * _ScreenParams.xy / IN.screenPos.w);
            float noise = frac(52.982 * frac(dot(pixel, float2(0.06711, 0.005837))));
            clip(visible - noise - 0.00001);
            o.Albedo = _Color.rgb;
            o.Emission = _EmissionColor.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
