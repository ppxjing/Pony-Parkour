Shader "ToyDash/Crown D12"
{
    Properties {
        _MainTex ("Numerals",2D)="white"{}
        _Dark ("Obsidian",Float)=0
        _Flash ("Impact",Float)=0
        _Royal ("Royal face",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Dark, _Flash, _Royal, _Combo, _FaceValue;
            struct Varying {float4 pos:SV_POSITION; float2 xy:TEXCOORD0; float2 data:TEXCOORD1; float3 n:TEXCOORD2;};
            Varying vert(appdata_full v)
            {
                Varying o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.xy=v.texcoord.xy;
                o.data=v.texcoord1.xy;
                o.n=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                return o;
            }
            fixed4 frag(Varying i):SV_Target
            {
                float3 n=normalize(i.n);
                float2 p=i.xy;
                float light=saturate(dot(n,normalize(float3(-.46,.68,.78))));
                float fres=pow(1-saturate(n.z),3);
                float gloss=pow(saturate(dot(n,normalize(float3(-.31,.42,1)))),18);
                float3 basalt=float3(.06,.08,.1)+light*.095+gloss*.12;
                float layer=round(i.data.y);
                float3 c=basalt;
                if(layer==1) c+=.08+.12*gloss+.15*_Flash;
                if(layer==2) c*=.5;
                float value=max(round(i.data.x),_Royal);
                float count=value<100?2:value<1000?3:4;
                float2 uv=p/float2(min(.31,.68/count),.386)+float2(.5*count,.45);
                float col=clamp(floor(uv.x),0,count-1);
                float digit=fmod(floor(value/pow(10,count-col-1)+.001),10);
                float2 cell=uv-float2(col,0);
                float2 tile=float2(fmod(digit,4),3-floor(digit/4));
                float4 ink=tex2Dgrad(_MainTex,(tile+clamp(cell,.025,.975))*.25,ddx(uv)*.25,ddy(uv)*.25);
                float mask=step(max(abs(cell.x-.5),abs(cell.y-.5)),.5)*step(layer,.5);
                float3 type=float3(.82,.84,.86);
                // Keep adjacent facets legible but subordinate to the scoring face.
                float front=smoothstep(.42,.94,n.z);
                if (_Combo != 0)
                {
                    float3 tint=lerp(float3(0,.91,1),float3(1,.30,.035),_Dark);
                    // Bevel normals can point forward even on an adjacent facet.
                    front=1-step(.5,abs(i.data.x-_FaceValue));
                    float3 face=_Combo>0 ? tint*(.94+p.y*.32)+.08*gloss : basalt;
                    if(layer==1) face=_Combo>0 ? tint+.62 : basalt+.16;
                    if(layer==2) face=_Combo>0 ? tint : basalt*.5;
                    c=lerp(basalt,face,front);
                    type=lerp(float3(.03,.04,.05),_Combo>0 ? float3(.01,.01,.02) : float3(.82,.84,.86),front);
                }
                c=lerp(c,type,ink.a*mask*(.56+.44*front));
                return float4(c*(.57+.43*saturate(n.z))+fres*basalt*.24,1);
            }
            ENDCG
        }
    }
}
