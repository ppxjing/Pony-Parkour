Shader "ToyDash/QuakeDust"
{
    SubShader
    {
        Tags { "Queue"="Transparent-8" "RenderType"="Transparent" }
        ZWrite Off Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Elapsed, _Radius, _Landing;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; };
            V vert(float4 v:POSITION,float3 uv:TEXCOORD0)
            {
                V o;
                float id=uv.z;
                if(_Landing>.5)
                {
                    float seed=frac(id*.373+.27);
                    float spin=id*2.39996;
                    float chip=step(51,id);
                    float life=saturate(_Elapsed/(.32+.22*seed));
                    float spread=1-(1-life)*(1-life);
                    float size=lerp((.19+.32*spread)*(.7+seed)*min(1.65,.52+.47*_Radius),.018+.048*seed,chip);
                    v.xz=float2(cos(spin),sin(spin))*(.78*_Radius+spread*(1.2+1.8*seed));
                    v.y=.055+lerp(.32*size+life*(.2+.6*seed),4*life*(1-life)*(.38+seed),chip);
                    float3 puff=UnityObjectToViewPos(v.xyz);
                    puff.xy+=uv.xy*size*float2(1.42-.66*chip,1);
                    o.pos=mul(UNITY_MATRIX_P,float4(puff,1));
                    o.uv=uv.xy;
                    o.data=float4(seed,chip,1-smoothstep(.18,1,life),life);
                    return o;
                }
                if(id<0)
                {
                    float seed=-1-id;
                    float warning=smoothstep(-.61,-.04,_Elapsed+.22*seed);
                    float lift=warning*(.045+.19*seed+.055*sin(_Elapsed*47+seed*18));
                    float tip=smoothstep(-.04,.15,_Elapsed-.07*seed);
                    float fall=saturate((_Elapsed-.085-.18*seed)*3.6);
                    v.y+=lift*(.44+uv.x)+uv.x*(.25*tip-.94*fall)-1.5*fall*fall-.07;
                    v.xz*=1-.19*fall;
                    o.pos=UnityObjectToClipPos(v);
                    o.uv=uv.xy;
                    o.data=float4(seed,-1,warning,fall);
                    return o;
                }
                float a=frac(id*.618+ .35), b=frac(id*.437+.18);
                float rock=step(47,id);
                float t=saturate((_Elapsed+(rock<.5 && frac(id*.337)<.55?.63*a:-.14*b))/(.38+.21*b));
                float size=lerp((.14+.77*t)*(.65+a),.024+.085*b*b,rock);
                v.xz+=normalize(v.xz)*t*(.28+1.85*a);
                v.y+=lerp(t*(.8+b*1.7),4*t*(1-t)*(1.5+a*9.5),rock);
                float3 eye=UnityObjectToViewPos(v.xyz);
                float angle=lerp(t+id,.24*sin(id*3+t*6),rock);
                float s=sin(angle),c=cos(angle);
                eye.xy+=mul(float2x2(c,s,-s,c),uv.xy)*size*_Radius/3.3;
                o.pos=mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv=uv.xy;
                o.data=float4(a,rock,smoothstep(0,.09,t)*(1-smoothstep(.45,1,t)),t);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv;
                float a=i.data.x;
                if(i.data.y<0)
                {
                    float3 rock=lerp(float3(.115,.057,.075),float3(.54,.29,.19),a);
                    rock*=.42+.58*p.y;
                    rock+=float3(1,.45,.12)*smoothstep(.94,1,p.y)*(.21+.5*p.x);
                    rock+=float3(.95,.22,.03)*smoothstep(.87,1,p.y)*(1-smoothstep(.95,1,p.y));
                    return half4(rock,i.data.z);
                }
                float billow=length(p+.13*sin(p.yx*6+a*15)+.054*sin(p*15+a*6));
                if(_Landing>.5)
                {
                    float3 ash=lerp(float3(.23,.125,.10),float3(.96,.73,.49),saturate(.46+.45*p.y+.28*a));
                    ash+=float3(.32,.14,.025)*(1-smoothstep(.0,.4,i.data.w));
                    float opacity=1-smoothstep(.23,.99,billow);
                    return half4(lerp(ash,float3(.21,.09,.052),i.data.y),opacity*i.data.z*.67);
                }
                float dust=(1-smoothstep(.16,1,billow))*.5;
                float edge=length(p*float2(1.22,.52));
                float3 face=lerp(float3(1,.18,.01),float3(1,.95,.35),1-smoothstep(.1,.8,edge));
                float3 col=lerp(float3(.62,.39,.23),float3(1,.85,.6),saturate(.53+p.y*.45+a*.25));
                return half4(lerp(col,face*(.64+a*.65),i.data.y),lerp(dust,1-smoothstep(.48,.95,edge),i.data.y)*i.data.z);
            }
            ENDCG
        }
    }
}
