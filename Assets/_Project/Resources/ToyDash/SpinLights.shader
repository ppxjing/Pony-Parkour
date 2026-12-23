Shader "ToyDash/SpinLights"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _CabinetRect;
            float4 _Spots[3], _Show;
            struct V { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            V vert(appdata_base v)
            {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = _CabinetRect.xy+(v.texcoord.xy-.5)*_CabinetRect.zw;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half3 tint = lerp(half3(.77,.56,1),half3(1,.81,.44),_Show.z);
                float pool = 0, light = 0;
                [unroll] for(int j=0;j<3;j++)
                {
                    float4 spot = _Spots[j];
                    float d = length(i.p-spot.xy)/spot.z;
                    float disc = 1-smoothstep(.89,1.03,d);
                    float halo = 1-smoothstep(.77,1.48,d);
                    float hit = saturate(spot.w);
                    float brightness = spot.w<0 ? .43 : .09+.17*hit;
                    pool = max(pool,disc+.26*halo);
                    light += brightness*(disc*.74+halo*.26)
                        + (.32+.28*hit)*exp2(-abs(d-.96)*32);
                }
                float shade = _Show.y*(1-saturate(pool))*(1-.39*_Show.w);
                return half4(tint*min(light,.73)+half3(.043,.024,.09)*shade,shade)*_Show.x;
            }
            ENDCG
        }
    }
}
