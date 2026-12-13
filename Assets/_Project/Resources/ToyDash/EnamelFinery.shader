Shader "ToyDash/EnamelFinery"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings {
                float4 pos : SV_POSITION;
                float4 tint : COLOR;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float3 local : TEXCOORD2;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                float t = _Time.y;
                float3 p = v.vertex.xyz;
                // Motion weights are authored per vertex, keeping the shoulders fixed.
                float3 normal = v.normal;
                if (v.texcoord.x > 0)
                {
                    float angle = sign(p.x) * v.texcoord.x * (.23*sin(t*6.7) + .045*sin(t*13.4));
                    float s, c;
                    sincos(angle,s,c);
                    float2x2 flap = float2x2(c,-s,s,c);
                    float2 shoulder = float2(sign(p.x)*.13,.31);
                    p.xy = shoulder + mul(flap,p.xy-shoulder);
                    normal.xy = mul(flap,normal.xy);
                }
                p.y += v.texcoord.y * .047 * sin(t*7 + p.z*15 + p.x*4);
                o.pos = UnityObjectToClipPos(float4(p,1));
                o.local = p;
                o.normal = UnityObjectToWorldNormal(normal);
                o.view = _WorldSpaceCameraPos - mul(unity_ObjectToWorld,float4(p,1)).xyz;
                o.tint = v.color;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                n *= dot(n,v) < 0 ? -1 : 1;
                float3 key = normalize(float3(-.45,.83,.4) + v*.45);
                float rim = pow(1-saturate(dot(n,v)), 3);
                float gloss = i.tint.a;
                float3 reflection = reflect(-v,n);
                float band = smoothstep(.05,.22,reflection.y) - smoothstep(.27,.46,reflection.y);
                float highlight = pow(saturate(dot(n,normalize(v+key))), 42);
                float sweep = frac(i.local.x*.82 + i.local.y*.51 - _Time.y*.43);
                float shine = pow(saturate(1-abs(sweep-.5)*11),3);
                float3 base = i.tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    base = GammaToLinearSpace(base);
                #endif
                float3 c = base * (.48 + .62*saturate(dot(n,key)) + .22*n.y);
                c += gloss * (highlight*.86 + band*.35*base + shine*.27 + rim*.52);
                c += rim * base * .42;
                return float4(c,1);
            }
            ENDCG
        }
    }
}
