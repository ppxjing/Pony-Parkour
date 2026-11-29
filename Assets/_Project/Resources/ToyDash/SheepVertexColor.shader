Shader "ToyDash/Sheep Vertex Color"
{
    Properties
    {
        _Color ("Wool tint", Color) = (1, 1, 1, 1)
        _Chasing ("Chasing", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert vertex:ReadVertexColor addshadow

        fixed4 _Color;
        half _Chasing;

        struct Input
        {
            fixed4 vertexColor;
            float3 worldNormal;
        };

        void ReadVertexColor(inout appdata_full vertex, out Input data)
        {
            UNITY_INITIALIZE_OUTPUT(Input, data);
            data.vertexColor = vertex.color;
        }

        void surf(Input input, inout SurfaceOutput output)
        {
            half3 color = input.vertexColor.rgb;
            half lightest = max(color.r, max(color.g, color.b));
            half wool = smoothstep(.76, .94, min(color.r, min(color.g, color.b)));
            // The author used near-black vertex colors for the eyes and lighter gray for the hooves.
            half eye = (1 - smoothstep(.08, .17, lightest)) * _Chasing;
            #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
            #endif
            // Keep the green team accent on top of the wool so adjacent silhouettes stay distinct.
            half teamAccent = wool * smoothstep(.35, .8, normalize(input.worldNormal).y);
            output.Albedo = lerp(color * lerp(half3(1, 1, 1), _Color.rgb, teamAccent), half3(.8, .015, .01), eye);
            output.Emission = half3(.6, .025, .015) * eye;
            output.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
