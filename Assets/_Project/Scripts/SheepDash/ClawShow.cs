using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // One non-interactive canvas mesh. Atlas coordinates are measured from the top left.
    internal sealed class ClawShow : MaskableGraphic
    {
        public const float ResultSeconds=2.35f;
        public const float FlightSeconds=.65f;
        public struct Frame
        {
            public Vector2 grip, countTarget;
            public int total, combo, best, streak, caught, locked;
            public float seconds, untilGold, impact, summary, entry;
            public bool golden, aiming;
        }
        Frame state;
        Texture2D sheet;
        VertexHelper mesh;
        float unit, width, height, opacity;
        public override Texture mainTexture => sheet;

        public static ClawShow Create(Transform owner)
        {
            var root=new GameObject("Claw Show",typeof(RectTransform),typeof(Canvas));
            root.transform.SetParent(owner,false);
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=90;
            var go=new GameObject("Arcade",typeof(RectTransform),typeof(CanvasRenderer));
            go.transform.SetParent(root.transform,false);
            var show=go.AddComponent<ClawShow>();
            show.raycastTarget=false;
            show.sheet=Resources.Load<Texture2D>("ToyDash/ClawShow");
            var rt=show.rectTransform;
            rt.anchorMin=rt.offsetMin=rt.offsetMax=Vector2.zero;
            rt.anchorMax=Vector2.one;
            rt.sizeDelta=Vector2.zero;
            return show;
        }

        public void Present(Frame frame)
        {
            state=frame;
            SetVerticesDirty();
        }

        void Stamp(Rect sprite,Vector2 center,float w,float h,float angle=0,float alpha=1)
        {
            if(alpha<=0 || w<=0 || h<=0)return;
            float a=angle*Mathf.Deg2Rad;
            Vector2 u=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*w*.5f;
            Vector2 v=new Vector2(-Mathf.Sin(a),Mathf.Cos(a))*h*.5f;
            int start=mesh.currentVertCount;
            Color32 tint=new Color(1,1,1,Mathf.Clamp01(alpha*opacity));
            Vector2 Pos(Vector2 p)=>new Vector2(p.x-width*.5f,height*.5f-p.y)*unit;
            float l=sprite.xMin/2048,r=sprite.xMax/2048,b=1-sprite.yMax/2048,t=1-sprite.yMin/2048;
            mesh.AddVert(Pos(center-u-v),tint,new Vector2(l,t));
            mesh.AddVert(Pos(center+u-v),tint,new Vector2(r,t));
            mesh.AddVert(Pos(center+u+v),tint,new Vector2(r,b));
            mesh.AddVert(Pos(center-u+v),tint,new Vector2(l,b));
            mesh.AddTriangle(start,start+1,start+2);
            mesh.AddTriangle(start,start+2,start+3);
        }

        void Type(string text,Vector2 at,float size,bool small=false,float alpha=1)
        {
            float stride=size*(small?.54f:.52f);
            for(int i=0;i<text.Length;i++)
            {
                int n="0123456789+/".IndexOf(text[i]);
                var glyph=small ? new Rect(n*112,164,112,86) : new Rect(n*112,0,112,161);
                Stamp(glyph,at+Vector2.right*((i-(text.Length-1)*.5f)*stride),size*glyph.width/glyph.height,size,0,alpha);
            }
        }

        static float Pop(float t)
        {
            t=Mathf.Clamp01(t)-1;
            return 1+t*t*(2.65f*t+1.65f);
        }

        void Confetti(Vector2 center,float time,float spread,int count)
        {
            for(int i=0;i<count;i++)
            {
                float t=time-(i%7)*.026f;
                if(t<0)continue;
                float x=Mathf.Sin(i*37.1f)*spread*(1-Mathf.Exp(-t*3));
                float y=spread*t*(.85f*t-.55f-.57f*Mathf.Abs(Mathf.Cos(i*13.7f)));
                float size=10+i%6*2;
                Stamp(new Rect(1240+i%4*96,606,96,78),center+new Vector2(x,y),
                    size,size*(.2f+Mathf.Abs(Mathf.Cos(t*13+i))*.63f),i*31+t*360,Mathf.Clamp01(2.1f-t*1.6f));
            }
        }

        void Flash(Vector2 center,float t,float radius,bool gold)
        {
            for(int i=0;i<32;i++)
            {
                float a=i*2.39996f;
                Vector2 dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                float age=t-i%5*.022f;
                if(age<0)continue;
                float travel=1-Mathf.Exp(-age*6);
                float range=radius*((gold?.57f:.45f)+.09f*(i%6));
                float fade=Mathf.Clamp01(1-age/(gold?1.2f:.53f));
                if(i%2==0)
                {
                    float len=radius*.54f*Mathf.Clamp01(1-age*2.7f);
                    Stamp(new(1642,612,394,65),center+dir*(range*travel+len*.55f),len,6+i%11,a*Mathf.Rad2Deg,fade);
                }
                float size=(gold?48:28)*Mathf.Sin(Mathf.PI*fade)*(.55f+i%4*.2f);
                Stamp(new(1238+i%4*192,412,192,192),center+dir*(range*travel),size,size,age*145+i*10,fade*1.6f);
            }
        }

        // Tapered lines stay sharp even when the screen is wider than the atlas.
        void SpeedLines(Vector2 mid,float energy)
        {
            if(energy<=0)return;
            var uv=new Vector2(1430f/2048,1-70f/2048);
            for(int i=0;i<58;i++)
            {
                float angle=i*Mathf.PI/29;
                Vector2 direction=new(Mathf.Cos(angle),Mathf.Sin(angle));
                float distance=Mathf.Min(mid.x/Mathf.Max(.001f,Mathf.Abs(direction.x)),
                    mid.y/Mathf.Max(.001f,Mathf.Abs(direction.y)));
                var edge=direction*(distance+15);
                var offset=new Vector2(-direction.y,direction.x)*(5+i%5*2.5f);
                float length=(.18f+.14f*Mathf.Sin(i*31+state.impact*7))*energy;
                Color32 color=new Color(1,.81f,.12f,.82f*energy);
                int k=mesh.currentVertCount;
                mesh.AddVert((edge-offset)*unit,color,uv);
                mesh.AddVert((edge+offset)*unit,color,uv);
                mesh.AddVert(edge*((1-length)*unit),new Color32(255,255,221,90),uv);
                mesh.AddTriangle(k,k+1,k+2);
            }
        }

        void Results(Vector2 mid)
        {
            float t=ResultSeconds-state.summary;
            float flight=state.total>0 ? Mathf.Clamp01(1-state.summary/FlightSeconds) : 0;
            opacity=flight>0 ? 1-Mathf.SmoothStep(0,1,flight/.45f) : Mathf.Clamp01(state.summary/.24f);

            Stamp(new(1360,60,12,12),mid,width,height,0,Mathf.SmoothStep(0,.69f,t/.18f));
            if(state.total>0)
            {
                Flash(mid,t,700,true);
                Confetti(mid+Vector2.up*50,t,660,88);
            }
            float scale=Pop(t/.31f);
            Vector2 center=mid+Vector2.up*((1-scale)*200+Mathf.Sin(t*5)*3);
            Stamp(new(0,900,1280,1024),center,754*scale,603*scale);
            int displayed=Mathf.RoundToInt(state.total*Mathf.SmoothStep(0,1,(t-.16f)/.53f));
            Type(state.best.ToString(),center+new Vector2(-26,172)*scale,42*scale,true);
            Type(state.streak.ToString(),center+new Vector2(211,172)*scale,42*scale,true);

            Vector2 number=center+Vector2.up*(18*scale);
            float size=151*scale*(1+.13f*Mathf.Exp(-Mathf.Pow((t-.72f)*12,2)));
            if(flight>0)
            {
                // Keep the gold digits visible while the card fades underneath.
                opacity=1;
                float bounce=Mathf.Sin(Mathf.PI*Mathf.Clamp01(flight/.32f));
                float travel=Mathf.SmoothStep(0,1,(flight-.12f)/.88f);
                Vector2 target=new(state.countTarget.x*width,(1-state.countTarget.y)*height);
                number=Vector2.Lerp(number,target,travel);
                number+=new Vector2(60*Mathf.Sin(Mathf.PI*travel),18*bounce);
                size=Mathf.Lerp(size,32,travel)*(1+.16f*bounce);
            }
            Type(displayed.ToString(),number,size);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(!sheet)return;
            mesh=vh;
            var rect=rectTransform.rect;
            unit=Mathf.Min(rect.width/1280,rect.height/720);
            if(unit<=0)return;
            width=rect.width/unit;
            height=rect.height/unit;
            Vector2 mid=new(width/2,height/2);
            opacity=state.entry;
            if(state.summary>0){ Results(mid);return; }
            Vector2 grip=new(state.grip.x*width,(1-state.grip.y)*height);
            float t=state.impact;
            Stamp(new(1724,1724,248,248),mid,width,height,0,state.golden?.65f:.36f);
            if(state.golden && state.caught>0 && t>0)
            {
                float energy=Mathf.SmoothStep(0,1,t/.36f)*Mathf.SmoothStep(1,0,(t-1.1f)/.6f);
                SpeedLines(mid,energy);
            }
            bool hit=t>=0 && state.caught>0;
            float flight=Mathf.SmoothStep(0,1,(t-(state.golden?1.30f:.33f))/(state.golden?.38f:.26f));
            float kick=hit ? Mathf.Sin(flight*Mathf.PI):0;
            Vector2 tally=new(190,58);
            Stamp(new(0,260,500,144),new(139,60),246,71,-3);
            Type(state.total.ToString(),tally,(state.total>=100?40:58)+kick*6);
            Stamp(new(500,260,500,144),new(width-139,60),246,71,3);
            Type(Mathf.CeilToInt(state.seconds).ToString(),new(width-95,57),57);
            if(state.golden)
                Stamp(new(1290,890,742,126),new(width-153,116),260,44,-2);
            else if(state.untilGold>0)
            {
                Stamp(new(1290,1020,742,126),new(width-139,110),230,39);
                Type(Mathf.CeilToInt(state.untilGold).ToString(),new(width-61,107),26,true);
            }
            if(state.aiming)
            {
                Vector2 pos=new(Mathf.Clamp(grip.x+79,60,width-60),Mathf.Clamp(grip.y-29,150,height-64));
                Stamp(new(1700,260,342,118),pos,111,39,-4);
                Type("+"+state.locked,pos+Vector2.down*2,25,true);
                Stamp(new(1248,690,790,115),new(mid.x,height-43),438,64);
            }
            if(t<0)return;
            Vector2 spot=grip+Vector2.up*(state.golden?72:24);
            float side=spot.x>width*.69f?-1:1;
            Vector2 start=new(Mathf.Clamp(spot.x+side*(state.golden?302:165),146,width-146),
                Mathf.Clamp(spot.y-17,state.golden?269:211,height-143));
            if(!hit)
            {
                Stamp(new(1350,260,350,118),start,155,52,-7,1-t);
                return;
            }
            float wave=(state.golden?675:315)*Mathf.SmoothStep(.35f,1,t/.48f);
            Stamp(new(1294,1670,372,370),spot,wave,wave,-48*t,1-t/.48f);
            Flash(spot,t,state.golden?410:155,state.golden);
            if(state.golden)Confetti(spot,t,500,62);
            float scale=Pop(t/.145f)*(state.golden?1.18f:.92f);
            float fade=1-flight;
            Stamp(new(state.golden?620:0,422,620,460),start,282*scale,212*scale,-6,fade);
            Stamp(new(1290,state.golden?1150:1410,742,126),
                start+Vector2.down*63*scale,188*scale,32*scale,-6,fade);
            var point=Vector2.Lerp(start,tally,flight)+Vector2.down*(kick*70);
            Type("+"+state.caught,point,Mathf.Lerp((state.caught>=100?75:95)*scale,38,flight),false,Mathf.Clamp01(fade*5));
            if(state.combo>=2)
            {
                var pos=start+Vector2.up*63*scale;
                Stamp(new(1000,260,344,118),pos,150*scale,51*scale,-3,fade);
                Type(state.combo.ToString(),pos+Vector2.right*47*scale,32*scale,true,fade);
            }
        }
    }
}
