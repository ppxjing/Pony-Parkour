Shader "ToyDash/Star Silk"
{
    Properties { _Shape ("Shape", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Shape;
            struct Vertex { float4 pos:POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }
            float4 frag(Pixel i):SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float d = abs(p.y);
                float3 color = i.tint.rgb;
                float core, glow;
                if (_Shape > 3.5)
                {
                    // A tuft with overlapping curls and a warm, softly shaded underside.
                    float tuft = length(p - float2(-.08,.13)) - .54;
                    tuft = min(tuft, length(p - float2(-.47,-.09)) - .37);
                    tuft = min(tuft, length(p - float2(.42,.02)) - .42);
                    tuft = min(tuft, length(p - float2(.06,-.29)) - .39);
                    float aa = max(.065, fwidth(tuft));
                    float alpha = (1-smoothstep(-aa,aa,tuft))*i.tint.a;
                    float light = saturate(.55+p.y*.65-p.x*.23-tuft*.5);
                    return float4(color*lerp(float3(.75,.62,.54),float3(1,.99,.94),light)*alpha,alpha);
                }
                else if (_Shape > 2.5)
                {
                    // Four tapered points, a pearl centre and a soft tinted halo.
                    float2 q = abs(p) * float2(1.22, 1);
                    float star = q.x + q.y + 5 * q.x * q.y;
                    float aa = clamp(fwidth(star), .055, .24);
                    core = 1 - smoothstep(.82-aa, .82+aa, star);
                    float r = length(p);
                    glow = saturate(1-r);
                    glow *= glow;
                    color = lerp(color, float3(1,1,.94), 1-smoothstep(.04,.36,r));
                }
                else if (_Shape > 1.5)
                {
                    float r = length(p);
                    float angle = atan2(p.x, p.y);
                    float edge = .45 + .14 * cos(5 * angle);
                    core = 1 - smoothstep(edge - .07, edge, r);
                    glow = pow(saturate(1-r), 2);
                    color = lerp(color, float3(1,.95,.6), saturate(1-r*3));
                }
                else
                {
                    if (_Shape < .5)
                    {
                        float t = saturate(i.uv.y + .12*sin(i.uv.x*10 - _Time.y*5));
                        color = lerp(float3(1,.22,.53), float3(1,.78,.16), smoothstep(.1,.48,t));
                        color = lerp(color, float3(.12,1,.86), smoothstep(.48,.85,t));
                        core = .59 * (1-smoothstep(.45,1,d)) + .35 * pow(saturate(1-abs(d-.57)),24);
                        glow = pow(saturate(1-d), 3);
                    }
                    else
                    {
                        core = 1-smoothstep(.02,.19,d);
                        glow = pow(saturate(1-d), 3);
                    }
                }
                return float4((color * core + (color+.38)*glow*.55)*i.tint.a, saturate(core)*i.tint.a);
            }
            ENDCG
        }
    }
}
