Shader "ToyDash/DiscoBeam"
{
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
        _Focus ("Spotlight mode", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            float _Focus;
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                if (_Focus > 4.5 || (_Focus > 2.5 && _Focus < 3.5))
                {
                    // Interpolate physical distance from the axis across both triangles.
                    float width = .06 + .94 * v.texcoord.y;
                    v.vertex.x *= width;
                    v.texcoord.x = (v.texcoord.x * 2 - 1) * width;
                }
                else if (_Focus < .5) v.vertex.x *= 0.1 + v.texcoord.y;
                else if (_Focus < 1.5)
                    v.vertex.x *= 1 - .95 * v.texcoord.y;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float edge = saturate(1 - abs(i.uv.x * 2 - 1));
                if (_Focus > 3.5 && _Focus < 4.5)
                {
                    float r = length(i.uv * 2 - 1);
                    return half4(_Color.rgb, .55 * (1 - smoothstep(.18, 1, r)));
                }
                if (_Focus > 2.5)
                {
                    // Broad haze across the cone, with no bright line along its axis.
                    float t = i.uv.y;
                    float side = saturate(1 - abs(i.uv.x) / (.06 + .94 * t));
                    float haze = smoothstep(0, .64, side) * (.76 + .24 * side);
                    float fade = _Focus > 4.5 ? 1 - smoothstep(.48, 1, t)
                        : (1 - .25 * t) * (1 - smoothstep(.91, 1, t));
                    return half4(_Color.rgb, .36 * haze * fade * smoothstep(.10, .22, t));
                }
                if (_Focus > 1.5)
                {
                    float r = length(i.uv * 2 - 1);
                    float rim = 1 - smoothstep(.012, .055, abs(r - .86));
                    return half4(_Color.rgb, .54 * (1 - smoothstep(.4, 1, r)) + rim * .9);
                }
                if (_Focus > .5)
                {
                    float rim = 1 - smoothstep(0, .13, abs(edge - .13));
                    float core = .28 + .18 * edge + .15 * i.uv.y;
                    return half4(_Color.rgb, smoothstep(0, .13, edge) * (core + .34 * rim));
                }
                return half4(_Color.rgb, edge * edge * (1 - i.uv.y) * .72);
            }
            ENDCG
        }
    }
}
