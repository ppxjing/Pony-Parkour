Shader "ToyDash/FollowerFabric"
{
    Properties { _MainTex ("Shepherd print", 2D) = "white" {} }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            sampler2D _MainTex;
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            Out vert(appdata_full v) {
                Out o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                half3 n=UnityObjectToWorldNormal(v.normal);
                half light=saturate(dot(n,_WorldSpaceLightPos0.xyz));
                o.tint=half4(v.color.rgb*(.68h+.38h*light+.12h*n.y),v.color.a);
                return o;
            }
            fixed4 frag(Out i):SV_Target {
                return fixed4(i.tint.rgb*lerp(1.0,tex2D(_MainTex,i.uv).rgb,i.tint.a),1);
            }
            ENDCG
        }
    }
}
