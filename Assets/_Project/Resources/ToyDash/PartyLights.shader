Shader "ToyDash/PartyLights" {
 Properties { _Color("Tint",Color)=(1,1,1,1) _Mode("Surface",Float)=0 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Blend One OneMinusSrcAlpha
  ZWrite Off
  Cull Off
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float4 _Color, _Beats, _Cue;
   float _Mode;
   float hash(float2 p) {
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p) {
    float2 b=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(hash(b),hash(b+float2(1,0)),f.x),
                lerp(hash(b+float2(0,1)),hash(b+1),f.x),f.y);
   }
   half4 frag(v2f_img i):SV_Target {
    float2 p=i.uv*2-1;
    float t=_Cue.y, beat=_Cue.z;
    float3 cyan=float3(.03,.72,1), pink=float3(1,.035,.57);
    float3 col=0;
    float opacity=0;
    if (_Mode>1.5) {
     float r=length(p);
     float a=atan2(p.y,p.x);
     float arc=smoothstep(.1,.32,frac(a*1.90986));
     col=cyan*exp2(-abs(r-.84)*45)*(.32+arc)+pink*exp2(-abs(r-.69)*60);
     col+=exp2(-abs(r-.83)*14)*.25;
    } else if (_Mode>.5) {
     float2 lines=frac(p.x*8+float2(1,-1)*(p.y*3.5+t*.68)+.5)-.5;
     float2 beams=exp2(-abs(lines)*95)+.12*exp2(-abs(lines)*13);
     col=(cyan*beams.x+pink*beams.y)*(.45+.32*beat)
        *(1-smoothstep(.63,1,abs(p.y)))*(1-smoothstep(.72,1,abs(p.x)));
    } else {
     float r=length(p);
     float2 q=p*7+float2(.28,-.12)*t;
     float mist=noise(q)*.6+noise(q*2.7-t*.27)*.3+noise(q*6.2)*.1;
     opacity=smoothstep(.38,.82,mist)*.47*smoothstep(.12,.33,r)*(1-smoothstep(.65,.99,r));
     col=lerp(float3(.33,.6,1),float3(.62,.33,1),noise(q*.7))*opacity;
     float4 dt=t-_Beats;
     float4 d=abs(r-dt*1.27);
     float4 ring=(exp2(-d*255)+.26*exp2(-d*58))*step(0,dt);
     col+=lerp(cyan,pink,.5+.5*sin(r*9-t*3))*dot(ring,1)*1.24*(1-smoothstep(.65,.99,r));
    }
    return half4(col*_Color.rgb,opacity);
   }
   ENDCG
  }
 }
}
