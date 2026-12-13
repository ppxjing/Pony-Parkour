Shader "ToyDash/MidnightTrack"
{
    Properties { _Phase ("Seconds", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Phase, _Tail, _Length, _Entry;
            struct TrackVertex { float4 clip : SV_POSITION; float2 ground : TEXCOORD0; };
            TrackVertex vert(float4 p : POSITION)
            {
                TrackVertex o;
                o.clip = UnityObjectToClipPos(p);
                o.ground = float2(p.x * 4, (p.y + .5) * _Length - _Entry);
                return o;
            }
            half4 frag(TrackVertex i) : SV_Target
            {
                float x = abs(i.ground.x);
                float z = i.ground.y;
                float edge = abs(x - 1.65);
                float pulse = .75 + .25 * sin(12 * _Phase);
                float glow = exp(-edge * 9);
                float rail = abs(x - 1.29);
                float tie = abs(frac(z / .62) - .5);
                float reveal = saturate((_Phase * _Length / .4 - z - _Entry) * 3);
                float sleeper = step(tie,.16) * step(x,1.48) * reveal;
                float railMask = (1 - smoothstep(.05,.085,rail)) * reveal;
                half4 c = half4(.94,.025,.045,.18 * step(x,1.65));
                c = lerp(c,half4(.44,.18,.075,.95),sleeper);
                c = lerp(c,half4(1,.54,.09,1),railMask);
                c.rgb += half3(.6,.5,.2) * railMask * exp(-rail * 50);
                float arrow = abs(frac((z + x * .84 - _Phase * 6.4) / 3.2) - .5);
                float mask = (1 - smoothstep(.048,.063,arrow)) * step(x,.72);
                c = lerp(c,half4(1,.81,.21,1),mask);
                c = lerp(c,half4(1,.025,.035,1),saturate(glow * 2.5 * pulse));
                c.rgb += half3(.8,.35,.21) * exp(-edge * 32);
                c.a *= smoothstep(_Tail, _Tail + .4, z);
                return c;
            }
            ENDCG
        }
    }
}
