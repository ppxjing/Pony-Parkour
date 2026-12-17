Shader "ToyDash/VacuumArmor"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 pos : SV_POSITION; half4 color : COLOR; };
            Varyings vert(float4 vertex:POSITION, half4 color:COLOR)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(vertex);
                o.color=color;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half pulse = .5+.5*sin(_Time.y*11);
                half3 paint = lerp(i.color.rgb,half3(1,.96,.55),pulse*(1-i.color.a));
                return half4(paint,1);
            }
            ENDCG
        }
    }
}
