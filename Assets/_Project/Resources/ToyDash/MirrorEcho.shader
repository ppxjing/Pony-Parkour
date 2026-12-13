Shader "ToyDash/MirrorEcho"
{
    Properties { _MainTex ("Costume", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct V { float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 eye:TEXCOORD1; float2 uv:TEXCOORD2; float h:TEXCOORD3; };
            V vert(appdata_base i)
            {
                V o;
                o.pos=UnityObjectToClipPos(i.vertex);
                o.n=UnityObjectToWorldNormal(i.normal);
                o.eye=WorldSpaceViewDir(i.vertex);
                o.uv=i.texcoord.xy;
                o.h=mul(unity_ObjectToWorld,i.vertex).y;
                return o;
            }
            float4 frag(V i):SV_Target
            {
                float3 n=normalize(i.n);
                float edge=pow(1-saturate(dot(n,normalize(i.eye))),2);
                float light=saturate(dot(n,float3(-.45,.8,.33))*.55+.45);
                float ink=dot(tex2D(_MainTex,i.uv).rgb,float3(.3,.55,.15));
                float band=pow(saturate(cos(i.h*5-_Time.y*6)),22);
                float3 c=lerp(float3(.018,.075,.36),float3(.08,.64,1),(.38+.62*ink)*light);
                return float4(c+float3(.65,1,1.4)*(edge*1.7+band*.15),.82+.18*edge);
            }
            ENDCG
        }
    }
}
