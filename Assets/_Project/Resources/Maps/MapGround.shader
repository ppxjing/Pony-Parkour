Shader "ToyDash/MapGround"
{
    Properties {
        [HideInInspector] _Control ("Terrain splat",2D)="white"{}
        _Color ("Base",Color)=(1,1,1,1)
        _Path ("Path",Color)=(1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Geometry-100" "RenderType"="Opaque" "TerrainCompatible"="True" }
        CGPROGRAM
        #pragma surface surf Lambert
        #pragma target 3.0
        sampler2D _Control;
        fixed4 _Color, _Path;
        struct Input { float2 uv_Control; float3 worldPos; };
        float hash(float2 p) {
            float3 q=frac(p.xyx*.1031);
            q+=dot(q,q.yzx+33.33);
            return frac((q.x+q.y)*q.z);
        }
        float noise(float2 p) {
            float2 a=floor(p),b=frac(p);
            b=b*b*(3-2*b);
            return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),
                        lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
        }
        void surf(Input i, inout SurfaceOutput o) {
            half4 splat=tex2D(_Control,i.uv_Control);
            float2 p=i.worldPos.xz;
            float grain=noise(p*.38)*.5+noise(p*1.7)*.32+noise(p*8)*.18;
            half3 color=lerp(_Color.rgb,_Path.rgb,saturate(splat.r+splat.a+.25*grain));
            color*=.64+.32*grain;
            o.Albedo=color*.9;
            o.Emission=color*.10;
            o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
