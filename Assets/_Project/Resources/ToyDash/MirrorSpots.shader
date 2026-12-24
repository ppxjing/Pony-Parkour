Shader "ToyDash/MirrorSpots" {
 Properties {
  _Color("Tint", Color)=(1,1,1,1)
  _Wall("Wall", Float)=0
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Blend One One
  ZWrite Off
  Cull Back
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   float4 _Spin, _PanelSize, _Color;
   float _Wall;

   half4 frag(v2f_img i):SV_Target {
    float2 p=i.uv-.5;
    float2 grid;
    float fade;
    if (_Wall>.5) {
     // One full turn advances exactly one repeat of the facet pattern.
     float2 wall=p*_PanelSize.xy;
     wall.y+=_PanelSize.y*.5-2;
     grid=wall/4.6;
     grid.y-=.72*_Spin.x+.38*sin(grid.x*.54)*_Spin.y;
     grid.x-=32*_Spin.z;
     fade=smoothstep(0,3,wall.y)*(1-smoothstep(50,84,wall.y));
    } else {
     float2 ground=p*180;
     grid=mul(float2x2(_Spin.y,-_Spin.x,_Spin.x,_Spin.y),ground)/4.1;
     fade=1-smoothstep(54,88,length(ground));
    }

    // Stable offsets keep the spots attached to the same facets through a rotation.
    float2 cell=floor(grid);
    cell.x=frac(cell.x/32)*32;
    float3 seed=frac(float3(cell.xyx)*float3(.1031,.1030,.0973));
    seed+=dot(seed,seed.yzx+33.33);
    seed=frac((seed.xxy+seed.yzz)*seed.zyx);
    float2 local=frac(grid)-.5;
    float2 delta=local-(seed.xy-.5)*.48;
    float radius=.057+.071*seed.z;
    float r2=dot(delta,delta)/(radius*radius);
    float aa=min(.8,length(fwidth(grid))/radius);
    float core=1-smoothstep(.48-aa,1.1+aa,r2);
    float2 falloff=1-smoothstep(.32,.5,abs(local));
    float halo=(.42*exp2(-r2*.32)+.09*exp2(-r2*.09))*falloff.x*falloff.y;
    float3 tint=lerp(float3(.17,.78,1),float3(1,.23,.76),seed.x);
    float glint=.78+.22*dot(_Spin.xy,seed.xy*2-1);
    float3 light=lerp(tint,1,.77)*core*1.24+tint*halo;
    return half4(light*_Color.rgb*fade*glint*(.92+.32*_Spin.w),0);
   }
   ENDCG
  }
 }
}
