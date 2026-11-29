Shader "Toy Dash/Clay Garden Study"
{
    Properties
    {
        _MainTex ("Base Texture", 2D) = "white" {}
        _Color ("Base Tint", Color) = (1,1,1,1)
        _BottomTint ("Bottom Tint", Color) = (0.68,0.53,0.57,1)
        _TopTint ("Top Tint", Color) = (1,0.96,0.87,1)
        _ShadowTint ("Shadow Tint", Color) = (0.63,0.56,0.76,1)
        _HeightRange ("Local Height (minimum, inverse range)", Vector) = (0,1,0,0)
        _Wrap ("Diffuse Wrap", Range(0,0.65)) = 0.35
        _ShadowFill ("Tinted Shadow Fill", Range(0,0.4)) = 0.18
        _Highlight ("Highlight Strength", Range(0,1)) = 0.18
        _Gloss ("Highlight Exponent", Range(4,64)) = 12
        _UpTint ("Upward Facing Tint Weight", Range(0,1)) = 0
        _Pigment ("Pigment Variation", Range(0,0.2)) = 0
        _PigmentScale ("Pigment Frequency", Range(1,24)) = 7
        _StrokeStretch ("Brush Stroke Stretch", Range(1,6)) = 1
        _EdgeGlow ("Warm Light Transition", Range(0,0.25)) = 0
        _RimAmount ("Soft Edge Sheen", Range(0,0.2)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Clay vertex:Vert fullforwardshadows addshadow exclude_path:deferred exclude_path:prepass noforwardadd nometa
        #include "UnityPBSLighting.cginc"

        sampler2D _MainTex;
        half4 _Color, _BottomTint, _TopTint, _ShadowTint;
        float4 _HeightRange;
        half _Wrap, _ShadowFill, _Highlight, _Gloss;
        half _UpTint, _Pigment, _PigmentScale, _StrokeStretch, _EdgeGlow, _RimAmount;

        struct Input
        {
            float2 uv_MainTex;
            float3 localPosition;
            float3 worldNormal;
        };

        void Vert(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input, output);
            output.localPosition = vertex.vertex.xyz;
        }

        float PigmentCell(float2 cell)
        {
            float3 digits = frac(cell.xyx * float3(.1031, .11369, .13787));
            digits += dot(digits, digits.zxy + 19.19);
            return frac((digits.x + digits.y) * digits.z);
        }

        void Surf(Input input, inout SurfaceOutput surface)
        {
            float3 p = input.localPosition;
            half height = saturate((p.y - _HeightRange.x) * _HeightRange.y);
            half upward = saturate(normalize(input.worldNormal).y);
            half tint = smoothstep(0.0h, 1.0h, lerp(height, upward, _UpTint));

            float3 brush = p * _PigmentScale;
            brush.y *= _StrokeStretch;
            float2 field = float2(dot(brush, float3(.85, .22, .30)),
                dot(brush, float3(-.19, .92, .79)));
            float2 cell = floor(field);
            float2 blend = smoothstep(0.0, 1.0, frac(field));
            float baseRow = lerp(PigmentCell(cell), PigmentCell(cell + float2(1,0)), blend.x);
            float nextRow = lerp(PigmentCell(cell + float2(0,1)),
                PigmentCell(cell + float2(1,1)), blend.x);
            half pigment = 1.0h + (lerp(baseRow, nextRow, blend.y) * 2.0h - 1.0h) * _Pigment;
            surface.Albedo = tex2D(_MainTex, input.uv_MainTex).rgb * _Color.rgb
                * lerp(_BottomTint.rgb, _TopTint.rgb, tint) * pigment;
            surface.Alpha = 1;
        }

        half4 LightingClay(SurfaceOutput surface, half3 viewDir, UnityGI gi)
        {
            half facing = dot(surface.Normal, gi.light.dir);
            half diffuse = saturate((facing + _Wrap) / (1.0h + _Wrap));
            half3 halfDir = Unity_SafeNormalize(gi.light.dir + viewDir);
            half highlight = pow(saturate(dot(surface.Normal, halfDir)), _Gloss)
                * _Highlight * saturate(facing * 4.0h);
            half3 indirect = max(gi.indirect.diffuse, _ShadowFill) * _ShadowTint.rgb;
            half transition = saturate(1.0h - abs(facing - .12h) * 2.5h);
            half3 warmEdge = half3(1.0h, .55h, .30h) * transition * transition * _EdgeGlow;
            half rim = 1.0h - saturate(dot(surface.Normal, viewDir));
            half grazing = rim * rim * rim * _RimAmount *
                saturate(dot(surface.Normal, half3(0,1,0)) + .3h);
            half3 direct = gi.light.color * (surface.Albedo * (diffuse + warmEdge) + highlight);
            return half4(surface.Albedo * (indirect + grazing) + direct, 1);
        }

        void LightingClay_GI(SurfaceOutput surface, UnityGIInput data, inout UnityGI gi)
        {
            gi = UnityGI_Base(data, 1.0h, surface.Normal);
        }
        ENDCG
    }
    Fallback "Diffuse"
}


