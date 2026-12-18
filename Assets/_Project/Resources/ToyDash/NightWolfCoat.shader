Shader "ToyDash/NightWolfCoat"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            UNITY_INSTANCING_BUFFER_START(Pose)
                UNITY_DEFINE_INSTANCED_PROP(float4, _WolfPose)
            UNITY_INSTANCING_BUFFER_END(Pose)
            struct Input {
                float4 pos : POSITION;
                float3 normal : NORMAL;
                float2 leg : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output { float4 pos : SV_POSITION; half3 color : COLOR; half3 normal : TEXCOORD0; };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                // x = diagonal gait, y = airborne, z = leg fold, w = contact and recoil.
                float4 pose = UNITY_ACCESS_INSTANCED_PROP(Pose, _WolfPose);
                float group = abs(v.leg.x);
                float bob = pose.x * pose.x;
                float pitch = 0;
                float2 pivot = 0;
                if (group == 1 || group == 2)
                {
                    float front = group == 1 ? 1 : -1;
                    pivot = float2(.092, front > 0 ? .052 : -.093);
                    pitch = .68 * sign(v.leg.x) * pose.x + front * (.84 * pose.z - .49 * pose.w);
                    v.pos.y += .036 * pose.y + .022 * max(0, sign(v.leg.x)*pose.x);
                }
                else if (group == 3)
                {
                    pivot = float2(.11,-.11);
                    pitch = -.21 * bob + .34 * pose.y - .38 * pose.w;
                }
                else if (group == 4)
                {
                    pivot = float2(.155,.05);
                    pitch = .083 * bob - .19 * pose.y + .53 * pose.w;
                }
                float sn, cs;
                sincos(pitch,sn,cs);
                float2x2 rotation = float2x2(cs,-sn,sn,cs);
                v.pos.yz = pivot + mul(rotation,v.pos.yz - pivot);
                v.normal.yz = mul(rotation,v.normal.yz);
                v.pos.y += .012 * bob;
                v.pos.z += .052 * pose.w;
                Output o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(v.normal));
                o.color = v.color.rgb;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 c = i.color * (.69 + .38 * saturate(dot(n,half3(-.42,.74,.52))));
                c += half3(.15,.19,.31) * pow(1-saturate(n.z),3);
                #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
                #endif
                return half4(c,1);
            }
            ENDCG
        }
    }
}
