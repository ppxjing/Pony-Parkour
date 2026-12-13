Shader "ToyDash/PreyImmunity"
{
    Properties
    {
        _MainTex ("Costume", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ImmunityProgress ("Elapsed fraction", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _ImmunityProgress;
        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half t = _ImmunityProgress;
            half flash = 1 - smoothstep(0.03, 0.19, t);
            half pulse = 0.5 + 0.5 * cos(12.56637 * (t - 0.28));
            half fade = 1 - smoothstep(0.82, 1.0, t);
            half rim = 1 - saturate(dot(normalize(IN.viewDir), o.Normal));
            half3 mint = half3(0.08, 0.95, 0.84);
            half3 cloth = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Albedo = cloth * (1 - 0.65 * flash);
            o.Smoothness = 0.35;
            o.Emission = flash * half3(0.86, 0.94, 1.0)
                + mint * fade * (0.06 + 0.19 * pulse + rim * rim * (0.95 + 0.55 * pulse));
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
