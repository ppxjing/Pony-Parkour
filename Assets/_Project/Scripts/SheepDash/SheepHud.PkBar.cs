using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static Color PkColor(int side) => side == 0 ? Color.white : Color.black;

        private RectTransform pkBar, pursuit;
        private RawImage shepherdess, flock, pinLight;
        private readonly RawImage[] modeFaces = new RawImage[2];
        private readonly Text[] modeNames = new Text[2];

        private readonly RawImage[] flow = new RawImage[3], sparks = new RawImage[9];
        private readonly Text[] pkScore = new Text[2];
        private readonly decimal[] previousScore = new decimal[2];
        private readonly float[] pop = new float[2];
        private float lastDividerX;
        private float flowUntil, flowSign;

        private static Rect SwitchCell(float x, float y, float w, float h) =>
            new Rect(x / 1254f, 1f - (y+h) / 1254f, w / 1254f, h / 1254f);

        private static Texture2D PkArt(string name) => Resources.Load<Texture2D>("HunterHUD/PK/" + name);

        private static RawImage Badge(Transform root, string name, float x, float y, float w, float h)
        {
            var art = Artwork(root, PkArt(name), name);
            Place(art.rectTransform,x,y,w,h);
            return art;
        }

        private PkGradient gradient;

        private readonly HudPose[] modePose=new HudPose[2], facePose=new HudPose[2], totalPose=new HudPose[2];
        private void BindPkBar(HunterHudView v)
        {
            pkBar=v.bar;
            gradient=v.gradient;
            for(int i=0;i<2;i++)
            {
                modePose[i]=new HudPose(modeNames[i]=v.modes[i]);
                facePose[i]=new HudPose(modeFaces[i]=v.faces[i]);
                pkScore[i]=v.totals[i];
                pkScore[i].color=PkColor(i);
                pkScore[i].GetComponent<Outline>().effectColor=PkColor(1-i);
                totalPose[i]=new HudPose(pkScore[i]);
            }
            BuildPushImpact();
            BuildPushGifts();
            for(int i=0;i<flow.Length;i++) flow[i]=Badge(pkBar,"Arrow",0,0,17,23);
            for(int i=0;i<sparks.Length;i++) sparks[i]=Badge(pkBar,"Spark",0,0,11,14);
            marker=v.pin;
            marker.SetAsLastSibling();
            pinLight=v.pinLight;
            pursuit=v.pursuit;
            shepherdess=v.shepherdess;
            flock=v.sheep;
            pinY=marker.anchoredPosition.y;
            pursuitHome=pursuit.anchoredPosition;
            actors[0]=new HudPose(shepherdess);
            actors[1]=new HudPose(flock);
        }

        private float pinY;
        private Vector2 pursuitHome;
        private readonly HudPose[] actors=new HudPose[2];

        private void ResetPkBar()
        {
            lastDividerX=PkGradient.DividerX(arena.Round);
            flowUntil=0;
            impact.ClearWaves();
            for(int i=0;i<2;i++)
            {
                previousScore[i]=i==0?arena.Round.CatchTotal:arena.Round.RunTotal;
                pkScore[i].text=previousScore[i].ToString("#,##0.#",System.Globalization.CultureInfo.InvariantCulture);
                pop[i]=0;
            }
        }

        private void DrawPkBar(SheepRound r, float animationProgress = 1f)
        {
            float t=Time.time;
            // Use the same coordinate for the fill, pin and impact effects.
            float x=PkGradient.DividerX(r)*animationProgress;
            gradient.SetDivider(x);
            // Lift the pair clear of the portrait as the pin enters the last segment.
            float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(310,362,Mathf.Abs(x)));
            pursuit.anchoredPosition=pursuitHome+new Vector2(Mathf.Clamp(x,-350,350)-x,66*edge);
            marker.anchoredPosition=new Vector2(x,pinY);
            bool hunt=r.Side==Polarity.Catch;
            float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*7);
            for(int i=0;i<2;i++)
            {
                bool active=hunt==(i==0);
                modeNames[i].color=active ? modePose[i].color * new Color(1,1,1,.55f+.45f*pulse) : new Color32(166,166,166,255);
                modeNames[i].rectTransform.localScale=modePose[i].scale*(active ? 1f : .82f);
                modeFaces[i].rectTransform.localScale=facePose[i].scale*(active?1.14f+.08f*pulse:.80f);
                // Pulse brightness without letting the track show through the wool.
                float brightness=active ? .70f+.30f*pulse : 1f;
                modeFaces[i].color=facePose[i].color * new Color(brightness,brightness,brightness,1);
                decimal value=i==0?r.CatchTotal:r.RunTotal;
                if(value!=previousScore[i])
                {
                    pkScore[i].text=value.ToString("#,##0.#",System.Globalization.CultureInfo.InvariantCulture);
                    if (value>previousScore[i] && r.Status==RoundStatus.Playing) impact.Hit(i,(float)(value-previousScore[i]));
                    previousScore[i]=value;
                    pop[i]=.56f;
                }
                pop[i]=Mathf.Max(0,pop[i]-Time.deltaTime);
                float beat=1-pop[i]/.56f;
                float punch=Mathf.Sin(beat*Mathf.PI*3.5f)*Mathf.Exp(-5*beat);
                var number=pkScore[i].rectTransform;
                number.localScale=Vector3.Scale(totalPose[i].scale,new Vector3(1+.36f*punch,1+.68f*punch,1));
                number.anchoredPosition=totalPose[i].position+Vector2.up*(10*punch);
                pkScore[i].color=Color.Lerp(PkColor(i),Color.gray,.45f*pop[i]/.56f);
                modeFaces[i].rectTransform.localScale*=1+.17f*punch;
            }
            impact.Step(x,hudRect);
            for (int side = 0; side < 2; side++) DrawPushGift(side, x, r);
            if(lastDividerX!=x)
            {
                flowSign=Mathf.Sign(x-lastDividerX);
                flowUntil=t+.38f;
                lastDividerX=x;
            }
            float dir=r.SwitchFeedback<=0 && t<flowUntil ? flowSign : 0;
            bool boost=dir!=0 && pop[dir>0?0:1]>0;
            // Even a one-point difference must be readable when the pin covers the midline.
            pinLight.enabled=r.RunLead!=0;
            pinLight.color=PkColor(r.RunLead<0 ? 0 : 1);
            float reach=Mathf.Min(122,PkGradient.Travel-dir*x);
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
                star.color=PkColor(dir>0 ? 1 : 0)*new Color(1,1,1,Mathf.Sin(v*Mathf.PI));
            }

            shepherdess.uvRect=hunt?SwitchCell(26,630,600,604):SwitchCell(42,10,584,604);
            flock.uvRect=hunt?SwitchCell(645,646,564,570):SwitchCell(665,49,562,562);
            for(int i=0;i<2;i++)
            {
                float phase=t*15+(hunt==(i==0)?1.9f:0);
                var actor=i==0?shepherdess:flock;
                actor.rectTransform.anchoredPosition=actors[i].position+new Vector2((i==0?-3:3)*Mathf.Sin(t*2.7f+i),3*Mathf.Sin(phase));
                actor.rectTransform.localRotation=Quaternion.Euler(0,0,4*Mathf.Cos(phase));
            }
        }
    }
}
