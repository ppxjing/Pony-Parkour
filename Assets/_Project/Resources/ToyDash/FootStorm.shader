Shader "ToyDash/FootStorm" {
 Properties { _Depth("Write depth",Float)=0 _Beat("Contact",Float)=0 _ScreenFX("Screen",Float)=0 _Pulse("Pulse",Float)=0 _MainTex("Texture",2D)="white"{} }
 SubShader {
 Tags {"Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Cull Off ZWrite [_Depth] Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
 float _Beat,_ScreenFX,_Pulse;
 v2f vert(appdata_full v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy*2-1;o.color=v.color;return o;}
 float hash(float n){return frac(sin(n*73.14)*921.28);}
 fixed4 frag(v2f i):SV_Target {
   if(_ScreenFX>1.5) return i.color;
   float2 p=i.uv; float r=length(p); float a=atan2(p.y,p.x+.00001);
   float t=_Beat;
   float3 red=float3(1,.08,.025),gold=float3(1,.72,.095),ice=float3(.1,.8,1);
   if(_ScreenFX>.5){
      float edge=smoothstep(.38,1.28,r);
      float build=smoothstep(2.5,11,t);
      float hush=smoothstep(12.65,13.9,t)*(1-smoothstep(14.23,14.25,t));
      float flash=smoothstep(14.22,14.25,t)*(1-smoothstep(14.25,14.54,t));
      float spoke=hash(floor((a+3.142)*39)+floor(t*16));
      float ray=smoothstep(1.22-spoke*.47,1.3-spoke*.47,r)*step(.72,spoke);
      float power=(.12+.46*build+.14*_Pulse)*(1-smoothstep(12.68,13,t))+.94*flash;
      float3 c=lerp(float3(.3,.025,.18),red,edge);
      float volley=smoothstep(.32,.55,t)*(1-smoothstep(5.56,5.88,t));
      float kick=volley*(.55+.45*pow(abs(cos((t-.5)*(3.52+.27*t))),4));
      float slam=smoothstep(6.17,6.38,t)*(1-smoothstep(6.56,6.95,t));
      kick=max(kick,slam);
      ice=lerp(ice,float3(1,.08,.48),smoothstep(2.5,2.8,t));
      ice=lerp(ice,gold,smoothstep(5.24,5.56,t));
      float streak=smoothstep(.68,.94,hash(floor((a+3.142)*78))) * smoothstep(.52,1.16,r);
      ray=max(ray,streak*kick);
      c=lerp(c,lerp(float3(.04,.06,.38),ice,ray),kick);
      power+=kick*.37;
      c=lerp(c,lerp(gold,ice,kick),ray); c=lerp(c,float3(.07,.025,.14),hush);
      // After the lob, alternate cool and hot impact frames around a clear centre.
      float drum=smoothstep(7.1,7.36,t)*(1-smoothstep(12.56,12.74,t));
      float3 ink=lerp(float3(.08,.02,.33),float3(.54,.022,.15),smoothstep(8.9,11.9,t));
      float spokes=smoothstep(.68,.94,hash(floor((a+3.142)*63)+floor(t*9)));
      float rush=drum*_Pulse*smoothstep(.48,1.04,r)*spokes;
      ray=max(ray,rush);
      c=lerp(c,lerp(ink,lerp(float3(.21,.92,1),gold,smoothstep(9.05,10.15,t)),ray),drum);
      power=(power+rush*.24)*(1-.46*smoothstep(8.6,9.5,t)*(1-smoothstep(12.6,13,t)));
      // A travelling burst follows the contact instead of whitening the entire screen.
      float shock=max(saturate(1-(t-6.56)/.48)*step(6.56,t),saturate(1-(t-14.24)/.65)*step(14.24,t));
      float front=abs(r-(.20+1.26*(1-shock*shock))+.045*sin(a*19+shock*8));
      float corona=(1-smoothstep(.014,.1,front))*smoothstep(.32,.69,r)*sqrt(shock);
      float blade=step(.56,spokes)*smoothstep(.46,1.2,r)*shock;
      float impact=max(corona,blade);
      c=lerp(c,float3(1,.81,.19),shock*ray);
      c=lerp(c,float3(1,.94,.70),flash*.48);
      c=lerp(c,lerp(gold,float3(1,1,.98),corona),impact);
      return fixed4(c,saturate((edge*.63+ray*.7)*power + hush*(.19+.47*edge)+.29*flash+.86*impact)*(1-smoothstep(14.55,15,t)));
   }
   clip(1-r);
   if(t<0){
      float f=saturate(1+t/.72);
      float ring=1-smoothstep(.006,.018,abs(r-.49));
      float ticks=step(.57,frac(a*3.82))*step(.505,r)*step(r,.55);
      float disk=1-smoothstep(.46,.49,r);
      float core=1-smoothstep(.008,.016,abs(r-.48*f));
      return fixed4(lerp(red,gold,core+ticks),saturate((.35*disk+ring+ticks+.6*core)*smoothstep(0,.18,f)));
   }
   float q=saturate(t/.65); float radius=.25+.72*(1-(1-q)*(1-q));
   float band=1-smoothstep(.009,.032,abs(r-radius+.013*sin(a*16)));
   float inner=1-smoothstep(.006,.021,abs(r-.83*radius));
   float spikes=pow(abs(sin(13*a+.5*sin(a*7))),12)*smoothstep(.21,.33,r)*step(r,radius);
   float crack=abs(frac(a*1.91+.036*sin(47*r)+.085*sin(16*r))-.5);
   float bolt=(1-smoothstep(.006,.026,crack))*step(r,radius);
   return fixed4(lerp(ice,gold,saturate(spikes+bolt+inner)),saturate(band+inner+spikes+bolt+.3*step(r,radius))*(1-q));
 }
 ENDCG
 }
 }
}
