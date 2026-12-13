Shader "ToyDash/ParcelSpark"
{
    Properties { _Pulse("Pulse", Float)=0  _Phase("Time", Float)=0 _Tint("Tint", Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Phase, _Pulse;
            half4 _Tint;
            struct Spark { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            Spark vert(appdata_base v)
            {
                Spark o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=v.texcoord.xy*2-1;
                return o;
            }
            half4 frag(Spark i):SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                float a=atan2(p.y,p.x+.00001);
                float t=saturate(_Phase);
                if (_Pulse>.5)
                {
                    float band=exp(-32*abs(r-.86));
                    float dash=smoothstep(.16,.28,cos(32*a+8*t))*exp(-90*abs(r-.76));
                    float glint=pow(saturate(cos(8*a-6*t)),24)*exp(-10*abs(r-.84));
                    float fade=smoothstep(0,.08,t)*(1-smoothstep(.65,1,t));
                    return half4(_Tint.rgb*1.55+band*.55,fade*(band+dash*.76+glint*.7));
                }
                float bloom=exp(-7*r)*(1-t);
                float spoke=pow(saturate(cos(a*13+sin(a*5))),22);
                float reach=(.79+.17*sin(7*a))*(1-(1-t)*(1-t));
                float rays=spoke*smoothstep(t*.38,t*.38+.09,r)*(1-smoothstep(reach-.24,reach,r));
                float ring=1-smoothstep(0,.018,abs(r-.56*sqrt(t)));
                float spark=0;
                for(int j=0;j<8;j++)
                {
                    float angle=2.4*j;
                    float2 q=abs(p-float2(cos(angle),sin(angle))*(.52+.33*frac(j*.618))*sqrt(t));
                    spark+=saturate(1-1100*q.x*q.y-8*length(q));
                }
                float power=(2*bloom+1.5*rays+ring*.55+spark*2)*(1-t*t);
                return half4(_Tint.rgb*1.6+power*.33,saturate(power));
            }
            ENDCG
        }
    }
}
