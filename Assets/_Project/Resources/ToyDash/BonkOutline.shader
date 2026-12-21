Shader "ToyDash/BonkOutline"
{
    Properties { _MainTex ("Silhouette", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _BonkStep;
        ENDCG

        // Opaque silhouette for skinned sheep. Wolves use the alpha of their animated coat pass.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            half4 frag() : SV_Target { return 1; }
            ENDCG
        }
        // Horizontal distance to the silhouette, with coverage kept separately.
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target
            {
                float d = 9;
                [unroll] for (int x=-8; x<=8; x++)
                {
                    float a = tex2D(_MainTex, i.uv + float2(x*_BonkStep.x,0)).a;
                    if (a > .5) d = min(d,abs((float)x));
                }
                return half4(d/9,tex2D(_MainTex,i.uv).a,0,1);
            }
            ENDCG
        }
        // Combine squared distances for round corners. Leave the face and fleece untouched.
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target
            {
                float d2 = 81;
                [unroll] for (int y=-8; y<=8; y++)
                {
                    float x = 9*tex2D(_MainTex,i.uv + float2(0,y*_BonkStep.y)).r;
                    d2 = min(d2,x*x+y*y);
                }
                float d = sqrt(d2);
                half3 gold = lerp(half3(1,.94,.08),half3(1,.46,.005),smoothstep(2,6,d));
                half3 c = lerp(gold,half3(.085,.022,.005),smoothstep(5.4,6.3,d));
                half a = (1-smoothstep(7.1,8.1,d)) * (1-tex2D(_MainTex,i.uv).g);
                return half4(c*a,a);
            }
            ENDCG
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target { return tex2D(_MainTex,i.uv); }
            ENDCG
        }
    }
}
