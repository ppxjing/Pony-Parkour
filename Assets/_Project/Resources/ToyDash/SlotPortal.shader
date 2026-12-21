Shader "ToyDash/SlotPortal"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Flow;
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            V vert(appdata_base v)
            {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = v.texcoord.xy*2-1;
                return o;
            }
            float4 frag(V i):SV_Target
            {
                float t = _Flow.x*_Flow.y;
                float gain = saturate(_Flow.y);
                float2 p = i.p;
                float3 ink = lerp(float3(.32,.035,.95),float3(.98,.26,.015),gain);
                float3 fire = lerp(float3(1,.19,.66),float3(1,.84,.18),gain);
                float3 hot = lerp(float3(1,.82,1),float3(1,1,.8),gain);
                if (_Flow.w > 1.5)
                {
                    // UV y runs from the flock to the portal. Reverse the moving highlights on loss.
                    float y = p.y*.5+.5;
                    float envelope = sin(y*3.141593);
                    float x = p.x/(.16+.77*envelope);
                    float twist = y*8+t*10;
                    float lanes = abs(abs(x)-(.58+.19*sin(twist)));
                    float streak = pow(saturate(.5+.5*cos(y*19+t*59+abs(x)*4)),4);
                    float filaments = exp(-lanes*74)+.46*exp(-abs(lanes-.11)*95);
                    float trail = exp(-lanes*11);
                    float sparks = pow(saturate(cos(x*42+sin(twist))),14)
                        *pow(saturate(cos(y*29+t*86+sin(x*16)*4)),6);
                    float3 energy = ink*trail*.55 + (fire+hot*streak)*filaments
                        + hot*sparks*1.6;
                    float fade = smoothstep(0,.14,y)*(1-smoothstep(.78,.98,y))*(1-smoothstep(.82,1,abs(x)));
                    return float4(energy*fade*_Flow.z,0);
                }
                if (_Flow.w > 0) t *= 2.1;
                p.y -= p.x*.16*_Flow.y;
                float r = length(p);
                float a = atan2(p.y,p.x+.00001);
                // Photon ring and light bending around the central shadow.
                float core = .275+.009*sin(t*9);
                float edge = r-core;
                float mask = smoothstep(-.015,.006,edge);
                float spin = a*3-r*23+t*7;
                float strands = .5+.5*sin(spin+.5*sin(5*a+t*4));
                float3 light = ink*exp(-abs(edge)*6)*(.45+strands*.7);
                light += fire*exp(-abs(edge)*23)+hot*1.7*exp(-abs(edge)*120);
                light += fire*exp(-abs(edge-.075-.018*sin(spin))*90)*strands;
                // An inclined accretion disk crosses in front only on the near side.
                float2 q = p*float2(1,4.4);
                float d = length(q);
                float phi = atan2(q.y,q.x+.00001);
                float band = sin(69*d+4*phi-13*t+.65*sin(phi*7+t*5));
                float disc = smoothstep(.29,.44,d)*(1-smoothstep(.52,.98,d));
                disc *= lerp(mask,1,smoothstep(.015,.09,-p.y));
                light += disc*(ink*.65+fire*(.6+.36*band)+hot*pow(saturate(band),8));
                float dust = pow(saturate(cos(19*a+6*r-t*6)),18)*pow(saturate(cos(22*r-t*9)),6);
                light += hot*dust*smoothstep(.31,.48,r);
                float wave = frac(t*1.35);
                float shock = exp(-abs(r-.36-.57*wave)*88)*sin(wave*3.141593);
                float rays = pow(saturate(cos(a*27+spin*.32)),12);
                light += _Flow.w*(fire*shock*(.38+rays)+ink*rays*exp(-abs(r-.48)*7));
                float alpha = (1-smoothstep(core,core+.18,r))*.99;
                float3 shadow = float3(.012,.004,.035)*(1-mask);
                return float4(shadow+light*(1-smoothstep(.79,1,r)),alpha)*_Flow.z;
            }
            ENDCG
        }
    }
}
