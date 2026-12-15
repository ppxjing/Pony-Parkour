Shader "ToyDash/StationBaseGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Power;
            float4 _HalfSize;
            struct Varying { float4 pos : SV_POSITION; float3 local : TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                return o;
            }
            float4 frag(Varying i) : SV_Target
            {
                float t = _Time.y;
                float3 gold = float3(1,.49,.055);
                float pulse = .87+.13*sin(3.5*t);
                float3 p = abs(i.local)*2;
                // The floor quad extends one metre past the box on all sides.
                if (_HalfSize.z > .5)
                {
                    float2 outside = max(p.xy*(_HalfSize.xy+1)-_HalfSize.xy,0);
                    float spill = saturate(1-length(outside));
                    return float4(gold*spill*spill*pulse*_Power,0);
                }
                float corner = 1-min(p.x,p.z);
                float rim = 1-p.y;
                float height = i.local.y+.5;
                float edge = exp2(-corner*14)+exp2(-rim*12);
                float stream = exp2(-abs(frac(height*.7-t*.38)-.5)*20);
                float fill = .12+.38*height*height+.24*stream;
                float3 color = gold*(fill+edge*.76) + float3(1,.86,.38)*exp2(-min(rim,corner)*80);
                // Repeat the overhead motif on each vertical face at eye level.
                float u = min(p.x,p.z);
                float v = i.local.y*2 + .52*u - .04*sin(t*3.5);
                float chevron = min(abs(v-.22),abs(v+.015));
                float aa = max(.003,fwidth(v)*.65);
                float mask = (1-smoothstep(.35,.39,u))*(1-step(.9999,p.y));
                float core = 1-smoothstep(.047-aa,.047+aa,chevron);
                color += (float3(1,.87,.42)*core + gold*exp2(-chevron*12))*mask;
                color += gold*.38*exp2(-5*u*u-4*p.y*p.y);
                return float4(color*pulse*_Power,0);
            }
            ENDCG
        }
    }
}
