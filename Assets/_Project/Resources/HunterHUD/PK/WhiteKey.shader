Shader "ToyDash/PushWhiteKey"
{
    Properties { [PerRendererData] _MainTex ("Video", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex { float4 pos:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            Varying vert(Vertex i)
            {
                Varying o;
                o.pos=UnityObjectToClipPos(i.pos);
                o.uv=i.uv;
                o.color=i.color;
                return o;
            }
            float4 frag(Varying i):SV_Target
            {
                float3 rgb=tex2D(_MainTex,i.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb=LinearToGammaSpace(rgb);
                #endif
                float diff=1-min(rgb.r,min(rgb.g,rgb.b));
                // Key only the near-white video backdrop. Cream fleece and faces
                // must reach full opacity before removing white from soft edges.
                float a=smoothstep(.025,.085,diff);
                rgb=saturate(1-(1-rgb)/max(diff,max(.001,a)));
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb=GammaToLinearSpace(rgb);
                #endif
                float2 edge=min(i.uv,1-i.uv);
                return float4(rgb,a*smoothstep(0,.046,min(edge.x,edge.y))*i.color.a);
            }
            ENDCG
        }
    }
}
