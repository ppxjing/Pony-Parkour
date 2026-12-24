Shader "ToyDash/ExpressBeam"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varying vert(float4 p:POSITION)
            {
                Varying o;
                o.uv = float2(p.x*2,p.y+.5);
                o.pos = UnityObjectToClipPos(p);
                return o;
            }
            half4 frag(Varying i):SV_Target
            {
                float t = i.uv.y;
                float x = abs(i.uv.x)/(.14+.86*t);
                float cone = (1-smoothstep(.32,1,x))*(1-t)*(1-t);
                float core = exp2(-x*x*4-t*16);
                return half4(half3(1,.69,.23)*cone*.67 + half3(1,.92,.61)*core,0);
            }
            ENDCG
        }
    }
}
