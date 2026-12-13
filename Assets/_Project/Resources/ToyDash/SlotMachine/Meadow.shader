Shader "ToyDash/Meadow"
{
    Properties { _MainTex ("Paint swatches", 2D) = "white" {} }
    SubShader {
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; float3 local:TEXCOORD2; };
            V vert(appdata_base v) {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                o.local = v.vertex.xyz;
                return o;
            }
            float4 frag(V i):SV_Target {
                float3 n = normalize(i.normal);
                float3 base = tex2D(_MainTex,i.uv).rgb;
                float light = saturate(dot(n, normalize(float3(-.47,.74,.62))));
                float edge = saturate(dot(n, normalize(float3(.86,.6,-.36))));
                float glint = pow(saturate(dot(n,normalize(float3(-.28,.42,1)))),22);
                float grain = sin(175*i.local.y + 3*sin(8*i.local.x + 4*i.local.y));
                float3 rgb = base * (float3(.53,.45,.43) + .81*light + grain*.024);
                rgb += float3(1,.74,.4)*edge*edge*.72 + glint*.105;
                return float4(rgb,1);
            }
            ENDCG
        }
    }
}
