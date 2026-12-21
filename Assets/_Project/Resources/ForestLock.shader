Shader "Hunter/LockedPreview"
{
    Properties { [PerRendererData] _MainTex("Portrait",2D)="white" {} }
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
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float gray=dot(tex2D(_MainTex,uv).rgb,float3(.299,.587,.114));
                float2 edge=min(uv,1-uv);
                float alpha=smoothstep(0,.095,edge.x)*smoothstep(0,.037,edge.y);
                float2 p=(uv-float2(.5,.38))*float2(.806,1);
                float r=length(p);
                float3 c=lerp(sqrt(gray.xxx)*.70,float3(.018,.052,.046),.91*(1-smoothstep(.104,.109,r)));
                float ring=1-smoothstep(.001,.004,abs(r-.106));
                float arch=abs(length(float2(p.x,max(0,p.y-.025)))-.03)-.006;
                float body=max(abs(p.x)-.049,abs(p.y+.018)-.034);
                float hole=min(length(p+float2(0,.014))-.011,max(abs(p.x)-.005,abs(p.y+.026)-.012));
                float lockShape=max(min(body,max(arch,-p.y)), -hole);
                float ink=max(ring,1-smoothstep(-.001,.002,lockShape));
                return fixed4(lerp(c,float3(1,.85,.52),ink),alpha);
            }
            ENDCG
        }
    }
}
