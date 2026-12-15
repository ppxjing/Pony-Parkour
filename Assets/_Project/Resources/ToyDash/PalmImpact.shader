Shader "ToyDash/PalmImpact"
{
    Properties { _Age("Seconds from contact",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+25" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Age;
            struct Vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            Vary vert(appdata_base v)
            {
                Vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy*2-1;
                return o;
            }
            float ink(float dist,float width)
            {
                return 1-smoothstep(width,width+.006,abs(dist));
            }
            half4 frag(Vary i):SV_Target
            {
                float2 p=i.uv;
                float t=saturate(_Age/.49);
                float r=length(p);
                float a=atan2(p.y,p.x+.00001);
                float3 honey=float3(1,.42,.025), mint=float3(.075,.94,1), hot=float3(1,.98,.68);
                // Three tapered brush strokes trace the backswing.
                if(_Age<0)
                {
                    float s=saturate(1+_Age/.205);
                    float x=p.x+.96;
                    float u=saturate(x/(.18+.83*s*s));
                    float y=p.y-.38*(1-x)*(1-x)-.04;
                    float tail=smoothstep(.0,.64,u)*(1-smoothstep(.76,1,u));
                    float w=tail*.033;
                    float gold=ink(y-.22,w)+ink(y+.17,w*.42);
                    float blue=ink(y+.34,w*.64);
                    float alpha=saturate(gold+blue)*tail*smoothstep(0,.38,s);
                    return half4(lerp(honey+hot*ink(y-.22,w*.33),mint,blue),1)*alpha;
                }
                float ease=1-pow(1-t,3);
                float fade=1-smoothstep(.32,1,t);
                float spoke=pow(saturate(.5+.5*cos(13*a+1.9*sin(5*a))),6);
                float flash=1-smoothstep(.04,.37,t);
                float radius=(.15+.32*ease)*(1+.9*spoke);
                float pop=(1-smoothstep(radius,radius+.01,r))*flash;
                float core=(1-smoothstep(.0,.35,r))*flash;
                float ring=ink(r-.09-.61*ease,.016*(1-t))*saturate(.6+.65*cos(3*a+5*t))*fade;
                float echo=ink(r-.065-.55*ease,.007)*(1-smoothstep(.2,.62,t));
                float ray=ink(r-.18-.56*ease,.115*(1-t))*spoke*fade*(1-smoothstep(.23,.5,t));
                // Fold into eight sectors, scatter alternating four-point glints.
                float sector=floor(a*1.2732395+.5);
                float angle=sector*.785398;
                float2 axis=float2(cos(angle),sin(angle));
                float2 q=float2(dot(p,axis),dot(p,float2(-axis.y,axis.x)));
                float k=.5+.5*cos(3.14159*sector);
                q-=float2(.12+ease*(.71-.22*k),.09*sin(sector*7+3*t));
                float starSize=(.071+.037*k)*fade*smoothstep(.0,.18,t);
                float2 g=abs(q);
                float star=(1-smoothstep(starSize,starSize+.008,g.x+g.y+33*g.x*g.y))*fade;
                float3 c=pop*lerp(hot,honey,smoothstep(.07,radius,r))+core*hot;
                c+=ring*mint+echo*hot+ray*honey+star*lerp(hot,mint,k);
                float alpha=saturate(pop+ring+echo+ray+star+core);
                return half4(c,alpha)*(1-smoothstep(.94,1,r));
            }
            ENDCG
        }
    }
}
