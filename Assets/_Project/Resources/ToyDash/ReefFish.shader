Shader "ToyDash/Reef Fish"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Fade;
            struct Varying { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy * 2 - 1;
                return o;
            }
            float disk(float2 p, float2 radius)
            {
                float2 q = p / radius;
                return 1 - smoothstep(.87, 1, dot(q,q));
            }
            half4 frag(Varying i):SV_Target
            {
                float2 p = i.uv;
                p.y += sin(_Time.y*10 + p.x*4) * .11 * saturate(-p.x);
                float2 q = p - float2(.18,0);
                float body = disk(q,float2(.74,.59));
                float tail = (1-smoothstep(.0,.075,abs(p.y) - (-p.x-.39)*1.12)) * smoothstep(-.99,-.82,p.x);
                float fin = disk(float2(p.x + p.y*.42,p.y-.5),float2(.34,.33));
                float stripe = smoothstep(.76,.91,cos(13*p.x+1.8*p.y*p.y));
                half3 gold = lerp(half3(1,.41,.045),half3(1,.94,.36),saturate(.58-p.y));
                half3 color = lerp(half3(.97,.38,.06),gold,body);
                color = lerp(color,half3(1,.99,.88),stripe*body*.94);
                color = lerp(color,half3(.02,.07,.15),disk(p-float2(.61,.12),float2(.061,.116)));
                return half4(color,max(body,max(tail,fin)) * _Fade);
            }
            ENDCG
        }
    }
}
