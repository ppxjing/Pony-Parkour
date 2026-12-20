Shader "ToyDash/RamStarlight"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Phase;
            struct Output
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 style:TEXCOORD1;
            };
            Output vert(float4 vertex:POSITION)
            {
                float id=vertex.z, t=_Phase.x, pulse=_Phase.y;
                float seed=frac(id*.618034+.12);
                float speed=frac(id*.414214+.28);
                float side=frac(id*.5)<.25 ? 1 : -1;
                float comet=1-step(4,id);
                float star=1-step(26,id);
                float age=frac(seed+t*(.098+.075*speed));
                float a=lerp(-.54,1.42,age);
                float radius=4.13+speed*1.55+.23*sin(5*age+id)+pulse*.87;
                float2 normal=float2(side*cos(a),sin(a));
                float2 tangent=float2(-normal.y,normal.x);
                float2 center=float2(0,8.28)+normal*radius;
                float twinkle=.5+.5*sin(t*(2.1+2.6*speed)+id*7.3);
                float size=lerp(.105,.39,star)*(.67+.56*speed)*(.72+.55*twinkle);
                size*=1+pulse*.54;
                float2 uv=vertex.xy;
                float2 offset=uv*size;
                if(comet>.5)
                {
                    // Local coordinates along the curved wake, in metres.
                    uv=float2(uv.x*.65,uv.y*1.35-.75);
                    offset=normal*uv.x+tangent*uv.y;
                }
                float fade=smoothstep(0,.16,age)*(1-smoothstep(.78,1,age));
                Output o;
                o.pos=UnityObjectToClipPos(float4(center+offset,.45+.63*sin(id),1));
                o.uv=uv;
                o.style=float4(star,comet,fade*(.48+.52*twinkle+pulse*.33),radius);
                if(frac(id*.37)<.36) o.style.w=-radius;
                return o;
            }

            half4 frag(Output i):SV_Target
            {
                float2 p=i.uv;
                float star=i.style.x;
                float wake=0;
                if(i.style.y>.5)
                {
                    float d=abs(length(float2(abs(i.style.w)+p.x,p.y))-abs(i.style.w));
                    float w=saturate(1+p.y*.5);
                    wake=(exp2(-d*36)+.35*exp2(-d*10))*w*w*(1-smoothstep(0,.07,p.y));
                    p*=2;
                }
                float r2=dot(p,p);
                float core=exp2(-r2*lerp(24,88,star));
                float halo=exp2(-r2*6)*.38;
                float crossLight=star*(exp2(-abs(p.x)*34-p.y*p.y*4)+exp2(-abs(p.y)*41-p.x*p.x*7));
                float energy=(core+halo+crossLight+wake)*i.style.z;
                float3 tint=i.style.w<0 ? float3(.08,.95,1) : float3(1,.64,.095);
                float3 light=lerp(tint,float3(1,1,.91),saturate(core+crossLight*.77));
                #ifndef UNITY_COLORSPACE_GAMMA
                light=GammaToLinearSpace(light);
                #endif
                return half4(light*energy*1.36,saturate(energy*.88));
            }
            ENDCG
        }
    }
}
