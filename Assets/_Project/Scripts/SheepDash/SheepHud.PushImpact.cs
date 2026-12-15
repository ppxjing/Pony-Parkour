using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private PushImpact impact;
        private void BuildPushImpact()
        {
            var root=Group(pkBar,"Push impact",0,0,1280,200);
            root.gameObject.AddComponent<CanvasRenderer>();
            impact=root.gameObject.AddComponent<PushImpact>();
            impact.raycastTarget=false;
        }

        // Two overlapping wavefronts per side. Repeated bursts cannot grow the mesh unboundedly.
        private sealed class PushImpact : MaskableGraphic
        {
            private struct Wave { public float start, power; }
            private readonly Wave[] waves=new Wave[4];
            private float pin;
            private Vector2 boundsMin,boundsMax;
            private bool live;
            private static readonly Color ice=new Color32(32,236,255,255);
            private static readonly Color fire=new Color32(255,57,122,255);
            public void ClearWaves()
            {
                System.Array.Clear(waves,0,waves.Length);
                live=false;
                SetVerticesDirty();
            }

            public void Hit(int side,long amount)
            {
                float power=.48f+.52f*Mathf.Clamp01(Mathf.Log10(1f+amount)/3.48f);
                if (Time.time-waves[side].start>.12f || waves[side].power==0)
                {
                    waves[side+2]=waves[side];
                    waves[side]=new Wave {start=Time.time,power=power};
                }
                else waves[side].power=Mathf.Min(1,waves[side].power+power*.25f);
                live=true;
            }

            public void Step(float x,RectTransform viewport)
            {
                if (!live) return;
                pin=x;
                boundsMin=rectTransform.InverseTransformPoint(viewport.TransformPoint(viewport.rect.min));
                boundsMax=rectTransform.InverseTransformPoint(viewport.TransformPoint(viewport.rect.max));
                live=false;
                for(int i=0;i<4;i++)
                    if(waves[i].power>0 && Time.time-waves[i].start<.84f) live=true;
                SetVerticesDirty();
            }

            private static Color Fade(Color c,float a) { c.a=Mathf.Clamp01(a);return c; }
            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if(!live) return;
                void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color near,Color far)
                {
                    int k=vh.currentVertCount;
                    vh.AddVert(a,near,Vector2.zero);vh.AddVert(b,near,Vector2.zero);
                    vh.AddVert(c,far,Vector2.zero);vh.AddVert(d,far,Vector2.zero);
                    vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
                }
                Vector2 Axis(float a) => new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                void Halo(Vector2 p,float r,float h,Color c,float inner)
                {
                    Vector2 prev=new Vector2(r,0);
                    for(int j=1;j<=40;j++)
                    {
                        Vector2 next=Vector2.Scale(Axis(j*Mathf.PI/20),new Vector2(r,h));
                        Quad(p+prev*inner,p+next*inner,p+next,p+prev,c,Fade(c,0));
                        prev=next;
                    }
                }
                for(int i=3;i>=0;i--)
                {
                    var w=waves[i];
                    float age=Time.time-w.start;
                    if(w.power==0 || age>=.84f) continue;
                    bool left=i%2==0;
                    float dir=left?1:-1;
                    Color hue=left?ice:fire;
                    Color hot=Color.Lerp(hue,Color.white,.78f);
                    float strength=w.power*(i>=2?.52f:1);
                    float decay=strength*Mathf.Pow(1-age/.84f,2);
                    float from=-dir*455;
                    if(i<2)
                    {
                        // Edge light fades inward, leaving the center and the camera untouched.
                        float x=left?boundsMin.x:boundsMax.x;
                        Vector2 a=new(x,boundsMin.y), b=new(x,boundsMax.y);
                        Vector2 dx=new(dir*(34+82*decay),0);
                        Quad(a,b,b+dx,a+dx,Fade(hue,.45f*decay),Fade(hue,0));
                        Quad(a,b,b+dx*.17f,a+dx*.17f,Fade(hot,.58f*decay),Fade(hue,0));
                        Halo(new Vector2(from,0),156,89,Fade(hue,.92f*decay),0);
                        Halo(new Vector2(from,0),55+age*134,48+age*118,Fade(hot,decay),.92f);
                    }
                    float progress=Mathf.Clamp01(age/.32f);
                    float front=Mathf.Lerp(from,pin,1-(1-progress)*(1-progress));
                    float tail=Mathf.Lerp(from,front,Mathf.SmoothStep(0,1,age/.55f));
                    Vector2 head=new(front,0), end=new(tail,0);
                    Vector2 y=Vector2.up*13;
                    Quad(head-y,head+y,end+y,end-y,Fade(hue,.92f*strength),Fade(hue,0));
                    Quad(head-y*.35f,head+y*.35f,end+y*.35f,end-y*.35f,Fade(Color.white,strength),Fade(hot,0));
                    Halo(head,95,42,Fade(hue,decay),0);
                    Halo(head,35,26,Fade(Color.white,decay),0);
                    for(int j=0;j<4;j++)
                    {
                        float cx=front-dir*(10+28*j);
                        if(dir*(cx-tail)<10) break;
                        Vector2 tip=new(cx,0),back=new(-dir*7,0);
                        for(int k=-1;k<=1;k+=2)
                        {
                            Vector2 wing=tip+new Vector2(-dir*10,k*13);
                            Quad(tip,tip+back,wing+back,wing,Fade(Color.white,decay*1.5f),Fade(hot,decay));
                        }
                    }
                    float t=Mathf.Clamp01((age-.20f)/.64f);
                    if(t<=0) continue;
                    Vector2 center=new(pin,0);
                    float alpha=strength*(1-t)*(1-t);
                    float radius=18+104*(1-(1-t)*(1-t));
                    Halo(center,radius,radius*.72f,Fade(hue,alpha),0);
                    Halo(center,radius,radius*.72f,Fade(hot,alpha),.94f);
                    for(int j=0;j<18;j++)
                    {
                        Vector2 u=Axis(j*2.4f+dir*.45f);
                        float speed=74+Mathf.Repeat(j*.618f,1)*112;
                        Vector2 p=center+u*(14+speed*t*(2-t))+Vector2.down*(t*t*65);
                        Vector2 v=new(-u.y,u.x);
                        float size=(1-t)*(j%3==0?4:2.3f);
                        Color c=Fade(j%3==0?Color.white:hot,alpha*1.7f);
                        Quad(p+v*size,p+u*size*2,p-v*size,p-u*size*(3+j%5),c,Fade(hue,alpha));
                        if(j%3==0) Quad(p+u*size*.45f,p+v*size*2,p-u*size*.45f,p-v*size*2,c,c);
                    }
                }
            }
        }
    }
}