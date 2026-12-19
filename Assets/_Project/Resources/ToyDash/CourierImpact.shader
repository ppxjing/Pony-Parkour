Shader "ToyDash/CourierImpact"
{
    Properties { _Age("Seconds", Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Age;
            struct Particle { float4 vertex:POSITION; float2 uv:TEXCOORD0; float2 id:TEXCOORD1; };
            struct Vary { float4 pos:SV_POSITION; float2 p:TEXCOORD0; float4 data:TEXCOORD1; };
            float2 rotate(float2 p,float a)
            {
                float s,c; sincos(a,s,c);
                return float2(c*p.x-s*p.y,s*p.x+c*p.y);
            }
            Vary vert(Particle v)
            {
                Vary o;
                float kind=v.id.x, i=v.id.y;
                float k=frac(.618034*i+.17), h=frac(.381*i*i+.4), side=1-2*fmod(i,2);
                // Decorrelate the stars, fleece and sparks so their trajectories do not coincide.
                k=frac(k+.371*kind);
                h=frac(h+.273*kind);
                float2 p=v.uv*2-1, origin=0, size=1;
                float angle=0, t=0, opacity=1;
                if(kind<.5) // elliptical shock front
                {
                    t=saturate((_Age-.064*i)/.36);
                    float reach=.24+1.78*(1-pow(1-t,3));
                    size=float2(reach,reach*.30);
                    angle=.08-.17*i;
                    opacity=(1-smoothstep(.23,1,t))*smoothstep(0,.055,t);
                }
                else if(kind<1.5) // curls of wool
                {
                    t=saturate((_Age-.012-.068*h)/(.46+.24*k));
                    origin=float2(side*(.29+(1.2+.91*h)*t*(2-t)),(.19+k)*3.95*t-2.85*t*t);
                    size=(.14+.175*h)*(.48+.52*smoothstep(0,.16,t))*(1-.8*t*t);
                    angle=side*(k*4+t*3);
                    opacity=smoothstep(0,.06,t)*(1-smoothstep(.43,1,t));
                }
                else if(kind<2.5) // tapered speed streaks
                {
                    t=saturate((_Age-.035*k)/(.15+.17*h));
                    angle=i*2.39996+.32*h;
                    float2 dir=float2(cos(angle),sin(angle));
                    origin=dir*(.21+(1.08+.95*k)*t*(2-t));
                    origin.y*=dir.y<0?.44:.89;
                    angle=atan2(origin.y,origin.x);
                    size=float2((.36+.33*h)*(1-t),.047+.051*k);
                    opacity=(1-t*t)*smoothstep(0,.09,t);
                }
                else if(kind<3.5) // warm contact flash
                {
                    t=saturate(_Age/.215);
                    size=float2(1.45,1.07)*(.55+.45*(1-pow(1-t,4)));
                    opacity=1-smoothstep(.21,1,t);
                }
                else // tumbling stars and glints
                {
                    t=saturate((_Age-.015-.082*h)/(.46+.27*k));
                    float travel=1-pow(1-t,2);
                    origin=float2(side*(.10+(.42+h*1.64)*travel),(1.10+2.06*k)*travel-1.79*t*t);
                    if(kind>4.5) origin.y-=.86*travel*h;
                    angle=side*(kind<4.5?.44+3.7*t:.36*t);
                    float scale=kind<4.5?.115+.11*h:.045+.115*h;
                    size=scale*(1-.6*t*t)*(.8+.2*cos(18*t+7*i));
                    opacity=smoothstep(0,.115,t)*(1-smoothstep(.55,1,t));
                }
                float2 xy=origin+rotate(p*size*(kind<.5?1:opacity),angle);
                o.pos=UnityObjectToClipPos(float4(xy,0,1));
                o.p=p;
                o.data=float4(kind,t,k,opacity);
                return o;
            }

            half4 frag(Vary i):SV_Target
            {
                float2 p=i.p;
                float kind=i.data.x,t=i.data.y,k=i.data.z;
                float r=length(p);
                float3 gold=float3(1,.48,.025), cream=float3(1,.98,.71), aqua=float3(.12,.98,1);
                float3 col=0; float alpha=0;
                if(kind<.5)
                {
                    float d=abs(r-.88);
                    float sweep=saturate(.65+.62*cos(3*atan2(p.y,p.x+.00001)+t*6));
                    float rim=1-smoothstep(.018,.052,d);
                    float bloom=exp(-16*d)*(1-smoothstep(.90,1,r));
                    float echo=1-smoothstep(.006,.02,abs(r-.78));
                    alpha=(rim+.46*bloom+.68*echo)*sweep;
                    col=(lerp(gold,aqua,step(.5,i.data.z))*bloom+cream*rim+aqua*echo*.84)*sweep;
                }
                else if(kind<1.5)
                {
                    // Overlapping round lobes, with a shaded lower edge and a soft fleece highlight.
                    float edge=min(length(p+float2(.39,.08))-.47,length(p-float2(.06,.29))-.55);
                    edge=min(edge,length(p-float2(.45,-.06))-.44);
                    edge=min(edge,length(p+float2(.04,.32))-.48);
                    alpha=1-smoothstep(-.085,.026,edge);
                    float shade=saturate(.54+.54*p.y-.23*p.x-.31*r-.28*edge);
                    col=lerp(float3(.64,.44,.47),float3(1,.85,.62),smoothstep(.0,.39,shade));
                    col=lerp(col,float3(1,1,.98),smoothstep(.32,.66,shade));
                    col+=.19*exp(-14*abs(edge));
                    col*=alpha;
                }
                else if(kind<2.5)
                {
                    float d=abs(p.y)+abs(p.x-.14)*.83;
                    alpha=1-smoothstep(.72,1,d);
                    col=lerp(k<.75?gold:aqua,cream,1-smoothstep(.14,.67,d))*alpha;
                    col+=.46*gold*exp(-3.5*d);
                }
                else if(kind<3.5)
                {
                    float a=atan2(p.y,p.x+.00001);
                    float ray=pow(saturate(.5+.5*cos(12*a+1.5*sin(5*a))),5);
                    float d=r/(.36+ray*(.27+.21*sin(7*a))+.08*cos(5*a));
                    float flare=1-smoothstep(.72,1,d);
                    float glow=exp(-4*r)*(1-smoothstep(.72,.99,r));
                    alpha=flare+.48*glow;
                    col=lerp(cream,gold,smoothstep(.26,.94,d))*flare+glow*float3(1.4,.82,.21);
                }
                else if(kind<4.5)
                {
                    // Five-pointed stars with a caramel rim and a light-catching top edge.
                    float a=abs(frac(atan2(p.x,p.y+.00001)*.7957747+.5)-.5)*1.256637;
                    float d=r*(cos(a)+1.69*sin(a));
                    alpha=1-smoothstep(.88,.99,d);
                    col=lerp(float3(1,.36,.015),float3(1,.93,.08),smoothstep(-.67,.28,p.y));
                    col=lerp(col,cream,smoothstep(.35,.79,p.y));
                    col=lerp(col,float3(.97,.23,.015),smoothstep(.68,.84,d))*alpha;
                    col+=gold*.48*exp(-3*r);
                }
                else
                {
                    float2 g=abs(p);
                    float star=1-smoothstep(.62,1,g.x+g.y+6*g.x*g.y);
                    float glow=exp(-4*r);
                    alpha=star+.42*glow;
                    col=cream*star+(k<.52?aqua:gold)*glow*1.7;
                }
                return half4(col,saturate(alpha))*i.data.w;
            }
            ENDCG
        }
    }
}
