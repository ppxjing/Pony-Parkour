Shader "Hidden/ToyDash/DiscoFloor" {
 SubShader {
  Tags { "Queue"="Geometry-100" "RenderType"="Opaque" "TerrainCompatible"="True" }
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float4 _Center, _Cue;
   struct V { float4 pos:SV_POSITION; float2 grid:TEXCOORD0; };
   V vert(float4 p:POSITION) {
    V o;
    o.pos=UnityObjectToClipPos(p);
    o.grid=(mul(unity_ObjectToWorld,p).xz-_Center.xz)/3.5;
    return o;
   }
   half4 frag(V i):SV_Target {
    float2 cell=floor(i.grid);
    float2 local=abs(frac(i.grid)-.5);
    float edge=.5-max(local.x,local.y);
    float aa=max(.002,.45*max(fwidth(i.grid.x),fwidth(i.grid.y)));
    float tile=smoothstep(.026-aa,.026+aa,edge);
    float seed=frac(52.982*frac(dot(cell,float2(.06711,.00584))));
    float t=_Cue.y;
    float wave=sin(length(cell+.5)*1.21-t*3.4);
    float hue=frac(.52+.47*seed+.09*wave+.065*sin(t+cell.x*.4));
    float3 rgb=saturate(abs(frac(hue+float3(0,.66667,.33333))*6-3)-1);
    float glow=.28+.19*wave+.17*seed+.16*_Cue.z;
    float rim=.19*exp(-edge*15);
    float3 color=float3(.024,.012,.075)+tile*(rgb+.09)*(glow+rim);
    // Fade fine detail where several tiles project onto a single pixel.
    return half4(lerp(color,float3(.12,.05,.26),smoothstep(.08,.45,aa)),1);
   }
   ENDCG
  }
 }
 Fallback "Diffuse"
}
