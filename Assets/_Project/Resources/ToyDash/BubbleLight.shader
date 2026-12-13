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
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float4 color:COLOR; };
            Varying vert(Input v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }
            float4 frag(Varying i):SV_Target
            {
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
