Shader "ToyDash/RamGold" {
 SubShader {
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct Vertex { float4 p:POSITION; float3 normal:NORMAL; float4 c:COLOR; };
   struct Fragment { float4 p:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float4 color:COLOR; };
   Fragment vert(Vertex v) {
    Fragment o;
    o.p=UnityObjectToClipPos(v.p);
    o.world=mul(unity_ObjectToWorld,v.p).xyz;
    o.color=v.c;
    o.normal=mul((float3x3)unity_ObjectToWorld,v.normal);
    return o;
   }
   float4 frag(Fragment i):SV_Target {
    float3 view=normalize(_WorldSpaceCameraPos-i.world);
    float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
    if(dot(i.normal,i.normal)>.01) n=normalize(i.normal);
    n*=sign(dot(n,view));
    float rim=pow(1-saturate(dot(n,view)),3);
    float3 r=reflect(-view,n);
    float band=smoothstep(.28,.45,r.y)*(1-smoothstep(.46,.64,r.y));
    float3 c=i.color.rgb;
    float key=saturate(dot(n,normalize(float3(-.5,.85,-.4))));
    float3 lit=c*(float3(.46,.42,.52)+.68*key+.17*n.y)
        + (band*.44+rim*.68)*(c+.14)+float3(.08,.65,.78)*rim*.48;
    // FBX vertex alpha tags emissive gems, polished metals and stone.
    float metal=1-smoothstep(.08,.3,abs(i.color.a-.55));
    float glint=pow(saturate(dot(r,normalize(float3(-.6,.75,-.48)))),32)
                +.8*pow(saturate(dot(r,normalize(float3(.65,.5,-.65)))),24);
    float3 polished=c*(.46+.59*key+.32*n.y+.58*band)
        +float3(1,.92,.64)*(glint+rim*.42)+float3(.04,.16,.21)*rim;
    c=lerp(c,lerp(lit,polished,metal),step(.1,i.color.a));
    #ifndef UNITY_COLORSPACE_GAMMA
    c=GammaToLinearSpace(c);
    #endif
    return float4(c,1);
   }
   ENDCG
  }
 }
}
