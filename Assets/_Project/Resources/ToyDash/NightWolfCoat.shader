Shader "ToyDash/NightWolfCoat"
{
    Properties { _MainTex ("Fur", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGINCLUDE
        #include "UnityCG.cginc"
        UNITY_INSTANCING_BUFFER_START(Pose)
            UNITY_DEFINE_INSTANCED_PROP(float4, _WolfPose)
        UNITY_INSTANCING_BUFFER_END(Pose)
        sampler2D _Frames;
        float4 _Frames_TexelSize;
        struct Input {
            float4 pos : POSITION;
            float2 lookup : TEXCOORD0;
            float2 fur : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        // Two rows per sample, followed by a duplicate first sample at each loop boundary.
        float3 sampleWolf(float x, float frame, float row)
        {
            float y = (floor(frame)*2 + row + .5) * _Frames_TexelSize.y;
            float3 a = tex2Dlod(_Frames,float4(x,y,0,0)).xyz;
            float3 b = tex2Dlod(_Frames,float4(x,y+2*_Frames_TexelSize.y,0,0)).xyz;
            return lerp(a,b,frac(frame));
        }
        float3 wolfVertex(float x, float row)
        {
            float4 pose = UNITY_ACCESS_INSTANCED_PROP(Pose, _WolfPose);
            float3 v = sampleWolf(x,pose.x,row);
            if (pose.z < 1) v = lerp(sampleWolf(x,pose.y,row),v,pose.z);
            if (row == 0) v.z += .052 * pose.w;
            return v;
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            sampler2D _MainTex;
            float _RushGlow;
            float4 _StormTarget;
            struct Output { float4 pos : SV_POSITION; float2 fur : TEXCOORD1; half3 normal : TEXCOORD0; float3 ray : TEXCOORD2; };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v.pos = float4(wolfVertex(v.lookup.x,0),1);
                float3 normal = wolfVertex(v.lookup.x,1);
                Output o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(normal));
                o.fur = v.fur;
                o.ray = mul(unity_ObjectToWorld,v.pos).xyz - _WorldSpaceCameraPos;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float3 toTarget = _StormTarget.xyz - _WorldSpaceCameraPos;
                float depth = dot(i.ray,toTarget)/max(.001,dot(toTarget,toTarget));
                if (_StormTarget.w > 0 && depth < 1 && depth > 0)
                {
                    float3 delta = (i.ray/depth - toTarget)/_StormTarget.w;
                    delta.y *= .55;
                    float fade = smoothstep(.13,.32,length(delta));
                    fade = lerp(1,fade,smoothstep(0,.12,(1-depth)*length(toTarget)/_StormTarget.w));
                    float noise = frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711,.005837))));
                    clip(fade - noise - .00001);
                }
                half3 n = normalize(i.normal);
                half3 c = tex2D(_MainTex,i.fur).rgb * (.69 + .38 * saturate(dot(n,half3(-.42,.74,.52))));
                c += half3(.15,.19,.31) * pow(1-saturate(n.z),3);
                // Mirrored amber irises in the 1024px NightWolfFur atlas.
                float2 iris = i.fur*1024-float2(171,610);
                iris.x = abs(iris.x)-25.5;
                float2 q = iris/float2(5.8,4.1);
                half glow = 1-smoothstep(.35,2.1,dot(q,q));
                c += glow * half3(1,.19,.025) * (.76 + _RushGlow*.85);
                return half4(c,1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            struct ShadowOutput { V2F_SHADOW_CASTER; };
            ShadowOutput shadowVert(Input input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                appdata_base v = (appdata_base)0;
                v.vertex = float4(wolfVertex(input.lookup.x,0),1);
                v.normal = wolfVertex(input.lookup.x,1);
                ShadowOutput o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFrag(ShadowOutput i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
