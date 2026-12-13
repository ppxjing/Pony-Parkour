Shader "ToyDash/JumpSurfaceHint"
{
    SubShader
    {
        Tags { "Queue"="Transparent-50" "DisableBatching"="True" }
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        // Reserve one stencil bit for the silhouette and each already-painted outline pixel.
        Stencil { Ref 0 ReadMask 16 WriteMask 16 Comp Equal Pass Invert }
        CGINCLUDE
        #include "UnityCG.cginc"
        float _HintOpacity;
        float4 shifted(float4 vertex, float2 direction)
        {
            float4 clipPos = UnityObjectToClipPos(vertex);
            float width = clamp(_ScreenParams.y / 320.0, 2.0, 5.0);
            clipPos.xy += direction * (2.0 * width / _ScreenParams.xy) * clipPos.w;
            return clipPos;
        }
        fixed4 frag() : SV_Target { return fixed4(1, .82, .24, .96 * _HintOpacity); }
        ENDCG
        Pass
        {
            ColorMask 0
            Stencil { Ref 16 WriteMask 16 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(1,0)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(-1,0)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(0,1)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(0,-1)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(.707,.707)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(-.707,.707)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(.707,-.707)); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return shifted(v, float2(-.707,-.707)); }
            ENDCG
        }
    }
}
