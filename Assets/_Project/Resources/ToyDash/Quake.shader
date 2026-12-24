Shader "ToyDash/Quake"
{
    SubShader
    {
        Tags { "Queue"="Transparent-12" "RenderType"="Transparent" }
        ZWrite Off
        Offset -2,-2
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Radius, _Seed, _Elapsed;
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; float3 eye:TEXCOORD1; };
            V vert(float4 v:POSITION)
            {
                V o;
                o.p=v.xz/_Radius;
                v.y+=.035*(1+sin(dot(v.xz,float2(5,3))+_Elapsed*54));
                o.pos=UnityObjectToClipPos(v);
                o.eye=WorldSpaceViewDir(v);
                return o;
            }
            float2 hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.xx+q.yz)*q.zy);
            }
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i).x,hash(i+float2(1,0)).x,f.x),
                            lerp(hash(i+float2(0,1)).x,hash(i+1).x,f.x),f.y);
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                clip(1.05-r);
                float t=_Elapsed, progress=saturate(1+t/.63);
                float rough=noise(p*31+_Seed)*.7+noise(p*87)*.3;
                float2 q=p*3.8+_Seed+.24*rough+.31*noise(p*11);
                float2 cell=floor(q), f=frac(q);
                float first=9, second=9, id=0;
                [unroll] for(int x=-1;x<=1;x++)
                [unroll] for(int y=-1;y<=1;y++)
                {
                    float2 n=float2(x,y), h=hash(cell+n);
                    float2 d=n+.08+.84*h-f;
                    float dist=dot(d,d);
                    second=min(second,max(first,dist));
                    id=dist<first?h.x:id;
                    first=min(first,dist);
                }
                float seam=sqrt(second)-sqrt(first);
                float growth=smoothstep(r*.58,r*.58+.34,progress+.16*rough);
                float width=growth*(.022+.10*progress*progress);
                float crack=growth*(1-smoothstep(width,width+.025,seam));
                float lip=growth*exp(-abs(seam-width)*28);
                float ring=1-smoothstep(.012,.026,abs(1-r));
                float pulse=1-smoothstep(.005,.024,abs(progress-r));
                float3 stone=float3(.58,.22,.10)*(.56+id*.46+rough*.38);
                float3 hot=float3(1,.32,.035);
                float3 col=lerp(stone,float3(.056,.024,.04),crack);
                col+=hot*(lip*1.3+pulse*.44+ring*1.35+growth*.15);
                float alpha=saturate(.31+.13*progress+.16*id+crack+lip+ring+pulse*.32);
                // Ignite the whole disc on the same beat as the rising column.
                float front=smoothstep(0,.038,t-.009*id);
                float flash=front*(1-smoothstep(.045,.19,t));
                float flow=noise(p*6 + noise(p*13-t*2.8)+t*1.4);
                float heat=saturate(.16+.74*flow+.28*rough+.22*crack);
                float3 lava=lerp(float3(.39,.016,.008),float3(1,.19,.006),smoothstep(.34,.66,heat));
                lava=lerp(lava,float3(1,.91,.34),smoothstep(.68,1,heat));
                lava=lerp(lava,float3(1,.91,.38),flash*(.48+.46*rough));
                col=lerp(col,lava,front)+hot*ring*.65;
                alpha=lerp(alpha,1,front);
                float fade=(1-smoothstep(.33,.63,t))*smoothstep(-.64,-.5,t);
                return half4(col,alpha*fade*(1-smoothstep(1,1.028,r)));
            }
            ENDCG
        }
    }
}
