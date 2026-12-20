Shader "ToyDash/SahurWood"
{
    Properties { _MainTex ("Original skin", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; };
            Vary vert(appdata_base v)
            {
                Vary o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                return o;
            }
            half4 frag(Vary i):SV_Target
            {
                half3 n = normalize(i.normal);
                half light = saturate(dot(n,half3(-.43,.64,.64)));
                half3 wood = tex2D(_MainTex,i.uv).rgb;
                return half4(wood*(.68+.55*light)+.08*pow(1-saturate(abs(n.z)),4),1);
            }
            ENDCG
        }
    }
}
