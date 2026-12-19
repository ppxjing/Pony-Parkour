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
            float4 _Storm;
            float _Exposure, _ShadowLift;

            float _Mirror, _Delivery, _Vacuum;
            float _RocketPunch;
            float4 _SheepContact;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _SeaCamera;
            float2 _SeaFrustum;
            float _DeepSea;
            float4 _WorldFlip;
            float4 _Renewal;

            float Seed(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031,.1030,.0973));
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float Bend(float y, float key)
            {
                float i = floor(y);
                return lerp(Seed(float2(i,key)),Seed(float2(i+1,key)),frac(y))-.5;
            }

            // A crooked trunk, with a thinner second path splitting off the same spine.
            float Fork(float2 p, float key)
            {
                float y = 1-p.y;
                float x = p.x - y*.32 - .16*Bend(y*7,key) - .052*Bend(y*27,key) - .017*Bend(y*99,key);
                float branch = abs(x + max(0,y-.28)*(.65+.24*Bend(y*23,key+3)));
                float width = .001 + .0035*saturate(1-y);
                float d = min(abs(x),branch*2+.014*smoothstep(.42,.58,y));
                return (1-smoothstep(.54,.88,y))*(exp2(-d*42)+2*(1-smoothstep(width*.4,width,d)));
            }

            half3 WorldChange(half3 scene, float2 uv)
            {
                float t = _WorldFlip.x;
                float2 coord = uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) coord.y = 1-coord.y;
                #endif
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,coord));
                float distant = smoothstep(2.4,7.5,depth);
                float2 p = coord-.5;
                p.x *= _SeaFrustum.x/_SeaFrustum.y;
                float edge = smoothstep(.15,.84,length(p));
                float fade = 1-smoothstep(.32,1.55,t);
                float hit = 1-smoothstep(.02,.34,t);
                float strength = saturate(.12+.66*distant+.45*edge);
                half3 result;
                if (_WorldFlip.y>.5)
                {
                    float strike = 1-smoothstep(.12,.56,t);
                    float arc = .014*sin(51*coord.y+22*t)*strike;
                    float bolts = Fork(float2(p.x+.64+arc,coord.y),11)
                        + .72*Fork(float2(.68-p.x+arc,coord.y),28);
                    float cloud = .5+.5*sin(7*p.x+3*p.y+t*3+2*Bend(4*p.x+t,4));
                    float shade = saturate(.35+edge*.58+.26*cloud);
                    result = lerp(scene,scene*half3(.27,.16,.59)+half3(.045,.005,.09),shade*strength);
                    result += half3(.32,.17,.64)*hit*strength*(.16+cloud*coord.y);
                    result += half3(.72,.49,1)*bolts*strike*strength;
                    result += half3(.38,.02,.32)*edge*edge*cloud;
                }
                else
                {
                    float2 light = float2(p.x+.34,p.y-.64);
                    float a = light.x/(.18-light.y);
                    float fan = .52+.24*sin(16*a+t)+.14*sin(43*a-t*2)+.1*sin(97*a+t*3);
                    float rays = fan*fan*saturate(1.24-length(light)*.77);
                    float glow = exp2(-dot(light,light)*6);
                    half3 lightColor = half3(1,.74,.29)*strength*(rays*1.15+glow*.52)
                        + half3(1,.89,.62)*hit*(.065+.26*strength);
                    result = scene*(1-.14*edge)+lightColor*(1-.83*saturate(scene))/(1+.45*lightColor);
                }
                // Bright dust rises through the room, with four-point glints on the day side.
                float2 grid = p*float2(13,9)-float2(.85*t,t*1.7);
                float2 cell = floor(grid);
                float seed = Seed(cell);
                float2 d = abs(frac(grid)-.22-.56*float2(seed,Seed(cell+24)));
                float shine = pow(saturate(.5+.5*sin(seed*62+t*7)),4)*smoothstep(.42,.88,seed);
                float glint = exp2(-dot(d,d)*450);
                if (_WorldFlip.y<.5) glint += exp2(-min(d.x,d.y)*85-length(d)*12);
                result += lerp(half3(1,.93,.65),half3(.98,.36,1),_WorldFlip.y)*shine*glint*strength*2;
                return lerp(scene,result,fade);
            }

            // Gift target: a warm sunburst or a violet star front, independent of the role-change flash.
            half3 Renewal(half3 scene, float2 uv)
            {
                float t = _Renewal.x;
                float night = _Renewal.y;
                float2 p = uv - float2(.11,.91);
                p.x *= abs(_MainTex_TexelSize.z / _MainTex_TexelSize.w);
                float radius = length(p);
                float wave = radius - t * 2.8;
                float band = exp2(-wave*wave*12);
                float rim = exp2(-abs(wave)*39);
                // Keep the shepherdess and the route ahead clear of the brightest part of the sweep.
                float outer = smoothstep(.13,.55,length((uv-float2(.5,.43))*float2(1.5,1)));
                float fade = smoothstep(0,.105,t)*(1-smoothstep(.53,1,t))*(.17+.83*outer);
                float angle = atan2(p.y,p.x+.0001) + .14*t;
                float rays = .5+.24*sin(18*angle)+.16*sin(37*angle)+.1*sin(79*angle);
                float2 grid = p*9 + float2(t*.55,-t*1.4);
                float2 cell = floor(grid);
                float seed = Seed(cell);
                float2 d = abs(frac(grid)-.2-.6*float2(seed,Seed(cell+7)));
                float stars = exp2(-min(d.x,d.y)*72-length(d)*9)*smoothstep(.28,.82,seed);
                float sparkle = (.32+.68*band)*stars*(2.6+1.9*sin(seed*53+t*14))*outer;
                half3 tint = lerp(half3(1,.61,.12),half3(.40,.29,1),night);
                half3 core = lerp(half3(1,.96,.61),half3(.65,.92,1),night);
                float fan = rays*rays*exp2(-radius*1.35);
                float glow = .36*band + fan*lerp(1.12,.52,night);
                half3 base = scene * (1-fade*lerp(half3(.02,.12,.24),half3(.32,.29,.04),night));
                return base + fade*(tint*glow*(1-.65*saturate(scene)) + core*(sparkle+.48*rim));
            }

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
                if (_Storm.x > 0)
                {
                    half rim = smoothstep(.17,1.34,dot(edge,edge));
                    half warm = saturate((color.r-color.b)*3);
                    half3 moon = color.rgb*half3(.73,.86,1.01)+half3(.006,.011,.021);
                    color.rgb = lerp(color.rgb,moon,_Storm.x*(1-.72*warm));
                    color.rgb *= 1-rim*(.10*_Storm.x+.11*_Storm.w);
                    color.rgb *= 1-_Storm.z*half3(.52,.47,.32)*(.57+.43*rim)*(1-.6*warm);
                    color.rgb += _Storm.y*half3(.38,.55,.82)*(.09+luma);
                }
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
                UNITY_BRANCH if (_DeepSea > 0)
                    color.rgb = lerp(color.rgb, Underwater(color.rgb, input.uv), _DeepSea);
                UNITY_BRANCH if (_SheepContact.w != 0 && _Mirror <= 0)
                    color.rgb = ContactLight(color.rgb, edge, _SheepContact);
                UNITY_BRANCH if (_WorldFlip.x < 1.55 && _Mirror<=0)
                    color.rgb = WorldChange(color.rgb,input.uv);
                UNITY_BRANCH if (_Renewal.x > 0 && _Renewal.x < 1 && _Mirror<=0)
                    color.rgb = Renewal(color.rgb,input.uv);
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
