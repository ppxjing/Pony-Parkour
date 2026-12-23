Shader "ToyDash/CreatorHeavens"
{
    Properties {
        _Storm ("Storm",2D)="black"{}
        _Closed ("Sleeping",2D)="black"{}
        [PerRendererData] _MainTex ("Awake",2D)="white"{}
        _Body ("Figure",Float)=0
        _Depth ("Depth",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite [_Depth] ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Storm, _Closed;
            float4 _Stage; // aspect, image width in screen heights, time, eyelid opening
            float _Body;
            struct v2f {
                float4 pos:SV_POSITION;
                float3 uv:TEXCOORD0;
                float4 screen:TEXCOORD1;
                float3 normal:TEXCOORD2;

            };
            v2f vert(appdata_base v) {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                // Compress depth only for the 3D figure. Keep self-occlusion and leave
                // the world-space sender canvas in front, even during the camera dive.
                if (_Body>.5) {
                    float depth=_ProjectionParams.y+.32+o.pos.w*.014;
                    o.pos.z=(UNITY_MATRIX_P._m23/depth-UNITY_MATRIX_P._m22)*o.pos.w;
                }
                o.screen=ComputeScreenPos(o.pos);
                o.uv=v.texcoord.xyz;
                o.normal=mul((float3x3)UNITY_MATRIX_IT_MV,v.normal);

                return o;
            }

            float3 face(float2 uv,float t) {
                float2 px=(uv-float2(.5,1))*float2(640,-360);
                float side=sign(px.x);
                float2 eye=float2(px.x-(side>0?38:-33),px.y-(side>0?106:112));
                eye.y+=eye.x*(side>0?.39:-.27);
                float open=_Stage.w;
                float aperture=smoothstep(-1.5,1.5,eye.y-6+open*17);
                float3 asleep=tex2D(_Closed,uv).rgb;
                float3 awake=tex2D(_MainTex,uv).rgb;
                float3 c=lerp(asleep,awake,aperture*open);
                float flash=exp2(-32*(t-3.34)*(t-3.34));
                float bloom=exp2(-dot(eye*float2(.044,.085),eye*float2(.044,.085)));
                float streak=exp2(-abs(eye.y)*.68-abs(eye.x)*.025);
                return c+float3(1,.54,.08)*open*(bloom*(.32+flash)+streak*flash);
            }

            float3 marble(float3 n,float3 uv,float t) {
                n=normalize(n);
                if(n.z<0) n=-n;
                float rim=pow(1-saturate(n.z),2.4);
                float key=saturate(dot(n,normalize(float3(-.46,.75,.29))));
                float back=saturate(dot(n,normalize(float3(.1,-.92,.15))));
                float3 violet=float3(.051,.026,.136);
                float3 p=float3(cos(6.283185*uv.x)*18,uv.y*(uv.z>2.5?90:245),sin(6.283185*uv.x)*18);
                float veins=sin(p.x*.09+p.y*.14+sin(p.z*.086)+.32*sin(p.y*.44+p.x*.18));
                float stars=pow(abs(sin(p.y*1.38+p.x)*cos(p.z*.75+p.x*.77)),40);
                float3 c=violet+float3(.39,.28,.59)*key*key+float3(.42,.17,.08)*back;
                c+=float3(1,.61,.23)*(.49*exp2(-abs(veins)*65)+.3*stars);
                c+=float3(1,.62,.39)*(rim*1.21+pow(key,14)*.3);
                float band=abs(uv.y-.25);
                if(uv.z<2.5 && band<.043)
                    c=lerp(float3(.32,.108,.027),float3(1,.85,.46),saturate(key+rim+exp2(-abs(band-.033)*350)));
                if(uv.z>2.5)
                {
                    float2 nail=(uv.xy-float2(.25,.868))*float2(7.7,10);
                    float plate=1-smoothstep(.81,1,length(nail));
                    c=lerp(c,c*1.27+float3(.21,.125,.21),plate);
                    c+=float3(1,.56,.18)*smoothstep(.73,1,uv.y)*(.3+.94*rim)*smoothstep(4.5,5.3,t);
                }
                return c;
            }

            float4 frag(v2f i):SV_Target {
                float t=_Stage.z;
                float2 screen=i.screen.xy/i.screen.w;
                float2 p=(screen-float2(.5,.605))*float2(abs(UNITY_MATRIX_P._m11/UNITY_MATRIX_P._m00),1);
                float2 uv=p*float2(1,1.77778)/_Stage.y+float2(.5,.69444);
                float edge=abs(uv.x-.5);
                if(edge>.5) uv.x=.5+sign(p.x)*(.375+.125*cos((edge-.5)*8));
                // Fit the upper halo into the extra space above the forehead without
                // sampling the opposite edge of the movie frame.
                uv.y=min(.8,uv.y)+.18*(1-exp(-max(0,uv.y-.8)/.18));
                float banks=smoothstep(.14,.39,abs(uv.x-.5));
                float reach=smoothstep(3.28,5.26,t);
                float2 wind=float2(.014*sin(uv.y*11+t),.009*cos(uv.x*15+t*1.3));
                wind.x*=1-smoothstep(.45,.5,abs(uv.x-.5));
                float2 offset=uv-float2(.5,.74);
                float neck=1-smoothstep(.105,.16,length(offset*float2(1,.45)));
                float2 drift=wind*banks+offset*neck*.13;
                drift.x-=sign(p.x)*reach*.08*banks*(1-smoothstep(.24,.48,uv.y));
                float3 deity=tex2D(_Closed,clamp(uv+drift,.005,.995)).rgb;
                float opening=smoothstep(1.78,2.95,t);
                float2 stormUV=uv+wind;
                stormUV.x-=sign(p.x)*smoothstep(0,.18,abs(uv.x-.5))*(.08*opening+.06*reach);
                float3 clouds=tex2D(_Storm,clamp(stormUV,.005,.995)).rgb;
                float billow=.06*sin(uv.y*13+t)+.026*cos(uv.x*24+uv.y*18+t);
                float reveal=1-smoothstep(opening*.68-.21,opening*.68,edge+billow+.075-.19*reach);
                float shaft=p.x/max(.28,1.13-p.y);
                float rays=.45+.22*sin(shaft*45+t)+.19*sin(shaft*96-1.4*t)+.12*cos(shaft*157+t);
                float flare=exp2(-14*(t-3.34)*(t-3.34))+exp2(-8*(t-5.48)*(t-5.48));
                float beam=exp2(-abs(shaft)*3.8)*smoothstep(.04,.35,-p.y);
                float3 gold=float3(1,.61,.19);
                float veil=smoothstep(.0,.22,screen.y);
                float fade=smoothstep(1.04,1.64,t)*(1-smoothstep(5.31,5.53,t));
                float3 light=gold*beam*(rays+.23)*(.44+flare*1.4+reach*.45)*opening;
                if(_Body>.5) {
                    if(i.uv.z<1.5)
                        deity=face(clamp(i.uv.xy,.005,.995),t);
                    else {
                        float exposed=smoothstep(3.42,3.97,t);
                        clip(exposed-.01);
                        deity=marble(i.normal,i.uv,t);
                        reveal*=exposed;
                        light*=.12;
                    }
                }
                // The lower cloud bank rolls away from the approaching palm.
                float part=smoothstep(3.52,5.16,t);
                float front=(1-smoothstep(.2,.43,uv.y+billow*.62))*(1-part);
                float2 mistUV=float2(.5+abs(p.x)*.49-.12*part,.53+uv.y*.58-.08*part);
                float3 mist=tex2D(_Storm,clamp(mistUV,float2(.59,.28),float2(.98,.9))).rgb;
                float3 c=lerp(clouds,deity,reveal);
                c=lerp(c,mist*float3(1.37,1.04,1.26)+gold*.19,front*opening*.72);
                if(_Body<.5) c=lerp(float3(.17,.115,.245),c,smoothstep(.19,.37,uv.y));
                else veil=1;
                return float4(c*veil+light,veil)*fade;
            }
            ENDCG
        }
    }
}
