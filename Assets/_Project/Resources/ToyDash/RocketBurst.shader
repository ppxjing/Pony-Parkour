Shader "ToyDash/RocketBurst"
{
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Beat; // age, layer, accent, final shot
            struct Varying { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy*2-1;
                return o;
            }
            float hash(float n) { return frac(sin(n*73.413+9.31)*4375.17); }
            float band(float d, float w) { return 1-smoothstep(w*.28,w,abs(d)); }
            float4 frag(Varying i) : SV_Target
            {
                float2 p=i.uv;
                float t=_Beat.x;
                float3 hot=float3(1,.28,.018);
                float3 gold=float3(1,.76,.11);
                float3 white=float3(1,1,.84);
                float3 accent=lerp(float3(1,.13,.055),float3(.02,1,.84),_Beat.z);
                float r=length(p);
                float a=atan2(p.y,p.x+.00001);
                float fade=1-smoothstep(.54,1,t);
                // A tapered white filament wrapped in two counter-rotating flame ribbons.
                if (_Beat.y>2.5)
                {
                    float x=p.x*.5+.5;
                    float y=p.y;
                    float turn=x*19-t*15;
                    float coil=sin(turn)*(.65-.4*x);
                    float fire=band(y-coil,.125)+band(y+coil,.085);
                    float core=band(y,.09+.17*x);
                    float glow=exp(-abs(y)*3);
                    return float4(white*core+gold*fire+hot*glow,core*.9+fire*.33)*smoothstep(0,.25,x)*fade;
                }
                if (r>=1) discard;
                float sweep=1-pow(1-t,3);
                if (_Beat.y>1.5)
                {
                    float d=r-.94*sweep;
                    float rim=band(d,.025+.045*(1-t));
                    float echo=band(d+.14,.014)*smoothstep(-.45,.55,sin(7*a+r*12));
                    float wash=exp(-abs(d)*14);
                    return float4(accent*wash*.85+white*rim+gold*echo,.44*rim)*fade;
                }
                // In polar space every flying ember has its own speed, length and taper.
                float sector=(a+UNITY_PI)*8.59437;
                float seed=hash(floor(sector));
                float along=r-(.12+sweep*.85)*(.4+.6*seed);
                float arcDistance=abs(frac(sector)-.5);
                float streak=band(arcDistance,.027+.09*seed)*band(along,.025+.19*(1-t)*seed);
                float sparks=streak*(.7+seed);
                float flare=band(p.y,.014+.028*(1-t))*exp(-r*3);
                float spoke=pow(abs(cos(a*5+.32)),16)*.33+pow(abs(sin(a*8)),24)*.16;
                float radius=(.18+spoke+.045*cos(3*a))*(1-smoothstep(.06,.54,t));
                float core=1-smoothstep(radius*.7,radius+.018,r);
                float glow=exp(-r*6)*(1-smoothstep(.06,.62,t));
                float3 light=white*(core+flare*(1-t))+hot*glow*2.1+gold*sparks;
                float opacity=core;
                if (_Beat.y>.5)
                {
                    // Scalloped, hot-edged smoke opens in the middle as the flock rises.
                    float noise=.049*sin(9*a+t*4)+.031*cos(15*a-3*t)+.016*sin(26*a);
                    float front=(.13+.43*sweep)*(1+noise*1.6);
                    float d=r-front;
                    float holes=smoothstep(-.29,-.16,d-.16*sweep+noise);
                    float cloud=(1-smoothstep(-.02,.025,d))*holes*(1-smoothstep(.29,.74,t));
                    float edge=band(d,.042);
                    float3 smoke=lerp(float3(.26,.047,.07),hot,saturate(.76-t+noise*2));
                    float3 fire=lerp(gold,accent,smoothstep(.2,.57,t));
                    light+=cloud*(smoke+fire*edge)+fire*edge*exp(-3*t);
                    light+=accent*band(r-sweep*.81,.016)*saturate(.42+sin(a*6+t*3))*.9;
                    opacity=saturate(opacity+cloud);
                    // Individual curling smoke lobes drift away from the bright centre.
                    float cell=(a+UNITY_PI)*2.22817;
                    float h=hash(floor(cell));
                    float2 local=float2((frac(cell)-.5)*.31,r-sweep*(.46+.29*h));
                    float curl=length(local)+.009*sin(atan2(local.y,local.x+.0001)*6+t*10);
                    float size=(.04+.11*h)*smoothstep(0,.36,t);
                    float puff=(1-smoothstep(size*.65,size+.005,curl))*smoothstep(.07,.32,t);
                    float ember=band(curl-size,.019);
                    float3 soot=lerp(float3(.18,.065,.12),float3(.86,.39,.13),saturate(.65-4*local.y-t*.6));
                    light=lerp(light,soot+gold*ember*.74,puff*.83);
                    opacity=saturate(opacity+puff*.82);
                }
                return float4(light*(1+.35*_Beat.w),opacity)*fade*(1-smoothstep(.89,1,r));
            }
            ENDCG
        }
    }
}
