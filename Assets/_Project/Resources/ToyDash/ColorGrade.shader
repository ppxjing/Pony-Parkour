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
            float _TrainFlash;
            float4 _TrainHit;
            float4 _Storm;
            float4 _FootDusk;
            float _Exposure, _ShadowLift;

            float _Mirror, _Delivery, _Vacuum;
            float _RocketPunch;
            float4 _SheepContact;
            float4 _MainTex_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _SeaCamera;
            float2 _SeaFrustum;
            float _DeepSea, _SeaFocus, _ForestNight, _CreatorOverview;
            float4 _Volcano;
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

            // The front follows the terrain. A combo sends another front without rewinding the sky.
            float4 _WaveOrigin;
            float GroundPulse(float radius, float age)
            {
                float delta = radius - 15 * max(0,age-.105);
                float rim = exp2(-abs(delta)*5) + .42*exp2(-abs(delta+1.12)*9);
                return (rim + .36*exp2(-delta*delta*.34))*smoothstep(.08,.18,age)*(1-smoothstep(.6,1.21,age));
            }

            half3 Renewal(half3 scene, float2 uv)
            {
                #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) uv.y = 1-uv.y;
                #endif
                float t = _Renewal.x, night = _Renewal.y;
                float aspect = abs(_MainTex_TexelSize.z/_MainTex_TexelSize.w);
                float2 scale = float2(aspect,1);
                float fade = smoothstep(0,.085,t)*(1-smoothstep(.54,1,t));
                float edge = smoothstep(.11,.52,length((uv-float2(.5,.43))*float2(1.38,1)));
                half3 tint = lerp(half3(1,.51,.055),half3(.45,.15,1),night);
                half3 core = lerp(half3(1,.96,.57),half3(.86,.68,1),night);
                half3 col = scene * (1-(.18+.82*edge)*lerp(half3(.06,.19,.42),half3(.71,.76,.36),night));

                // Rise beside the central countdown, with a brief overshoot on impact.
                float lift = smoothstep(.015,.22,t);
                float impact = exp2(-abs(t-.19)*14);
                float2 p = (uv-float2(lerp(.20,.218,smoothstep(.65,1.55,aspect)),.665+.107*lift+.036*t))*scale;
                float size = min(.142,.145*aspect)*(.42+.58*lift+.13*impact);
                float r = length(p)/size;
                float a = atan2(p.y,p.x+.00001);
                float spokes = .5+.5*cos(14*a+3*t);
                float shafts = .5+.24*sin(18*a+t)+.16*sin(37*a-3*t)+.1*sin(79*a+t);
                float corona = exp2(-abs(r-1)*3) + .55*exp2(-abs(r-1.16)*46);
                float teeth = (1-smoothstep(1.21,1.26,r+.39*(1-spokes)))*smoothstep(1.045,1.08,r);
                col += tint*(corona*.69 + teeth*(1-night) + shafts*shafts*exp2(-r*.31)*edge*(1.42-.83*night+impact));
                float2 q = p/size;
                half3 sun = lerp(half3(1,.53,.035),half3(1,1,.77),saturate(.64+.54*q.y));
                half3 moon = lerp(half3(.28,.043,.46),half3(1,.18,.26),saturate(.64-.62*q.y-.38*q.x));
                float pits = min(length(q+float2(.4,.27))-.18,min(length(q-float2(.41,.27))-.22,length(q-float2(.21,-.45))-.095));
                moon *= .79+.21*smoothstep(-.05,.02,pits);
                moon += half3(.77,.21,.32)*smoothstep(.84,.99,length(q-float2(.16,.16)));
                half3 orb = lerp(sun,moon,night);
                orb = lerp(orb,core,smoothstep(.927,.968,r));
                col = lerp(col,orb,(1-smoothstep(.99,1.018,r))*lift);
                if (night > .5)
                {
                    float flash = exp2(-abs(t-.21)*34)+.64*exp2(-abs(t-.35)*45);
                    col += core*flash*(Fork(uv-float2(.68,0),7)+Fork(float2(.24-uv.x,uv.y),13))*.75;
                }

                float2 grid = uv*scale*7 + float2(.55*t,-1.8*t);
                grid.x += .36*sin(grid.y*2.1);
                float2 cell = floor(grid);
                float seed = Seed(cell);
                float2 d = abs(frac(grid)-.2-.6*float2(seed,Seed(cell+7)));
                float star = exp2(-min(d.x,d.y)*64-length(d)*8)*smoothstep(.39,.86,seed);
                col += core*star*(2.1+1.6*sin(seed*53+t*14))*edge*smoothstep(.8,1.4,r);
                if (_WaveOrigin.w > 0)
                {
                    float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
                    float3 ray = mul((float3x3)_SeaCamera,float3((uv*2-1)*_SeaFrustum,-1));
                    float3 offset = _SeaCamera._m03_m13_m23 + ray*depth - _WaveOrigin.xyz;
                    float front = GroundPulse(length(offset.xz),_Renewal.z);
                    float ground = (1-smoothstep(.23,1.48,abs(offset.y)))*(1-step(_ProjectionParams.z*.999,depth));
                    return lerp(scene,col,fade) + ground*front*(tint*.76+core*front*.59);
                }
                return lerp(scene,col,fade);
            }
            float AshNoise(float2 p)
            {
                float2 f=frac(p), k=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Seed(k),Seed(k+float2(1,0)),f.x),
                            lerp(Seed(k+float2(0,1)),Seed(k+1),f.x),f.y);
            }

            half3 Caldera(half3 scene, float2 uv)
            {
                #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) uv.y=1-uv.y;
                #endif
                float z=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
                float3 ray=mul((float3x3)_SeaCamera,float3((uv*2-1)*_SeaFrustum,-1));
                float3 w=_SeaCamera._m03_m13_m23+ray*min(z,90);
                float time=_Volcano.y;
                float2 st=w.xz*.27;
                float drift=AshNoise(st*1.3)+.48*AshNoise(st*4.4);
                float river=abs(sin(dot(st,float2(.73,.58))+drift*3.8));
                float lava=1-smoothstep(.02,.19,river);
                float ground=(1-smoothstep(.12,.67,abs(w.y-_Volcano.z)))*smoothstep(5,11,z);
                float hot=smoothstep(.13,.53,scene.r-scene.g);
                float molten=smoothstep(.73,.95,scene.r)*smoothstep(.2,.56,scene.g-scene.b);
                hot=max(hot,molten);
                float white=smoothstep(.38,.85,min(scene.g,scene.b));
                float focus=1-smoothstep(4,12,z);
                float mask=saturate(1-max(hot,white*focus));
                float luma=dot(scene,float3(.26,.61,.13));
                half3 basalt=half3(.092,.045,.083)+half3(.63,.32,.32)*luma+scene*half3(.39,.14,.22);
                half3 c=lerp(scene,basalt,mask*.92);
                c+=molten*half3(.09,.06,0);
                c+=ground*mask*half3(1,.21,.012)*(lava*(.58+.27*sin(time*3+drift*9))+.29*exp(-river*3));
                float haze=smoothstep(9,48,z);
                float smoke=AshNoise(ray.xz*3+ray.y*5+float2(.08,.13)*time);
                float glow=saturate(.82-abs(normalize(ray).y+.07)*1.9+smoke*.38);
                half3 sky=lerp(half3(.14,.044,.105),half3(.95,.23,.045),glow*glow);
                c=lerp(c,sky,haze*(.66+.3*smoke)*(1-.6*hot));
                // Wind-blown cinders. Keep the HUD and the centre of the action clear.
                float2 s=uv*float2(24,14)-float2(.74,2.4)*time;
                float key=Seed(floor(s));
                float2 f=frac(s)-.5;
                float ember=saturate(1-length(f*float2(18,10)))*step(.64,key);
                c+=half3(1,.54,.1)*ember*(.4+.6*sin(key*37+time*4));
                return c;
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
                // A large flock moves the camera back. Keep the water clear up to the flock.
                float haze = 1 - exp2(-max(0, depth - _SeaFocus * .76) * .078);
                float surface = saturate(.38 + normalize(ray).y * .72 + screen.y * .22);
                half3 water = lerp(half3(.009,.055,.20), half3(.035,.63,.76), surface);
                half3 submerged = scene * half3(.62,.86,.99) + half3(.005,.044,.105);
                // Keep the central character and nearby sheep legible through the blue haze.
                float nearFocus = (1 - smoothstep(_SeaFocus, _SeaFocus + 8, depth)) * (1 - smoothstep(.05,.52,dot(screen,screen)));
                submerged = lerp(submerged, scene, nearFocus * .83);
                // Transparent fish and score graphics share the background depth.
                // Keep their saturated markings visible even against the distant surface.
                float vivid = smoothstep(.38,.78,max(scene.r, max(scene.g,scene.b)) - min(scene.r,min(scene.g,scene.b)));
                float veil = lerp(.72,.35,vivid) * (1 - nearFocus * .82);
                half3 result = lerp(submerged, water, haze * veil);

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
                float2 impact = _TrainHit.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_MainTex_TexelSize.y < 0) impact.y = 1-impact.y;
                #endif
                float tHit = _TrainHit.z;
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
                UNITY_BRANCH if (_ForestNight > 0)
                {
                    float2 uv = input.uv;
                    #if UNITY_UV_STARTS_AT_TOP
                        if (_MainTex_TexelSize.y < 0) uv.y = 1-uv.y;
                    #endif
                    float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
                    float3 ray = mul((float3x3)_SeaCamera, float3((uv*2-1)*_SeaFrustum,-1));
                    float3 world = _SeaCamera._m03_m13_m23 + ray * depth;
                    float drift = sin(world.x*.32 + world.z*.17 + _Time.y*.43)
                                + sin(world.z*.51 - world.x*.12 - _Time.y*.26);
                    float low = 1-smoothstep(.3,5,world.y+drift*.72);
                    float mist = smoothstep(9,44,depth)*(.46+.43*low);
                    mist *= 1 - _CreatorOverview;
                    mist *= 1-step(_ProjectionParams.z*.999,depth);
                    half rim = smoothstep(.18,1.45,dot(edge,edge));
                    half3 cold = max(0,color.rgb-half3(.006,.012,.092)) * half3(.86,.97,.96);
                    // Lift terrain and silhouettes without blowing out bright wool or lightning.
                    cold += .95 * cold * saturate(1-cold);
                    half3 fog = half3(.16,.28,.35) * (.72+.43*low+.09*drift);
                    cold = lerp(cold,fog,mist*(1-smoothstep(.42,.87,luma)));
                    cold *= 1-rim*(.18+.08*_Storm.w);
                    color.rgb = lerp(color.rgb,cold,_ForestNight*(1-.8*_Storm.y));
                }
                half warmth = saturate((color.r - color.b) * 2.5);
                half3 moonlight = color.rgb * half3(.46, .46, .86) + half3(.036, .021, .095);
                color.rgb = lerp(color.rgb, moonlight, _Midnight * (1 - warmth * .86));
                UNITY_BRANCH if (_TrainFlash > 0)
                {
                    float2 sky = input.uv;
                    #if UNITY_UV_STARTS_AT_TOP
                        if (_MainTex_TexelSize.y < 0) sky.y = 1-sky.y;
                    #endif
                    float fork = Fork(float2((sky.x-.22)*1.65,sky.y*1.9-.9),18);
                    color.rgb += half3(.59,.52,1)*_TrainFlash*(fork+.19*sky.y*sky.y);
                }
                UNITY_BRANCH if (_TrainHit.w > 0)
                {
                    float2 delta = (input.uv-impact)*float2(_ScreenParams.x/_ScreenParams.y,1);
                    float r = length(delta);
                    float a = atan2(delta.y,delta.x+.000001);
                    float q = smoothstep(0,.34,tHit);
                    float ring = .075+.19*sqrt(q)+.012*abs(frac(a*3.82)*2-1);
                    float rim = 1-smoothstep(.001,.008,abs(r-ring));
                    float rays = abs(frac(a*5.093+.5)-.5);
                    float lines = (1-smoothstep(.004,.032,rays))*smoothstep(ring,ring+.06,r)
                        *(1-smoothstep(.25,.47,r));
                    float jag = abs(frac(a*1.273+.17*Bend(r*67,13))-.5);
                    float bolts = (1-smoothstep(.012,.038,jag))*smoothstep(.045,.09,r)*(1-smoothstep(.13,.23,r));
                    color.rgb += (1-q)*(half3(1,.64,.045)*(rim+bolts*1.5)+lines*.83);
                }
                half gold = smoothstep(.22,.74,color.r-color.b)*smoothstep(.64,.95,color.r);
                half3 dusk = color.rgb * half3(.4,.32,.58) + half3(.044,.02,.105);
                color.rgb = lerp(color.rgb, dusk, _Delivery * (1-gold));
                if (_Vacuum > 0)
                {
                    half vignette = smoothstep(.18,.92,dot(edge,edge));
                    half3 tint = lerp(half3(.38,.54,.93),half3(.97,.54,.34),input.uv.x);
                    color.rgb *= lerp(half3(1,1,1),tint*.63,vignette);
                }
                UNITY_BRANCH if (_FootDusk.x > 0)
                {
                    half blue = smoothstep(.06,.33,color.b-max(color.r,color.g));
                    half rim = smoothstep(.14,1.4,dot(edge,edge));
                    half shade = smoothstep(-.42,.18,input.uv.x+.36*input.uv.y-1.8*_FootDusk.w);
                    half3 warm = color.rgb * half3(1.06,.85,.82) + half3(.058,.012,.021);
                    warm *= 1-.17*rim-.18*shade-.14*_FootDusk.z;
                    warm += half3(.24,.14,.035)*_FootDusk.y*(.38+rim);
                    color.rgb = lerp(color.rgb,warm,_FootDusk.x*(1-.86*blue));
                }
                half3 baseWorld=color.rgb;
                UNITY_BRANCH if (_Volcano.x>0)
                    color.rgb=lerp(baseWorld,Caldera(baseWorld,input.uv),_Volcano.x);
                UNITY_BRANCH if (_DeepSea>0)
                    color.rgb=lerp(baseWorld,Underwater(baseWorld,input.uv),_DeepSea);
                UNITY_BRANCH if (_SheepContact.w != 0 && _Mirror <= 0)
                    color.rgb = ContactLight(color.rgb, edge, _SheepContact);
                UNITY_BRANCH if (_WorldFlip.x < 1.55 && _Mirror<=0)
                    color.rgb = WorldChange(color.rgb,input.uv);
                UNITY_BRANCH if ((_Renewal.w > 0 || (_Renewal.x > 0 && _Renewal.x < 1)) && _Mirror<=0)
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
