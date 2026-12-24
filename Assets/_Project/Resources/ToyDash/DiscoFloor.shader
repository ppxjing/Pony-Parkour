Shader "Hidden/ToyDash/DiscoFloor" {
 SubShader {
  Tags { "Queue"="Geometry-100" "RenderType"="Opaque" "TerrainCompatible"="True" }
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float4 _ToyDashFloorCenterTime, _ToyDashFloorBeats;
   struct V { float4 pos:SV_POSITION; float2 grid:TEXCOORD0; };
   V vert(float4 p:POSITION) {
    V o;
    o.pos=UnityObjectToClipPos(p);
    o.grid=(mul(unity_ObjectToWorld,p).xz-_ToyDashFloorCenterTime.xz)/3.5;
    return o;
   }
   half4 frag(V i):SV_Target {
    float2 cell=floor(i.grid);
    float2 local=abs(frac(i.grid)-.5);
    float edge=.5-max(local.x,local.y);
    float aa=max(.002,.45*max(fwidth(i.grid.x),fwidth(i.grid.y)));
    float tile=smoothstep(.026-aa,.026+aa,edge);
    float seed=frac(52.982*frac(dot(cell,float2(.06711,.00584))));
    float t=_ToyDashFloorCenterTime.w;
    // Delay each musical hit by distance. Keep earlier rings travelling during fast runs.
    float radius=length(cell+.5);
    float4 elapsed=t-_ToyDashFloorBeats-radius*.046;
    float4 pulse=saturate(1-abs(elapsed-.048)*lerp(5,21,step(elapsed,.048)));
    float ring=max(max(pulse.x,pulse.y),max(pulse.z,pulse.w));
    float sparkle=pow(saturate(.5+.5*sin(seed*39+t*7)),6);
    float power=max(ring,.77*sparkle);
    float hue=frac(.49+.46*seed+.06*sin(t+cell.x*.4));
    float3 rgb=saturate(abs(frac(hue+float3(0,.66667,.33333))*6-3)-1);
    float core=smoothstep(.035,.45,edge);
    float glow=.035+power*(.83+.35*core);
    float rim=(.16+.72*power)*exp(-max(0,edge-.026)*25);
    float3 color=float3(.009,.004,.032)+tile*(rgb*(glow+rim)+.16*power*power*core);
    // Fade fine detail where several tiles project onto a single pixel.
    return half4(lerp(color,float3(.12,.05,.26),smoothstep(.08,.45,aa)),1);
   }
   ENDCG
  }
 }
 Fallback "Diffuse"
}
