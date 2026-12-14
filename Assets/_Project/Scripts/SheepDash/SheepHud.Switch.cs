using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Material switchPanels;
        private RectTransform switchRoot, switchStage;
        private CanvasGroup switchGameplay;
        private RawImage runnerArt, sheepArt, switchLeft, switchRight;
        private RectTransform rescueGuide, switchResult;
        private RawImage guideFlock, guideDie;
        private readonly RawImage[] guideGlows = new RawImage[3];
        private Texture2D purifyDie, darkenDie;
        private Text switchTitle, switchNumber, switchGift, switchGoal, guideLeft, guideRight;
        private readonly Text[] switchArrows = new Text[3];
        private float switchPhase, switchPower;
        private int switchState = -1;
        private static readonly Color SwitchGold = new Color32(255,217,36,255);

        private void BuildSwitchHud()
        {
            if (!gameplay.TryGetComponent(out switchGameplay))
                switchGameplay = gameplay.AddComponent<CanvasGroup>();
            switchRoot = Group(hudRect.parent,"Mode switch",0,0,1280,720);
            switchRoot.gameObject.SetActive(false);
            var backdrop = Artwork(switchRoot, Texture2D.whiteTexture,"Lightning");
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.sizeDelta = Vector2.zero;
            switchPanels = new Material(Resources.Load<Shader>("RoundResults/SwitchPanels"));
            backdrop.material = switchPanels;
            switchStage = Group(switchRoot,"Countdown",0,0,1280,720);
            var cast = RoundTexture("SwitchCast");
            switchLeft = Artwork(switchRoot,cast,"Light team");
            switchRight = Artwork(switchRoot,cast,"Dark team");
            switchLeft.uvRect = CastCell(true,true);
            switchRight.uvRect = CastCell(true,false);
            runnerArt = Artwork(switchStage,cast,"Shepherdess");
            sheepArt = Artwork(switchStage,cast,"Sheep");
            Place(Artwork(switchStage,RoundTexture("Header_plate"),"Banner").rectTransform,0,306,446,111);
            switchTitle = BoardLabel(switchStage,"",0,315,335,62,39);
            switchNumber = BoardLabel(switchStage,"",0,185,192,156,118);
            switchNumber.color = SwitchGold;
            OutlineSwitch(switchNumber,7);
            for(int i=0;i<3;i++)
            {
                switchArrows[i]=BoardLabel(switchStage,">",(i-1)*38,85,55,64,55);
                OutlineSwitch(switchArrows[i],4);
            }
            rescueGuide = Group(switchStage,"Gift choices",0,0,560,440);
            Sticker(rescueGuide,43,-217,0,122,98);
            Sticker(rescueGuide,44,217,0,110,98);
            const float row = 130;
            for(int i=0;i<guideGlows.Length;i++)
            {
                guideGlows[i] = Artwork(rescueGuide,burstTexture,"Gift rays");
                Place(guideGlows[i].rectTransform,0,(1-i)*row,176,176);
            }
            guideFlock = Sticker(rescueGuide,8,0,row,138,96);
            purifyDie = Resources.Load<Texture2D>("HunterHUD/LightDice");
            darkenDie = Resources.Load<Texture2D>("HunterHUD/DarkDice");
            guideDie = Artwork(rescueGuide,purifyDie,"Dice");
            Place(guideDie.rectTransform,0,0,124,124);
            var send = BoardLabel(rescueGuide,"SEND ANY",0,220,264,55,44);
            send.color = SwitchGold;
            OutlineSwitch(send,6);
            guideLeft = BoardLabel(rescueGuide,"",-123,0,63,64,42);
            guideRight = BoardLabel(rescueGuide,"",123,0,63,64,42);
            guideLeft.color = guideRight.color = SwitchGold;
            OutlineSwitch(guideLeft,4);
            OutlineSwitch(guideRight,4);

            // The slot machine can move the meter either way.
            var slot = Artwork(rescueGuide,Resources.Load<Texture2D>("HunterHUD/MeadowMusicBox"),"Random spin");
            Place(slot.rectTransform,0,-row,124,124);
            var random = BoardLabel(rescueGuide,"RANDOM",142,-row,142,40,28);
            random.color = Color.white;
            OutlineSwitch(random,5);

            switchResult = Group(switchStage,"Mode result",0,-265,625,128);
            Place(Artwork(switchResult,RoundTexture("MVP_card"),"Rescue").rectTransform,0,0,625,128);
            switchGift = BoardLabel(switchResult,"",0,15,460,49,33);
            switchGoal = BoardLabel(switchResult,"",0,-29,570,39,22);
        }

        private static Rect CastCell(bool sheep,bool hunt) =>
            new Rect(sheep?.501f:.001f,hunt?.501f:.001f,.498f,.498f);

        private static void OutlineSwitch(Graphic graphic,int width)
        {
            var line=graphic.gameObject.AddComponent<Outline>();
            line.effectColor=BoardInk;
            line.effectDistance=new Vector2(width,-width);
        }

        private void DrawSwitchHud(SheepRound round)
        {
            bool feedback=round.SwitchFeedback>0;
            bool visible=round.Status==RoundStatus.Playing && gameplay.activeSelf &&
                (round.SwitchRemaining>0 || feedback);
#if UNITY_EDITOR
            visible &= !GiftPanelOpen;
#endif
            if (switchRoot.gameObject.activeSelf!=visible)
            {
                switchRoot.gameObject.SetActive(visible);
                switchGameplay.alpha=visible?0:1;
                switchState=-1;
                if(visible) switchRoot.SetAsLastSibling();
            }
            if(!visible)return;

            bool hunt=feedback ? round.Side==Polarity.Catch : round.Side==Polarity.Chase;
            bool saved=feedback && round.SwitchSaved;
            int state=(hunt?1:0)+(feedback?2:0)+(saved?4:0);
            var size=hudRect.rect.size;
            switchRoot.anchorMin=hudRect.anchorMin;
            switchRoot.anchorMax=hudRect.anchorMax;
            switchRoot.sizeDelta=Vector2.zero;
            switchRoot.localScale=hudRect.localScale;
            float scale=Mathf.Min(size.x/1280,size.y/720);
            switchStage.localScale=Vector3.one*scale;
            long gap=round.PointsToSave;
            float progress=feedback?1:1-round.SwitchRemaining/SheepRound.WarningSeconds;
            float power=(hunt?1:-1)*(feedback?1:(.8f+.2f*progress)*(.65f+.35f*Mathf.Clamp01(gap/80f)));
            if(state!=switchState)
            {
                if(switchState<0) switchPower=power;
                switchState=state;
                switchTitle.text=hunt?"CATCH SHEEP":"RUN AWAY";
                runnerArt.uvRect=CastCell(false,hunt);
                sheepArt.uvRect=CastCell(true,hunt);
                rescueGuide.gameObject.SetActive(!feedback);
                switchResult.gameObject.SetActive(feedback);
                if(feedback)
                {
                    switchGift.text=saved?"MODE SAVED!":"MODE SWITCH!";
                    switchGoal.text=hunt?"CATCH THE SHEEP!":"DODGE THE SHEEP!";
                    switchGoal.color=hunt?new Color32(154,24,73,255):new Color32(2,97,80,255);
                }
                else
                {
                    guideFlock.texture=StickerTexture(hunt?12:8);
                    guideDie.texture=hunt?darkenDie:purifyDie;
                    guideLeft.text=guideRight.text=hunt?">>":"<<";
                }
                foreach(var arrow in switchArrows) arrow.text=hunt?">":"<";
            }
            float dt=Time.deltaTime;
            switchPower=Mathf.Lerp(switchPower,power,1-Mathf.Exp(-dt*9));
            switchPhase+=dt*(progress>.6f?2.75f:2.05f);
            float t=switchPhase*Mathf.PI;
            if(!feedback)
            {
                float beat=.5f+.5f*Mathf.Sin(t*1.5f);
                // Keep all three alternatives together and inside the lower half on wide screens.
                float fit=scale>0?Mathf.Min(1.12f,size.y/(scale*900f)):.8f;
                rescueGuide.anchoredPosition=new Vector2(0,-244*fit);
                rescueGuide.localScale=Vector3.one*fit;
                foreach(var glow in guideGlows)
                    glow.color=new Color(1,1,1,.34f+.24f*beat);
                float slide=(hunt?1:-1)*Mathf.Lerp(-9,9,Mathf.Repeat(switchPhase,1));
                guideLeft.rectTransform.anchoredPosition=new Vector2(-123+slide,2);
                guideRight.rectTransform.anchoredPosition=new Vector2(123+slide,2);
            }
            float left=.5f+.5f*switchPower;
            switchPanels.SetVector("_Flow",new Vector4(switchPhase,left,size.x,size.y));
            float Width(float weight,float phase) => .53f+.52f*weight+(.008f+.028f*weight)*Mathf.Sin(phase);
            switchPanels.SetVector("_Widths",new Vector4(Width(left,t),Width(1-left,t+.6f),0,0));
            void Team(RawImage art,int direction,float strength)
            {
                float w=Mathf.Min(size.x,size.y*1.78f)*(.21f+.14f*strength);
                Place(art.rectTransform,direction*(size.x*.5f-.11f*w),6*Mathf.Sin(t*.37f),w,w);
                art.color=Color.Lerp(new Color(.58f,.58f,.62f),Color.white,strength);
            }
            Team(switchLeft,-1,left);
            Team(switchRight,1,1-left);
            Place(runnerArt.rectTransform,-239+(hunt?20:-7)*progress,132+11*Mathf.Abs(Mathf.Sin(2*t)),224,224);
            float sheepSize=hunt?205:229;
            Place(sheepArt.rectTransform,238+(hunt?7:-20)*progress,135+14*Mathf.Sin(t*1.66f),sheepSize,sheepSize);
            int n=Mathf.Clamp(Mathf.CeilToInt(round.SwitchRemaining),1,5);
            switchNumber.text=feedback?(saved?"SAFE!":"GO!"):n switch { 5=>"5",4=>"4",3=>"3",2=>"2",_=>"1" };
            switchNumber.rectTransform.localScale=Vector3.one*(feedback?.44f:.5f+.07f*Mathf.Pow(1-(n-round.SwitchRemaining),5));
            for(int i=0;i<3;i++)
            {
                float pulse=Mathf.Repeat(switchPhase*1.5f-(hunt?i:2-i)/3f,1);
                switchArrows[i].color=Color.Lerp(SwitchGold,new Color(1,.84f,.25f,.48f),pulse);
            }
        }
    }
}
