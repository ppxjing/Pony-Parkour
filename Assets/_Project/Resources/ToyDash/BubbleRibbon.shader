Shader "ToyDash/Bubble Ribbon"
{
    Properties { _MainTex ("Portrait", 2D) = "white" {} _Badge ("Badge", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Badge, _Current;
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            Varying vert(appdata_full v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            fixed4 frag(Varying i):SV_Target
            {
                float2 p = i.uv * 2 - 1;
                if (_Current > .5)
                {
                    float core = 1 - smoothstep(.02, .33, abs(p.y));
                    float mist = 1 - smoothstep(.12, 1, abs(p.y));
                    float glint = pow(saturate(cos(24 * i.uv.x + _Time.y * 15)), 8);
                    return fixed4(lerp(i.color.rgb, float3(.94,1,1), core),
                        i.color.a * (.36 * mist + .56 * core + .24 * glint * mist));
                }
                float hue = i.uv.y * .84 + .035 * sin(i.uv.x * 9 - _Time.y * 6);
                if (_Badge > .5) hue = atan2(p.y,p.x) / 6.283 + _Time.y * .4;
                float3 rainbow = .59 + .41 * cos(6.283 * hue + float3(0,-2.094,2.094));
                if (_Badge > .5)
                {
                    float r = length(p);
                    float3 face = tex2D(_MainTex, p * .59 + .5).rgb;
                    float3 ring = lerp(1, rainbow, smoothstep(.84,.91,r));
                    return fixed4(lerp(face,ring,smoothstep(.81,.85,r)),1-smoothstep(.95,1,r));
                }
                return fixed4(rainbow, i.color.a * (1-smoothstep(.72,1,abs(p.y))));
            }
            ENDCG
        }
    }
}
