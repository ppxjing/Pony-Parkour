Shader "ToyDash/CreatorHeavens"
{
    Properties { [PerRendererData] _MainTex ("Texture",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Stage; // viewport relative to seal, time, reveal
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata_base v) {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                return o;
            }
            float hash(float2 p) {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float stars(float2 p,float t,float density) {
                float2 cell=p*density+float2(0,-t*.84);
                float2 id=floor(cell);
                float s=hash(id);
                float2 q=abs(frac(cell)-.18-.64*float2(s,hash(id+5)));
                float glow=1/(1+dot(q,q)*950);
                float crossLight=exp2(-75*min(q.x,q.y)-13*max(q.x,q.y));
                return (glow+crossLight)*smoothstep(.58,.98,s)*(.6+.4*sin(t*4+90*s));
            }
            float4 frag(v2f i):SV_Target {
                float t=_Stage.z, open=_Stage.w;
                float2 p=(i.uv-float2(.5,.715))*_Stage.xy;
                float r=length(p), a=atan2(p.y,p.x+.00001);
                float fade=smoothstep(0,.8,t)*(1-smoothstep(5.65,7.55,t));
                float3 gold=float3(1,.56,.135), ice=float3(.15,.68,1);
                float glow=exp2(-1.65*r*r);
                float rays=pow(abs(sin(19*a+t*.72)+.33*sin(47*a-t*.53))*.75,4);
                rays+=.24*pow(abs(sin(79*a+t)),12);
                float x=p.x/(max(.28,1.24-.28*p.y));
                float shafts=.4+.22*cos(20*x-t)+.18*cos(51*x+t)+.14*cos(87*x+2*t);
                float beam=exp2(-abs(x)*4.2)*(.35+shafts)*(.7+.42*p.y);
                float burst=exp2(-42*(t-2.75)*(t-2.75))+exp2(-35*(t-5.55)*(t-5.55));
                float radius=1.15+max(t-5.15,0)*2.7;
                float arc=abs(r-radius);
                float ring=exp2(-220*arc)+.27*exp2(-35*arc);
                ring+=.65*exp2(-260*abs(r-radius*.95));
                float tick=frac(a*22.91831+t*.42);
                ring+=smoothstep(.94,.99,tick)*(1-smoothstep(.0,.045,arc));
                float petals=abs(r-radius*(.82+.12*cos(12*a-t)));
                ring+=.6*exp2(-180*petals);
                float shine=stars(p,t,5)+.65*stars(p+4,t*1.8,11);
                float band=exp2(-abs(p.y+1.43)*9)*exp2(-abs(p.x)*.95);
                float veil=smoothstep(.11,.30,i.uv.y)*(.94+.06*open);
                float3 c=lerp(float3(.25,.48,.66),float3(.013,.042,.14),smoothstep(.21,.82,i.uv.y))*veil;
                c+=ice*(.35*beam+.13*glow)*fade;
                c+=gold*(rays*.65+.48)*exp2(-r*r*.65)*open;
                c+=float3(1,.81,.42)*(ring*.82*open+shine*fade);
                c+=float3(1,.87,.52)*burst*(.29+glow+exp2(-abs(p.y)*55));
                c+=gold*.75*exp2(-abs(p.y+1.62)*220-abs(p.x)*1.9)*open;
                return float4(c,saturate(veil))*smoothstep(0,.85,t)*(1-smoothstep(5.64,6.38,t));
            }
            ENDCG
        }
    }
}
