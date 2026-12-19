Shader "ToyDash/PeelGlints"
{
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 corner:TEXCOORD0; float2 timing:TEXCOORD1; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 data:TEXCOORD1; };
            Output vert(Input v)
            {
                Output o;
                float id = v.timing.x;
                float3 eye = UnityObjectToViewPos(v.vertex);
                float width = length(mul((float3x3)unity_ObjectToWorld,float3(v.timing.y,0,0)));
                float t = _Time.y + dot(unity_ObjectToWorld._m03_m13_m23,float3(.031,0,.023));
                float age = frac(t*.72+id*.2);
                float a = id*2.4 + t*3 + .64*sin(t*5+id);
                float2 offset = float2(.32*sin(id*4+.9*t)+.07*sin(age*7+id),.04+.8*age);
                float radius = .24+.16*age;
                if (id >= 5)
                {
                    offset = float2(.52*cos(a)+.04*sin(13*t+id),.38+.22*sin(1.6*a+id)+.038*cos(17*t));
                    eye.z += width*.31*sin(a);
                    radius = .088;
                }
                eye.xy += width*(offset+radius*v.corner);
                o.pos = mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv = v.corner;
                o.data = float2(id,age);
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                float2 p = i.uv;
                float id = i.data.x;
                if (id < 5)
                {
                    float age = i.data.y;
                    float haze = 1-smoothstep(.12,1,length(p));
                    float bend = p.x+.19*sin(p.y*5+age*6+id);
                    float wisp = (1-smoothstep(.025,.16,abs(bend)))*(1-smoothstep(.22,.86,abs(p.y)));
                    return float4(lerp(float3(.14,.16,.045),float3(.61,.65,.12),wisp),
                        (.43*haze+.51*wisp)*sin(age*UNITY_PI));
                }
                float beat = sin(_Time.y*47+id);
                float2 q = float2(abs(p.x),p.y);
                float wing = 1-smoothstep(.85,1,length((q-float2(.43,.35+.17*beat))*float2(2.6,4.2)));
                float body = 1-smoothstep(.82,1,length((p+float2(0,.09))*float2(2.9,2.1)));
                float eyes = 1-smoothstep(.065,.14,length(q-float2(.14,.11)));
                float3 ink = lerp(float3(.012,.009,.018),float3(.85,.085,.02),eyes);
                return float4(lerp(float3(.83,.91,.72),ink,body),max(wing*.86,body));
            }
            ENDCG
        }
    }
}
