using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly (float time, int speaker, string text)[] Call = {
            (0,2,"We've got trouble at the ranch!"),
            (1.8f,2,"{0} of our {1} sheep got loose!"),
            (4.5f,2,"Good news! It's your job to find them."),
            (6.6f,1,"Do I get hazard pay?"),
            (8.7f,2,"Ahem. Let's warm up first."),
            (11,0,""),
            (21.5f,2,"Got one! It'll follow you now."),
            (23.5f,1,"One bump and it follows me? Really?"),
            (26,2,"One tiny detail..."),
            (27.5f,2,"See that bar? It shows how dark the flock is getting. When it gets high enough, the sheep will charge at you!"),
            (29.5f,2,"Three seconds left! Run!"),
            (31.5f,0,""),
            (34,2,"Harder hits cost you more sheep!"),
            (35,2,"Left-click to fire your water gun! Each black sheep you hit adds {0} Purify point."),
            (35.5f,0,""),
            (36,1,"You call that a little detail?!"),
            (38,2,"Relax! You've got a toy cannon."),
            (40.5f,1,"A cannon?!"),
            (41.8f,0,""),
            (46.5f,2,"{0} cannon shots! A shot that hits adds {1} Purify points. Each black sheep hit adds {2} sheep to your flock."),
            (48.5f,2,"Find all {0} sheep and you can clock out."),
            (51,1,"What if they all get away?"),
            (53,2,"Then you work for me forever."),
            (55.5f,2,"Shh! Don't wake the owner! We're toys. Act like it.")
        };
        private RectTransform introRoot, phoneHit, dialogue, hintBar, countPlate, advanceArea, stationArrow;
        private Image night;
        private IntroArt phone, girl, boss;
        private Text speech, speakerName, hint;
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
        private Text actionKey;
        private RawImage hintFace;
        private Transform scoreHome, pkHome;
        private int scoreIndex, pkIndex;
        private CanvasGroup meterDock, goalDock;
        private float cueAge;
        private const float WaveAt = 1.65f;
        private bool ShowingMeter => Call[line].time == 27.5f;
        private bool ShowingGoal => Call[line].time == 48.5f;
        private bool CanAdvanceCall => Call[line].speaker != 0 && Call[line].time != 29.5f &&
            (!ShowingMeter || cueAge >= WaveAt + .9f) && (!ShowingGoal || cueAge >= 1.85f);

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
        private Text Caption(Transform parent,string value,float x,float y,float width,int size,Color tint,bool singleLine=false)
        {
            // Match BoardLabel's supersampling while preserving the original layout bounds.
            const int density=2;
            var label=CallPart<Text>(parent,"Caption",x,y,width*density,size*(singleLine?1.5f:2.7f)*density);
            label.rectTransform.localScale=Vector3.one/density;
            label.font=callFont;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=16*density;
            label.resizeTextMaxSize=label.fontSize=size*density;
            label.fontStyle=FontStyle.Bold;
            label.alignment=TextAnchor.MiddleCenter;
            label.color=tint;
            label.text=GameLanguage.T(value);
            if(!GameLanguage.English) GameLanguage.Fit(label);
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
        private RectTransform primaryPrompt, sprintPrompt;
        private RectTransform PracticePrompt(Transform parent,out RawImage face,out Text keyText,out Text description)
        {
            var bar=Group(parent,"Practice prompt",0,0,440,96);
            Sticker(bar,46,0,8,428,109);
            face=Badge(bar,"ModeSheep",-195,0,91,91);
            var key=CallPart<Image>(bar,"Key",-90,-6,106,48);
            CallPlate(key.rectTransform,"Main_menu_button",31,14);
            key.color=new Color32(255,222,111,255);
            keyText=Caption(key.transform,"",0,2,98,21,CallInk);
            description=Caption(bar,"",78,-5,224,22,CallInk);
            return bar;
        }

        private void BuildPracticePrompts()
        {
            hintBar=Group(introRoot,"Practice prompts",0,83,440,96);
            hintBar.anchorMin=hintBar.anchorMax=new Vector2(.5f,0);
            primaryPrompt=PracticePrompt(hintBar,out hintFace,out actionKey,out hint);
            sprintPrompt=BuildSprintPrompt(hintBar,"Hold to sprint into a sheep");
        }

        private RectTransform BuildSprintPrompt(Transform parent,string tip)
        {
            var prompt=PracticePrompt(parent,out var face,out var key,out var description);
            face.uvRect=new Rect(0,0,.5f,1);
            key.text="Shift";
            description.text=GameLanguage.T(tip);
            return prompt;
        }

        private const float SprintReminderDelay = 10f;
        private double walkSeconds;
        private RectTransform sprintReminder;

        private void UpdateSprintReminder(RoundStatus status)
        {
            var motor = arena.PlayerMotor;
            bool playing = status == RoundStatus.Playing && !CinematicPlaying && gameplay.activeSelf &&
                motor && motor.isActiveAndEnabled && Time.deltaTime > 0;
            DrawSprintReminder(playing, playing && motor.WalkingThisFrame, playing && motor.SprintingThisFrame, Time.deltaTime);
        }

        private void DrawSprintReminder(bool playing, bool walking, bool sprinting, float dt)
        {
            // Once visible, keep the reminder latched through stops until a real sprint.
            if (sprinting) walkSeconds = 0;
            else if (walkSeconds < SprintReminderDelay)
                walkSeconds = walking ? walkSeconds + dt : 0;
            bool show = playing && walkSeconds >= SprintReminderDelay;
            if (show && !sprintReminder)
            {
                sprintReminder = BuildSprintPrompt(gameplay.transform, "Sprint");
                sprintReminder.anchorMin = sprintReminder.anchorMax = new Vector2(.5f, 0);
                sprintReminder.anchoredPosition = new Vector2(0, 83);
            }
            if (sprintReminder && sprintReminder.gameObject.activeSelf != show)
                sprintReminder.gameObject.SetActive(show);
        }

        private void DrawPracticePrompts(float t,bool walking)
        {
            bool practice=t>=11 && t<21.5f;
            bool narrow=introRoot.rect.width<940;
            sprintPrompt.gameObject.SetActive(practice);
            primaryPrompt.anchoredPosition=!practice ? Vector2.zero :
                narrow ? new Vector2(0,109) : new Vector2(-233,0);
            sprintPrompt.anchoredPosition=narrow ? Vector2.zero : new Vector2(233,0);
            string key="",tip="";
            if(practice) (key,tip)=("WASD","Move");
            else if(t>=31.5f && t<34) (key,tip)=("Shift","Hold to sprint and dodge");
            else if(t>=35.5f && t<36) (key,tip)=(GameLanguage.T("Mouse"),"Click the left mouse button");
            else if(walking) (key,tip)=("Space","Jump onto the cannon box");
            hintBar.gameObject.SetActive(tip.Length>0);
            hintFace.uvRect=new Rect(t>=31.5f?.5f:0,0,.5f,1);
            hintFace.rectTransform.localRotation=Quaternion.Euler(0,0,5*Mathf.Sin(Time.unscaledTime*3));
            actionKey.text=key;
            hint.text=GameLanguage.T(tip);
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
            Caption(phone.transform,"Rancher",0,2,200,32,CallInk);
            Caption(phone.transform,"Incoming call...",0,-48,200,23,new Color32(26,94,83,255));
            Caption(phone.transform,"Tap to answer",0,-155,166,21,CallInk,singleLine:true);
            advanceArea=Panel(0,0,0,0,Color.clear,AdvanceCall);
            advanceArea.anchorMin=Vector2.zero;
            advanceArea.anchorMax=Vector2.one;
            dialogue=Panel(0,-202,700,132,Color.white);
            Caption(advanceArea,"Tap to continue",0,-291,260,20,Paper).gameObject.AddComponent<Outline>().effectColor=CallInk;
            CallPlate(dialogue,"Main_menu_button",31,14);
            nameRibbon=CallDecoration(dialogue,"Header_plate",0,62,238,59).rectTransform;
            speakerName=Caption(nameRibbon,"",0,3,172,24,CallInk);
            speech=Caption(dialogue,"",0,-9,638,29,CallInk);
            girl=CallPart<IntroArt>(introRoot,"Shepherdess",-480,-172,266,266);
            boss=CallPart<IntroArt>(introRoot,"Rancher",480,-172,266,266);
            countPlate=(RectTransform)score.transform.parent;
            scoreHome=countPlate.parent;
            pkHome=pkBar.parent;
            scoreIndex=countPlate.GetSiblingIndex();
            pkIndex=pkBar.GetSiblingIndex();
            goalDock=PracticeDock(countPlate);
            meterDock=PracticeDock(pkBar);
            switchRoot.gameObject.SetActive(false);

            BuildPracticePrompts();
            stationArrow=Badge(introRoot,"Arrow",0,0,36,54).rectTransform;
            var skip=Panel(-100,-50,147,52,Color.white,FinishIntro);
            CallPlate(skip,"Main_menu_button",31,14);
            skip.anchorMin=skip.anchorMax=Vector2.one;
            Caption(skip,"Skip",0,2,138,24,CallInk,singleLine:true).fontStyle=FontStyle.BoldAndItalic;
            TickIntro();
        }

        private void AnswerIntro()
        {
            if(answered) return;
            answered=true;
            phoneHit.gameObject.SetActive(false);
            receiver.Stop();
            receiver.PlayOneShot(connect);
            callTime=Call[0].time;
        }
        private void AdvanceCall()
        {
            if(!answered || hangingUp || !CanAdvanceCall) return;
            advanceArea.gameObject.SetActive(false);
            cueAge=0;
            if(line+1<Call.Length) callTime=Call[++line].time;
            else callTime=59.1f;
        }
        private void FinishIntro()
        {
            if (introRoot) BeginRound(0);
        }

        private void CloseIntroOverlay()
        {
            receiver.Stop();
            countPlate.SetParent(scoreHome,false);
            pkBar.SetParent(pkHome,false);
            countPlate.SetSiblingIndex(scoreIndex);
            pkBar.SetSiblingIndex(pkIndex);
            countPlate.gameObject.SetActive(true);
            pkBar.gameObject.SetActive(true);
            switchRoot.gameObject.SetActive(false);
            shownCount=null;
            introRoot.gameObject.SetActive(false);
            Destroy(introRoot.gameObject);
            introRoot=null;
            ReleaseCallSlices();
            Destroy(ringTone); Destroy(connect); Destroy(hangup); Destroy(reverse);
            arena.CloseIntro();
        }
        private float NextIntroTime(float dt)
        {
            // The rancher's warning runs on the same clock as the three-second switch.
            if(callTime>=59) return callTime+dt;
            if(callTime>=29.5f && callTime<31.5f) return Mathf.Min(31.5f,callTime+2*dt/SheepRound.WarningSeconds);
            if(Call[line].speaker!=0) return callTime;
            if(callTime<17) return arena.IntroMoved ? 17 : 11;
            if(callTime<21.5f) return arena.IntroCaught ? 21.5f : 17;
            if(callTime<34) return arena.IntroHitComplete ? 34 : Mathf.Min(33.9f,callTime+dt);
            if(callTime<36) return arena.IntroWaterDone ? 36 : 35.5f;
            if(!arena.IntroToyReady || arena.IntroShotDone) return 46.5f;
            return arena.IntroSeated ? 44 : 41.8f;
        }

        private CanvasGroup PracticeDock(RectTransform item)
        {
            var dock=Dock(introRoot,"Practice "+item.name,.5f,1);
            item.SetParent(dock,false);
            var group=dock.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts=false;
            return group;
        }

        // Animate temporary parents so skipping mid-zoom leaves the gameplay prefab untouched.
        private void FocusPracticeHud(CanvasGroup group, RectTransform item, bool meter)
        {
            var dock=(RectTransform)group.transform;
            float age=cueAge;
            float enter=Mathf.SmoothStep(0,1,(age-.22f)/.44f);
            float back=Mathf.SmoothStep(0,1,(age-(meter?1.12f:1.35f))/.5f);
            float focus=(meter?enter:1)*(1-back);
            float flash=Mathf.Clamp01((age-(meter?1.62f:.35f))/.96f);
            float pulse=Mathf.Sin(flash*Mathf.PI*3);
            float zoom=meter ? Mathf.Lerp(1,1.3f,focus) :
                Mathf.Lerp(Mathf.SmoothStep(.45f,2.05f,age/.36f),1,back);
            float fit=introRoot.rect.width*.95f/(item.rect.width*item.localScale.x);
            dock.localScale=Vector3.one*Mathf.Min(1280f/1678*zoom*(1+.045f*pulse*pulse),fit);
            dock.anchoredPosition=Vector2.zero;
            Vector2 center=introRoot.InverseTransformPoint(item.TransformPoint(item.rect.center));
            dock.anchoredPosition=(introRoot.rect.center-center)*focus;
            group.alpha=Mathf.SmoothStep(0,1,age/.2f)*(1-.45f*pulse*pulse);
        }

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
            else callTime=NextIntroTime(dt);
            float t=callTime;
            if(t>=59.5f) { FinishIntro(); return; }
            if(t>=59 && !hangingUp) { hangingUp=true; receiver.PlayOneShot(hangup); }
            if(t>=29.5f && !reversing) { reversing=true; receiver.PlayOneShot(reverse); }
            arena.ShowIntroScene(t);
            while(line+1<Call.Length && t>=Call[line+1].time) { line++; cueAge=0; }
            cueAge+=dt;
            var cue=Call[line];
            bool talking=answered && cue.speaker!=0 && !hangingUp;
            advanceArea.gameObject.SetActive(talking && CanAdvanceCall);
            dialogue.gameObject.SetActive(talking);
            girl.gameObject.SetActive(talking && cue.speaker==1);
            boss.gameObject.SetActive(talking && cue.speaker==2);
            bool left=cue.speaker==1;
            nameRibbon.anchoredPosition=new Vector2(left?-184:184,62);
            speakerName.text=GameLanguage.T(left?"Shepherdess":"Rancher");
            speech.text=GameLanguage.T(cue.text);
            girl.Speak(left,t>=20 && t<46.5f,0);
            boss.Speak(!left,t<4.5f || t>=27.5f && t<36,1);
            night.color=new Color(.08f,.025f,.19f,!answered?.39f:0);
            var demo=arena.IntroRound;
            bool switchVisible=t>=29.5f && t<34;
            bool weaponMeter=t>=35 && t<38 || t>=41.8f && t<48.5f;
            pkBar.gameObject.SetActive(ShowingMeter || switchVisible || weaponMeter);
            DrawPracticeFlight();
            if(ShowingMeter)
            {
                FocusPracticeHud(meterDock,pkBar,true);
                if(cueAge>=WaveAt && demo.RunTotal==0)
                    demo.ApplyPressure(SheepRound.PointerLimit*3/4,0);
                // The existing wave reaches the divider after .32 s.
                float travel=Mathf.SmoothStep(0,1,(cueAge-WaveAt-.32f)/.42f);
                DrawPkBar(demo,travel);
            }
            else if(switchVisible) { DrawPkBar(demo); DrawSwitchHud(demo); }
            else if(weaponMeter) DrawPkBar(demo);
            bool cannonPractice=t>=41.8f && t<51;
            countPlate.gameObject.SetActive(t>=17 && t<23.5f || t>=27.5f && t<36 || cannonPractice);
            if(ShowingGoal) FocusPracticeHud(goalDock,countPlate,false);
            DrawFlockCount(demo);
            bool walking=t>=41.8f && t<46.5f && arena.IntroToyReady && !arena.IntroSeated && !arena.IntroAtToy;
            DrawPracticePrompts(t,walking);
            stationArrow.gameObject.SetActive(walking);
            if(walking)
            {
                var p=arena.IntroStationMarker;
                var extent=introRoot.rect.size*.5f;
                var delta=new Vector2((p.x*2-1)*extent.x,(p.y*2-1)*extent.y);
                if(p.z<0) delta=new Vector2(delta.x>0 ? -extent.x : extent.x,0);
                var pos=new Vector2(Mathf.Clamp(delta.x,65-extent.x,extent.x-65),
                    Mathf.Clamp(delta.y,150-extent.y,extent.y-110));
                var dir=delta-pos;
                if(dir.sqrMagnitude<1)
                {
                    pos.y+=65+5*Mathf.Sin(Time.unscaledTime*5);
                    dir=Vector2.down;
                }
                stationArrow.anchoredPosition=pos;
                stationArrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            }
        }
    }
}
