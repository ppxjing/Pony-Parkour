Shader "ToyDash/Triple Burst"
{
    Properties { _MainTex ("UI",2D)="white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Age, _Dark, _Lift;
            struct V { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct P { float4 pos:SV_POSITION; float2 xy:TEXCOORD0; float alpha:TEXCOORD1; };
            P vert(V v)
            {
                P o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.xy=(v.uv-.5)*float2(416,304);
                o.alpha=v.color.a;
                return o;
            }
            float4 frag(P i):SV_Target
            {
                float t=_Age;
                float2 p=i.xy;
                float2 q=p*float2(.68,1.13);
                float r=length(q);
                float a=atan2(q.y,q.x+.0001);
                float3 gold=float3(1,.48,.025);
                float3 hot=float3(1,.95,.48);
                float fade=1-smoothstep(75,139,r);
                float wave=exp2(-abs(r-140*(1-exp2(-8*t)))*.25)*(1-smoothstep(.16,.61,t));
                float rays=pow(saturate(.5+.5*sin(a*21+t*3+sin(a*7-t*5)*2)),5);
                float streak=pow(saturate(.5+.5*cos(a*38-t*2)),12);
                float pulse=exp2(-9*t);
                float light=(.55+.54*rays+.34*streak+1.3*pulse)*fade;
                float3 col=lerp(gold,hot,saturate(rays+pulse))*light+wave*hot;
                float alpha=.63*fade+.25*wave;
                // One rotating, expanding spark per angular sector.
                float sector=(a+3.141593)*3.819719;
                float id=floor(sector);
                float h=frac(sin(id*14.57)*1787.21);
                float phase=frac(t*.95+h);
                float2 star=float2((frac(sector)-.5)*r*.26,r-52-75*phase);
                float2 e=abs(star);
                float sparkle=saturate(1-(e.x+e.y+e.x*e.y*2.4)/(6+6*h))*sin(phase*3.14159);
                col+=sparkle*float3(2,1.8,.95);
                alpha+=sparkle;
                // Bevelled pennant with three swept feathers on each side.
                float2 b=p-float2(0,66+_Lift);
                b.y-=.046*b.x;
                float x=abs(b.x);
                float sweep=exp2(-.002*pow(abs(b.x+b.y*.45-350*(frac(t*.86)-.5)),2));
                float3 trim=lerp(gold,hot,saturate(.5+b.y*.03))+sweep*.5;
                float wingX=x-148;
                float wingY=b.y-wingX*.32;
                float feather=floor((wingY+25)/13);
                float wing=min(min(wingX,40+feather*8-wingX),min(wingY+25,14-wingY));
                wing=min(wing,5.6-abs(frac((wingY+25)/13)-.5)*13-.045*wingX);
                float w=smoothstep(-1,1,wing);
                col=lerp(col,trim+smoothstep(0,2,wing)*.26,w);
                alpha=lerp(alpha,1,w);
                float d=min(28-abs(b.y),172-x-abs(b.y)*.56);
                float3 enamel=lerp(float3(.30,.034,.005),float3(.12,.012,.28),_Dark);
                enamel*=.48+.52*smoothstep(-10,23,b.y);
                enamel+=.12*sweep+.24*gold*exp2(-abs(d-6));
                float3 plate=lerp(float3(.14,.03,.015),trim,smoothstep(0,1,d));
                plate=lerp(plate,enamel,smoothstep(3,5,d));
                float cover=smoothstep(-2,-.5,d);
                col=lerp(col,plate,cover);
                alpha=lerp(alpha,1,cover);
                return float4(col,saturate(alpha))*i.alpha;
            }
            ENDCG
        }
    }
}
