Shader "ToyDash/SwitchPanels" {
Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
 Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
 V vert(appdata_base a) { V o; o.pos=UnityObjectToClipPos(a.vertex); o.uv=a.texcoord; return o; }
 float4 _Flow; // phase, left strength, viewport width, viewport height
 float2 _Widths;
 static const float4 ink=float4(.025,.14,.18,1);
 static const float4 cream=float4(1,.96,.84,1);
 float edge(float2 p,float2 a,float2 b) {
    float2 v=b-a;
    return length(p-a-v*saturate(dot(p-a,v)/dot(v,v)));
 }
 float4 frag(V v):SV_Target {
    float2 uv=v.uv;
    float t=_Flow.x;
    float left=step(uv.x,.5);
    float strength=lerp(1-_Flow.y,_Flow.y,left);
    float2 p=float2(min(uv.x,1-uv.x)*1600/lerp(_Widths.y,_Widths.x,left),abs(uv.y-.5)*900);
    float4 col=float4(.025,.065,.14,.12+.63*pow(uv.y,3));
    if(p.x<430) {
        // Fold the contour across the horizontal centre. All segments share one continuous ink border.
        float2 a=float2(420,0), b=float2(314,53), c=float2(357,164);
        float2 d=float2(266,128), e=float2(310,296), f=float2(206,236), g=float2(88,490);
        float dist=min(min(edge(p,a,b),edge(p,b,c)),min(edge(p,c,d),edge(p,d,e)));
        dist=min(dist,min(edge(p,e,f),edge(p,f,g)));
        float y=p.y;
        float inside=step(p.x,y<53?420-2*y:y<128?314+(y-53)*43/111:
            y<164?min(314+(y-53)*43/111,266+(y-128)*44/168):
            y<236?266+(y-128)*44/168:206-(y-236)*118/254);
        // Include the outward pointing triangular tips beyond the two inset corners.
        if(y>=128 && y<164 && p.x>=266+(y-128)*91/36 && p.x<=314+(y-53)*43/111) inside=1;
        if(y>=236 && y<296 && p.x>=206+(y-236)*104/60 && p.x<=266+(y-128)*44/168) inside=1;
        if(inside>0 || dist<4) {
            float2 q=float2(p.x-129,(uv.y-.5)*900);
            float3 base=lerp(float3(.48,.22,.91),float3(.25,.7,1),left);
            float3 lightTone=lerp(float3(.92,.84,1),cream.rgb,left);
            base=lerp(lightTone,base,saturate(length(q)/375));
            float angle=atan2(q.y,q.x+.001);
            base=lerp(base,lightTone,.34*smoothstep(-.1,.1,sin(angle*24-t*1.5)));
            float2 dotUV=frac((q+float2(-8,5)*t)/15)-.5;
            base*=.85+.15*smoothstep(.12,.19,length(dotUV));
            base+=.19*saturate(1-abs(q.x+q.y*.31-800*(frac(t*.24)-.45))/55);
            base=lerp(dot(base,float3(.3,.6,.1))*.67,base,strength);
            col=lerp(ink,cream,smoothstep(4,5,dist));
            col=lerp(col,ink,smoothstep(11,12,dist));
            col=lerp(col,float4(base,1),smoothstep(15,16,dist));
        }
    }
    float2 ray=uv-.5;
    float spoke=atan2(ray.y,abs(ray.x)+.0001)*37;
    float streak=smoothstep(.95,1,sin(spoke*2.3+sin(spoke*4)));
    float trail=saturate(1-abs(frac(length(ray)*2.4-t*.92+sin(floor(spoke)))-.5)*4);
    col=lerp(col,cream,.8*streak*trail*smoothstep(.19,.42,abs(ray.x))*smoothstep(.1,.3,abs(ray.y)));
    #ifndef UNITY_COLORSPACE_GAMMA
    col.rgb=GammaToLinearSpace(col.rgb);
    #endif
    return col;
 }
 ENDCG
 }
}
}
