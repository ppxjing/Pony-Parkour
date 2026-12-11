Shader "ToyDash/Magnet Range"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 position : TEXCOORD1;
            };
            Varyings vert(appdata_base input)
            {
                Varyings output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.position = mul(unity_ObjectToWorld, input.vertex).xyz;
                return output;
            }
            fixed4 frag(Varyings input) : SV_Target
            {
                float3 eye = normalize(_WorldSpaceCameraPos - input.position);
                float rim = pow(1 - saturate(dot(normalize(input.normal), eye)), 2.2);
                return fixed4(.22, .94, 1, .025 + .48 * rim);
            }
            ENDCG
        }
    }
}
