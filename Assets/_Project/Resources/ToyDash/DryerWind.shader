Shader "ToyDash/DryerWind"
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
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float d = abs(i.uv.y * 2 - 1);
                if (i.color.r > .9)
                {
                    float x = i.uv.x;
                    float width = pow(saturate(sin(3.14159*x)),.72);
                    float vane = 1-smoothstep(width-.14,width,d);
                    float ribs = .75+.25*cos(66*x-6*d);
                    return half4(i.color.rgb,i.color.a*max(vane*ribs,1-smoothstep(.02,.08,d)));
                }
                float core = 1 - smoothstep(.06,.32,d);
                float halo = 1 - smoothstep(.08,1,d);
                return half4(lerp(i.color.rgb,1,core*.78), i.color.a*(.51*halo+.49*core));
            }
            ENDCG
        }
    }
}
