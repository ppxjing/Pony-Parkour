Shader "ToyDash/VacuumInferno"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Age, _Pulse, _Fade;
            float hash(float2 p)
            {
                float3 q = frac(p.xyx*float3(.1031,.103,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise2(float2 p)
            {
                float2 a = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                    lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            half4 frag(v2f_img i) : SV_Target
            {
                float y = i.uv.y;
                float2 uv = float2(i.uv.x*54,y*3-_Age*4);
                uv.x += (noise2(uv*.68)-.5)*2*y;
                float n = noise2(uv)*.61+noise2(uv*2.34)*.27+noise2(uv*5.1)*.12;
                float2 wrap = float2((i.uv.x-1)*54,uv.y);
                wrap.x += (noise2(wrap*.68)-.5)*2*y;
                float other = noise2(wrap)*.61+noise2(wrap*2.34)*.27+noise2(wrap*5.1)*.12;
                n = lerp(n,other,smoothstep(.955,1,i.uv.x));
                float heat = saturate(.46+n*.98-y*1.65+_Pulse*.21);
                float3 rgb = lerp(float3(.88,.025,.003),float3(1,.32,.008),smoothstep(.17,.62,heat));
                rgb = lerp(rgb,float3(1,1,.53),smoothstep(.63,1,heat));
                float alpha = smoothstep(.12,.36,heat);
                return half4(rgb,alpha*_Fade*(1-smoothstep(.74,1,y)));
            }
            ENDCG
        }
    }
}
