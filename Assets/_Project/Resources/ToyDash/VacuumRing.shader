Shader "ToyDash/VacuumRing"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Host, _Viewer, _Guides;
            float _Age, _Power;
            float edgeGuide(float2 p, float2 car)
            {
                float2 dir = car / max(.0001,length(car));
                float along = dot(dir,p);
                float lateral = abs(dot(float2(-dir.y,dir.x),p));
                float dashes = (1-smoothstep(.006,.012,lateral))*step(.36,frac(along*18));
                float end = 1-smoothstep(.019,.029,distance(p,dir));
                return max(end,dashes*step(length(car),along)*step(along,1))*smoothstep(.025,.08,length(car));
            }
            half4 frag(v2f_img i) : SV_Target
            {
                float2 p = (i.uv - .5)*2.4;
                float r = length(p);
                float a = atan2(p.y,p.x)/6.2831853;
                float delta = abs(r-1);
                float rim = 1-smoothstep(.005,.011,delta);
                float ticks = step(.84,frac(a*96)) * step(.94,r)*step(r,.983);
                float marks = step(.935,frac(a*16)) * step(.917,r)*step(r,1.018);
                float run = pow(frac(a*4-_Age*.68),6)*step(1.025,r)*step(r,1.038);
                float alert = 1-smoothstep(.16,.48,min(distance(p,_Host.xy),distance(p,_Viewer.xy)));
                float3 gold = lerp(float3(1,.59,.065),float3(1,.042,.01),alert);
                float glow = exp(-delta*42);
                float shape = saturate(rim+ticks+marks+run);
                float3 light = float3(.025,.055,.15);
                light += float3(.02,.22,.7)*exp(-5*distance(p,_Host.xy));
                light += float3(.8,.18,.015)*exp(-5*distance(p,_Viewer.xy));
                float strength = saturate(shape+glow*.68);
                float3 rgb = lerp(light,gold,strength)+rim*.27;
                float blue = edgeGuide(p,_Host.xy)*_Guides.x;
                float orange = edgeGuide(p,_Viewer.xy)*_Guides.y;
                rgb = lerp(rgb,float3(.17,.78,1),blue);
                rgb = lerp(rgb,float3(1,.51,.08),orange);
                strength = max(strength,max(blue,orange));
                return half4(rgb,_Power*max(.44*(1-smoothstep(1,1.19,r)),strength));
            }
            ENDCG
        }
    }
}
