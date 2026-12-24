Shader "ToyDash/Dice Aura"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Motion;
            float _Dark, _Combo;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; float2 p : TEXCOORD0; float alpha : TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.p = v.uv * 2 - 1;
                o.alpha = v.color.a;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float2 p = i.p;
                float r = length(p);
                float phase = _Motion.x * (3 + 5 * _Motion.z) + _Motion.w * 17;
                float a = atan2(p.y,p.x);
                float wave = a * 2 - phase;
                float distortion = sin(wave * 3 + r * 12) * .026 + sin(a * 9 + phase) * .014;
                float orbit = .39 + .09 * sin(wave) + distortion * _Dark;
                float band = abs(r - orbit);
                float arc = exp2(-band * lerp(150,45,_Dark)) * (.55 + .45 * cos(wave));
                float mist = exp2(-band * 15) * (.55 + .45 * sin(wave + distortion * 35));
                float burst = _Motion.y * exp2(-abs(r - .38) * 9);
                float sector = floor((a + UNITY_PI) * (7 / UNITY_PI));
                float seed = frac(sin(sector * 54.3 + _Motion.w) * 413.7);
                float age = frac(seed + _Motion.x * 1.2);
                float2 star = float2(frac((a + UNITY_PI) * (7 / UNITY_PI)) - .5, r - .32 - age * .43);
                float sparkle = (exp2(-abs(star.x)*15 - abs(star.y)*160) +
                    exp2(-abs(star.x)*95 - abs(star.y)*26)) * (1-age) * 2;
                float3 tint = lerp(float3(0,.91,1),float3(1,.30,.035),_Dark);
                if(_Combo<0) return 0;
                if(_Combo>0)
                {
                    float2 d=abs(p)-.17;
                    float edge=length(max(d,0))-.067;
                    return float4(tint,i.alpha*saturate(.84*exp2(-max(0,edge)*24)));
                }
                tint = float3(.46,.53,.6);
                float energy = saturate(_Motion.z * 2 + _Motion.y * .55);
                float3 rgb = tint * (.65 * mist + .45 * burst + arc) + (tint + .5) * (.65 * arc + sparkle);
                rgb *= .22 + .64 * energy;
                return float4(rgb, i.alpha * (1 - smoothstep(.82,1,r)));
            }
            ENDCG
        }
    }
}
