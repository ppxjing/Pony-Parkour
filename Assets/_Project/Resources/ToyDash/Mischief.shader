Shader "Hidden/ToyDash/Mischief" {
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   Offset -1, -1
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float3 _Center, _Size;
   float _Pillow, _Night;
   struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;};
   V vert(float4 p:POSITION){
    V o;o.pos=UnityObjectToClipPos(p);o.p=(p.xyz-_Center)/_Size;return o;
   }
   half4 frag(V i):SV_Target {
    float3 p=i.p;
    float2 q;
    if(_Pillow>.5){
     clip(p.y-.06);
     q=p.xz*float2(2.8,2.2);
    }else{
     clip(max(abs(p.x),abs(p.z))-.43);
     q=float2(abs(p.x)>abs(p.z)?p.z:p.x,p.y-.012)*float2(3.8,4.6);
    }
    q.x=abs(q.x);
    float2 eye=q-float2(.39,.2);
    eye.y-=eye.x*.44;
    float r=length(eye*float2(1,1.8));
    float eyes=1-smoothstep(.166,.19,r);
    float3 ink=float3(.18,.035,.21);
    if(_Pillow<.5){
     float slit=1-smoothstep(.26,.31,abs(q.y-.2)+.28*q.x);
     float halo=.7*exp(-6*r);
     return half4(ink*.45+float3(1,.12,.55)*(eyes+halo),_Night*saturate(slit+halo));
    }
    float y=q.y-.56*q.x*q.x;
    float smile=smoothstep(-.47,-.44,y-.44*q.x*q.x)*(1-smoothstep(-.19,-.16,y));
    float fang=step(abs(q.x-.32)*2-.39,y);
    return half4(lerp(ink,float3(1,.84,.94),fang*smile),max(eyes,smile)*_Night);
   }
   ENDCG
  }
 }
}
