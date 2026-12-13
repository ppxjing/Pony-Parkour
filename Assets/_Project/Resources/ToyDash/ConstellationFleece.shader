Shader "ToyDash/ConstellationFleece"
{
    Properties {
        _MainTex ("Sheep", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Color;
            struct Varyings {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
            };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = _WorldSpaceCameraPos - mul(unity_ObjectToWorld,v.vertex).xyz;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 original = tex2D(_MainTex,i.uv).rgb;
                float3 n = normalize(i.normal);
                float3 eye = normalize(i.view);
                float light = saturate(dot(n,normalize(eye*.55 + float3(-.4,.8,.28))));
                float rim = pow(1-saturate(dot(n,eye)),2.5);
                float3 sampleColor = original;
                #ifndef UNITY_COLORSPACE_GAMMA
                    sampleColor = LinearToGammaSpace(original);
                #endif
                float wool = smoothstep(.53,.82,sampleColor.b) * (1-smoothstep(.08,.23,sampleColor.r-sampleColor.b));
                float cloud = .5+.5*sin(i.uv.y*38 + sin(i.uv.x*31+_Time.y*.7)*1.7 + _Time.y*.42);
                float3 sky = lerp(float3(.23,.11,.69),float3(.75,.37,1),cloud);
                sky = lerp(sky,float3(.31,.94,1),saturate(rim*1.4));
                float2 p = i.uv*62;
                float seed = frac(sin(dot(floor(p),float2(127.1,311.7)))*4375.545);
                float2 d = abs(frac(p)-.5);
                float sparkle = saturate(1-length(d)*5) + saturate(1-min(d.x,d.y)*24)*saturate(1-max(d.x,d.y)*2.6);
                sparkle *= step(.65,seed)*(.6+.4*sin(_Time.y*4+seed*62));
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky = GammaToLinearSpace(sky);
                #endif
                float3 color = lerp(original*_Color.rgb, sky, wool)*(.62+.49*light);
                return float4(color + rim*.13 + wool*sparkle,1);
            }
            ENDCG
        }
    }
}
