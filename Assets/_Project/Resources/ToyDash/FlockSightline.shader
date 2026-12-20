Shader "ToyDash/FlockSightline"
{
    Properties
    {
        _MainTex ("Wool", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = .15
        _Metallic ("Metallic", Range(0,1)) = 0
        [HideInInspector] _RoomProp ("Room prop", Float) = 0
        [HideInInspector] _CutawayFade ("Cutaway strength", Float) = 1
        _MetallicGlossMap ("Metallic map", 2D) = "white" {}
        [HideInInspector] _Shepherd ("Centre and height", Vector) = (0,0,0,0)
        [HideInInspector] _Flock ("Centre and radius", Vector) = (0,0,0,0)
        [HideInInspector] _StarBody ("Bottom, inverse diameter, reveal and centre X", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_local _ _METALLICGLOSSMAP
        sampler2D _MetallicGlossMap;
        half _RoomProp, _CutawayFade;
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness, _Metallic;
        #include "GiftStar/StarGradient.cginc"
        float4 _Shepherd, _Flock, _StarBody;
        struct Input { float2 uv_MainTex; float3 worldPos; float4 screenPos; };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 offset = IN.worldPos - _WorldSpaceCameraPos;
            float3 toPlayer = _Shepherd.xyz - _WorldSpaceCameraPos;
            float height = max(.01, _Shepherd.w);
            float depth = dot(offset, toPlayer) / max(.001, dot(toPlayer, toPlayer));
            // Wool may hide the shepherdess. Only fade wool immediately around the lens.
            float visible = smoothstep(.18, .55, length(offset) / height);
            if (_RoomProp > .5 && depth > 0 && depth < 1)
            {
                // Project onto the player's plane so the opening stays the same size through all layers.
                float3 delta = (offset / depth - toPlayer) / height;
                delta.y *= .85;
                float front = smoothstep(0, .12 * height, (1 - depth) * length(toPlayer));
                visible *= lerp(1, smoothstep(.74, 1.25, length(delta)), front);
            }
            if (_RoomProp > .5 && _Flock.w > 0)
            {
                float3 ball = _Flock.xyz - _WorldSpaceCameraPos;
                float3 ray = normalize(offset);
                float along = dot(ball, ray);
                if (along > length(offset))
                    visible *= lerp(1, smoothstep(.98, 1.28, length(ball - along * ray) / _Flock.w),
                        smoothstep(0, .12 * _Flock.w, along - length(offset)));
            }
            if (_RoomProp > .5) visible = lerp(1, visible, _CutawayFade);
            // Match the train's screen-space pattern across overlapping pieces of wool.
            float2 pixel = floor(IN.screenPos.xy * _ScreenParams.xy / IN.screenPos.w);
            float noise = frac(52.982 * frac(dot(pixel, float2(.06711, .005837))));
            clip(visible - noise - .00001);
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            if (_StarBody.z > 0)
            {
                float h = (IN.worldPos.y - _StarBody.x) * _StarBody.y;
                float3 candy = StarGradient(StarWave(h, (IN.worldPos.x - _StarBody.w) * _StarBody.y));
                half blend = .84 * smoothstep(0, .18, h + _StarBody.z * 1.2 - 1);
                half3 wool = candy * (.8 + .35 * o.Albedo);
                o.Albedo = lerp(o.Albedo, wool * .75, blend);
                o.Emission = wool * (.25 * blend);
            }
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            #ifdef _METALLICGLOSSMAP
                half4 metal = tex2D(_MetallicGlossMap, IN.uv_MainTex);
                o.Metallic = metal.r;
                o.Smoothness = metal.a;
            #endif
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
