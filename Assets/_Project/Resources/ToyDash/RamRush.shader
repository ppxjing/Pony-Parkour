Shader "ToyDash/Ram Rush"
{
    Properties
    {
        _Length ("Lane length", Float) = 12
        _Charge ("Windup", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ EMBER_TRAIL
            #include "UnityCG.cginc"

            float _Charge, _Length;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.tint = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x;
                float y = i.uv.y * 2 - 1;
                float r = abs(y);
                #if defined(EMBER_TRAIL)
                    // Split the wake into a hot filament and two curling wisps.
                    float wave = sin(14*x + _Time.y*15);
                    float filament = 1-smoothstep(.02,.34,abs(y-.18*wave));
                    float wisp = 1-smoothstep(.01,.17,abs(r-.57-.12*wave));
                    float glow = (1-r)*(1-r);
                    half3 fire = lerp(half3(1,.035,.018),i.tint.rgb,filament+.3*wisp);
                    return half4(fire, i.tint.a*saturate(.67*glow+.73*filament+.43*wisp));
                #else
                    float along = x * _Length;
                    float edge = smoothstep(0,.09,min(along,_Length-along))*(1-smoothstep(.91,1,r));
                    float pulse = .5-.5*cos(6.283185*(_Charge+2*_Charge*_Charge));
                    float sweep = 1-smoothstep(.0,.045,abs(x-_Charge));
                    float filled = 1-smoothstep(_Charge,_Charge+.02,x);
                    // The chevrons accelerate towards a fixed arrowhead at the stop point.
                    float phase = along/1.55 + r*.46 - _Charge*(1.8+1.6*_Charge);
                    float d = abs(frac(phase+.5)-.5);
                    float aa = max(.008,fwidth(phase));
                    float arrows = (1-smoothstep(.056,.056+aa,d))*(1-smoothstep(.52,.62,r));
                    float tip = (1-smoothstep(.09,.16,abs(_Length-along-.16-r*.92)))*(1-smoothstep(.69,.74,r));
                    float rails = 1-smoothstep(.018,.055,abs(r-.84));
                    float marks = max(rails,max(tip,arrows*smoothstep(1,1.5,_Length-along)));
                    float tick = smoothstep(.64,.69,r)*(1-smoothstep(.83,.86,r))*
                        (1-smoothstep(.12,.16,abs(frac(along*2+r*.39)-.5)));
                    float halo = exp2(-10*d)*(1-smoothstep(.48,.8,r))*smoothstep(1,1.5,_Length-along);
                    float heat = saturate(.32*pulse+.68*_Charge+sweep);
                    half3 bed = lerp(half3(.48,.008,.035),half3(1,.105,.018),.42*filled+.48*r);
                    half3 gold = lerp(half3(1,.37,.035),half3(1,.98,.63),heat);
                    float opacity = .17+.15*filled+.1*pulse+.28*pow(r,4)+.28*sweep;
                    bed += half3(.45,.16,.025)*(halo+.75*sweep);
                    marks = max(marks,tick*(.32+.6*filled));
                    return half4(lerp(bed,gold,marks),edge*lerp(saturate(opacity+.24*halo),.96,marks));
                #endif
            }
            ENDCG
        }
    }
}
