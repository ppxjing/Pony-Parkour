Shader "Hunter/LockedPreview"
{
    Properties
    {
        [PerRendererData] _MainTex("Portrait",2D)="white" {}
        _Required("Wins required", Float)=1
        _Earned("Wins earned", Float)=0
    }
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
            float4 _MainTex_TexelSize;
            float _Required, _Earned;
            float trophy(float2 q)
            {
                q.x=abs(q.x);
                float cup=max(q.x-(.58+.31*q.y),abs(q.y-.33)-.55);
                float handles=max(abs(length(q-float2(.61,.49))-.34)-.09, .18-q.y);
                float stem=max(q.x-.12,abs(q.y+.41)-.34);
                float base=max(q.x-.51,abs(q.y+.79)-.12);
                return min(min(cup,handles),min(stem,base));
            }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv=i.uv;
                float3 portrait=tex2D(_MainTex,uv).rgb;
                float2 edge=min(uv,1-uv);
                float alpha=smoothstep(0,.095,edge.x)*smoothstep(0,.037,edge.y);
                if(_Earned>=_Required) return fixed4(portrait,alpha);
                float gray=dot(portrait,float3(.299,.587,.114));
                float2 p=(uv-float2(.5,.38))*float2(_MainTex_TexelSize.z*_MainTex_TexelSize.y,1);
                float r=length(p);
                float3 c=lerp(sqrt(gray.xxx)*.70,float3(.018,.052,.046),.91*(1-smoothstep(.104,.109,r)));
                float ring=1-smoothstep(.001,.004,abs(r-.106));
                float arch=abs(length(float2(p.x,max(0,p.y-.025)))-.03)-.006;
                float body=max(abs(p.x)-.049,abs(p.y+.018)-.034);
                float hole=min(length(p+float2(0,.014))-.011,max(abs(p.x)-.005,abs(p.y+.026)-.012));
                float lockShape=max(min(body,max(arch,-p.y)), -hole);
                float ink=max(ring,1-smoothstep(-.001,.002,lockShape));
                float3 gold=float3(1,.85,.52);
                c=lerp(c,gold,ink);
                float2 q=(p+float2(0,.19))/.045;
                float slot=clamp(floor(q.x/2.64+_Required*.5),0,_Required-1);
                float earned=step(slot+1,_Earned);
                q.x-=2.64*(slot-.5*(_Required-1));
                float d=trophy(q);
                c=lerp(c,float3(.02,.06,.05),1-smoothstep(.12,.24,d));
                float rim=1-smoothstep(.05,.16,abs(d));
                return fixed4(lerp(c,gold,max(rim,earned*step(d,0))),alpha);
            }
            ENDCG
        }
    }
}
