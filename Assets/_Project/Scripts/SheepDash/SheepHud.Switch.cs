using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Text phaseName, phaseTime, phaseReminder;
        private RectTransform hand;
        private Vector3 dialScale;
        private int lastPhaseSecond = int.MinValue;
        private Font lastPhaseFont;
        private RectTransform switchBanner;
        private Text switchFrom, switchTo, switchDigit;
        private RawImage switchSource, switchTarget, switchVeil, switchSky;
        private Image switchRing;
        private static Texture2D twilightVeil, twilightSky;
        private static Sprite twilightRing;
        private int reminderSize;

        // Rays taper to zero inside the play area. Stretch the sky independently of the dial.
        private static Texture2D SkyRays()
        {
            const int size=768;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            var pixels=new Color32[size*size];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(i%size+.5f)*2/size-1, y=(i/size+.5f)*2/size-1;
                float angle=Mathf.Atan2(y,x);
                float edge=Mathf.Max(Mathf.Abs(x),Mathf.Abs(y));
                float rays=Mathf.Pow(.5f+.5f*Mathf.Cos(38*angle+2*Mathf.Sin(9*angle)),8);
                float glow=Mathf.Pow(edge,3);
                float light=rays*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1,edge));
                pixels[i]=new Color(1,1,1,.04f+.36f*glow+.30f*light);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        // Feather the two ends into the scene. The centre stays darker behind the digit.
        private static Texture2D TwilightArt(bool ring)
        {
            int w=ring ? 192 : 1120, h=192;
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            var pixels=new Color32[w*h];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(i%w+.5f-w*.5f)*.5f, y=(i/w+.5f-h*.5f)*.5f;
                float r=Mathf.Sqrt(x*x+y*y);
                if(ring)
                {
                    pixels[i]=new Color(1,1,1,Mathf.Clamp01(2.5f-Mathf.Abs(r-41)));
                    continue;
                }
                float edge=Mathf.Abs(x)/280;
                float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,edge));
                float height=29-10*edge*edge;
                float d=Mathf.Abs(y)-height;
                Color tint=Color.Lerp(new Color32(15,18,47,255),new Color32(44,28,72,255),edge);
                tint.a=.32f*fade*Mathf.Clamp01(1-d/9);
                float line=Mathf.Clamp01(1.5f-Mathf.Abs(d))*fade;
                tint=Color.Lerp(tint,new Color(1,.93f,.72f,.75f),line);
                float arrow=x-(x<0 ? -78 : 66)+Mathf.Abs(y)*.72f;
                if(Mathf.Abs(y)<10 && (Mathf.Abs(arrow)<2 || Mathf.Abs(arrow-11)<2))
                    tint=new Color(1,.97f,.83f,arrow>5 ? .96f : .55f);
                if(r<44) tint=new Color(.055f,.07f,.19f,.29f);
                if(Mathf.Abs(r-41)<2) tint=new Color(.72f,.8f,1,.45f);
                if(Mathf.Abs(r-36)<.7f) tint=new Color(1,1,1,.32f);
                pixels[i]=tint;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        private void BindPhaseClock(HunterHudView view)
        {
            hand=view.clockHand;
            dialScale=view.clock.localScale;
            phaseName=view.phaseName;
            phaseTime=view.phaseTime;
            phaseReminder=view.phaseReminder;
            lastPhaseSecond=int.MinValue;
            if(!sunArt) sunArt=SkyArt(0);
            if(!moonArt) moonArt=SkyArt(1);
            if(!twilightVeil) twilightVeil=TwilightArt(false);
            if(!twilightRing) twilightRing=Sprite.Create(TwilightArt(true),new Rect(0,0,192,192),Vector2.one*.5f);
            if(!twilightSky) twilightSky=SkyRays();
            switchSky=Artwork(gameplay.transform,twilightSky,"Sky transition");
            switchSky.rectTransform.anchorMin=Vector2.zero;
            switchSky.rectTransform.anchorMax=Vector2.one;
            switchSky.rectTransform.offsetMin=switchSky.rectTransform.offsetMax=Vector2.zero;
            switchBanner=Group(switchSky.transform,"Twilight",0,16,560,96);
            switchBanner.localScale=Vector3.one*1.95f;
            switchVeil=Artwork(switchBanner,twilightVeil,"Dusk");
            Place(switchVeil.rectTransform,0,0,560,96);
            switchRing=new GameObject("Seconds",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            switchRing.transform.SetParent(switchBanner,false);
            Place(switchRing.rectTransform,0,0,96,96);
            switchRing.sprite=twilightRing;
            switchRing.type=Image.Type.Filled;
            switchRing.fillMethod=Image.FillMethod.Radial360;
            switchRing.fillOrigin=(int)Image.Origin360.Top;
            switchRing.raycastTarget=false;
            switchSource=Artwork(switchBanner,null,"Current sky");
            switchTarget=Artwork(switchBanner,null,"Next sky");
            switchDigit=BoardLabel(switchBanner,"",0,-2,68,74,64);
            switchFrom=BoardLabel(switchBanner,"",0,-2,114,48,30);
            switchTo=BoardLabel(switchBanner,"",0,-2,114,48,35);
            foreach(var label in new[]{switchFrom,switchTo,switchDigit})
            {
                label.fontStyle=FontStyle.Bold;
                var outline=label.gameObject.AddComponent<Outline>();
                outline.effectColor=new Color32(13,10,38,215);
                outline.effectDistance=new Vector2(2,-2);
            }
            switchSky.gameObject.SetActive(false);
        }

        private void DrawPhaseReminder(SheepRound round, bool day)
        {
            int left=Mathf.CeilToInt(round.PhaseRemaining);
            int key=day ? left : -left-1;
            bool urgent=round.SwitchRemaining>0;
            float beat=.5f+.5f*Mathf.Cos(2*Mathf.PI*round.PhaseRemaining);
            int size=urgent ? 0 : 68+Mathf.RoundToInt(14*beat);
            if(urgent)
            {
                switchRing.fillAmount=round.SwitchRemaining/SheepRound.WarningSeconds;
                switchDigit.rectTransform.localScale=Vector3.one*(.53f+.11f*beat);
                switchDigit.rectTransform.anchoredPosition=Vector2.up*(beat*6-3);
                var sky=day ? new Color(.32f,.46f,1f) : new Color(1f,.66f,.18f);
                sky.a=.74f+.26f*beat;
                switchSky.color=sky;
            }
            if(key==lastPhaseSecond && size==reminderSize && lastPhaseFont==GameLanguage.Font) return;
            reminderSize=size;
            lastPhaseFont=GameLanguage.Font;
            phaseTime.text=$"{left/60:00}:{left%60:00}";
            lastPhaseSecond=key;
            switchSky.gameObject.SetActive(urgent);
            phaseReminder.enabled=!urgent;
            if(!urgent)
            {
                string seconds=$"<color=#FFE381><size={size}>{left}</size></color>";
                phaseReminder.text=string.Format(GameLanguage.T(day ? "Night in {0}s" : "Day in {0}s"),seconds);
                return;
            }

            float direction=GameLanguage.RightToLeft ? -1 : 1;
            switchVeil.rectTransform.localScale=new Vector3(direction,1,1);
            switchSource.texture=day ? sunArt : moonArt;
            switchTarget.texture=day ? moonArt : sunArt;
            Place(switchSource.rectTransform,-221*direction,0,51,51);
            Place(switchTarget.rectTransform,221*direction,0,66,66);
            switchFrom.rectTransform.anchoredPosition=new Vector2(-137*direction,0);
            switchTo.rectTransform.anchoredPosition=new Vector2(137*direction,0);
            GameLanguage.Fit(switchFrom);
            GameLanguage.Fit(switchTo);
            GameLanguage.Fit(switchDigit);
            switchFrom.text=GameLanguage.T(day ? "Day" : "Night");
            switchTo.text=GameLanguage.T(day ? "Night" : "Day");
            switchDigit.text=left.ToString();
            switchFrom.color=phaseName.color;
            switchDigit.color=new Color(1,1,1,.88f);
            switchRing.color=switchTo.color=day ? new Color32(169,221,255,255) : new Color32(255,218,112,255);
        }

        private void DrawPhaseClock(SheepRound round)
        {
            bool day=round.Side==Polarity.Catch;
            phaseName.color=day ? new Color32(255,212,103,255) : new Color32(172,204,255,255);
            phaseName.text=GameLanguage.T(day ? "Day" : "Night");
            DrawPhaseReminder(round,day);
            float fraction=round.PhaseRemaining/SheepRound.PhaseSeconds;
            hand.localRotation=Quaternion.Euler(0,0,90*(fraction-(day?0:1)));
        }
    }
}
