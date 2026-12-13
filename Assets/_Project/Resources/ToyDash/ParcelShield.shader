Shader "ToyDash/ParcelShield"
{
    Properties { _Power("Energy", Float)=1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Power;
            struct Shell { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 eye:TEXCOORD1; float2 uv:TEXCOORD2; };
            Shell vert(appdata_full v)
            {
                Shell o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.eye=WorldSpaceViewDir(v.vertex);
                o.uv=v.texcoord.xy;
                return o;
            }
            half4 frag(Shell i):SV_Target
            {
                float rim=pow(1-saturate(dot(normalize(i.normal),normalize(i.eye))),2.3);
                float2 p=i.uv*float2(20,17.32051);
                float2 grid=float2(1,1.732051);
                float2 a=frac(p/grid)*grid-grid*.5;
                float2 b=frac(p/grid+.5)*grid-grid*.5;
                float2 q=abs(dot(a,a)<dot(b,b)?a:b);
                float border=max(q.x,dot(q,float2(.5,.866025)));
                float lines=smoothstep(.464,.497,border);
                float scan=pow(saturate(.5+.5*cos(i.uv.y*14-_Time.y*5)),7);
                float energy=.055+rim*1.7+lines*(.14+scan*.47+rim)+.09*scan;
                return half4(1.6,.69+.36*rim,.075+.38*rim,saturate(energy*_Power));
            }
            ENDCG
        }
    }
}
