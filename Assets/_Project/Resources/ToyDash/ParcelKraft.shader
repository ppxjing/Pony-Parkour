Shader "ToyDash/ParcelKraft"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        struct Input { float4 color:COLOR; float3 worldPos; };
        void surf(Input i, inout SurfaceOutput o)
        {
            float3 c=i.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
            c=GammaToLinearSpace(c);
            #endif
            float grain=frac(sin(dot(floor(i.worldPos*180),float3(12.9898,78.233,45.427)))*43758.5453);
            o.Albedo=c*(.93+.07*grain);
            o.Emission=c*.17;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
