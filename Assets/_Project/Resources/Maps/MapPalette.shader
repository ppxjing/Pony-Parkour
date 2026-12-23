Shader "ToyDash/MapPalette"
{
    Properties {
        _Color ("Tint",Color) = (1,1,1,1)
        _MainTex ("Surface",2D) = "white" {}
        _Style ("0 vertex colour, 1 stone, 2 leaves", Float) = 0
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Style;
        struct Input { float2 uv_MainTex; float4 color:COLOR; };
        void surf(Input i, inout SurfaceOutput o) {
            half4 tex = tex2D(_MainTex,i.uv_MainTex);
            if (_Style > 1.5) clip(tex.a-.48);
            half3 paint=i.color.rgb;
            #ifdef UNITY_COLORSPACE_GAMMA
                paint=LinearToGammaSpace(paint);
            #endif
            half3 c = _Color.rgb * (_Style < .5 ? paint : .58 + dot(tex.rgb,half3(.24,.66,.10)));
            o.Albedo = c*.82;
            o.Emission = c*.18;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
