Shader "ToyDash/RocketNet"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o;
                float z = v.texcoord.y;
                v.vertex.y *= .84 + .32*z - .31*z*z;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float4 frag(Varying i):SV_Target
            {
                float2 lattice = float2(i.uv.x+i.uv.y,i.uv.x-i.uv.y)*5;
                float2 grid = abs(frac(lattice+.5)-.5)/max(fwidth(lattice),.001);
                float d = min(grid.x,grid.y);
                float r = length(i.uv);
                float rim = (1-r)/max(fwidth(r),.001);
                float wave = exp(-abs(r-frac(_Time.y*2))*14);
                float core = 1-smoothstep(.38,1.3,d);
                float glow = exp(-d*.55);
                float edge = exp(-max(0,rim)*.24);
                float3 col = lerp(float3(.015,.76,.59),float3(.55,1,.96),core);
                col += float3(.95,.65,.09)*edge;
                return float4(col,saturate(.015+.39*core+.21*glow+.79*edge+.14*wave));
            }
            ENDCG
        }
    }
}
