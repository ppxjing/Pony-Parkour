Shader "ToyDash/ParcelPuff"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Particle
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };
            Particle vert(appdata_full input)
            {
                Particle output;
                output.pos = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy*2-1;
                output.tint = input.color;
                return output;
            }
            half4 frag(Particle input) : SV_Target
            {
                float2 p = input.uv;
                if (input.tint.b < .35)
                {
                    clip(.47-abs(p.x));
                    return input.tint;
                }
                float edge = length(p) + .085*cos(6*atan2(p.y,p.x+.0001));
                half shade = .86+.14*p.y+.1*(1-edge);
                return half4(input.tint.rgb*shade,input.tint.a*(1-smoothstep(.78,.91,edge)));
            }
            ENDCG
        }
    }
}
