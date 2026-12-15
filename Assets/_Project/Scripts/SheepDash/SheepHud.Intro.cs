using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly (float time, int speaker, string text)[] Call = {
            (4,2,"完了！牧场出大事了！"),
            (5.5f,2,$"咱们的{SheepRound.MaxSheep}只羊，跑了{SheepRound.TargetScore}只！"),
            (8.5f,1,"……"),(9,2,"好消息是，这事归你管。"),
            (11,2,"来，先活动活动筋骨。"),(13.5f,1,"有工伤保险吗？"),(16,2,"……"),
            (17,2,"看见那些羊了吗？"),(18.5f,2,"冲过去！撞它！"),
            (20,1,"这么原始？！"),(21.5f,2,"抓到的羊会跟在你屁股后面。"),
            (24,2,"对了，还有件小事忘了告诉你。"),(26,2,"羊也是有脾气的！"),
            (27.5f,2,"它们生气了，就会反过来撞你！"),(29.5f,0,""),
            (31.5f,1,"啊？？？"),(32,2,"快跑！被撞了会掉羊！"),
            (34,2,"撞得越狠，掉得越多！"),(36,1,"你管这叫小事？！"),
            (38,2,"没事的，这个时候你可以用大炮保护自己！"),
            (40.5f,1,"大炮？？？"),(41.5f,2,"就在这里！使用大炮可以保护你。"),
            (44,2,"但注意，只有五发，省着点！"),(46.5f,1,"……"),
            (47,2,$"找齐{SheepRound.MaxSheep}只羊，你就能下班了。"),
            (49,1,"那要是全跑光了呢？"),(50.5f,2,"那你就得给我打一辈子工了。"),
            (52,2,"记住了，不要吵醒主人，\n我们做玩具要有玩具的自觉。")
        };
        private RectTransform introRoot, phoneHit, dialogue, hintBar, countPlate, moodTrack;
        private Image night, introMood;
        private IntroArt phone, girl, boss;
        private Text speech, speakerName, hint, number, countdown;
        private Font callFont;
        private AudioSource receiver;
        private AudioClip ringTone, connect, hangup, reverse;
        private float callTime, ringTime;
        private int line;
        private bool answered, reversing, hangingUp;
        private static readonly Color Paper = new Color32(255,245,214,255);
        private static readonly Color CallInk = new Color32(4,35,42,255);
        private readonly System.Collections.Generic.List<Sprite> callSlices = new();
        private RectTransform nameRibbon;
        private RawImage moodThumb;
        private IntroArt countIcon;

        // Preserve the menu artwork's outlines and rounded caps at varying caption widths.
        private Image CallPlate(RectTransform root,string asset,float cap,float edge)
        {
            var tex=RoundTexture(asset);
            var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,
                100,0,SpriteMeshType.FullRect,new Vector4(cap,edge,cap,edge));
            callSlices.Add(sprite);
            var plate=root.GetComponent<Image>();
            plate.sprite=sprite;
            plate.type=Image.Type.Sliced;
            plate.color=Color.white;
            return plate;
        }
        private static RawImage CallDecoration(Transform parent,string asset,float x,float y,float w,float h)
        {
            var art=CallPart<RawImage>(parent,asset,x,y,w,h);
            art.texture=RoundTexture(asset);
            return art;
        }
        private void ReleaseCallSlices()
        {
            foreach(var sprite in callSlices) Destroy(sprite);
            callSlices.Clear();
        }

        private static T CallPart<T>(Transform parent,string id,float x,float y,float w,float h) where T:Graphic
        {
            var item = new GameObject(id,typeof(RectTransform),typeof(T)).GetComponent<T>();
            item.transform.SetParent(parent,false);
            Place(item.rectTransform,x,y,w,h);
            item.raycastTarget=false;
            return item;
        }
        private Text Caption(Transform parent,string value,float x,float y,float width,int size,Color tint)
        {
            var label=CallPart<Text>(parent,"Caption",x,y,width,size*2.7f);
            label.font=callFont;
            label.fontSize=size;
            label.fontStyle=FontStyle.Bold;
            label.alignment=TextAnchor.MiddleCenter;
            label.color=tint;
            label.text=value;
            return label;
        }
        private RectTransform Panel(float x,float y,float w,float h,Color tint,UnityEngine.Events.UnityAction action=null)
        {
            var panel=CallPart<Image>(introRoot,"Panel",x,y,w,h);
            panel.color=tint;
            if(action!=null)
            {
                panel.raycastTarget=true;
                var button=panel.gameObject.AddComponent<Button>();
                button.navigation=new Navigation { mode=Navigation.Mode.None };
                button.onClick.AddListener(action);
            }
            return panel.rectTransform;
        }
        private void OpenIntro()
        {
            gameplay.SetActive(false);
            arena.PrepareIntro();
            introRoot=new GameObject("Toy Ranch • First shift",typeof(RectTransform)).GetComponent<RectTransform>();
            introRoot.SetParent(gameplay.transform.parent,false);
            introRoot.anchorMin=Vector2.zero;
            introRoot.anchorMax=Vector2.one;
            introRoot.sizeDelta=Vector2.zero;
            callFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","PingFang SC","Noto Sans CJK SC","Arial"},36);
            receiver=introRoot.gameObject.AddComponent<AudioSource>();
            receiver.volume = HunterOrPrey.HunterSettings.Effects;
            ringTone=SheepArena.IntroTone(820,1230,.36f);
            connect=SheepArena.IntroTone(610,1080,.22f);
            hangup=SheepArena.IntroTone(640,240,.27f);
            reverse=SheepArena.IntroTone(390,90,.8f);
            night=CallPart<Image>(introRoot,"Twilight",0,0,0,0);
            night.rectTransform.anchorMin=Vector2.zero;
            night.rectTransform.anchorMax=Vector2.one;
            phoneHit=Panel(0,0,338,484,Color.clear,AnswerIntro);
            phone=CallPart<IntroArt>(phoneHit,"Phone",0,0,512,512);
            phone.SelectCell(2,0);
            Caption(phone.transform,"牧场老板",0,2,200,32,CallInk);
            Caption(phone.transform,"来电中…",0,-48,200,23,new Color32(26,94,83,255));
            Caption(phone.transform,"点击接听",0,-157,166,27,CallInk);
            dialogue=Panel(0,-202,700,132,Color.white,AdvanceCall);
            CallPlate(dialogue,"Main_menu_button",31,14);
            nameRibbon=CallDecoration(dialogue,"Header_plate",0,62,238,59).rectTransform;
            speakerName=Caption(nameRibbon,"",0,3,172,24,CallInk);
            speech=Caption(dialogue,"",0,-9,638,29,CallInk);
            girl=CallPart<IntroArt>(introRoot,"Shepherdess",-480,-172,266,266);
            boss=CallPart<IntroArt>(introRoot,"Rancher",480,-172,266,266);
            hintBar=Panel(0,281,748,62,Color.white);
            CallPlate(hintBar,"Main_menu_button",32,14);
            hint=Caption(hintBar,"",0,2,704,24,CallInk);
            countPlate=Panel(0,-311,408,60,Color.white);
            CallPlate(countPlate,"Next_round_button",48,19);
            countIcon=CallPart<IntroArt>(countPlate,"Sheep", -167,5,60,60);
            countIcon.SelectCell(2,1);
            number=Caption(countPlate,"",18,4,336,26,CallInk);
            moodTrack=Panel(0,278,440,24,Color.white);
            CallPlate(moodTrack,"Progress_track",12,5);
            introMood=CallPart<Image>(moodTrack,"Rage",0,0,432,16);
            CallPlate(introMood.rectTransform,"Progress_fill",8,4);
            introMood.rectTransform.pivot=new Vector2(0,.5f);
            introMood.rectTransform.anchoredPosition=new Vector2(-216,0);
            moodThumb=CallDecoration(moodTrack,"Balance_thumb",0,0,40,40);
            CallDecoration(moodTrack,"Happy_sheep",-258,5,88,79);
            CallDecoration(moodTrack,"Evil_sheep",258,5,88,79);
            countdown=Caption(introRoot,"",0,0,900,90,Paper);
            var outline=countdown.gameObject.AddComponent<Outline>();
            outline.effectColor=CallInk;
            outline.effectDistance=new Vector2(4,-4);
            countdown.fontStyle=FontStyle.BoldAndItalic;
            var skip=Panel(-100,-50,147,52,Color.white,FinishIntro);
            CallPlate(skip,"Main_menu_button",31,14);
            skip.anchorMin=skip.anchorMax=Vector2.one;
            Caption(skip,"SKIP  »",0,2,138,24,CallInk).fontStyle=FontStyle.BoldAndItalic;
            TickIntro();
        }

        private void AnswerIntro()
        {
            if(answered) return;
            answered=true;
            phoneHit.gameObject.SetActive(false);
            receiver.Stop();
            receiver.PlayOneShot(connect);
            callTime=4;
        }
        private void AdvanceCall()
        {
            if(line+1<Call.Length) callTime=Call[++line].time;
            else callTime=55.6f;
        }
        private void FinishIntro()
        {
            if (introRoot) BeginRound(1000);
        }

        private void CloseIntroOverlay()
        {
            receiver.Stop();
            introRoot.gameObject.SetActive(false);
            Destroy(introRoot.gameObject);
            introRoot=null;
            ReleaseCallSlices();
            Destroy(callFont);
            Destroy(ringTone); Destroy(connect); Destroy(hangup); Destroy(reverse);
            arena.CloseIntro();
        }
        private static string KeyHint(string name,bool active) =>
            active ? "<color=#CA321D>"+name+"</color>" : name;

        private void TickIntro()
        {
            float dt=Time.unscaledDeltaTime;
            if(!answered)
            {
                float beat=ringTime%1.65f;
                if(ringTime==0 || beat<dt || (beat>=.26f && beat<.26f+dt)) receiver.PlayOneShot(ringTone,.55f);
                phone.rectTransform.localRotation=Quaternion.Euler(0,0,beat<.52f ? Mathf.Sin(beat*48)*5 : 0);
                phone.rectTransform.anchoredPosition=Vector2.down*Mathf.SmoothStep(610,0,ringTime*4);
                ringTime+=dt;
            }
            else callTime+=dt;
            float t=callTime;
            if(t>=56) { FinishIntro(); return; }
            if(t>=55.5f && !hangingUp) { hangingUp=true; receiver.PlayOneShot(hangup); }
            if(t>=29.5f && !reversing) { reversing=true; receiver.PlayOneShot(reverse); }
            arena.ShowIntroScene(t);
            while(line+1<Call.Length && t>=Call[line+1].time) line++;
            var cue=Call[line];
            bool talking=answered && cue.speaker!=0 && !hangingUp;
            dialogue.gameObject.SetActive(talking);
            girl.gameObject.SetActive(talking);
            boss.gameObject.SetActive(talking);
            bool left=cue.speaker==1;
            nameRibbon.anchoredPosition=new Vector2(left?-184:184,62);
            speakerName.text=left?"牧羊女":"牧场老板";
            speech.text=cue.text;
            girl.Speak(left,t>=20 && t<46.5f,0);
            boss.Speak(!left,t<8.5f || t>=26 && t<38,1);
            bool switching=answered && cue.speaker==0;
            night.color=new Color(.08f,.025f,.19f,!answered?.39f:switching?.65f:0);
            countdown.text=switching?"RUN AWAY\n"+(t<30.5f?"2":t<31.4f?"1":"0"):"";
            moodTrack.gameObject.SetActive(t>=26 && t<29.5f);
            float lead=216*Mathf.InverseLerp(1000,SheepRound.RunThreshold,arena.IntroRound.Darkness);
            introMood.rectTransform.sizeDelta=new Vector2(216+lead,16);
            moodThumb.rectTransform.anchoredPosition=new Vector2(lead,0);
            countPlate.gameObject.SetActive(t>=5.5f && t<38 && !switching || t>=47 && t<50.5f);
            number.text=t>=49?$"0 / {SheepRound.MaxSheep}   终身打工！":t>=47?$"{SheepRound.MaxSheep} / {SheepRound.MaxSheep}   成功下班！":
                arena.IntroRound.FlockText;
            number.color=t>=34 && t<35 || t>=49 ? new Color32(171,31,27,255) : CallInk;
            countPlate.localScale=Vector3.one*(1+.11f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-34)*2)));
            string tip="";
            if(t>=5.5f && t<11) tip=$"找回跑掉的{SheepRound.TargetScore}只羊";
            if(t>=11 && t<17 && Keyboard.current is Keyboard k)
            {
                bool moving=k.wKey.isPressed||k.aKey.isPressed||k.sKey.isPressed||k.dKey.isPressed;
                tip=KeyHint("W",k.wKey.isPressed)+KeyHint("A",k.aKey.isPressed)+KeyHint("S",k.sKey.isPressed)+
                    KeyHint("D",k.dKey.isPressed)+" 移动     "+KeyHint("按住 Shift 加速",moving&&k.shiftKey.isPressed)
                    +"     "+KeyHint("空格 跳跃",k.spaceKey.isPressed);
            }
            if(t>=17 && t<21.5f) tip=t<18.5f?"CATCH THE SHEEP":"WASD 移动  ·  按住 Shift 加速";
            if(t>=32 && t<36) tip="按住 Shift 加速逃跑";
            if(t>=41.5f && t<44) tip="黑化时解锁  ·  站上纸箱按 F 使用";
            if(t>=44 && t<46.5f) tip=t<45.2f?$"鼠标左键 发射  ·  F 退出  ·  弹药 {arena.IntroRound.ToyAmmo} / 5":
                $"CATCH +5  ·  弹药 {arena.IntroRound.ToyAmmo} / 5  ·  用尽后 10 分钟补满";
            hintBar.gameObject.SetActive(tip.Length>0);
            hint.text=tip;
        }
    }
}

