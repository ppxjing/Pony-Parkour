Shader "ToyDash/Peel Portrait"
{
    Properties { _MainTex ("Portrait", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZTest LEqual ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv - .5;
                float2 crop = min(_MainTex_TexelSize.z, _MainTex_TexelSize.w) * _MainTex_TexelSize.xy;
                fixed4 face = tex2D(_MainTex, .5 + p * crop);
                float radius = length(p);
                face.a *= saturate((.5 - radius) / max(fwidth(radius), .0001));
                return face;
            }
            ENDCG
        }
    }
}
