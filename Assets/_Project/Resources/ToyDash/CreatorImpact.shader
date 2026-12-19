Shader "ToyDash/CreatorImpact" {
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent"}
 Blend One One Cull Off ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float life:TEXCOORD1;};
 V vert(appdata_base v){
   V o;
   o.pos=UnityObjectToClipPos(v.vertex);
   o.uv=v.texcoord.xy*2-1;
   o.life=unity_ObjectToWorld._m11;
   return o;
 }
 half4 frag(V i):SV_Target {
   float r=length(i.uv);
   float ring=exp2(-48*abs(r-.83))+.42*exp2(-15*abs(r-.72));
   float star=exp2(-12*min(abs(i.uv.x),abs(i.uv.y))-3*r);
   return half4(float3(1,.59,.16)*(ring+star)*i.life,0);
 }
 ENDCG
 }
 }
}
