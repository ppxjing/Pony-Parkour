Shader "ToyDash/LandingGuide"
{
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Guide; // RGB accent and visibility
            struct Varying { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = (v.texcoord.xy - .5) * 2.32;
                return o;
            }

            float4 frag(Varying i) : SV_Target
            {
                float2 p = abs(i.p);
                float r = length(p);
                float aa = clamp(fwidth(r)*.65,.002,.045);
                float d = abs(r-1);
                float axis = min(p.x,p.y);
                float gap = smoothstep(.06,.09,axis);
                float arc = (1-smoothstep(.014-aa,.014+aa,d))*gap;
                float angle = atan2(i.p.y,i.p.x+.00001);
                float sweep = pow(saturate(.5+.5*cos(angle*3-_Time.y*2)),6);
                float pulse = .5+.5*sin(_Time.y*4);
                float ticks = smoothstep(.52,.88,cos(angle*32)) * gap
                            * (1-smoothstep(.014-aa,.014+aa,abs(r-.918)));
                // Four inward chevrons keep the perimeter legible even on pale floors.
                float edge = abs(max(p.x,p.y)-.91-.028*pulse-axis*.84);
                float arrow = (1-smoothstep(.034-aa,.034+aa,edge))
                            * (1-smoothstep(.085,.11,axis));
                float glow = exp2(-d*24);
                float wash = saturate(1-d*3.5)*step(r,1);
                float marks = saturate(arc+arrow+ticks*.8);
                float3 ink = _Guide.rgb;
                float3 core = lerp(ink,float3(1,1,.96),.26+.64*sweep+.24*arrow);
                float3 rgb = core*marks + ink*(glow*(.32+.23*pulse)+wash*.14);
                float alpha = saturate(marks+glow*.54+wash*.19);
                return float4(rgb,alpha)*_Guide.a;
            }
            ENDCG
        }
    }
}
