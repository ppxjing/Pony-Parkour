Shader "ToyDash/Reef Fish"
{
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float _SwimTime;
            struct FishVertex
            {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varying
            {
                float4 clip:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 region:TEXCOORD2;
                float3 world:TEXCOORD3;
            };
            Varying vert(FishVertex v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varying o;
                o.local = v.vertex.xyz;
                o.region = v.uv;
                float z = v.vertex.z;
                float beat = _SwimTime * (8 + v.uv.y * .85) + z * 5 + v.uv.y * 2.4;
                float tail = saturate(.28 - z);
                v.vertex.x += sin(beat) * tail * tail * .29;
                v.normal.z -= v.normal.x * tail * (.29 * tail * 5 * cos(beat) - .58 * sin(beat));
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.clip = UnityObjectToClipPos(v.vertex);
                return o;
            }
            half4 frag(Varying i):SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - i.world;
                clip(dot(toEye,toEye) - 1.2);
                float3 n = normalize(i.normal);
                float3 eye = normalize(toEye);
                if (dot(n,eye)<0) n = -n;
                float z = i.local.z, y = i.local.y;
                float species = i.region.y;
                half3 coat = half3(1,.29,.026);
                half3 accent = half3(1,.98,.88);
                float band = smoothstep(.49,.72,cos(z*23 + y*y*19));
                if (species > 4.5)
                {
                    coat = half3(.62,.23,1);
                    band = 1-smoothstep(.14,.21,length(frac(float2(z,y)*8)-.5));
                }
                else if (species > 3.5)
                {
                    coat = half3(1,.84,.045);
                    accent = half3(.065,.06,.20);
                    band = smoothstep(.24,.57,cos(z*15 + y*1.8));
                }
                else if (species > 2.5)
                {
                    coat = half3(.04,.91,.76);
                    band = 1-smoothstep(.015,.03,abs(y-.016*sin(z*7)));
                }
                else if (species > 1.5)
                {
                    coat = half3(1,.15,.41);
                    band = 1-smoothstep(.024,.04,abs(y+.038));
                }
                else if (species > .5)
                {
                    coat = half3(.02,.52,1);
                    accent = half3(.01,.06,.28);
                }
                half3 color = lerp(coat,accent,band);
                color = lerp(color,half3(.98,.95,.72),saturate(-y*3.2)*.74);
                if (i.region.x > .5) color = lerp(coat,half3(1,.78,.13),saturate(.35-z));
                if (i.region.x > 1.5) color = i.region.x > 2.5 ? half3(.008,.014,.051) : half3(1,1,1);
                float3 sun = normalize(float3(.36,.85,.42));
                float diffuse = .64 + .47*saturate(dot(n,sun)) + .13*n.y;
                float gleam = pow(saturate(dot(n,normalize(eye+sun))),22);
                float rim = pow(1-saturate(dot(n,eye)),3);
                return half4(color*diffuse + .28*gleam + half3(.08,.24,.28)*rim,1);
            }
            ENDCG
        }
    }
}
