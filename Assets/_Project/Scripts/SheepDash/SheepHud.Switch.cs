using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private RectTransform switchRoot;
        private RawImage transformPanel, saved;
        private Texture2D toRun, toCatch;
        private Text switchNumber;
        private Image ring;
        private Sprite ringSprite;
        private readonly RawImage[] shards=new RawImage[10], cues=new RawImage[6];

        private static Rect SwitchCell(float x, float y, float w, float h) =>
            new Rect(x / 1254f, 1f - (y+h) / 1254f, w / 1254f, h / 1254f);

        private void BuildSwitchHud()
        {
            // Leave room below the CAUGHT plate for both switch banners.
            switchRoot=Group(gameplay.transform,"Continuous lead",0,-170,480,150);
            switchRoot.localScale=Vector3.one*.84f;
            switchRoot.gameObject.SetActive(false);
            toRun=PkArt("ToRun");
            toCatch=PkArt("ToCatch");
            transformPanel=Badge(switchRoot,"ToRun",12,0,480,150);
            for(int i=0;i<6;i++)
                cues[i]=Badge(transformPanel.transform,"Arrow",(i<3?-110:59)+i%3*16-12,0,21,36);
            var tex=PkArt("Ring");
            ringSprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            ring=Group(switchRoot,"Seconds",0,0,104,104).gameObject.AddComponent<Image>();
            ring.sprite=ringSprite;
            ring.type=Image.Type.Filled;
            ring.fillMethod=Image.FillMethod.Radial360;
            ring.fillOrigin=(int)Image.Origin360.Top;
            ring.raycastTarget=false;
            switchNumber=BoardLabel(switchRoot,"3",0,0,64,75,60);
            switchNumber.color=Color.white;
            saved=Badge(switchRoot,"Saved",0,0,90,90);
            for(int i=0;i<shards.Length;i++) shards[i]=Badge(switchRoot,"Spark",0,0,15,23);
        }

        private static Sprite clockDisk, clockNeedle;
        private Text phaseName, phaseTime, phaseReminder;
        private static Sprite reminderBackground;
        private int lastPhaseSecond = -1;

        private void BuildPhaseReminder()
        {
            var goal = (RectTransform)score.transform.parent;
            var strip = Group(goal.parent,"Phase reminder",0,279,380,54);
            var bg = strip.gameObject.AddComponent<Image>();
            if (!reminderBackground)
            {
                var tex = new Texture2D(380,54,TextureFormat.RGBA32,false);
                var pixels = new Color32[380*54];
                for (int i=0;i<pixels.Length;i++)
                {
                    float dx=Mathf.Max(0,Mathf.Abs(i%380-189.5f)-163);
                    float dy=i/380-26.5f;
                    float r=Mathf.Sqrt(dx*dx+dy*dy);
                    pixels[i]=r>27 ? new Color32(0,0,0,0) : r>25 ? new Color32(255,216,130,255) : new Color32(23,29,57,239);
                }
                tex.SetPixels32(pixels);
                tex.Apply(false,true);
                reminderBackground=Sprite.Create(tex,new Rect(0,0,380,54),Vector2.one*.5f);
            }
            bg.sprite=reminderBackground;
            bg.raycastTarget=false;
            phaseReminder=BoardLabel(strip,"",0,-2,342,45,29);
            phaseReminder.fontStyle=FontStyle.Bold;
        }
        private RectTransform hand;

        // Draw the dial only once. The needle is a separate rotating layer.
        private static Sprite ClockArt(bool needle)
        {
            const int size = 320;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,true);
            var pixels = new Color32[size*size];
            Color32 gold = new(255,211,110,255), ink = new(23,29,57,255);
            Color32 cream = new(255,248,193,255), coral = new(255,85,49,255);
            for (int i=0;i<pixels.Length;i++)
            {
                float x=(i%size-159.5f)/2, y=(i/size-159.5f)/2;
                float r=Mathf.Sqrt(x*x+y*y);
                if (r>79) continue;
                if (needle)
                {
                    float edge=5-y*.071f;
                    if (y>=0 && y<69 && Mathf.Abs(x)<edge+1.2f)
                        pixels[i]=Mathf.Abs(x)<edge ? coral : Color.white;
                    if (r<8) pixels[i]=r<5 ? gold : ink;
                    continue;
                }
                Color32 color = r>77 ? ink : r>74 ? gold : ink;
                if (r<64 && y>0)
                {
                    color=x<0 ? Color.Lerp(new Color32(255,235,151,255),new Color32(255,150,49,255),y/64)
                              : Color.Lerp(new Color32(118,113,204,255),new Color32(31,37,85,255),y/64);
                    float dx=x+30, dy=y-27;
                    float sun=Mathf.Sqrt(dx*dx+dy*dy);
                    if (sun<10 || (sun>13 && sun<17 && Mathf.Cos(10*Mathf.Atan2(dy,dx))>.83f))
                        color=cream;
                    dx=x-30;
                    if (dx*dx+dy*dy<178 && (dx-6)*(dx-6)+(dy-5)*(dy-5)>136) color=cream;
                    if (Mathf.Abs(x-42)*Mathf.Abs(y-35)<2 && Mathf.Abs(x-42)+Mathf.Abs(y-35)<5) color=gold;
                    if (Mathf.Abs(x)<.6f) color=cream;
                }
                if (r<65 && Mathf.Abs(y)<1) color=gold;
                if (r>63 && r<73 && y>=0)
                {
                    float tick=Mathf.Atan2(y,x)*30/Mathf.PI;
                    int index=Mathf.RoundToInt(tick);
                    bool major=index%5==0;
                    if (Mathf.Abs(tick-index)<(major ? .18f : .09f) && (major || r>68)) color=cream;
                }
                pixels[i]=color;
            }
            texture.SetPixels32(pixels);
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.Apply(true,true);
            return Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }

        private void DrawPhaseClock(SheepRound round)
        {
            pkBar.gameObject.SetActive(false);
            if (!hand)
            {
                BuildPhaseReminder();
                if (!clockDisk) clockDisk=ClockArt(false);
                if (!clockNeedle) clockNeedle=ClockArt(true);
                var face=Group(gameplay.transform,"Day cycle",0,0,136,136);
                face.anchorMin=face.anchorMax=Vector2.up;
                face.anchoredPosition=new Vector2(84,-78);
                var back=face.gameObject.AddComponent<Image>();
                back.sprite=clockDisk;
                back.raycastTarget=false;
                hand=Group(face,"Hand",0,0,136,136);
                var pointer=hand.gameObject.AddComponent<Image>();
                pointer.sprite=clockNeedle;
                pointer.raycastTarget=false;
                phaseName=BoardLabel(face,"",0,-17,96,20,16);
                phaseTime=BoardLabel(face,"",0,-38,80,24,21);
                phaseName.fontStyle=phaseTime.fontStyle=FontStyle.Bold;
                phaseTime.color=Color.white;
            }
            bool day=round.Side==Polarity.Catch;
            phaseName.color=day ? new Color32(255,212,103,255) : new Color32(172,204,255,255);
            phaseName.text=GameLanguage.T(day ? "Day" : "Night");
            int left=Mathf.CeilToInt(round.PhaseRemaining);
            int key = day ? left : -left-1;
            if (key!=lastPhaseSecond)
            {
                lastPhaseSecond=key;
                phaseTime.text=$"{left/60:00}:{left%60:00}";
                phaseReminder.text=string.Format(GameLanguage.T(day ? "Night in {0}s" : "Day in {0}s"),left);
                phaseReminder.color=left<=3 ? new Color32(255,208,92,255) : Color.white;
            }
            float fraction=round.PhaseRemaining/SheepRound.PhaseSeconds;
            hand.localRotation=Quaternion.Euler(0,0,90*(fraction-(day?0:1)));
        }

        private void DrawSwitchHud(SheepRound round)
        {
            bool lead=round.SwitchRemaining>0;
            bool rescue=round.SwitchFeedback>0 && !lead;
            switchRoot.gameObject.SetActive(lead || rescue);
            if(!lead && !rescue) return;
            bool hunt=round.Side==Polarity.Catch;
            transformPanel.gameObject.SetActive(false);
            ring.enabled=switchNumber.enabled=lead;
            saved.enabled=rescue;
            Color accent=hunt?new Color32(255,98,129,255):new Color32(120,255,244,255);
            if(lead)
            {
                transformPanel.texture=hunt?toRun:toCatch;
                float left=round.SwitchRemaining;
                ring.color=accent;
                ring.fillAmount=left/SheepRound.WarningSeconds;
                switchNumber.text=left>2.00001f?"3":left>1.00001f?"2":"1";
                switchNumber.rectTransform.localScale=Vector3.one*(.5f+.065f*Mathf.Pow(1-Mathf.Repeat(3-left,1),4));
                for(int i=0;i<cues.Length;i++)
                {
                    Color c=i<3?Color.white:accent;
                    c.a=.65f+.35f*Mathf.Cos(Time.time*9-i%3*1.4f);
                    cues[i].color=c;
                }
            }
            float v=1-round.SwitchFeedback/.55f;
            saved.rectTransform.localScale=Vector3.one*Mathf.Min(1,(1-v)*5);
            for(int i=0;i<shards.Length;i++)
            {
                var shard=shards[i];
                shard.enabled=rescue;
                if(!rescue) continue;
                float angle=i*2*Mathf.PI/shards.Length;
                shard.rectTransform.anchoredPosition=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(43+57*v);
                shard.rectTransform.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg+90+v*95);
                accent.a=1-v;
                shard.color=accent;
            }
        }
    }
}
