Shader "ToyDash/WolfElement"
{
    Properties { _Arc ("Lightning",Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Arc, _Dusk;
            struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Out vert(appdata_base v)
            {
                Out o;
                o.pos = _Arc > 1.5 ? float4(v.vertex.xy*2,UNITY_NEAR_CLIP_VALUE,1) : UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            half4 frag(Out i):SV_Target
            {
                if (_Arc>1.5)
                {
                    float edge = smoothstep(.05,.64,length(i.uv-.5));
                    return half4(.013,.016,.075,_Dusk*(.39+.58*edge));
                }
                if (_Arc>.5)
                {
                    float r = abs(2*i.uv.y-1);
                    float3 c = lerp(float3(.31,.05,1),float3(.1,.76,1),1-smoothstep(.12,.56,r));
                    c = lerp(float3(.95,1,1),c,smoothstep(.05,.21,r));
                    return half4(c,(1-smoothstep(.05,1,r))*(1-.5*smoothstep(.18,.52,r)));
                }
                float y = i.uv.y;
                float x = i.uv.x*2-1;
                float t = _Time.y*10 + i.pos.x*.021;
                x += y*(.23*sin(8*y-t)+.12*sin(17*y-t*1.23));
                float d = length(float2(x*(1.15+y*.85), (y-.34)*1.19))+.39*y;
                d += .12*y*sin(22*x+t);
                float3 col = lerp(float3(1,.045,.005),float3(1,.48,.01),1-smoothstep(.3,.73,d));
                col = lerp(col,float3(1,1,.5),1-smoothstep(.08,.43,d));
                return half4(col,(1-smoothstep(.61,.95,d))*smoothstep(.02,.22,y)*.92);
            }
            ENDCG
        }
    }
}