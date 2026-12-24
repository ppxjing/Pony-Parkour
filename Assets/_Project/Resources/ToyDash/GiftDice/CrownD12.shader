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
            float _Dark, _Flash, _Royal, _Combo;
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
                float band=sin(n.x*7+n.y*13+p.x*2+p.y*3);
                float gloss=pow(saturate(dot(n,normalize(float3(-.31,.42,1)))),18);
                float3 gold=lerp(float3(1,.46,.055),float3(1,.31,.14),_Dark);
                float3 gem=lerp(float3(.02,.64,.77),float3(.94,.03,.34),_Dark);
                float3 enamel=lerp(float3(1,.955,.82),float3(.093,.034,.21),_Dark);
                float3 c=enamel*(.56+.54*light+.21*p.y-.48*dot(p,p));
                c+=lerp(float3(.12,.16,.21),float3(.19,.078,.29),_Dark)*(gloss+.5*fres);
                float layer=round(i.data.y);
                if(layer==1) c=gold*(.38+.57*light+.38*band)+float3(1,.91,.58)*(gloss+.65*pow(saturate(band),6)+_Flash);
                if(layer==2) c=gold*.19;
                if(layer==3) c=gem*(.4+light)+gloss+.22*saturate(band);
                float value=max(round(i.data.x),_Royal);
                float count=value<100?2:value<1000?3:4;
                float2 uv=p/float2(min(.28,.64/count),.338)+float2(.5*count,.45);
                float col=clamp(floor(uv.x),0,count-1);
                float digit=fmod(floor(value/pow(10,count-col-1)+.001),10);
                float2 cell=uv-float2(col,0);
                float2 tile=float2(fmod(digit,4),3-floor(digit/4));
                float4 ink=tex2Dgrad(_MainTex,(tile+clamp(cell,.025,.975))*.25,ddx(uv)*.25,ddy(uv)*.25);
                float mask=step(max(abs(cell.x-.5),abs(cell.y-.5)),.5)*step(layer,.5);
                float3 type=lerp(float3(.11,.042,.12)+.12*ink.rgb,ink.rgb+float3(.24,.16,.095),_Dark);
                // Keep adjacent facets legible but subordinate to the scoring face.
                float front=smoothstep(.42,.94,n.z);
                float crown=saturate(_Combo)*front;
                float sweep=exp2(-90*pow(abs(p.x+p.y*.32-.58*sin(_Time.y*4)),2));
                c=lerp(c,lerp(float3(1,.62,.08),float3(.08,.81,1),step(1.5,_Combo))+.3*p.y+.42*sweep,crown*step(layer,.5));
                type=lerp(type,float3(.145,.035,.035),crown);
                c=lerp(c,type,ink.a*mask*(.56+.44*front));
                return float4(c*(.57+.43*saturate(n.z))+fres*gem*.24,1);
            }
            ENDCG
        }
    }
}
