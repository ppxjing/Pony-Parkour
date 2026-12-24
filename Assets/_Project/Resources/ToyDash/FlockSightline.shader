Shader "ToyDash/FlockSightline"
{
    Properties
    {
        [HideInInspector] _UsePaint ("Vertex paint", Float) = 0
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
        half _RoomProp, _UsePaint;
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness, _Metallic;
        #include "GiftStar/StarGradient.cginc"
        #include "Sightline.cginc"
        #include "Bonk.cginc"
        float4 _StarBody, _Scorch;
        struct Input { float4 color:COLOR; float2 uv_MainTex; float3 worldPos; float4 screenPos; float3 worldNormal; };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            if (_Shepherd.w > 0 || _RoomProp > .5) ClipSightline(IN.worldPos, IN.screenPos, _RoomProp);
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            if (_UsePaint > .5)
            {
                o.Albedo=IN.color.rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                    o.Albedo=LinearToGammaSpace(o.Albedo);
                #endif
            }
            if (_StarBody.z > 0)
            {
                float h = (IN.worldPos.y - _StarBody.x) * _StarBody.y;
                float3 candy = StarGradient(StarWave(h, (IN.worldPos.x - _StarBody.w) * _StarBody.y));
                half blend = .84 * smoothstep(0, .18, h + _StarBody.z * 1.2 - 1);
                half3 wool = candy * (.8 + .35 * o.Albedo);
                o.Albedo = lerp(o.Albedo, wool * .75, blend);
                o.Emission = wool * (.25 * blend);
            }
            if (_Scorch.x>0)
            {
                float3 q=IN.worldPos*_Scorch.z;
                float pulse=.55+.22*sin(dot(q,float3(11,6,4))-_Scorch.y*12)
                              +.18*sin(dot(q,float3(-5,13,7))-_Scorch.y*18);
                float heat=_Scorch.x*saturate(pulse+.24);
                o.Albedo*=lerp(half3(1,1,1),half3(.52,.17,.05),heat);
                o.Emission+=heat*heat*half3(1.15,.24,.014)*(.35+.65*o.Albedo);
            }
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            #ifdef _METALLICGLOSSMAP
                half4 metal = tex2D(_MetallicGlossMap, IN.uv_MainTex);
                o.Metallic = metal.r;
                o.Smoothness = metal.a;
            #endif
            float3 ray = IN.worldPos - _WorldSpaceCameraPos;
            o.Emission += BonkLight(ray, IN.screenPos.xy * _ScreenParams.xy / IN.screenPos.w,
                dot(normalize(ray),normalize(IN.worldNormal)));
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
