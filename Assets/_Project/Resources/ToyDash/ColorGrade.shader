Shader "Hidden/ToyDash/ColorGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Saturation ("Saturation", Float) = 1
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Grade
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Saturation;

            half4 Grade(v2f_img input) : SV_Target
            {
                half4 color = tex2D(_MainTex, input.uv);
                half luma = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                color.rgb = max(0, lerp(luma.xxx, color.rgb, _Saturation));
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
