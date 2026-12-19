Shader "ToyDash/FlockSightline"
{
    Properties
    {
        _MainTex ("Wool", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = .15
        _Metallic ("Metallic", Range(0,1)) = 0
        [HideInInspector] _Shepherd ("Centre and height", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness, _Metallic;
        float4 _Shepherd;
        struct Input { float2 uv_MainTex; float3 worldPos; float4 screenPos; };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 offset = IN.worldPos - _WorldSpaceCameraPos;
            float3 toPlayer = _Shepherd.xyz - _WorldSpaceCameraPos;
            float height = max(.01, _Shepherd.w);
            float depth = dot(offset, toPlayer) / max(.001, dot(toPlayer, toPlayer));
            float visible = smoothstep(.45, 1.35, length(offset) / height);
            if (depth > 0 && depth < 1)
            {
                // Project onto the player's plane so the opening stays the same size through all layers.
                float3 delta = (offset / depth - toPlayer) / height;
                delta.y *= .62;
                visible *= smoothstep(.39, .66, length(delta));
            }
            // Match the train's screen-space pattern across overlapping pieces of wool.
            float2 pixel = floor(IN.screenPos.xy * _ScreenParams.xy / IN.screenPos.w);
            float noise = frac(52.982 * frac(dot(pixel, float2(.06711, .005837))));
            clip(visible - noise - .00001);
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
