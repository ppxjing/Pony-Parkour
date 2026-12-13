Shader "ToyDash/ClawInk"
{
    Properties { _Badge ("Badge",Float)=0 _Gold ("Gold",Float)=0 _Count ("Fill",Float)=0 _Flash ("Flash",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Badge,_Gold,_Count,_Flash;
            float shape(float d,float aa){ return 1-smoothstep(-aa,aa,d); }
            half4 frag(v2f_img i):SV_Target
            {
                float2 p=(i.uv-.5)*2;
                float t=_Time.y;
                float3 ink=float3(.016,.004,.045);
                float3 pink=lerp(float3(.97,.012,.26),float3(1,.21,.005),_Gold);
                float3 pop=lerp(float3(.49,1,.035),float3(1,.78,.025),_Gold);
                if(_Badge>.5)
                {
                    // A printed chevron with a small offset shadow.
                    float d=max(abs(p.x)-.8,abs(p.y-abs(p.x)*.72+.29)-.25);
                    float aa=max(.025,fwidth(p.y)*.55);
                    float3 c=lerp(ink,pop,shape(d,aa));
                    return half4(c,shape(d-.19,aa));
                }
                p*=1.32;
                float r=length(p);
                float aa=max(.002,fwidth(r)*.55);
                float a=atan2(p.y,p.x+.000001)/6.2831853;
                float beat=sin(t*5);
                float full=step(.999,_Count);
                float3 accent=lerp(float3(.53,.16,1),pop,max(_Gold,saturate(_Count*5)));
                float2 grid=frac(p*22)-.5;
                float dots=shape(length(grid)-.26,aa*15);
                float4 c=float4(.12,.016,.32,shape(r-.99,aa)*(.045+(.17+dots*.21)*smoothstep(.51,.98,r)));
                float band=abs(r-1);
                float phase=frac(a*8-t*.23);
                float dash=shape(abs(phase-.5)-.39,aa*1.3);
                float3 paint=lerp(pink,accent,step(.5,frac(a*4-t*.115)));
                paint=lerp(paint,1,_Flash);
                // Keep the heavy gold outline centred on the catch boundary.
                float outerWidth=lerp(.059,.118,_Gold);
                float paintWidth=lerp(.029,.092,_Gold);
                float3 rim=lerp(ink,paint,shape(band-paintWidth,aa)*dash);
                c=lerp(c,float4(rim,1),shape(band-outerWidth,aa));
                // Counter-rotating inner speed lines.
                float streak=frac(a*3+t*.42);
                float arc=shape(abs(r-lerp(.898,.839,_Gold))-.022*streak,aa)*smoothstep(.12,.55,streak);
                c=lerp(c,float4(accent,1),arc);
                float bulbs=length(float2(frac(a*32-t*.7)-.5,(r-lerp(1.12,1.179,_Gold))*4.5));
                c=lerp(c,float4(ink,1),shape(bulbs-.19,aa*4));
                c=lerp(c,float4(pop,1),shape(bulbs-.115,aa*4));
                // Four inward-facing comic darts.
                float2 q=float2(min(abs(p.x),abs(p.y)),max(abs(p.x),abs(p.y)));
                float dart=max(q.x-.117,abs(q.y-.946-.024*beat-q.x*.94)-.066);
                c=lerp(c,float4(ink,1),shape(dart-.035,aa));
                c=lerp(c,float4(accent,1),shape(dart,aa));
                float2 s=abs(abs(p)-lerp(.825,.866,_Gold));
                float star=min(s.x,s.y)*2.7+max(s.x,s.y)-.087-.031*beat;
                float shine=max(_Gold,full);
                c=lerp(c,float4(ink,1),shine*shape(star-.043,aa));
                c=lerp(c,float4(pop,1),shine*shape(star,aa));
                return c;
            }
            ENDCG
        }
    }
}
