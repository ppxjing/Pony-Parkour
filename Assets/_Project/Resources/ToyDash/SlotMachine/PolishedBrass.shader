Shader "ToyDash/Polished Brass"
{
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
            };
            Surface vert(appdata_base v)
            {
                Surface o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                return o;
            }
            fixed4 frag(Surface input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float x = n.x + .35 * n.y;
                float highlight = exp(-55 * (x+.38)*(x+.38)) + .8 * exp(-110 * (x-.64)*(x-.64));
                float rim = pow(1-saturate(n.z), 3);
                float3 base = lerp(float3(.22,.048,.012),float3(.94,.48,.105),saturate(.5 + .48*n.y + .32*cos(x*8)));
                return fixed4(lerp(base,float3(1,.93,.67),saturate(highlight + rim)),1);
            }
            ENDCG
        }
    }
}
