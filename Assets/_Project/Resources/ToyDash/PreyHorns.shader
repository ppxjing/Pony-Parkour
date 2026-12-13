Shader "ToyDash/PreyHorns"
{
    Properties
    {
        _Root ("Base", Color) = (.26,.035,.105,1)
        _Body ("Curl", Color) = (.95,.155,.085,1)
        _Tip ("Tip", Color) = (1,.76,.36,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Root, _Body, _Tip;
            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
            };
            Varyings vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 colour = lerp(_Root.rgb, _Body.rgb, smoothstep(.02,.55,i.uv.x));
                colour = lerp(colour, _Tip.rgb, smoothstep(.60,.96,i.uv.x));
                half ridge = smoothstep(.0,.21,abs(frac(i.uv.y+.5)-.5));
                half light = saturate(dot(n,half3(-.43,.72,.54)));
                half gloss = pow(saturate(dot(n,half3(-.28,.48,.83))),16);
                colour *= (.54+.53*light)*(.74+.26*ridge);
                colour += _Tip.rgb * (.34*gloss + .13*pow(1-saturate(n.z),3));
                return half4(colour,1);
            }
            ENDCG
        }
    }
}
