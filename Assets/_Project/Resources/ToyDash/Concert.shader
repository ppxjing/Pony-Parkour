Shader "ToyDash/Concert" {
 Properties { _Color("Color",Color)=(1,1,1,1) _Mode("Mode",Float)=0 _Beat("Beat",Float)=0 _Clock("Clock",Float)=0 }
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent"}
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 _Color;
 float _Clock,_Beat,_Mode;
 float neon(float d,float w) {return exp(-abs(d)/w)+.32*exp(-abs(d)/(w*5));}
 float4 frag(v2f_img i):SV_Target {
   float2 p=i.uv*2-1;
   float3 c=_Color.rgb;
   float r=length(p);
   if(_Mode>3.5){
     float2 grid=i.uv*float2(18,10);
     float2 f=abs(frac(grid)-.5);
     float tile=1-smoothstep(.39,.5,max(f.x,f.y));
     float seed=frac(dot(floor(grid),float2(.618,.427)));
     float3 facet=lerp(float3(.04,.7,1),float3(1,.06,.64),seed);
     return float4(.04+tile*(facet*(.35+seed)+step(.87,seed)),1);
   }
   if(_Mode>2.5){

     float stripe=1-smoothstep(.37,.46,abs(p.x));
     return float4(lerp(float3(.1,1,1),float3(1,.2,.53),i.uv.y),stripe);
   }
   if(_Mode>1.5){
     float a=atan2(p.y,p.x);
     float glow=neon(r-.68,.035)+neon(r-.47,.019)*.7;
     glow+=pow(saturate(cos(a*10)),12)*neon(r-.78,.1);
     return float4(lerp(c,1,saturate(glow*.7)),saturate(glow)*_Color.a);
   }
   if(_Mode>.5){
     float2 q=p-float2(-.2,-.39);
     float head=length(float2(q.x,q.y-.32*q.x)*float2(.84,1.18))-.33;
     float stem=max(abs(p.x-.105)-.088,abs(p.y-.18)-.55);
     float flag=max(abs(p.x-.36)-.32,abs(p.y-.58+.4*(p.x-.36))-.13);
     float d=min(head,min(stem,flag));
     return float4(lerp(c,1,saturate(-d*5+.18)),saturate(.95-d*23)+.34*exp(-abs(d)*8));
   }
   float2 b=p*float2(1,2.25);
   float3 col=float3(.032,.027,.11)+.06*cos(9*b.y)*cos(70*b.x)*cos(70*b.y);
   float a=abs(b.x);
   col+=c*.65*neon(max(a-.94,abs(b.y)-2.18),.012);
   float2 v=b-float2(0,b.y>.18?.87:-.94);
   float radius=length(v)/(b.y>.18?.7:.88);
   float angle=atan2(v.y,v.x);
   if(radius<1.08){
      float seg=step(.15,frac(angle*7.64));
      float pulse=.56+.44*cos(angle*3+_Clock*5);
      col=.035+.09*pow(saturate(sin(radius*21)),4);
      col+=lerp(c,c.brg,.38*pulse)*(neon(radius-.94,.026)+seg*neon(radius-.81,.046)*(.55+pulse)+neon(radius-.35-_Beat*.09,.025));
      col+=c*(.55+_Beat)*exp(-radius*radius*14);
   }
   if(a>.81 && abs(b.y)<1.79){
      float bars=step(.23,frac(b.y*10))*step(a,.9)*step(abs(b.y),.7+.9*_Beat+.22*sin(_Clock*7));
      col+=bars*c*1.4;
   }
   return float4(col,1);
 }
 ENDCG
 }
 }
}
