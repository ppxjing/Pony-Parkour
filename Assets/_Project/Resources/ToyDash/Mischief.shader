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
   float _Pillow, _Night, _Tree;
   struct V {float4 pos:SV_POSITION;float3 p:TEXCOORD0;};
   V vert(float4 p:POSITION){
    V o;
    if (_Tree > 0) {
     float3 root=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
     float3 delta=_WorldSpaceCameraPos-root;
     float dist=length(delta);
     float3 facing=delta/max(.001,dist);
     float3 right=normalize(cross(facing,float3(0,1,0))+float3(.00001,0,0));
     float width=length(unity_ObjectToWorld._m00_m10_m20);
     float3 world=root+width*(right*p.x+cross(right,facing)*p.y+facing*.49);
     o.pos=UnityWorldToClipPos(world);
     o.p=float3(p.xy,smoothstep(2,5,dist)*(1-smoothstep(32,58,dist)));
    } else {
     o.pos=UnityObjectToClipPos(p);o.p=(p.xyz-_Center)/_Size;
    }
    return o;
   }
   half4 frag(V i):SV_Target {
    float3 p=i.p;
    float2 q;
    float visibility=_Night;
    if(_Tree>0){
     float blink=smoothstep(.002,.021,abs(frac(_Time.y*.17+_Tree*19)-.5));
     q=p.xy*float2(2.65,3.15);
     q.y=q.y/max(.04,blink)+.2;
     visibility*=p.z*blink;
    }else if(_Pillow>.5){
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
     if(_Tree>0) slit=max(eyes,slit*.18);
     return half4(ink*.45+float3(1,.12,.55)*(eyes+halo),visibility*saturate(slit+halo));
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
