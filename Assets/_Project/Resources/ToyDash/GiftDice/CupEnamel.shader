Shader "ToyDash/Cup Enamel"
{
    Properties { _Dark ("Dark", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float _Dark;
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 normal:TEXCOORD0;
                float2 uv:TEXCOORD1;
            };
            Varyings Vert(appdata_base v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                o.uv=v.texcoord.xy;
                return o;
            }
            float4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.normal);
                float3 r=reflect(float3(0,0,-1),n);
                float rim=pow(1-saturate(n.z),3);
                float diffuse=.46+.54*saturate(dot(n,float3(-.48,.64,.6)));
                float strip=exp2(-70*pow(abs(r.x+.46-.15*r.y),2));
                float gleam=pow(saturate(dot(r,normalize(float3(.62,.6,.5)))),18);
                float3 spec=(strip*.56+gleam*.85+rim*.34)*float3(1,.94,.83);
                // Blender's palette UV keeps the whole relief in one submesh.
                int k=(int)(i.uv.x*8);
                float3 c;
                if(k==0)
                    c=lerp(float3(.006,.55,.46),float3(.37,.046,.77),_Dark)
                        *diffuse*(.58+.65*i.uv.y)+spec*.48;
                else if(k==1 || k==2)
                {
                    float band=smoothstep(-.26,-.14,r.y)-smoothstep(-.14,.08,r.y);
                    c=lerp(float3(.43,.121,.019),float3(1.18,.66,.145),diffuse-.52*band)
                        +spec+float3(.23,.29,.35)*pow(saturate(r.y),5);
                    if(k==2) c*=.23;
                }
                else if(k==3) c=float3(.035,.005,.019)*diffuse;
                else if(k==4) c=float3(1.15,1.04,.84)*diffuse+spec*.25;
                else if(k==5) c=float3(.022,.009,.036)+spec*.18;
                else c=lerp(float3(.02,1,.78),float3(1,.05,.32),_Dark)*(.35+diffuse)+spec;
                #ifdef UNITY_COLORSPACE_GAMMA
                    c=LinearToGammaSpace(c);
                #endif
                return float4(c,1);
            }
            ENDCG
        }
    }
}
