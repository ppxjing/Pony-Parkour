Shader "ToyDash/RamRadiance"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Phase;
            struct Output { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            Output vert(float4 vertex:POSITION)
            {
                Output o;
                o.pos=UnityObjectToClipPos(vertex);
                o.p=vertex.xy-float2(0,8.25);
                return o;
            }

            float shaft(float x,float width)
            {
                float q=x/width;
                return exp2(-q*q);
            }

            half4 frag(Output i):SV_Target
            {
                float2 p=i.p;
                float h=max(0,p.y);
                float t=_Phase.x, burst=_Phase.y;
                float fade=smoothstep(-5.9,-2.0,p.y)*(1-smoothstep(16,25,h))
                          *(1-smoothstep(8,10.9,abs(p.x)));
                // The fine streaks share the central shaft's perspective.
                float x=p.x/(1+.055*h);
                float u=x+.12*sin(.71*t);
                float filament=.82+.13*cos(u*15+.54*t)+.05*cos(u*39-t);
                float core=shaft(u,.82)*filament+.48*shaft(u,.14);
                float beam=core+.31*shaft(x,2.05);
                float sweep=.095*sin(t*.47);
                float left=p.x+h*(.39+sweep)+.84;
                float right=p.x-h*(.49-sweep)-.71;
                float w=.41+.045*h;
                beam+=.51*shaft(left,w)+.38*shaft(left-1.04,w*.29);
                beam+=.45*shaft(right,w)+.29*shaft(right-.87,w*.21);
                beam*=smoothstep(-3,2,p.y)*(.88+.08*sin(t*1.37)+burst*.65);

                // A soft solar corona and moving rays extend past the physical ring.
                float r=length(p);
                float a=atan2(p.y,p.x+.00001);
                float spokes=saturate(.52+.31*cos(a*24-t*.42)+.17*cos(a*43+t*.58));
                float halo=shaft(r-3.9,.24)*.39+shaft(r-3.7,1.24)*.33;
                halo+=spokes*spokes*shaft(r-3.84,2.15+burst)*.56;
                float star=shaft(p.x,.18)*shaft(p.y-3.82,.94)
                          +shaft(p.x,1.62)*shaft(p.y-3.82,.065);
                float energy=(beam+halo*(1+burst*.74)+star)*fade;
                float alpha=1-exp2(-1.36*energy);
                float3 light=lerp(float3(1,.63,.16),float3(1,.98,.76),saturate(energy*.86));
                #ifndef UNITY_COLORSPACE_GAMMA
                light=GammaToLinearSpace(light);
                #endif
                return half4(light*alpha*1.25,alpha);
            }
            ENDCG
        }
    }
}
