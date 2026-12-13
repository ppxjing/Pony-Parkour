Shader "ToyDash/Magnet Range"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Pulse, _Fade;
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 position : TEXCOORD1;
            };
            Varyings vert(appdata_base input)
            {
                Varyings output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.position = mul(unity_ObjectToWorld, input.vertex).xyz;
                return output;
            }
            float4 frag(Varyings input, float face : VFACE) : SV_Target
            {
                float3 eye = normalize(_WorldSpaceCameraPos - input.position);
                float3 normal = normalize(input.normal);
                float facing = abs(dot(normal, eye));
                float rim = exp2(-facing * 7);
                float angle = atan2(normal.z, normal.x + .00001);
                float time = _Time.y;
                float latitude = normal.y + .12 * sin(angle * 2 + time * 2);
                float band = abs(latitude + .16);
                float orbit = exp2(-band * 105) * pow(.5 + .5 * cos(3 * angle - time * 4), 3);
                float wave = exp2(-abs(normal.y + .65 - _Pulse * 1.65) * 39) * (1 - _Pulse);
                float2 cell = float2(angle * 8, normal.y * 15);
                float seed = dot(floor(cell),float2(72.3,31.7));
                float2 jitter = frac(sin(float2(seed,seed+3.7))*4393.13);
                float2 offset = abs(frac(cell) - .25 - jitter * .5);
                float sparkle = exp2(-min(offset.x,offset.y)*60 - max(offset.x,offset.y)*8);
                sparkle *= pow(saturate(sin(jitter.x * 31 + time*4)),12);
                float3 light = float3(.025,.51,1) * (rim * .85 + wave * .9 + .014);
                light += float3(.42,1,1) * (exp2(-facing * 22) + orbit + sparkle * 1.4);
                return float4(light * _Fade * (face > 0 ? 1 : .55),1);
            }
            ENDCG
        }
    }
}
