Shader "ToyDash/Dice Runner"
{
    Properties { _MainTex ("Coat",2D)="white" {} _Glow ("Rim",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent-20" }
        Pass
        {
            ZTest Always ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Glow;
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; };
            Pixel vert(appdata_base v)
            {
                Pixel o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.normal=mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                return o;
            }
            half4 frag(Pixel p):SV_Target
            {
                float3 n=normalize(p.normal);
                float rim=pow(1-saturate(n.z),2);
                half3 coat=tex2D(_MainTex,p.uv).rgb*(.48+.54*saturate(dot(n,float3(-.4,.7,.58))));
                return half4(lerp(coat,_Glow.rgb*1.5,saturate(.09+1.6*rim)),1);
            }
            ENDCG
        }
    }
}
