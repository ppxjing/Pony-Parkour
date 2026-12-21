Shader "Hidden/ToyDash/BedroomSky" {
 Properties { _Night ("Night", Range(0,1)) = 0 }
 SubShader {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float _Night, _Forest;
   float4 _Storm;
   struct V { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
   V vert(float4 p:POSITION){V o;o.pos=UnityObjectToClipPos(p);o.dir=p.xyz;return o;}
   float hash(float2 p){
    float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
   }
   float noise(float2 p){
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target {
    float3 d=normalize(i.dir);
    float h=saturate((d.y+.09)*1.55);
    float2 p=d.xz*5/(max(.01,d.y+.36));
    float n=noise(p)*.65+noise(p*2.6)*.25+noise(p*6)*.1;
    float cloud=smoothstep(.50,.68,n-d.y*.18);
    float3 day=lerp(float3(1,.86,.71),float3(.17,.62,1),sqrt(h));
    day=lerp(day,float3(1,.98,.96),cloud);
    float3 night=lerp(float3(.78,.27,.64),float3(.09,.07,.34),sqrt(h));
    night+=cloud*float3(.20,.11,.29);
    float2 uv=float2(atan2(d.x,d.z),asin(clamp(d.y,-1,1)));
    float2 s=uv*50;
    night+=step(.965,hash(floor(s)))*(1-smoothstep(.015,.09,length(frac(s)-.5)))*.8;
    float2 m=uv-float2(1.81,.112);
    float radius=length(m);
    float moon=(1-smoothstep(.049,.052,radius))*smoothstep(.042,.045,length(m-float2(.023,.019)));
    night+=float3(1,.22,.56)*(.48*exp(-radius*15)+moon*1.6);
    if (_Forest > 0 || _Storm.x > 0) {
     float bank=noise(uv*6+float2(_Time.y*.16,0));
     float2 rain=float2(uv.x-uv.y*.16,uv.y)*float2(310,32);
     rain.y+=_Time.y*17;
     float drop=hash(floor(rain));
     float streak=step(.87,drop)*saturate(1-abs(frac(rain.x)-.5)*5)*sin(frac(rain.y)*3.14);
     float3 storm=lerp(float3(.09,.13,.28),float3(.36,.43,.61),bank*.65+cloud*.35);
     if (_Forest > 0) {
      float cover=smoothstep(.28,.76,bank*.48+n*.52);
      float horizon=exp(-max(0,d.y)*7);
      float3 overcast=lerp(float3(.012,.019,.043),float3(.17,.27,.32),horizon);
      overcast*=1-.78*cover;
      overcast+=float3(.49,.73,.85)*(moon+.34*exp(-radius*12))*(1-.65*cover);
      night=overcast;
      storm=overcast+streak*.13;
     } else {
      storm+=moon*float3(.66,.75,1)+streak*.24;
     }
     float arc=abs(frac(uv.x*.76+.13+.095*noise(uv.yy*17)+.027*noise(uv.yy*83))-.5);
     storm+=_Storm.y*(.86+1.5*exp(-arc*360))*float3(.66,.8,1);
     night=lerp(night,storm,_Storm.x);
    }
    return half4(lerp(day,night,_Night),1);
   }
   ENDCG
  }
 }
}
