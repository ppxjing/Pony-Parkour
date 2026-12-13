Shader "ToyDash/ParcelGate"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Phase, _Burst;

            float oval(float2 p, float2 center, float2 radius)
            {
                return 1-smoothstep(.94,1.02,length((p-center)/radius));
            }

            float badge(float2 p)
            {
                p.x = abs(p.x);
                float wool = max(oval(p,float2(.11,.27),float2(.15,.15)),
                                 oval(p,float2(.26,.19),float2(.11,.12)));
                float head = oval(p,float2(0,-.065),float2(.248,.32));
                float ear = oval(p,float2(.29,.006),float2(.109,.073));
                float face = oval(p,float2(0,-.05),float2(.211,.277));
                float mark = max(wool,max(ear,head-face));
                mark = max(mark,oval(p,float2(.098,-.05),float2(.026,.043)));
                mark = max(mark,oval(p,float2(0,-.223),float2(.04,.029)));
                float x = p.x-.34;
                for(int i=0;i<3;i++)
                {
                    float t = x/(.53-.09*i);
                    float y = .08-.113*i+.22*t*t;
                    float feather = 1-smoothstep(.052,.061,abs(p.y-y)+.048*t*t);
                    mark = max(mark,feather*smoothstep(0,.07,t)*(1-smoothstep(.95,1,t)));
                }
                return mark;
            }

            half4 frag(v2f_img input) : SV_Target
            {
                float2 p = input.uv*2-1;
                float r = length(p);
                float a = atan2(p.y,p.x+.00001);
                float3 amber = float3(1,.32,.025);
                float3 hot = float3(1,.86,.39);
                if (_Burst > .5)
                {
                    float ray = pow(abs(sin(a*13+sin(7*a)*3)),10);
                    float wave = exp(-75*abs(r-.79));
                    float flare = saturate((.77-r)*4)*(.24+ray);
                    return half4((hot*wave+amber*flare)*(1-_Phase),0);
                }
                float spin = a-_Phase*2;
                float edge = r-.78+.017*sin(spin*5)+.014*sin(8*a+_Phase*6);
                float glow = exp(-10*abs(edge));
                float core = exp(-80*abs(edge)) + exp(-180*abs(r-.815))*.8;
                float swirl = pow(saturate(.5+.5*sin(spin*4-r*25)),5);
                float inside = 1-smoothstep(.76,.82,r);
                float marks = smoothstep(.97,1,cos(spin*60))*exp(-55*abs(r-.865));
                float3 color = amber*(glow+inside*(.39+.65*swirl*r)) + hot*(core+marks);
                color += badge(p*float2(1.56,1.02))*float3(1.4,1.16,.6);
                return half4(color,inside*.8);
            }
            ENDCG
        }
    }
}
