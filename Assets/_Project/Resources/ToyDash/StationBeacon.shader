Shader "ToyDash/StationBeacon"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _Brightness;
            struct Varying { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = v.texcoord.xy;
                return o;
            }

            float4 frag(Varying i) : SV_Target
            {
                float t = _Time.y;
                float x = abs(i.p.x-.5)*2;
                float y = i.p.y;
                float pulse = .85+.15*sin(t*3.5);
                float fade = smoothstep(0,.08,y)*(1-smoothstep(.48,1,y));
                float halo = exp2(-6*x*x-18*(y-.2)*(y-.2));
                float shaft = exp2(-9*x) + .32*exp2(-50*abs(x-.16));
                float3 gold = float3(1,.54,.06);
                float3 light = gold*(halo*.84 + shaft*fade)*pulse;
                // A hovering pair of arrowheads remains readable above the ammo label.
                float h = y-.51-.017*sin(t*3.5)-.27*x;
                float aa = max(.002,fwidth(h)*.55);
                float edge = min(abs(h),abs(h-.064));
                float arrow = (1-smoothstep(.021-aa,.021+aa,edge))*(1-smoothstep(.18,.205,x));
                light += float3(1,.93,.52)*arrow*1.6 + gold*exp2(-36*edge)*saturate(1-x*3);
                // Staggered glints rising beside the body.
                float2 grid = i.p*float2(7,4);
                grid.y -= t*.76 + frac(floor(grid.x)*.618)*5;
                float seed = frac(dot(floor(grid),float2(.73,.37)));
                float2 d = abs(frac(grid)-float2(.25+.5*seed,.5));
                float star = saturate(1-6*min(d.x,d.y)-2.7*max(d.x,d.y));
                light += float3(1,.9,.46)*star*star*fade*(1-smoothstep(.68,.97,x))*2;
                return float4(light*_Brightness*smoothstep(0,.04,y),0);
            }
            ENDCG
        }
    }
}
