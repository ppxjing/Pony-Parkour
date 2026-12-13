Shader "ToyDash/MeadowDouble"
{
    Properties
    {
        _MainTex ("UI", 2D) = "white" {}
        _Glint ("Highlight", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(appdata_base v) {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float _Glint;
            float stroke(float2 p, float2 a, float2 b) {
                float2 ab = b-a;
                return length(p-a-ab*saturate(dot(p-a,ab)/dot(ab,ab)));
            }
            // Rounded hand-drawn multiplication sign, and a 2 with a tangent diagonal.
            float glyph(float2 p) {
                p.x -= p.y*.09;
                float times = stroke(abs(p-float2(-.46,0)),float2(0,0),float2(.197,.197))-.088;
                float2 q = p-float2(.318,.15);
                float arc = (q.y >= 0 || (q.x>0 && q.y>=-1.33333*q.x)) ? abs(length(q)-.197) : 1;
                arc = min(arc,length(q+float2(.197,0)));
                float diag = stroke(p,float2(.4362,-.0076),float2(.104,-.292));
                float base = stroke(p,float2(.104,-.292),float2(.582,-.292));
                return min(times,min(arc,min(diag,base))-.098);
            }
            float4 frag(V input):SV_Target {
                float2 p = (input.uv-.5)*float2(2,1.28)-float2(-.07,.038);
                float d = glyph(p);
                float back = glyph(p+float2(0,.074));
                float aa = max(.001,fwidth(d));
                float3 face = lerp(float3(1,.52,.035),float3(1,.96,.46),saturate(.48+p.y*1.7));
                face += .25*exp(-abs(p.y-.09)*24);
                face += .6*saturate(1-abs(p.x-.35*p.y-_Glint)*5);
                float3 color = float3(.28,.055,.15);
                color = lerp(color,float3(.77,.12,.16),smoothstep(-aa,aa,.072-back));
                color = lerp(color,float3(1,.95,.73),smoothstep(-aa,aa,.062-d));
                color = lerp(color,float3(.93,.32,.045),smoothstep(-aa,aa,.025-d));
                color = lerp(color,face,smoothstep(-aa,aa,-d));
                float alpha = 1-smoothstep(.088-aa,.088+aa,min(d,back));
                return float4(color,alpha);
            }
            ENDCG
        }
    }
}
