Shader "ToyDash/EchoAura"
{
    Properties { _Wave("Wave",Float)=0 _Phase("Phase",Float)=0 _Intensity("Intensity",Float)=1 }
    SubShader
    {
        Tags { "DisableBatching"="True" "Queue"="Transparent+8" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Wave, _Phase, _Intensity;
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            V vert(appdata_base v)
            {
                V o;
                float3 c=UnityObjectToViewPos(float3(0,0,0));
                float size=length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                c.xy+=v.vertex.xy*size;
                o.pos=mul(UNITY_MATRIX_P,float4(c,1));
                o.p=v.texcoord.xy*2-1;
                return o;
            }
            float4 frag(V i):SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                float3 col=0;
                if (_Wave>.5)
                {
                    float t=_Phase;
                    float d=r-(.24+.57*(1-(1-t)*(1-t)));
                    float angle=atan2(p.y,p.x+.00001);
                    float rays=pow(saturate(cos(angle*16+t*3)),12);
                    col=float3(1,.48,.055)*(exp(-abs(d)*17)*.84+rays*exp(-abs(d-.06)*13));
                    col+=float3(1,.95,.52)*(exp(-abs(d)*140)+.6*exp(-abs(d+.085)*100));
                    col*=saturate((1-t)*1.65);
                }
                else
                {
                    float x=abs(p.x);
                    float beat=sin(_Time.y*7+unity_ObjectToWorld._m03);
                    col=float3(.04,.22,.68)*exp(-r*r*6);
                    [unroll] for(int j=0;j<4;j++)
                    {
                        float u=saturate((x-.07)/(.79-.115*j));
                        float y=.02-j*.069+u*u*(.58-.135*j+.14*beat)+u*.12;
                        float w=sin(u*3.14159);
                        float d=abs(p.y-y);
                        col+=lerp(float3(.23,.09,.95),float3(.18,.96,1),u)*
                            (exp(-d*19)*.9+exp(-d*65)*1.7)*w;
                        col+=float3(.75,1,1)*exp(-abs(d-.043*w)*140)*w*.7;
                    }
                    float2 q=abs(float2(x-.71,p.y-.53-.12*beat));
                    col+=float3(.68,1,1)*exp(-min(q.x*110+q.y*12,q.x*17+q.y*110))*2;
                }
                return float4(col*(_Wave>.5 ? _Intensity : .52)*saturate((1-max(abs(p.x),abs(p.y)))*12),0);
            }
            ENDCG
        }
    }
}

