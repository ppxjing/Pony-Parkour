Shader "Hunter/ForestCycle"
{
    Properties { [PerRendererData] _MainTex("Dial",2D)="white" {} _Night("Night",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Night;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p=i.uv-.5;
                float r=length(p);
                fixed4 dial=tex2D(_MainTex,i.uv);
                float right=step(0,p.x);
                float inside=1-smoothstep(.416,.425,r);
                // Carry the two sky colours below the tree line, keeping the rim gold.
                float3 tint=lerp(float3(.008,.155,.084),float3(.009,.076,.19),right);
                dial.rgb+=tint*inside*smoothstep(0,.34,-p.y);
                float gray=dot(dial.rgb,float3(.299,.587,.114));
                dial.rgb=lerp(dial.rgb,gray.xxx*.55,inside*abs(right-_Night));
                float seam=1-smoothstep(.0005,.003,abs(p.x));
                dial.rgb=lerp(dial.rgb,float3(1,.8,.42),seam*inside*.42);
                // Echo the gilded dots from the upper arc around the lower arc.
                float2 top=float2(i.uv.x,.5+abs(p.y));
                float3 sampleTop=tex2D(_MainTex,top).rgb;
                float dots=smoothstep(.34,.62,sampleTop.r)*smoothstep(.373,.389,r)*(1-smoothstep(.402,.415,r));
                dial.rgb=lerp(dial.rgb,float3(1,.81,.38),dots);
                return dial;
            }
            ENDCG
        }
    }
}
