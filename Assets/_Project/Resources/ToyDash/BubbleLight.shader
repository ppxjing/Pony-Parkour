Shader "ToyDash/Bubble Light"
{
    Properties { _Ocean ("Ocean", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Ocean;
            float _CatchRadius;
            float4 _Surge;
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float4 color:COLOR; };
            Varying vert(Input v)
            {
                Varying o;
                // Project the built-in sphere's vertices onto the exact catch radius.
                if (_CatchRadius > 0) v.vertex.xyz = normalize(v.vertex.xyz) * .5;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }
            float4 frag(Varying i):SV_Target
            {
                if (_CatchRadius > 0)
                {
                    float3 center = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz;
                    float3 eye = _WorldSpaceCameraPos - center;
                    float fade = smoothstep(0, 1.6, length(eye) - _CatchRadius);
                    float3 p = i.world - center;
                    float facing = dot(normalize(p), normalize(eye - p));
                    // The same material draws two-sided water quads. Hide the far hemisphere here.
                    clip(facing);
                    float rim = 1 - smoothstep(.025, .23, facing);
                    float glow = pow(1 - saturate(facing), 3);
                    float t = _Time.y * 1.4;
                    float flow = sin(p.x * 2 + t) + cos(p.z * 2.3 - t) + sin(p.y * 3 - t * 1.2);
                    float lace = 1 - smoothstep(0, .32, abs(flow));
                    float alpha = .36 * rim + .14 * glow + lace * (.018 + .18 * glow);
                    return float4(.18, .78, 1, alpha * fade * _Ocean);
                }
                if (_Surge.x > 0)
                {
                    float2 p = i.uv * (_Surge.x + .5);
                    float t = _Surge.y;
                    float noise = sin(p.x * 5 + t * 8) * cos(p.y * 4 - t * 6)
                                + .45 * sin(p.y * 11 + p.x * 7 + t * 13);
                    float d = _Surge.x - length(p) + .09 * noise;
                    float crest = 1 - smoothstep(.03, .14 + .14*t, abs(d));
                    float glow = 1 - smoothstep(0, .55 + .55*t, abs(d - .12));
                    float wake = d - .38 - 1.45*t + .15*noise;
                    float foam = (1 - smoothstep(.025,.21,abs(wake))) * saturate(.68 + noise);
                    float spray = saturate(noise - .32) * (1 - smoothstep(0,.6,abs(wake + .3)));
                    float3 light = float3(.13,.9,1) * glow * .52
                                 + float3(.8,1,1) * crest + float3(.46,.73,1) * (foam + spray);
                    return float4(light, .31 * (1 - smoothstep(.72,1,t)));
                }
                if (_Ocean > 0)
                {
                    float2 p = i.world.xz * 2.7;
                    float t = _Time.y * .72;
                    p += .55 * sin(p.yx * 1.4 + t) + .32 * cos(p * 2.3 - t);
                    float waves = sin(p.x + t) + sin(p.y - t) + .7 * sin(p.x + p.y + t) + .28 * cos(p.x * 1.7 - p.y * 2.4);
                    float lace = pow(saturate(1 - abs(waves) * .65), 6);
                    return float4(.12, .85, 1, _Ocean * (.022 + .17 * lace));
                }
                float r = length(i.uv);
                float edge = smoothstep(.65,.91,r) * (1-smoothstep(.91,1,r));
                float glow = saturate(1-r);
                float shine = pow(saturate(1-length(i.uv - float2(-.4,.5))), 9);
                float3 pearl = .65 + .35 * cos(float3(0,2,4) + i.uv.x*4 + i.uv.y*3);
                return float4(i.color.rgb * pearl + shine, i.color.a * (edge + .16*glow + shine));
            }
            ENDCG
        }
    }
}
