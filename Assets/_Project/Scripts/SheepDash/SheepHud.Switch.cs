using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Material switchPanels;
        private RectTransform switchRoot, switchStage;
        private CanvasGroup switchGameplay;
        private RawImage runnerArt, sheepArt, switchLeft, switchRight, rescueIcon;
        private Text switchTitle, switchNumber, switchGift, switchGoal;
        private readonly Text[] switchArrows = new Text[3];
        private float switchPhase, switchPower, gapPulse;
        private long shownGap = -1;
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
            Place(Artwork(switchStage,RoundTexture("MVP_card"),"Rescue").rectTransform,0,-265,625,128);
            rescueIcon = Sticker(switchStage,8,-224,-270,104,84);
            switchGift = BoardLabel(switchStage,"",0,-250,460,49,33);
            switchGoal = BoardLabel(switchStage,"",0,-296,570,39,22);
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
                shownGap=-1;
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
                rescueIcon.gameObject.SetActive(!feedback);
                rescueIcon.texture=stickers[hunt?12:8];
                switchGift.rectTransform.anchoredPosition=new Vector2(feedback?0:44,-248);
                switchGoal.rectTransform.anchoredPosition=new Vector2(feedback?0:44,-292);
                switchGift.text=feedback?(saved?"MODE SAVED!":"MODE SWITCH!") :
                    (hunt?"SEND DARKEN":"SEND PURIFY");
                gapPulse=0;
                foreach(var arrow in switchArrows) arrow.text=hunt?">":"<";
                shownGap=-1;
            }
            if(shownGap!=gap)
            {
                // Group consecutive ticks from a sustained gift into one readable beat.
                if(gap<shownGap && gapPulse<=0) gapPulse=.42f;
                shownGap=gap;
                switchGoal.text=feedback?(hunt?"CATCH THE SHEEP!":"DODGE THE SHEEP!") :
                    gap.ToString("N0")+(hunt?" PTS TO KEEP RUNNING":" PTS TO KEEP CATCHING");
            }
            float dt=Time.deltaTime;
            gapPulse=Mathf.Max(0,gapPulse-dt);
            float accent=Mathf.Sin(Mathf.PI*gapPulse/.42f);
            switchGoal.rectTransform.localScale=Vector3.one*(.5f+.055f*accent);
            switchGoal.color=Color.Lerp(hunt?new Color32(154,24,73,255):new Color32(2,97,80,255),BoardInk,accent);
            switchPower=Mathf.Lerp(switchPower,power,1-Mathf.Exp(-dt*9));
            switchPhase+=dt*(progress>.6f?2.75f:2.05f);
            float t=switchPhase*Mathf.PI;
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
