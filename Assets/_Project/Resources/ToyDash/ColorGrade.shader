Shader "Hidden/ToyDash/ColorGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Saturation ("Saturation", Float) = 1
        _Exposure ("Exposure", Float) = 1
        _ShadowLift ("Shadow Lift", Float) = 1
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Grade
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Saturation, _Night, _Midnight;
            float _Exposure, _ShadowLift;

            float _Mirror, _Delivery, _Vacuum;
            float _RocketCatch;
            float _RocketPunch;
            float4 _SheepContact;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _SeaCamera;
            float2 _SeaFrustum;
            float _DeepSea;

            half3 Underwater(half3 scene, float2 uv)
            {
                #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
                #endif
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                float2 screen = uv * 2 - 1;
                float3 ray = mul((float3x3)_SeaCamera, float3(screen * _SeaFrustum, -1));
                float3 world = _SeaCamera._m03_m13_m23 + ray * min(depth, 60);
                float time = _Time.y * .58;
                float haze = 1 - exp2(-max(0, depth - 4) * .094);
                float surface = saturate(.38 + normalize(ray).y * .72 + screen.y * .22);
                half3 water = lerp(half3(.009,.055,.20), half3(.035,.63,.76), surface);
                half3 submerged = scene * half3(.34,.78,.95) + half3(.005,.044,.105);
                // Keep the central character and nearby sheep legible through the blue haze.
                float nearFocus = (1 - smoothstep(6, 13, depth)) * (1 - smoothstep(.05,.52,dot(screen,screen)));
                submerged = lerp(submerged, scene, nearFocus * .83);
                half3 result = lerp(submerged, water, haze * (.94 - nearFocus * .76));

                float2 p = (world.xz + world.y * float2(.47,.32)) * 2.15;
                p += .56 * sin(p.yx * 1.3 + time) + .35 * cos(p * 1.8 - time);
                float wave = sin(p.x + time) + sin(p.y - time) + .58 * cos(p.x + p.y + time);
                float lace = pow(saturate(1 - abs(wave) * .65), 7);
                result += half3(.12,.8,.86) * lace * .29 * (1-haze) * (1-nearFocus*.8);

                // Light fans out from above the frame, shifting slowly with the surface.
                float u = (screen.x + .25) / (2.65 - screen.y) + .07 * ray.x;
                float bands = .51 + .25*sin(27*u + time) + .14*sin(63*u - time) + .1*cos(113*u + time);
                float rays = pow(saturate(bands), 3) * pow(uv.y, 1.6) * saturate(depth * .15);
                result += half3(.32,.88,1) * rays * .55;
                result *= 1 - .23 * smoothstep(.38,1.65,dot(screen,screen));
                return result * (1 + .26 * nearFocus);
            }
            half3 BlueGlow(float2 uv)
            {
                half3 s=tex2D(_MainTex,uv).rgb;
                return s*saturate((s.b-s.r)*3)*smoothstep(.55,1,s.b);
            }

            half3 ContactLight(half3 scene, float2 p, float4 pulse)
            {
                float age = pulse.z;
                float fade = abs(pulse.w) * (1 - smoothstep(.08, 1, age));
                float radius = length(p);
                float rim = smoothstep(.54, 1.04, max(abs(p.x), abs(p.y)));
                float sweep = 1 - (1 - age) * (1 - age);
                if (pulse.w > 0)
                {
                    float distanceToWave = radius - (.24 + sweep * 1.16);
                    float wave = 1 - smoothstep(.02, .19, abs(distanceToWave));
                    float glint = 1 - smoothstep(.002, .024, abs(distanceToWave - .038));
                    float light = .035 + rim * (.34 + .42 * sweep) + wave * .27;
                    return scene + (1 - saturate(scene)) * (half3(1,.83,.25) * light + half3(1,.94,.65) * glint * .29) * fade;
                }
                float facing = saturate(.5 + .5 * dot(p, pulse.xy) / max(.01, radius));
                float impact = fade * (.32 + .68 * facing * facing);
                float band = 1 - smoothstep(.01, .15, abs(radius - (1.15 - .49 * sweep)));
                float heat = (.045 + .62 * rim + .19 * band) * impact;
                float2 dir = p / max(.01,radius);
                float sector = atan2(dir.y,dir.x + .00001) * 7.003; // 44 strokes
                float reach = frac(sin(floor(sector)*12.78)*453.2);
                float tip = .94 - (.18 + reach*.27) * smoothstep(0,.26,age);
                float stroke = smoothstep(tip,1.19,radius) * (1 - smoothstep(.01,.105,abs(frac(sector)-.5)));
                float sparks = stroke * impact * (1 - smoothstep(.22,.76,age));
                return lerp(scene, half3(1,.13,.045), saturate(heat)) + half3(.18,.08,.01) * rim * impact
                    + half3(.68,.39,.13) * sparks;
            }

            half4 Grade(v2f_img input) : SV_Target
            {
                half4 color = tex2D(_MainTex, input.uv);
                UNITY_BRANCH if (_RocketPunch > 0)
                {
                    float2 offset = input.uv-.5;
                    float strength = saturate(dot(offset,offset)*4)*_RocketPunch;
                    float2 streak = offset*strength*.013*(1-smoothstep(.24,.35,abs(offset.y)));
                    color.rgb = (color.rgb*2 + tex2D(_MainTex,input.uv-streak).rgb
                        + tex2D(_MainTex,input.uv-streak*2).rgb)*.25;
                    color.rgb *= 1 - strength*.32;
                }
                half luma = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                color.rgb = max(0, lerp(luma.xxx, color.rgb, _Saturation));

                half shadow = (1 - smoothstep(.15, .86, luma)) * _ShadowLift;
                half3 day = color.rgb * half3(1.025,1.04,1.065) + shadow * half3(.052,.066,.09);
                half3 night = color.rgb * half3(.81,.81,1.055) + shadow * half3(.025,.045,.144);
                half2 edge = input.uv * 2 - 1;
                night += half3(.12,.002,.065) * saturate(dot(edge,edge) - .38) * luma;
                color.rgb = lerp(day,night,_Night) * _Exposure;
                half warmth = saturate((color.r - color.b) * 2.5);
                half3 moonlight = color.rgb * half3(.39, .5, .83) + half3(.02, .025, .09);
                color.rgb = lerp(color.rgb, moonlight, _Midnight * (1 - warmth * .86));
                half gold = smoothstep(.22,.74,color.r-color.b)*smoothstep(.64,.95,color.r);
                half3 dusk = color.rgb * half3(.4,.32,.58) + half3(.044,.02,.105);
                color.rgb = lerp(color.rgb, dusk, _Delivery * (1-gold));
                if (_Vacuum > 0)
                {
                    half vignette = smoothstep(.18,.92,dot(edge,edge));
                    half3 tint = lerp(half3(.38,.54,.93),half3(.97,.54,.34),input.uv.x);
                    color.rgb *= lerp(half3(1,1,1),tint*.63,vignette);
                }
                UNITY_BRANCH if (_RocketCatch>0)
                {
                    half fade = smoothstep(.04,.8,dot(edge,edge));
                    half3 stage = color.rgb * lerp(half3(1.12,1.09,1.04),half3(.32,.41,.67),fade);
                    half3 bloom = 0;
                    [unroll] for(int j=0;j<8;j++)
                    {
                        float a=j*.785398;
                        float2 delta=float2(cos(a),sin(a))*_MainTex_TexelSize.xy;
                        bloom+=BlueGlow(input.uv+delta*3)*.08+BlueGlow(input.uv+delta*9)*.05;
                    }
                    half netMask = saturate((color.g-color.r)*3) * saturate((color.b-color.r)*3);
                    color.rgb = lerp(color.rgb,stage+bloom*half3(.23,.8,.71)*netMask*(1-fade),_RocketCatch);
                }
                UNITY_BRANCH if (_DeepSea > 0)
                    color.rgb = lerp(color.rgb, Underwater(color.rgb, input.uv), _DeepSea);
                UNITY_BRANCH if (_SheepContact.w != 0 && _Mirror <= 0)
                    color.rgb = ContactLight(color.rgb, edge, _SheepContact);
                UNITY_BRANCH if (_Mirror<=0) return color;
                half2 p = input.uv - half2(.5,.48);
                half mirrorEdge = smoothstep(.01,.31,dot(p,p));
                half cyan = saturate((color.b-color.r)*2.5);
                half3 mirrorNight = color.rgb * half3(.18,.31,.68) + half3(.008,.017,.075);
                mirrorNight *= 1-.58*mirrorEdge;
                half3 lit = lerp(mirrorNight,color.rgb, .38*(1-mirrorEdge)+.61*cyan);
                half3 halo=0;
                [unroll] for(int i=0;i<8;i++)
                {
                    float a=i*.785398;
                    float2 stepUV=float2(cos(a),sin(a))*_MainTex_TexelSize.xy;
                    halo+=BlueGlow(input.uv+stepUV*3)*.055+BlueGlow(input.uv+stepUV*8)*.027;
                }
                color.rgb = lerp(color.rgb,lit+halo*half3(.24,.5,.78),_Mirror);
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
