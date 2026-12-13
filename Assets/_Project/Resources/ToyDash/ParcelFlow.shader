Shader "ToyDash/ParcelFlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Flow { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            Flow vert(appdata_full v)
            {
                Flow o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            half4 frag(Flow i):SV_Target
            {
                float y=abs(i.uv.y*2-1);
                float edge=1-smoothstep(.02,.17,abs(y-.62));
                float core=1-smoothstep(0,.18,y);
                float wave=sin(26*i.uv.x+_Time.y*18);
                return half4(i.tint.rgb*1.65+core*.69,(1-i.uv.x)*(core+.43*edge+.28*(1-y))*(.85+.15*wave));
            }
            ENDCG
        }
    }
}
