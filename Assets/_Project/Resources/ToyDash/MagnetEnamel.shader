Shader "ToyDash/Magnet Enamel"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
                float metal : TEXCOORD1;
            };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                o.metal = v.texcoord.x;
                return o;
            }
            float4 frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normal);
                float key = saturate(dot(normal, normalize(float3(-.45,.75,.48))));
                float rim = pow(1-saturate(normal.z), 3);
                float spec = pow(saturate(dot(normal, normalize(float3(-.33,.54,.81)))), 42);
                float3 lacquer = lerp(float3(.35,.002,.013),float3(1,.025,.042), .24 + .76 * key);
                lacquer += float3(.95,.35,.21)*rim + spec * .92;
                float3 chrome = lerp(float3(.28,.42,.6),float3(.95,.99,1), smoothstep(-.55,.24,normal.y));
                chrome += .18 * sin(normal.y * 14 + normal.x * 3) + .7 * rim + spec;
                return float4(lerp(lacquer, chrome, input.metal),1);
            }
            ENDCG
        }
    }
}
