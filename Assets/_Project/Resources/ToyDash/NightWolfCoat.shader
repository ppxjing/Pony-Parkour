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
            UNITY_DEFINE_INSTANCED_PROP(float, _SponsorGlow)
            UNITY_DEFINE_INSTANCED_PROP(float, _WolfElement)
        UNITY_INSTANCING_BUFFER_END(Pose)
        sampler2D _Frames;
        float4 _Frames_TexelSize;
        struct Input {
            float4 pos : POSITION;
            float2 lookup : TEXCOORD0;
            float2 fur : TEXCOORD1;
            half3 ornament : COLOR;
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
            if (row == 0 && pose.w > 0)
            {
                // Fast forward snap, then settle back on the paws.
                float t = 1 - pose.w;
                float strike = (.35 + .65 * smoothstep(0, .18, t)) * (1 - smoothstep(.2, 1, t));
                float head = smoothstep(.08, .26, v.z);
                float muzzle = smoothstep(.23, .34, v.z);
                float jaw = 1 - smoothstep(.245, .29, v.y);
                float openMouth = 1 - smoothstep(.04, .22, t);
                v.y += strike * (.047 - .075 * head) - .047 * muzzle * jaw * openMouth;
                v.z += strike * (.092 + .045 * head);
            }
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
            #include "Bonk.cginc"
            float _RushGlow, _SkyEyeFlash;
            float4 _StormTarget;
            half4 _LargeShadow, _LargeLight, _LargeTips, _LargeRim, _LargeEyes;
            struct Output { float4 pos : SV_POSITION; float2 fur : TEXCOORD1; half3 normal : TEXCOORD0; float3 ray : TEXCOORD2; half sponsor : TEXCOORD3; half element : TEXCOORD4; half3 ornament : COLOR; };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v.pos = float4(wolfVertex(v.lookup.x,0),1);
                float3 normal = wolfVertex(v.lookup.x,1);
                Output o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(normal));
                o.fur = v.fur;
                o.ornament = v.ornament;
                o.sponsor = UNITY_ACCESS_INSTANCED_PROP(Pose, _SponsorGlow);
                o.element = UNITY_ACCESS_INSTANCED_PROP(Pose, _WolfElement);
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
                if (i.fur.x < 0)
                {
                    half3 trim = i.ornament;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        trim = GammaToLinearSpace(trim);
                    #endif
                    return half4(trim * (.68 + .54 * saturate(dot(n,half3(-.42,.74,.52)))) + BonkLight(i.ray,i.pos.xy,n.z),1);
                }
                half3 c = tex2D(_MainTex,i.fur).rgb * (.69 + .38 * saturate(dot(n,half3(-.42,.74,.52))));
                c += half3(.15,.19,.31) * pow(1-saturate(n.z),3);
                half rim = pow(1 - saturate(n.z), 2.4);
                if (i.sponsor > 0)
                {
                    half value = dot(c,half3(.3,.59,.11));
                    half3 velvet = lerp(half3(.023,.014,.068),half3(.165,.18,.41),saturate(value*1.65));
                    c = lerp(velvet,half3(.93,.91,1),smoothstep(.34,.76,value));
                    c += i.sponsor * half3(1,.54,.14) * (rim + .028);
                }
                // Mirrored amber irises in the 1024px NightWolfFur atlas.
                float2 iris = i.fur*1024-float2(171,610);
                iris.x = abs(iris.x)-25.5;
                float2 q = iris/float2(5.8,4.1);
                half glow = 1-smoothstep(.35,2.1,dot(q,q));
                c += glow * half3(1,.19,.025) * (.76 + _RushGlow*.85);
                if (i.element > 4.5)
                {
                    half value = saturate(dot(c,half3(.28,.57,.15)));
                    // Ice-blue coat with silver tips and a bright silhouette at night.
                    c = lerp(_LargeShadow.rgb, _LargeLight.rgb, smoothstep(.32,.96,value));
                    c += _LargeTips.rgb * smoothstep(.72,1.,value);
                    c += _LargeRim.rgb * rim;
                    c = lerp(c,_LargeEyes.rgb,saturate(glow*1.6));
                }
                else if (i.element > .5)
                {
                    float v = dot(c,half3(.28,.57,.15));
                    float pulse = .5+.5*sin(_Time.y*13 + i.fur.y*32);
                    if (i.element < 1.5)
                    {
                        c = lerp(half3(.23,.008,.002),half3(1,.31,.012),saturate(v*1.8));
                        c += half3(1,.65,.06)*(rim*(1+pulse)+glow);
                    }
                    else
                    {
                        half3 edge = i.element > 3.5 ? half3(.74,.22,1) : half3(.02,.85,1);
                        c = lerp(half3(.035,.014,.22),half3(.5,.15,1),saturate(v*1.7));
                        c += edge*(rim*1.5+glow*2+.09*pulse);
                        if (i.element>2.5)
                        {
                            c = edge*(.35+v) + half3(.52,.78,1)*(rim+glow);
                        }
                    }
                }
                half red = (1-smoothstep(.8,4.5,dot(q,q))) * _SkyEyeFlash;
                c = lerp(c, half3(1.6,.005,.015),red);
                return half4(c + BonkLight(i.ray,i.pos.xy,n.z),1);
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
