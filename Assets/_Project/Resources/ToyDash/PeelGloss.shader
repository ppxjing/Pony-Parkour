Shader "ToyDash/PeelGloss"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _PeelBounds;
            struct Output { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 eye:TEXCOORD1; float band:TEXCOORD2; };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.eye = WorldSpaceViewDir(v.vertex);
                o.band = dot((v.vertex.xyz-_PeelBounds.xyz)*_PeelBounds.w,float3(.85,.31,.45));
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                float rim = pow(1-saturate(dot(normalize(i.normal),normalize(i.eye))),3);
                float d = i.band - (frac(_Time.y*.47)*1.65-.82);
                float sweep = exp(-320*d*d) + .45*exp(-1800*(d+.095)*(d+.095));
                return float4(float3(1,.87,.55)*(.29*rim + (.42+.44*rim)*sweep),1);
            }
            ENDCG
        }
    }
}
