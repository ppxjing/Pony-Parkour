Shader "ToyDash/StarGlove"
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
            struct Vary { float4 pos:SV_POSITION; half3 color:COLOR; float3 n:TEXCOORD0; float3 eye:TEXCOORD1; };
            Vary vert(appdata_full v)
            {
                Vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.n=UnityObjectToWorldNormal(v.normal);
                o.eye=WorldSpaceViewDir(v.vertex);
                o.color=v.color.rgb;
                return o;
            }
            half4 frag(Vary i):SV_Target
            {
                float3 n=normalize(i.n), eye=normalize(i.eye);
                float3 light=normalize(float3(-.42,.86,-.28)+eye*.55);
                float d=dot(n,light);
                float rim=pow(1-saturate(dot(n,eye)),3);
                float shine=pow(saturate(dot(n,normalize(light+eye))),30);
                half3 c=i.color*lerp(half3(.46,.39,.45),half3(1.13,1.1,1.06),smoothstep(-.6,.95,d));
                c+=half3(1,.84,.51)*shine*.18+half3(.32,.62,.85)*rim*.34;
                c=lerp(c,c*.27,smoothstep(.76,.98,rim));
                return half4(c,1);
            }
            ENDCG
        }
    }
}
