Shader "ToyDash/Spring Pulse"
{
    Properties { _Phase ("Phase", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Phase;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy * 2 - 1;
                return output;
            }
            float4 frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv);
                float angle = atan2(input.uv.y, input.uv.x + .00001);
                float edge = .15 + .59 * (1 - pow(1 - _Phase, 3));
                float distanceToRing = abs(radius - edge);
                float sparks = pow(abs(sin(53 * angle + 4 * sin(13 * angle))), 14);
                float rays = sparks * saturate(1 - distanceToRing * (6 + 3 * sin(17 * angle)));
                float halo = exp2(-distanceToRing * 16) + .5 * exp2(-abs(radius - edge * .72) * 25);
                float core = exp2(-distanceToRing * 95) + .6 * exp2(-abs(radius - edge * .72) * 120);
                float3 light = float3(1,.34,.035) * (halo + rays * 1.8) + float3(1,.91,.44) * core * 2;
                return float4(light * (1 - _Phase * _Phase) * saturate((1 - radius) * 10), 1);
            }
            ENDCG
        }
    }
}
