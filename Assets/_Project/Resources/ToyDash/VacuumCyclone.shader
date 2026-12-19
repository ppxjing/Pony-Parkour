Shader "ToyDash/VacuumCyclone"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Flow; // age, envelope, intake impulse
            struct Air { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float2 phase:TEXCOORD1; };
            float hash(float x) { return frac(52.982 * frac(x*.06711056)); }

            // Mesh coordinates encode strip progress, side and stream index.
            Air vert(float4 v:POSITION)
            {
                Air o;
                float t=v.x, side=v.y, id=v.z, age=_Flow.x;
                float seed=hash(id*3.17);
                float a,r,h;
                float fade=1;
                if (id<.5)
                {
                    a=t*6.2831853;
                    r=lerp(.455,1.39,(side+1)*.5);
                    h=.026;
                }
                else if (id<16.5)
                {
                    float u=t*t;
                    a=id*2.39996-age*(2.7+seed*1.2)+t*(2.2+seed*1.4);
                    float wave=sin(a*2+age*3+id);
                    float width=(.038+.075*seed)*sin(t*3.14159);
                    r=.459+(.63+.3*seed)*u+width*side;
                    h=.052+t*(.05+.26*hash(id*5.1))+.048*wave*t+side*width*.49;
                }
                else
                {
                    float u=frac(age*(.68+seed*.96)+hash(id*4.91));
                    float d=1-u;
                    float tail=t*(.022+.15*seed*seed)*(.5+.5*u);
                    a=id*2.39996+hash(id*9.45)*.65-3.5*u*u+tail*2.7;
                    r=.47+.91*(1-u*u)+tail*.56;
                    float w=(.003+.013*hash(id*7.83))*(.55+.45*sin(t*3.14159));
                    h=.065+(.04+.32*hash(id*1.32))*d+side*w;
                    r+=side*w*.85;
                    fade=smoothstep(0,.22,u)*smoothstep(0,.12,d);
                }
                r=.46+(r-.46)*_Flow.y;
                o.pos=UnityObjectToClipPos(float3(cos(a)*r,h,sin(a)*r));
                o.uv=float4(t,side,id,fade);
                o.phase=float2(seed,age);
                return o;
            }
            half4 frag(Air i):SV_Target
            {
                float t=i.uv.x, y=i.uv.y, id=i.uv.z, seed=i.phase.x, age=i.phase.y;
                float k=_Flow.y, hit=_Flow.z;
                float3 blue=float3(.015,.34,1), ice=float3(.16,.94,1);
                float3 rgb;
                float alpha;
                if (id<.5)
                {
                    float d=(y+1)*.5;
                    float p=t*6.2831853+age*2.4-d*2.8;
                    float gust=.5+.5*sin(p*5+.45*sin(p*9+age));
                    float ring=exp(-d*18);
                    float ripple=pow(saturate(1-frac(d*2.4+age*1.8)),5);
                    alpha=(ring*.85+(.12+.13*gust+.2*ripple)*(1-d))*smoothstep(0,.045,d);
                    rgb=lerp(blue,ice,ring+gust*.23);
                }
                else if (id<16.5)
                {
                    float x=y+.13*sin(t*21+id+age*4);
                    float core=exp(-abs(x)*12);
                    float body=saturate(1-y*y);
                    float flow=.5+.5*sin(17*t+age*10+id);
                    float edge=exp(-abs(x-.52)*23)*flow;
                    alpha=(body*body*.29+core*.75+edge*.65)*sin(t*3.14159)*(.54+.46*flow);
                    rgb=lerp(blue,ice,.28+seed*.52)+core*.58+edge*.4;
                }
                else
                {
                    alpha=i.uv.w*saturate(1-y*y)*smoothstep(0,.18,t)*(1-t*t);
                    rgb=seed<.17 ? float3(1,.79,.28) : lerp(ice,float3(1,1,1),1-t);
                }
                alpha=saturate(alpha*k*(1+.45*hit));
                return half4(rgb*alpha*(1.28+hit*.28),alpha*.78);
            }
            ENDCG
        }
    }
}
