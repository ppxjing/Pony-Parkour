Shader "ToyDash/Jackpot"
{
    Properties
    {
        _MainTex ("Gold type", 2D) = "white" {}
        [HideInInspector] _First ("Glyphs 1-4", Vector) = (0,0,0,0)
        [HideInInspector] _Middle ("Glyphs 5-8", Vector) = (0,0,0,0)
        [HideInInspector] _Last ("Glyphs 9-12", Vector) = (0,0,0,0)
        _Count ("Characters", Float) = 1
        _Sweep ("Reflection", Float) = -1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _First, _Middle, _Last;
            float _Count, _Sweep;
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Output vert(appdata_base input)
            {
                Output o;
                o.pos = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord.xy;
                return o;
            }
            fixed4 frag(Output input) : SV_Target
            {
                float2 uv = input.uv;
                float2 p = uv - .5;
                float span = min(.87, .195 * _Count);
                float col = (p.x / span + .5) * _Count;
                int i = clamp((int)floor(col), 0, 11);
                float4 group = i < 4 ? _First : (i < 8 ? _Middle : _Last);
                float symbol = group[i % 4];
                float2 continuous = float2(col, p.y * 1.06 + .5);
                float2 cell = continuous - float2(i,0);
                float2 tile = float2(fmod(symbol,4), 3-floor(symbol/4));
                // Use continuous derivatives to keep adjacent glyphs out of the mip selection.
                float4 ink = tex2Dgrad(_MainTex, (tile + clamp(cell,.025,.975)) * .25,
                    ddx(continuous) * .25, ddy(continuous) * .25);
                ink.a *= step(max(abs(cell.x-.5),abs(cell.y-.5)),.5) * step(col,_Count);
                float shine = saturate(1 - abs(uv.x + p.y*.32 - _Sweep) * 6);
                ink.rgb = lerp(ink.rgb, float3(1,1,.92), shine * .68);
                return ink;
            }
            ENDCG
        }
    }
}
