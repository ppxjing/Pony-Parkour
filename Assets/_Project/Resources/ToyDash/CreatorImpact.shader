Shader "ToyDash/CreatorImpact" {
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent"}
 Blend One One Cull Off ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 half4 _Glow;
 struct V {float4 pos:SV_POSITION;float4 uv:TEXCOORD0;};
 V vert(appdata_base v){
   V o;
   o.pos=UnityObjectToClipPos(v.vertex);
   o.uv=v.texcoord;
   return o;
 }
 half4 frag(V i):SV_Target {
   float r=length(i.uv.xy);
   if (i.uv.z > 3.5) {
     float ripple=exp2(-175*abs(r-.86))+.44*exp2(-100*abs(r-.81));
     float skirt=exp2(-20*abs(r-.78))*.23;
     return half4((_Glow.rgb*(ripple+skirt)+.4*ripple)*i.uv.w,0);
   }
   if (i.uv.z > 2.5) {
     float2 q=float2(i.uv.x,i.uv.y+.83);
     float radius=length(q);
     float angle=atan2(q.x,q.y+.0001);
     float spike=pow(abs(cos(angle*8)),16)*exp2(-3.5*radius);
     float spark=exp2(-72*abs(radius-(.68+.26*sin(5*angle))))*pow(abs(cos(angle*11)),6);
     float burst=(spike+spark)*smoothstep(.02,.18,q.y)+exp2(-6*radius);
     return half4((_Glow.rgb+.38)*burst*i.uv.w,0);
   }
   if (i.uv.z > 1.5) {
     float t = i.uv.y*.5+.5;
     float d = abs(i.uv.x) / (1.15-.85*t);
     float core = exp2(-9*d);
     float haze = exp2(-4*d);
     return half4((_Glow.rgb*(core+.6*haze)+.38*core)*(1-t)*(1-t)*i.uv.w,0);
   }
   float ring=exp2(-48*abs(r-.83))+.42*exp2(-15*abs(r-.72));
   float star=exp2(-12*min(abs(i.uv.x),abs(i.uv.y))-3*r);
   if (i.uv.z > .5) {
     float halo = exp2(-5*abs(r-.7));
     float flare = exp2(-8*r*r);
     return half4((_Glow.rgb*(ring+halo*.38+star)+flare)*i.uv.w,0);
   }
   return half4(_Glow.rgb*(ring+star)*i.uv.w,0);
 }
 ENDCG
 }
 }
}
