using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private RectTransform pkBar, pursuit;
        private RawImage mood, shepherdess, flock, pinLight;
        private Texture2D[] faces;
        private readonly RawImage[] flow = new RawImage[3], sparks = new RawImage[9];
        private readonly Text[] pkScore = new Text[2];
        private readonly long[] previousScore = new long[2];
        private readonly float[] pop = new float[2];
        private long lastDark;
        private float flowUntil, flowSign;

        private static Texture2D PkArt(string name) => Resources.Load<Texture2D>("HunterHUD/PK/" + name);

        private static RawImage Badge(Transform root, string name, float x, float y, float w, float h)
        {
            var art = Artwork(root, PkArt(name), name);
            Place(art.rectTransform,x,y,w,h);
            return art;
        }

        // Fixed colour scale: a moving colour boundary reads as a competing PK fill.
        private sealed class PkGradient : MaskableGraphic
        {
            private const float seam = 0;

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                void Stop(float x, Color32 color)
                {
                    int n=vh.currentVertCount;
                    vh.AddVert(new Vector3(x,-18),color,Vector2.zero);
                    vh.AddVert(new Vector3(x,18),color,Vector2.zero);
                    if(n==0) return;
                    vh.AddTriangle(n-2,n-1,n);
                    vh.AddTriangle(n,n-1,n+1);
                }
                Stop(-491,new Color32(101,201,255,255));
                Stop(Mathf.Lerp(-491,seam,.56f),new Color32(112,229,215,255));
                Stop(Mathf.Lerp(-491,seam,.87f),new Color32(166,236,193,255));
                Stop(seam,new Color32(255,241,152,255));
                Stop(Mathf.Lerp(seam,491,.15f),new Color32(255,178,103,255));
                Stop(Mathf.Lerp(seam,491,.65f),new Color32(255,116,92,255));
                Stop(491,new Color32(238,65,109,255));
            }
        }

        private void BuildPkBar(RectTransform top)
        {
            pkBar = Group(top,"Gift PK",0,310,1280,48);
            pkBar.localScale = Vector3.one * 1.21f;
            // Compress only the track vertically. Keep the full horizontal travel and round faces.
            var rail=Group(pkBar,"Track",0,0,1028,80);
            rail.localScale=new Vector3(1,.75f,1);
            Badge(rail,"Frame",0,0,1028,80);
            var track=Group(rail,"Mood",0,0,982,36);
            track.gameObject.AddComponent<CanvasRenderer>();
            var gradient=track.gameObject.AddComponent<PkGradient>();
            gradient.raycastTarget=false;
            void Line(float x,float y,float w,float h,Color color)
            {
                var tick=Artwork(rail,Texture2D.whiteTexture,"Tick");
                Place(tick.rectTransform,x,y,w,h);
                tick.color=color;
            }
            Line(0,12,966,7,new Color(1,1,1,.32f));
            for(int i=-10;i<=10;i++)
                Line(i*42,-10,4,i%5==0?14:9,new Color(.02f,.16f,.2f,.38f));
            Line(0,0,5,50,BoardInk);
            for(int i=0;i<2;i++)
            {
                int sign=i==0?-1:1;
                var plate=Badge(pkBar,i==0?"Catch":"Run",sign*357,-41,268,53);
                BoardLabel(plate.transform,i==0?"CATCH":"RUN",sign*69,0,104,36,26);
                pkScore[i]=BoardLabel(plate.transform,"0",-sign*52,0,126,37,31);
                Badge(pkBar,i==0?"Mood0":"Mood4",sign*511,0,102,82);
            }
            for(int i=0;i<flow.Length;i++) flow[i]=Badge(pkBar,"Arrow",0,0,17,23);
            for(int i=0;i<sparks.Length;i++) sparks[i]=Badge(pkBar,"Spark",0,0,11,14);
            BuildPushGifts();
            marker=Badge(pkBar,"Pin",0,0,28,51).rectTransform;
            pinLight=Artwork(marker,Texture2D.whiteTexture,"Impulse");
            Place(pinLight.rectTransform,0,0,6,22);
            faces=new[]{PkArt("Mood0"),StickerTexture(43),PkArt("Mood2"),StickerTexture(44),PkArt("Mood4")};
            mood=Artwork(marker,faces[2],"Sheep mood");
            pursuit=Group(pkBar,"Pursuit",0,-112,260,100);
            var cast=RoundTexture("SwitchCharacters");
            for(int i=0;i<2;i++)
                Badge(pursuit,"Disc",i==0?-67:67,-41,68,10).color=new Color(0,0,.08f,.32f);
            shepherdess=Artwork(pursuit,cast,"Shepherdess");
            flock=Artwork(pursuit,cast,"Sheep");
        }

        private void ResetPkBar()
        {
            lastDark=arena.Round.Darkness;
            flowUntil=0;
            for(int i=0;i<2;i++)
            {
                previousScore[i]=0;
                pkScore[i].text="0";
                pop[i]=0;
                StopPushGift(i);
            }
        }

        private void DrawPkBar(SheepRound r)
        {
            float t=Time.time;
            // The scale measures anger, rising from calm on the left to furious on the right.
            float x=Mathf.Lerp(-442,442,r.Meter);
            marker.anchoredPosition=new Vector2(x,0);
            int stage=r.RunLead==0?2:r.Darkness<800?0:r.RunLead<0?1:r.Darkness<3200?3:4;
            mood.texture=faces[stage];
            float w=stage==1?111:stage==3?101:136;
            Place(mood.rectTransform,0,63+3*Mathf.Abs(Mathf.Sin(t*6)),w,w*mood.texture.height/mood.texture.width);
            mood.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*(stage==4?35:5))*(stage==4?3:1.5f));
            for(int i=0;i<2;i++)
            {
                long value=i==0?r.CatchTotal:r.RunTotal;
                if(value!=previousScore[i])
                {
                    pkScore[i].text=value.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
                    previousScore[i]=value;
                    pop[i]=.23f;
                }
                pop[i]=Mathf.Max(0,pop[i]-Time.deltaTime);
                pkScore[i].rectTransform.localScale=Vector3.one*(.5f+pop[i]*.18f);
                DrawPushGift(i,x,r);
            }
            if(lastDark!=r.Darkness)
            {
                flowSign=Mathf.Sign(r.Darkness-lastDark);
                flowUntil=t+.38f;
                lastDark=r.Darkness;
            }
            float dir=r.SwitchFeedback<=0 && t<flowUntil ? flowSign : 0;
            bool boost=dir!=0 && pop[dir<0?0:1]>0;
            // Even a one-point difference must be readable when the pin covers the midline.
            pinLight.enabled=r.RunLead!=0;
            pinLight.color=r.RunLead<0?new Color32(0,180,194,255):new Color32(243,67,107,255);
            float reach=Mathf.Min(122,430-dir*x);
            for(int i=0;i<3;i++)
            {
                float v=Mathf.Repeat(t*(boost?1.6f:.78f)+i/3f,1);
                var a=flow[i];
                a.enabled=dir!=0 && reach>32;
                a.rectTransform.anchoredPosition=new Vector2(x+dir*(20+v*reach),0);
                a.rectTransform.localScale=new Vector3(dir,1,1);
                a.color=new Color(1,1,1,Mathf.Sin(v*Mathf.PI)*(boost?1:.66f));
            }
            for(int i=0;i<sparks.Length;i++)
            {
                var star=sparks[i];
                star.enabled=boost;
                if(!boost) continue;
                float v=Mathf.Repeat(t*2+i*.382f,1);
                star.rectTransform.anchoredPosition=new Vector2(x-dir*(15+Mathf.Min(150,435+dir*x)*(1-v)),Mathf.Sin(i*8)*18);
                star.color=new Color(1,1,.88f,Mathf.Sin(v*Mathf.PI));
            }

            bool hunt=r.Side==Polarity.Catch;
            pursuit.anchoredPosition=new Vector2(x,-112);
            shepherdess.uvRect=hunt?SwitchCell(26,630,600,604):SwitchCell(42,10,584,604);
            flock.uvRect=hunt?SwitchCell(645,646,564,570):SwitchCell(665,49,562,562);
            for(int i=0;i<2;i++)
            {
                float phase=t*15+(hunt==(i==0)?1.9f:0);
                var actor=i==0?shepherdess:flock;
                float size=i==0?98:92;
                Place(actor.rectTransform,(i==0?-1:1)*(67+6*Mathf.Sin(t*2.7f+i)),4*Mathf.Sin(phase),size,size);
                actor.rectTransform.localRotation=Quaternion.Euler(0,0,4*Mathf.Cos(phase));
            }
        }
    }
}
