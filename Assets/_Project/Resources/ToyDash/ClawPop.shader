Shader "ToyDash/ClawPop"
{
    Properties { _Color("Enamel",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex outline
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 outline(appdata_base v):SV_POSITION
            {
                float4 p=UnityObjectToClipPos(v.vertex);
                float2 n=mul((float3x3)UNITY_MATRIX_IT_MV,v.normal).xy;
                p.xy+=n/max(.15,length(n))*min(p.w*2.7,34.0)/_ScreenParams.xy;
                return p;
            }
            half4 frag():SV_Target {return half4(.009,.002,.024,1);}
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 view:TEXCOORD1; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.view=WorldSpaceViewDir(v.vertex);
                return o;
            }
            half3 _Color;
            half4 frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.normal), v=normalize(i.view);
                float3 l=normalize(float3(.55,.9,.32));
                float light=dot(n,l);
                float3 shade=lerp(float3(.43,.27,.61),float3(.79,.69,.95),smoothstep(-.19,-.14,light));
                shade=lerp(shade,1,smoothstep(.44,.48,light));
                float glint=smoothstep(.965,.98,dot(n,normalize(l+v)));
                return half4(_Color*shade+glint*.42,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
