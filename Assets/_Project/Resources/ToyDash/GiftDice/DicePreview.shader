Shader "ToyDash/Dice Preview"
{
    Properties
    {
        _MainTex ("Dice Texture", 2D) = "white" {}
        _Combo ("Group", Float) = 0
    }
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
            float _Combo;
            float3 _ComboFace;

            // Project onto the settled face even where the mesh curves onto another side.
            float3 Inlay(float3 p)
            {
                float3 up = abs(_ComboFace.y) > .5 ? float3(0,0,1) : float3(0,1,0);
                float2 xy = float2(dot(p,cross(up,-_ComboFace)), dot(p,up));
                float2 q = abs(xy) - .378;
                float depth = .122 - length(max(q,0)) - min(max(q.x,q.y),0);
                float3 tint = lerp(float3(0,.91,1),float3(1,.30,.035),_Dark);
                float stripe = xy.y-xy.x*.8;
                float gloss = .18*smoothstep(.02,.04,stripe)*(1-smoothstep(.27,.3,stripe));
                gloss += .12*(1-smoothstep(-.37,-.35,stripe));
                float rim = exp2(-abs(depth-.036)*70);
                float3 face = tint*(.9+.21*xy.y)+gloss+.18*exp2(-depth*9);
                return lerp(tint*.48,face,smoothstep(0,.04,depth))+rim*1.6;
            }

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
                output.local = (input.vertex.xyz - _FaceCenter) / max(_FaceSize, .0001);
                // The original pip recesses end at .342; the rounded bevel starts at .3875.
                float3 outer = step(.365, abs(output.local));
                if (outer.x + outer.y + outer.z == 1)
                {
                    input.normal = sign(output.local) * outer;
                    output.local = lerp(output.local, .5 * input.normal, outer);
                    input.vertex.xyz = _FaceCenter + output.local * _FaceSize;
                }
                output.clip = UnityObjectToClipPos(input.vertex);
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
                // Opposite faces sum to seven, in the order used by DiceDirections.
                if (a.x >= a.y && a.x >= a.z) { face = float3(sign(p.x),0,0); index = p.x > 0 ? 0 : 5; }
                else if (a.y >= a.z) { face = float3(0,sign(p.y),0); index = p.y > 0 ? 1 : 4; }
                else { face = float3(0,0,sign(p.z)); index = p.z > 0 ? 2 : 3; }
                float3 up = abs(face.y) > .5 ? float3(0,0,1) : float3(0,1,0);
                float2 offset = float2(dot(p,cross(up,-face)),dot(p,up));
                float2 uv = offset + .5;
                uv = (uv + float2(index,1-_Dark)) / float2(8,2);
                // Keep atlas derivatives at face changes off the bevel entirely.
                float ink = abs(tex2D(_MainTex, uv).r - (1-_Dark));
                ink *= 1 - smoothstep(.38, .405, max(abs(offset.x),abs(offset.y)));
                float rim = pow(1 - saturate(dot(n,eye)), 2);
                // Rolling and unmatched dice share the same graphite finish.
                float3 body = float3(.08,.11,.13)+.055*diffuse+.19*flare+.12*rim;
                float3 pip = float3(.82,.82,.85);
                if (_Combo > 0)
                {
                    body = Inlay(p);
                    pip = float3(.012,.019,.03);
                }
                float3 color = lerp(body,pip,ink);
                return fixed4(saturate(color), 1);
            }
            ENDCG
        }
    }
}

