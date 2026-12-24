Shader "ToyDash/LavaJets"
{
    SubShader
    {
        Tags { "Queue"="Transparent-6" "RenderType"="Transparent" }
        ZWrite Off Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Elapsed, _Radius, _Wave;
            float3 _Subject;
            struct V
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float4 flow:TEXCOORD1;
                float3 phase:TEXCOORD2;
            };

            V vert(float4 v:POSITION,float3 uv:TEXCOORD0)
            {
                V o;
                float angle=uv.x, h=uv.y, j=uv.z;
                float2 n=float2(cos(angle),sin(angle));
                float main=1-step(.5,j);
                float seed=frac(j*.618+_Wave*.391);
                float t=max(0,_Elapsed-(1-main)*seed*.14);
                float theta=angle+_Wave*1.7;
                float tongue=sin(theta*7+2*h)+.57*sin(theta*13-h*4)+.34*cos(theta*23);
                float ripple=sin(h*26-t*39+theta*5)+.48*sin(h*47-t*56-theta*9);
                // The leading edge accelerates out of the vent, then the tail follows it upward.
                float rise=1-pow(1-saturate(t/.29),2);
                float sustain=main*smoothstep(.23,.63,t);
                float lift=(1-main)*smoothstep(.26,.58,t);
                rise*=lerp(1,.56+.13*sin(7*t+_Wave)+.07*ripple,sustain);
                float crown=1+.13*tongue+.037*ripple;
                float y=h*rise*crown + lift*(1-h)*.64;
                float height=lerp(7+9*seed,max(24,6*_Radius),main);
                float radius=lerp(.52+seed*.58,_Radius,main);
                float width=1+smoothstep(0,.18,y)*(.095*tongue+.065*ripple-.17);
                width*=1-.36*sustain*smoothstep(0,.16,h)-.53*smoothstep(.38,1,h)-.29*lift;
                // The CPU placed the main rim on the sampled terrain at the warning radius.
                v.xz+=n*radius*(width-main);
                v.y+=height*y-.09;
                if(j<0)
                {
                    // A heaving liquid surface seals the vent below the braided streams.
                    float a=-j*2.39996+_Wave+h*2.6+.48*sin(t*5-j);
                    float2 radial=float2(cos(a),sin(a));
                    if(j> -1.5)
                    {
                        v.xz=n*h*_Radius;
                        v.y=.08+rise*(1-h*h)*min(_Radius,2.2)*(.54+.13*sin(t*13+h*7)+.12*h*ripple);
                        n*=h;
                        y=v.y/height;
                        h=0;
                    }
                    else
                    {
                        float core=step(-2.5,j);
                        float taper=1-.73*smoothstep(.06,.84,h);
                        float spread=lerp(.48,.04,core)*taper;
                        float strand=lerp(.22,.45,core)*(.92+.15*ripple)*taper;
                        v.xz=(radial*spread+n*strand)*_Radius;
                        y*=.43+.35*seed+.1*sin(t*9+j);
                        v.y=height*y+.025;
                    }
                }
                o.pos=UnityObjectToClipPos(v);
                o.world=mul(unity_ObjectToWorld,v).xyz;
                o.flow=float4(n,h,y);
                o.phase=float3(t,main,j);
                return o;
            }

            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 a=floor(p), b=frac(p);
                b=b*b*(3-2*b);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),
                            lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
            }

            half4 frag(V i):SV_Target
            {
                float t=i.phase.x, main=i.phase.y;
                float h=i.flow.z, y=i.flow.w;
                float sustain=main*smoothstep(.23,.63,t);
                float opacity=smoothstep(0,.032,t)*(1-smoothstep(.26,.55,t)*(1-.78*main));
                clip(opacity-.004);
                float2 n=i.flow.xy;
                float2 p=n*9+_Wave*11.2+i.phase.z*2.1;
                float travel=y*16-t*15;
                float curl=noise(p*.63+float2(travel*.26,travel));
                float veins=noise(p*1.8+curl*2.7+float2(.33,1)*travel*1.45);
                float speck=noise(p*4.2+float2(-.9,1)*travel*3);
                float heat=saturate(.20+.61*curl+.42*veins+.16*speck-.42*h);
                float interior=step(i.phase.z,-.5);
                heat+=interior*(-.21+.32*veins);
                float holes=veins*.6+speck*.4;
                float spray=smoothstep(.18,.92,h)+(.73-.51*sustain)*smoothstep(.24,.53,t);
                opacity*=smoothstep(-.12,.07,holes-.64*spray);
                half3 lava=lerp(half3(.46,.017,.004),half3(1,.15,.003),smoothstep(.24,.55,heat));
                lava=lerp(lava,half3(1,.79,.045),smoothstep(.51,.8,heat));
                lava=lerp(lava,half3(1,1,.76),smoothstep(.78,.99,heat));
                lava+=half3(.23,.12,.018)*(1-smoothstep(.0,.11,y));

                // Keep the near face translucent along the sightline to the shepherdess.
                float3 axis=normalize(_Subject-_WorldSpaceCameraPos);
                float3 delta=i.world-_Subject;
                float along=dot(delta,axis);
                float clearance=length(delta-axis*along);
                float nearFace=1-smoothstep(-.35,.2,along);
                float window=1-smoothstep(.35,1.65,clearance);
                opacity*=1-main*nearFace*lerp(.51+.46*window,.83+.16*window,sustain);
                if(i.phase.z<-.5)
                    opacity=i.phase.z> -1.5 ? smoothstep(0,.045,t) :
                        opacity*.69*(1-.86*nearFace*(1-smoothstep(.5,1.6,clearance)));
                return half4(lava,opacity*lerp(.81,.94,main));
            }
            ENDCG
        }
    }
}
