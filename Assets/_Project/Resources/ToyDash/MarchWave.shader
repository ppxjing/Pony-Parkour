Shader "ToyDash/MarchWave"
{
    SubShader
    {
        Tags { "Queue"="Transparent-12" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float2 ground:TEXCOORD1; };
            V vert(float4 p:POSITION,float3 uv:TEXCOORD0)
            {
                V o;
                o.pos=UnityObjectToClipPos(p);
                o.uv=uv;
                o.ground=mul(unity_ObjectToWorld,p).xz;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.ground;
                float grit=sin(p.x*3.1+p.y*1.4)*sin(p.y*4.7-p.x*1.7);
                float u=i.uv.x+.045*grit;
                float thickness=.09+.14*i.uv.y;
                float crest=1-smoothstep(.02,thickness,abs(u));
                float wake=1-smoothstep(0,.94,abs(u));
                float echo=(1-smoothstep(.008,.065,abs(u+.57+.13*i.uv.y)))*i.uv.y;
                half3 c=lerp(half3(.52,.18,.06),half3(1,.40,.055),wake);
                c=lerp(c,half3(1.45,1.09,.57),crest+.58*echo);
                return half4(c,i.uv.z*saturate(.5*wake+.74*crest+.64*echo));
            }
            ENDCG
        }
    }
}
