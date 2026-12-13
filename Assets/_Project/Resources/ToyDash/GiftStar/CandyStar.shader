Shader "ToyDash/Candy Star"
{
    Properties
    {
        _ModelMin ("Mesh Minimum", Vector) = (-0.5,-0.5,-0.5,0)
        _ModelSize ("Mesh Size", Vector) = (1,1,1,0)
        _MainTex ("Costume", 2D) = "white" {}
        _Costume ("Costume blend", Float) = 0
        _Body ("Feet and inverse height", Vector) = (0,1,0,0)
        _Phase ("Color Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _ModelMin, _ModelSize;
            float _Phase, _Costume;
            float4 _Body;
            sampler2D _MainTex;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 colorPosition : TEXCOORD0;
                float3 worldPosition : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.uv = input.texcoord.xy;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.colorPosition = (input.vertex.xyz - _ModelMin.xyz) / max(_ModelSize.xyz, .0001);
                output.worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.worldNormal = UnityObjectToWorldNormal(input.normal);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float wave = frac(dot(input.colorPosition, float3(.61, .32, .18)) + _Time.y * .65 + _Phase);
                float height = (input.worldPosition.y - _Body.x) * _Body.y;
                if (_Costume > 0)
                    wave = frac(height * 1.12 + _Time.y * .78 + .15 * sin(input.uv.x * 6.28));
                float3 peach = float3(1, .37, .50);
                float3 lemon = float3(1, .88, .25);
                float3 mint = float3(.23, 1, .85);
                float3 color = wave < .3333 ? lerp(peach, lemon, smoothstep(0, .3333, wave)) :
                    wave < .6667 ? lerp(lemon, mint, smoothstep(.3333, .6667, wave)) :
                    lerp(mint, peach, smoothstep(.6667, 1, wave));

                float3 n = normalize(input.worldNormal);
                float3 eye = normalize(_WorldSpaceCameraPos - input.worldPosition);
                float3 key = normalize(float3(-.45, .8, -.4));
                float diffuse = saturate(dot(n, key));
                float edge = pow(1 - saturate(dot(n, eye)), 2.8);
                float sheen = pow(saturate(dot(n, normalize(key + eye))), 22);
                float3 finish = color * (.75 + .25 * diffuse) + edge * float3(.35, .36, .30) + sheen * .5;
                if (_Costume > 0)
                {
                    float3 fabric = tex2D(_MainTex, input.uv).rgb;
                    float mask = smoothstep(0, .18, height + _Body.z * 1.2 - 1);
                    float3 silk = finish * (.8 + .35 * fabric) + edge * float3(1,.72,.32);
                    finish = lerp(fabric, silk, mask * .84);
                }
                return fixed4(saturate(finish), 1);
            }
            ENDCG
        }
    }
}

