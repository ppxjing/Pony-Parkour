Shader "ToyDash/CharredEarth"
{
    Properties { _MainTex ("Ash", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            Offset -1, -2
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct varyings { float4 pos:SV_POSITION; float2 p:TEXCOORD0; half2 tint:TEXCOORD1; };
            varyings vert(appdata_full v)
            {
                varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = mul(unity_ObjectToWorld,v.vertex).xz;
                o.tint = v.color.ra;
                return o;
            }
            half4 frag(varyings i):SV_Target
            {
                float2 p = i.p;
                half ash = tex2D(_MainTex,p*.079).r;
                half grit = tex2D(_MainTex,p.yx*.63).r;
                half burn = tex2D(_MainTex,p*.21+grit*.024).r;
                half edge = abs(burn-.76);
                half ember = (1-smoothstep(.002,.018,edge))*smoothstep(.79,.91,ash);
                half3 soil = half3(.22,.145,.10)*saturate((ash+grit-1.22)*1.65);
                soil *= .42+.58*smoothstep(.005,.045,edge);
                half3 color = soil + half3(1,.32,.045)*ember;
                if (i.tint.x>.8)
                {
                    half ridge = tex2D(_MainTex,p*.009).r;
                    color = half3(.26,.245,.175)*(ridge*.6+ash*.45+grit*.25);
                    color = lerp(color,half3(.65,.47,.34),smoothstep(155,660,distance(_WorldSpaceCameraPos.xz,p)));
                }
                return half4(color,i.tint.y);
            }
            ENDCG
        }
    }
}
