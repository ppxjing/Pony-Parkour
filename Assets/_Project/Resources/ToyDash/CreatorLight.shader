Shader "ToyDash/CreatorLight"
{
 Properties { [PerRendererData] _MainTex("Texture",2D)="white"{} }
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent"}
 Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 _Shot;
 float _Moon;
 struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
 v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
 float rnd(float x){return frac(sin(x*47.83)*1253.29);}
 float4 frag(v2f i):SV_Target {
   float t=_Shot.x, fade=_Shot.z*_Shot.w;
   float2 uv=i.uv,p=(uv-.5)*float2(_Shot.y,1);
   float bars=1-smoothstep(.044*fade,.044*fade+.002,min(uv.y,1-uv.y));
   float fall=smoothstep(5.58,6.23,t)*(1-smoothstep(7.65,8.41,t));
   float rise=smoothstep(.55,1.25,t)*(1-smoothstep(2.25,2.82,t));
   float sparks=0;
   [unroll] for(int k=0;k<3;k++){
     float x=(p.x+.075*sin(t*1.9+p.y*3+k)+.12*p.y)*float(27+k*14);
     float h=rnd(floor(x)+k*313);
     float y=frac(uv.y+h*87+(t-5.5)*(fall>0?1:-1)*(.64+1.4*h));
     float dx=abs(frac(x)-.5);
     float tail=fall>0?y:1-y;
     sparks+=exp2(-dx*28-tail*27)*step(.38,h);
   }
   float flash=.38*exp2(-52*(t-2.79)*(t-2.79))+.64*exp2(-48*(t-3.34)*(t-3.34));
   float release=exp2(-92*(t-5.49)*(t-5.49));
   float ray=exp2(-abs(p.y-.08)*84-abs(p.x)*2);
   float shade=.36*smoothstep(.22,.99,length(p))*fade;
   float3 tint=lerp(float3(1,.61,.16),float3(.24,.74,1),_Moon);
   float beat=t-7.26-.445*clamp(floor((t-7.26)/.445+.5),0,2);
   float impact=exp2(-120*beat*beat);
   float gate=exp2(-10*abs(.96-uv.y))*(.58+.21*sin(p.x*33+t*4)+.14*sin(p.x*91-t*5));
   float3 light=tint*(sparks*fall+.82*gate*fall+impact*.13*exp2(-2*length(p)));
   light+=float3(1,.72,.29)*sparks*rise+float3(1,.88,.57)*flash*(.18+.7*ray);
   light+=float3(1,.78,.39)*release*(.82+.35*ray);
   return float4(light*(1-bars),saturate(shade+bars*fade+.67*release));
 }
 ENDCG
 }
 }
}
