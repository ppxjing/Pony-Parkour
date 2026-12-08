Shader "ToyDash/Dice Preview"
{
    Properties { _MainTex ("Dice Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 position : TEXCOORD2;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.position = mul(unity_ObjectToWorld, input.vertex).xyz;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float3 key = normalize(float3(-.5, .9, -.55));
                float3 eye = normalize(_WorldSpaceCameraPos - input.position);
                float diffuse = saturate(dot(n, key));
                float flare = pow(saturate(dot(n, normalize(key + eye))), 28);
                fixed3 color = tex2D(_MainTex, input.uv).rgb * (.58 + diffuse * .42) + flare * .23;
                return fixed4(saturate(color), 1);
            }
            ENDCG
        }
    }
}

