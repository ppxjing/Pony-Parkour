Shader "ToyDash/Dice Preview"
{
    Properties { _MainTex ("Dice Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float3 _FaceCenter, _FaceSize;
            float _Dark;

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 position : TEXCOORD2;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.local = (input.vertex.xyz - _FaceCenter) / max(_FaceSize, .0001);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.position = mul(unity_ObjectToWorld, input.vertex).xyz;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float3 key = normalize(float3(-.5, .9, -.55));
                float3 eye = normalize(_WorldSpaceCameraPos - input.position);
                float diffuse = saturate(dot(n, key));
                float flare = pow(saturate(dot(n, normalize(key + eye))), 28);
                float3 p = input.local;
                float3 a = abs(p);
                float3 face;
                float index;
                if (a.x >= a.y && a.x >= a.z) { face = float3(sign(p.x),0,0); index = p.x > 0 ? 0 : 1; }
                else if (a.y >= a.z) { face = float3(0,sign(p.y),0); index = p.y > 0 ? 2 : 3; }
                else { face = float3(0,0,sign(p.z)); index = p.z > 0 ? 4 : 5; }
                float3 up = abs(face.y) > .5 ? float3(0,0,1) : float3(0,1,0);
                float2 uv = clamp(float2(dot(p,cross(up,-face)),dot(p,up)) + .5,.005,.995);
                uv = (uv + float2(index,1-_Dark)) / float2(8,2);
                fixed3 color = lerp(.05,.97,tex2D(_MainTex, uv).rgb) * (.58 + diffuse * .42) + flare * .23;
                return fixed4(saturate(color), 1);
            }
            ENDCG
        }
    }
}

