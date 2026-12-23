Shader "ToyDash/ChristmasFabric"
{
    Properties
    {
        [HideInInspector] _Shepherd ("Shepherd", Vector) = (0,0,0,0)
        [HideInInspector] _Flock ("Flock", Vector) = (0,0,0,0)
        [HideInInspector] _CutawayFade ("Tree fade", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert
        #pragma target 3.0
        #include "Sightline.cginc"
        struct Input { fixed4 color : COLOR; float3 worldPos; float4 screenPos; };
        void surf(Input i, inout SurfaceOutput o)
        {
            if (_Shepherd.w > 0) ClipSightline(i.worldPos, i.screenPos, _CutawayFade > 0 ? 1 : 0);
            fixed3 tint = i.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                tint = GammaToLinearSpace(tint);
            #endif
            o.Albedo = tint * .67;
            o.Emission = tint * (.09 + i.color.a * .88);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
