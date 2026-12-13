Shader "ToyDash/VacuumFinalBlast"
{
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Blast; // viewport origin, seconds, blue side
            float hash(float2 p)
            {
                float3 q = frac(p.xyx*float3(.1031,.103,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise2(float2 p)
            {
                float2 a=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                            lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            float clouds(float2 p)
            {
                float2x2 m=float2x2(1.69,1.25,-1.25,1.69);
                float n=noise2(p)*.54;
                p=mul(m,p); n+=noise2(p)*.27;
                p=mul(m,p); n+=noise2(p)*.13;
                return n+.06*noise2(mul(m,p));
            }
            half4 frag(v2f_img i) : SV_Target
            {
                float2 uv=i.pos.xy/_ScreenParams.xy;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y=1-uv.y;
                #endif
                float2 aspect=_ScreenParams.xy/max(_ScreenParams.x,_ScreenParams.y);
                float2 p=(uv-_Blast.xy)*aspect;
                float t=_Blast.z;
                float d=length(p);
                float2 dir=p/max(d,.0001);
                float radius=.025+1.21*(1-exp(-5.4*t));
                float front=d/radius;
                float2 q=p/radius-float2(0,t*.23);
                float turbulence=clouds(q*5.8+dir*.8-float2(0,t*2.5));
                float n=clouds(q*12+dir*(turbulence*2.3-2*t));
                float rays=pow(noise2(dir*23),5);
                float fire=1-front+.9*(turbulence-.52)+.8*(n-.5)+.48*rays;
                float heat=saturate(fire*.86+.38*n+.28-1.78*t);
                float3 col=lerp(float3(.12,.045,.10),float3(.78,.065,.012),smoothstep(.04,.32,heat));
                col=lerp(col,float3(1,.45,.015),smoothstep(.29,.56,heat));
                col=lerp(col,float3(1,.94,.26),smoothstep(.53,.81,heat));
                col=lerp(col,float3(1,1,.92),smoothstep(.79,1,heat));
                float alpha=smoothstep(-.1,.08,fire)*(1-smoothstep(.38,.92,t+.34*(.55-n)));
                float ring=1-smoothstep(.002,.034,abs(d-(t*2.75+.03)));
                float3 team=lerp(float3(1,.46,.035),float3(.12,.72,1),_Blast.w);
                float rim=(1-smoothstep(.01,.12,abs(fire)))*(1-smoothstep(.06,.45,t));
                col=lerp(col,team+float3(.1,.14,.18),rim);
                // Radial fragments have different lengths, launch speeds and trails.
                float a=atan2(p.y,p.x+.00001)*31;
                float seed=hash(float2(floor(a),8));
                float trail=saturate(1-abs(frac(a)-.5)*9);
                float tip=(.35+seed*1.65)*(1-exp(-2.7*t));
                float spark=trail*smoothstep(tip-.17,tip,d)*step(d,tip)*step(.28,seed);
                float glow=(1-smoothstep(.01,.21,t))*(.32+1.4*rays);
                float extra=saturate(ring+spark+glow);
                col=lerp(col,float3(1,1,.78),extra);
                return half4(col,max(max(alpha,rim),extra)*(1-smoothstep(.82,1.04,t)));
            }
            ENDCG
        }
    }
}
