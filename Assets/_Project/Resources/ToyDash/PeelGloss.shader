Shader "ToyDash/PeelGloss"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _PeelBounds;
            struct Output { float4 pos:SV_POSITION; float3 p:TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = (v.vertex.xyz-_PeelBounds.xyz)*_PeelBounds.w;
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                float3 cell = i.p * 14;
                float seed = frac(sin(dot(floor(cell),float3(17.3,47.1,13.7))) * 4375.5);
                float d = length(frac(cell)-.5);
                float spots = smoothstep(.52,.92,seed)*(1-smoothstep(.12,.47,d));
                float bruise = .5+.25*sin(i.p.x*21+i.p.y*14)+.25*cos(i.p.z*23-i.p.x*9);
                return float4(.105,.065,.012,saturate(.12+.34*bruise*bruise+.78*spots));
            }
            ENDCG
        }
    }
}
