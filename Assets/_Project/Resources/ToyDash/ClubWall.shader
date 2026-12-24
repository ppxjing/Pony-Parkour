Shader "ToyDash/ClubWall" {
 Properties { _Color("Tint",Color)=(1,1,1,1) }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Cull Off
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float4 _Cue, _Color, _PanelSize;

   float tube(float d, float width) {
    return exp2(-d/width) + .22*exp2(-d/(width*6));
   }

   half4 frag(v2f_img i):SV_Target {
    float t=_Cue.y, beat=_Cue.z;
    float2 p=(i.uv-float2(.5,0))*_PanelSize.xy-float2(0,20);
    float3 ice=float3(.01,.68,1), pink=float3(1,.012,.42);
    float3 violet=float3(.32,.025,1);
    float3 col=float3(.006,.002,.028);
    float x=abs(p.x);
    float3 tint=lerp(ice,pink,smoothstep(-18,18,p.x));

    // Log spacing makes each ring grow faster as it travels out to the wings.
    float2 q=abs(p)*float2(.68,1);
    float r=max(max(q.x,q.y),dot(q,float2(.7071,.7071)));
    float lane=log2(max(r,1)/12)*2.45-t*1.85;
    float d=abs(frac(lane+.5)-.5);
    float mask=smoothstep(9,15,r)*(1-smoothstep(43,67,r));
    float3 arch=lerp(violet,tint,.5+.5*cos(floor(lane+.5)*3.14159));
    col+=mask*(arch*tube(d,.021)*(.84+.48*beat)+.28*exp2(-d*85));

    // Segmented LED columns mirror one another across the stage.
    float2 grid=float2(x/2.45,(p.y+18)/.92);
    float bar=floor(grid.x);
    float wave=.5+.31*sin(bar*.81-t*6.4)+.19*sin(bar*2.33+t*9);
    float drive=saturate(wave*(.74+.22*sin(t*4.2))+.53*sqrt(beat));
    float level=4+46*smoothstep(.04,.94,drive);
    float2 led=abs(frac(grid)-.5);
    float lit=(1-smoothstep(.36,.47,led.x))*(1-smoothstep(.29,.48,led.y));
    float3 meter=lerp(tint,violet,.78*smoothstep(4,45,grid.y));
    float row=floor(grid.y);
    float cap=saturate(1-abs(row-level-1));
    col+=(meter*.62*saturate(level-row)+(tint+.24)*cap)
        *lit*smoothstep(19,34,x)*step(0,grid.y);

    // Sweep two banks of narrow lasers through the haze.
    for(int side=-1;side<=1;side+=2) {
     float2 v=float2(46+side*p.x,p.y+15);
     float a=atan2(v.y,v.x)-.59-.24*sin(t*1.65+side*.45);
     float fan=clamp(floor(a/.105+.5),-2,2);
     float dist=abs(a-fan*.105)*length(v);
     float fade=1-smoothstep(25,86,length(v));
     col+=(side<0?pink:ice)*tube(dist,.088)*fade*(.67+.33*beat);
    }
    return half4(col*_Color.rgb,1);
   }
   ENDCG
  }
 }
}
