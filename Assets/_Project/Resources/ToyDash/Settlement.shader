Shader "ToyDash/Settlement"
{
 Properties { _MainTex("Texture",2D)="white"{} _Beat("Beat",Vector)=(0,1,1,0) }
 SubShader
 {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
   float4 _Beat;
   v2f vert(appdata_full v)
   {
       v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy*2-1; return o;
   }
   fixed4 frag(v2f i):SV_Target
   {
       float2 p=i.uv*_ScreenParams.xy/min(_ScreenParams.y,_ScreenParams.x*.5625);
       float r=length(p);
       float a=frac(atan2(p.x,p.y+.00001)/6.2831853+1);
       float edge=smoothstep(.38,1.28,length(i.uv));
       float t=max(0,_Beat.x-.13);
       float impact=step(.13,_Beat.x)*exp(-8*t);
       float3 hot=lerp(float3(1,.09,.035),float3(1,.84,.45),_Beat.z);
       float3 baseColor=lerp(float3(.02,.12,.105),float3(.01,.06,.05),edge);
       float radius=.396+.043*impact;
       float d=abs(r-radius);
       float tick=step(.76,frac(a*60+.38))*step(d,.019);
       float segment=step(.035,frac(a*10+.0175))*step(d,.004);
       float dial=max(tick,segment)*lerp(.16,1,step(a,_Beat.y));
       float flare=saturate(dial+.12*impact*exp(-8*d));
       float shade=.15+edge*(.58+.12*_Beat.w)+impact*.1;
       float3 col=lerp(baseColor,hot,saturate(flare+.13*edge*_Beat.w));
       // Tapered bands keep the two captions legible over the live score and gifts.
       float band=(1-smoothstep(.066,.083,abs(p.y-(p.y>0?.483:-.636))))*
                  (1-smoothstep(.35,.66,abs(p.x+.2*p.y-.129*sign(p.y))));
       col=lerp(col,baseColor,band*.94);
       return fixed4(col,max(max(shade,flare),band*.92));
   }
   ENDCG
  }
 }
}
