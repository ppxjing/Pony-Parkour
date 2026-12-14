Shader "ToyDash/SwitchPanels" {
Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
 Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
 V vert(appdata_base a) { V o; o.pos=UnityObjectToClipPos(a.vertex); o.uv=a.texcoord; return o; }
 float _Phase;
 float4 frag(V v):SV_Target {
    float2 uv=v.uv;
    float t=_Phase*2.1;
    float4 cream=float4(1,.96,.84,1);
    float4 col=float4(.035,.055,.12,.43+.17*abs(uv.y-.5)*2);
    float2 ray=uv-.5;
    float spoke=atan2(ray.y,abs(ray.x)+.0001)*37;
    float streak=smoothstep(.95,1,sin(spoke*2.3+sin(spoke*4)));
    float trail=saturate(1-abs(frac(length(ray)*2.4-t*.92+sin(floor(spoke)))-.5)*4);
    col=lerp(col,cream,.8*streak*trail*smoothstep(.34,.49,abs(ray.x)));
    #ifndef UNITY_COLORSPACE_GAMMA
    col.rgb=GammaToLinearSpace(col.rgb);
    #endif
    return col;
 }
 ENDCG
 }
}
}
