Shader "ToyDash/LavaBurn"
{
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" }
        ZWrite Off Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Elapsed, _Body, _Heat, _Smoke;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 data:TEXCOORD1; };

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

            V vert(float4 v:POSITION,float3 uv:TEXCOORD0)
            {
                V o;
                // Draw soot first, then incandescent gas and finally drifting sparks.
                float id=uv.z, smoke=1-step(30,id), spark=step(158,id);
                float seed=hash(float2(id,7)), angle=id*2.399963;
                float life=frac(_Elapsed*(.92+seed*.83-.42*smoke)+hash(float2(id,1)));
                float y=lerp(frac(id*.4271)*1.94-.97,.48+.46*seed,smoke);
                float2 n=float2(cos(angle),sin(angle));
                v.xz=n*(1.065*sqrt(1-y*y)+life*(.095+.32*smoke+.46*spark));
                v.y=y+life*(.18+1.85*smoke+2.2*spark);
                float h=uv.y*.5+.5;
                float height=(.62+seed*.98)*(.45+.55*_Heat);
                float halfWidth=.25+.19*seed;
                height=lerp(height,1.2+life,smoke);
                halfWidth=lerp(halfWidth,.43+.46*life,smoke);
                height=lerp(height,.04+.16*seed,spark);
                halfWidth=lerp(halfWidth,.008+.018*seed,spark);
                float sway=sin(6*life+angle)+.35*sin(9*_Elapsed+2*angle);
                v.y+=(h-.14-.31*smoke)*height;
                v.xz+=n*(.13*h+.21*life*smoke);
                float3 eye=UnityObjectToViewPos(v.xyz);
                float scale=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                eye.x+=scale*(uv.x*halfWidth+sway*.16*h*height+.24*life*smoke);
                float front=saturate((eye.z-UnityObjectToViewPos(float3(0,0,0)).z)/scale);
                float fade=saturate(sin(life*3.14159)*1.45);
                fade*=lerp(_Heat,_Smoke,max(smoke,spark));
                fade*=1-front*lerp(.48,.86,_Body);
                fade*=1-_Body*step(.29,hash(float2(id,43)));
                o.pos=mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv=float2(uv.x,h);
                o.data=float4(seed,fade,smoke,spark);
                return o;
            }

            half4 frag(V i):SV_Target
            {
                clip(i.data.y-.006);
                float2 uv=i.uv;
                float seed=i.data.x, h=uv.y;
                if(i.data.w>.5)
                {
                    float d=length(float2(uv.x,h*2-1));
                    return half4(1,.32+.67*seed,.08,i.data.y*(1-smoothstep(.12,1,d)));
                }
                float2 p=float2(uv.x*1.5,h*3.3-_Elapsed*(3.6+seed*1.8))+seed*119;
                float bend=noise(p*.74)-.5;
                p.x+=1.3*bend;
                float density=.52*noise(p)+.27*noise(p*2.17+9)+.14*noise(p*4.68)+.07*noise(p*9.7);
                float edge=(1-smoothstep(.62,1,abs(uv.x)))*smoothstep(0,.18,h)*(1-smoothstep(.73,1,h));
                if(i.data.z>.5)
                {
                    float soot=saturate(1-length(float2(uv.x,h*2-1))+density-.5);
                    return half4(lerp(half3(.075,.052,.045),half3(.37,.31,.27),density),
                                 soot*edge*i.data.y*.29);
                }
                float width=abs(uv.x+.67*h*bend);
                float temp=saturate(.76+1.48*(density-.5)-.69*h-.56*width);
                half3 col=lerp(half3(.68,.038,.002),half3(1,.32,.012),smoothstep(.08,.48,temp));
                col=lerp(col,half3(1.25,.88,.18),smoothstep(.43,.73,temp));
                col=lerp(col,half3(1.38,1.15,.82),smoothstep(.68,.94,temp));
                return half4(col,edge*i.data.y*smoothstep(.095,.41,temp));
            }
            ENDCG
        }
    }
}
