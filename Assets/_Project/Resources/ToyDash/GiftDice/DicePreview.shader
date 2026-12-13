Shader "ToyDash/Dice Preview"
{
    Properties
    {
        _MainTex ("Dice Texture", 2D) = "white" {}
        _ComboOutline ("Combo outline", Color) = (0,0,0,0)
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
            float4 _ComboOutline;
            float3 _ComboFace;

            // Project onto the settled face even where the mesh curves onto another side.
            float3 Inlay(float3 body, float3 p)
            {
                float3 up = abs(_ComboFace.y) > .5 ? float3(0,0,1) : float3(0,1,0);
                float2 xy = float2(dot(p,cross(up,-_ComboFace)), dot(p,up));
                float2 q = abs(xy) - .378;
                float depth = .122 - length(max(q,0)) - min(max(q.x,q.y),0);
                float3 metal = _ComboOutline.rgb;
                float sweep = dot(xy, float2(.91,.42)) - .84 * sin(_Time.y * 2.8 + metal.r);
                float glint = exp2(-95 * sweep * sweep);
                float reflection = .53 + .32 * sin(12 * xy.x + 7 * xy.y) + .25 * xy.y;
                float ridge = exp2(-abs(depth - .025) * 68);
                float3 enamel = metal * (.38 + reflection + .54 * ridge);
                enamel += float3(1,.98,.88) * (ridge * .43 + glint * .94);
                enamel *= .48 + .52 * smoothstep(.002,.016,depth);
                body *= .72 + .28 * smoothstep(.054,.071,depth);
                body += metal * .22 * exp2(-abs(depth - .06) * 15);
                return lerp(enamel, body, smoothstep(.044,.055,depth));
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
                float3 tint = lerp(float3(1,.65,.22),float3(.66,.2,1),_Dark);
                float3 ceramic = float3(1,.96,.91) * (.63 + diffuse * .37);
                float3 obsidian = float3(.055,.035,.085) + diffuse * .055;
                float3 body = lerp(ceramic,obsidian,_Dark) + tint * rim * .66 + flare * .32;
                if (_ComboOutline.a > 0) body = Inlay(body, p);
                float3 pip = lerp(float3(.025,.018,.03),float3(1,.98,1),_Dark);
                if (_ComboOutline.a > 0 && ink > 0)
                {
                    // The pip atlas uses a 63px grid on 256px tiles.
                    float radius = index == 0 ? 36 : index == 1 ? 27 : index < 4 ? 25 : index == 4 ? 23 : 22;
                    float2 px = offset * 256;
                    float2 center = index == 0 ? float2(0,0) : round(px / 63) * 63;
                    float2 v = (px - center) / radius;
                    float lens = saturate(1 - dot(v,v));
                    float2 light = v - float2(-.3,.36);
                    float shine = exp2(-10 * dot(light,light));
                    float3 gem = _ComboOutline.rgb * (.38 + .68 * lens - .18 * v.y);
                    pip = gem * lerp(.56,1,_Dark) + shine * .86 + .11 * lens;
                }
                float3 color = lerp(body,pip,ink);
                return fixed4(saturate(color), 1);
            }
            ENDCG
        }
    }
}

