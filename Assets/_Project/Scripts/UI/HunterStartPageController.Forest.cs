using UnityEngine;
using UnityEngine.UI;
using ToyDash;

namespace HunterOrPrey
{
    public sealed partial class HunterStartPageController
    {
        RectTransform forestActions;
        bool returnToSettings;
        static readonly string[] Outfits={"ForestOutfit0","ForestLocked","ForestLockedWolf","ForestNoelle"};
        int outfitIndex;
        Material lockMaterial;
        Text pageNumber;
        Text[] outfitTitles;
        RawImage costume;
        public static Color DressTint(int index) => index switch {
            1=>new Color(.94f,.12f,.32f), 2=>new Color(.08f,.72f,.68f), _=>Color.white
        };
        static readonly Color Ivory=new Color32(255,246,213,255);
        static readonly Color Pine=new Color32(6,33,30,246);
        static readonly Color Amber=new Color32(242,200,110,255);

        static Image Surface(Transform parent,string id,float x,float y,float w,float h,Color tint)
        {
            var image=new GameObject(id,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent,false);
            image.rectTransform.anchoredPosition=new Vector2(x,y);
            image.rectTransform.sizeDelta=new Vector2(w,h);
            image.color=tint;
            image.raycastTarget=false;
            return image;
        }
        // Draw the same icons across all fonts and languages, with a separate hit area.
        internal static void CornerIcon(Button button,bool back)
        {
            ((RectTransform)button.transform).sizeDelta=new Vector2(104,92);
            void Stroke(float x,float y,float length,float angle)
            {
                var bar=Surface(button.transform,"Gold stroke",x,y,length,5,Amber);
                bar.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
            }
            if(back)
            {
                Stroke(1,0,53,0);
                Stroke(-15,10,30,45);
                Stroke(-15,-10,30,-45);
            }
            else
            {
                Stroke(0,0,51,45);
                Stroke(0,0,51,-45);
            }
        }
        static Text Caption(Transform parent,string key,float x,float y,float w,int size)
        {
            var t=GameLanguage.Plate(parent,key,x,y,w,size*1.65f,size,Color.clear);
            t.color=Ivory;
            t.fontStyle=FontStyle.Normal;
            return t;
        }
        static Button Action(Transform parent,string key,float x,float y,float w,int size,UnityEngine.Events.UnityAction click)
        {
            var face=Surface(parent,key,x,y,w,size*1.7f,Color.white);
            face.raycastTarget=true;
            var b=face.gameObject.AddComponent<Button>();
            b.targetGraphic=face;
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=colors.disabledColor=Color.clear;
            colors.highlightedColor=colors.selectedColor=new Color32(230,196,109,45);
            colors.pressedColor=new Color32(230,196,109,90);
            b.colors=colors;
            b.onClick.AddListener(click);
            Caption(face.transform,key,0,0,w,size);
            return b;
        }
#if UNITY_EDITOR
        public void BuildForestCover()
        {
            var forestMenuOrigin=new Vector2(711,-128);
            const float forestMenuSpacing=85;
            var scene=new GameObject("Forest",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            scene.transform.SetParent(transform,false);
            scene.transform.SetAsFirstSibling();
            scene.texture=Resources.Load<Texture2D>("ForestTitle");
            scene.rectTransform.anchorMin=Vector2.zero;
            scene.rectTransform.anchorMax=Vector2.one;
            scene.rectTransform.offsetMax=scene.rectTransform.offsetMin=Vector2.zero;
            var forestActions=new GameObject("Forest actions",typeof(RectTransform)).GetComponent<RectTransform>();
            forestActions.SetParent(scene.transform,false);
            var menu=forestActions;
            var focus=new GameObject("Selection",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            focus.transform.SetParent(menu,false);
            focus.rectTransform.sizeDelta=new Vector2(466,96);
            focus.texture=Resources.Load<Texture2D>("ForestStroke");
            focus.raycastTarget=false;
            var audio=GetComponent<HunterMenuAudio>();
            void Option(int index,string key,UnityEngine.Events.UnityAction click)
            {
                float y=forestMenuOrigin.y-index*forestMenuSpacing;
                int size=index==0?53:49;
                var face=Surface(menu,key,forestMenuOrigin.x,y,394,size*1.7f,Color.white);
                face.raycastTarget=true;
                var button=face.gameObject.AddComponent<Button>();
                button.targetGraphic=face;
                face.color=Color.clear;
                button.transition=Selectable.Transition.None;
                UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,click);
                if(audio) UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,audio.PlayBubbleClick);
                var t=new GameObject("Localized",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(face.transform,false);
                t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.text=key;
                t.fontSize=size;
                t.color=Ivory;
                t.raycastTarget=false;
                t.alignment=TextAnchor.MiddleLeft;
                t.rectTransform.sizeDelta=new Vector2(313,78);
                t.rectTransform.anchoredPosition=new Vector2(-4,0);
                if(index==0) focus.rectTransform.anchoredPosition=new Vector2(forestMenuOrigin.x,y);
            }
            Option(0,"Start game",StartGame);
            Option(1,"Settings",OpenSettings);
            Option(2,"Quit",OpenQuitConfirmation);
            Surface(menu,"Rule",forestMenuOrigin.x,forestMenuOrigin.y-2*forestMenuSpacing-55,300,2,Amber);
        }
#endif
        void AddDiscordButton()
        {
            const float scale=.275f;
            var face=new GameObject("Discord",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            face.transform.SetParent(forestActions,false);
            face.texture=Resources.Load<Texture2D>("DiscordBanner");
            face.rectTransform.sizeDelta=new Vector2(1800,560)*scale;
            face.rectTransform.anchoredPosition=new Vector2(684,-443);
            face.raycastTarget=true;
            var button=face.gameObject.AddComponent<Button>();
            button.targetGraphic=face;
            var colors=button.colors;
            colors.highlightedColor=colors.selectedColor=new Color(1.14f,1.14f,1);
            colors.pressedColor=new Color32(191,198,255,255);
            button.colors=colors;
            button.onClick.AddListener(() =>
            {
                var audio=GetComponent<HunterMenuAudio>();
                if(audio) audio.PlayBubbleClick();
                Application.OpenURL("https://discord.gg/Q9TUFqYaF");
            });

            // Keep the English artwork intact. Sample the adjacent gradient behind translated captions.
            void Localize(string key,Rect area,int size,bool vertical)
            {
                var strip=new GameObject(key,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                strip.transform.SetParent(face.transform,false);
                strip.raycastTarget=false;
                strip.texture=face.texture;
                strip.uvRect=vertical
                    ? new Rect(559f/1800,1-area.yMax/560,0,area.height/560)
                    : new Rect(area.x/1800,1-217f/560,area.width/1800,0);
                strip.rectTransform.sizeDelta=area.size*scale;
                strip.rectTransform.anchoredPosition=new Vector2(area.center.x-900,280-area.center.y)*scale;
                // Rasterize small glyphs at higher resolution while keeping the banner layout fixed.
                const int detail=2;
                var label=new GameObject("Localized",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(strip.transform,false);
                label.rectTransform.sizeDelta=new Vector2(vertical ? area.width : 760,area.height)*scale*detail;
                label.rectTransform.localScale=Vector3.one/detail;
                label.raycastTarget=false;
                label.alignment=TextAnchor.MiddleCenter;
                label.fontStyle=FontStyle.Bold;
                label.fontSize=size*detail;
                label.color=vertical ? new Color32(124,255,241,255) : Color.white;
                GameLanguage.Bind(label,key,()=>strip.gameObject.SetActive(!GameLanguage.English));
            }
            Localize("JOIN LORKULUP TT GAME",new Rect(545,207,685,76),16,false);
            Localize("INVITE CODE",new Rect(550,320,150,84),13,true);
        }

        internal void StyleForest()
        {
            if(!pausedHud)
            {
                forestActions=(RectTransform)transform.Find("Forest/Forest actions");
                var cover=forestActions.parent.GetComponent<RawImage>();
                if(IsSetup)
                    cover.texture=Resources.Load<Texture2D>("ForestSettings");
                else
                {
                    // Keep the whole title visible, including on ultrawide screens.
                    var matte=Surface(transform,"Cover margins",0,0,0,0,new Color32(4,13,10,255)).rectTransform;
                    matte.SetAsFirstSibling();
                    matte.anchorMin=Vector2.zero;
                    matte.anchorMax=Vector2.one;
                    var fit=cover.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
                    fit.aspectRatio=(float)cover.texture.width/cover.texture.height;
                }
                var focus=(RectTransform)forestActions.Find("Selection");
                foreach(var b in forestActions.GetComponentsInChildren<Button>(true))
                {
                    GameLanguage.Bind(b.GetComponentInChildren<Text>(),b.name);
                    var trigger=b.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                    void SelectRow() => focus.anchoredPosition=((RectTransform)b.transform).anchoredPosition;
                    foreach(var id in new[]{UnityEngine.EventSystems.EventTriggerType.PointerEnter,UnityEngine.EventSystems.EventTriggerType.Select})
                    {
                        var e=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=id};
                        e.callback.AddListener(_=>SelectRow());
                        trigger.triggers.Add(e);
                    }
                    if(b.name=="Start game") SelectRow();
                }
                if(!IsSetup) AddDiscordButton();
            }
            foreach(var panel in new[]{settingsPanel,controlsPanel,quitConfirmation})
            foreach(var g in panel.GetComponentsInChildren<Graphic>(true))
            {
                if(g is Text t) { t.color=Ivory; t.fontStyle=FontStyle.Normal; continue; }
                if(g.name.Contains("Backdrop")) {g.color=new Color32(2,12,14,159);continue;}
                if(g.name=="Close_button" || g.name=="Graphics_left" || g.name=="Graphics_right")
                {
                    if(g is Image face) face.sprite=null;
                    if(g is RawImage rawFace) rawFace.texture=null;
                    g.color=new Color32(6,33,30,220);
                    if(g.name=="Close_button") continue;
                    var symbol=Caption(g.transform,"",0,0,g.rectTransform.rect.width,36);
                    symbol.text=g.name=="Graphics_left" ? "‹":"›";
                    symbol.color=Amber;
                    continue;
                }
                if(g.name.EndsWith("_Thumb")) g.rectTransform.sizeDelta=new Vector2(14,0);
                if(g is Image img) img.sprite=null;
                if(g is RawImage raw) raw.texture=null;
                g.color=g.name.Contains("body_Fill") ? Pine :
                    g.name.Contains("header") || g.GetComponent<Button>() ? new Color32(52,87,70,255) :
                    g.name.Contains("Thumb") || g.name=="Fill" || g.name=="Divider" ? Amber :
                    g.name.Contains("Track") ? new Color32(24,59,52,255) : Color.clear;
            }
            LayoutSettings();
            LayoutDialog(controlsPanel,true);
            LayoutDialog(quitConfirmation,false);
            RefreshLabels();
        }

        internal static void MetalRule(Transform parent,float x,float y,float length,bool vertical=false)
        {
            var line=Surface(parent,"Brass inlay",x,y,vertical?1.5f:length,vertical?length:1.5f,new Color32(231,204,137,177));
            foreach(int side in new[]{-1,1})
            {
                float end=side*length*.5f;
                Surface(line.transform,"Finial",vertical?0:end,vertical?end:0,7,7,Amber).transform.localRotation=Quaternion.Euler(0,0,45);
            }
        }

        internal static void Frame(Transform root,float width,float height,float y=0)
        {
            foreach(int side in new[]{-1,1})
            {
                MetalRule(root,0,y+side*height*.5f,width);
                MetalRule(root,0,y+side*(height*.5f-10),width-20);
                MetalRule(root,side*(width*.5f-10),y,height-20,true);
            }
        }

        internal static void Brush(Transform root,float x,float y,float width)
        {
            var brush=new GameObject("Gold brush",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            brush.transform.SetParent(root,false);
            brush.texture=Resources.Load<Texture2D>("ForestStroke");
            brush.raycastTarget=false;
            brush.rectTransform.anchoredPosition=new Vector2(x,y);
            brush.rectTransform.sizeDelta=new Vector2(width,width*.206f);
        }

        void LayoutDialog(GameObject panel,bool help)
        {
            var root=(RectTransform)panel.transform.Find("Artwork Layout - editable native coordinates");
            root.localScale=Vector3.one;
            root.anchoredPosition=Vector2.zero;
            foreach(Transform t in root) t.gameObject.SetActive(false);
            float width=help?1060:860;
            Surface(root,"Jade",0,0,width,474,Pine).transform.SetAsFirstSibling();
            Frame(root,width,474);
            MetalRule(root,0,100,width-120);
            RectTransform Move(string id,float x,float y,float w,float h)
            {
                var rect=(RectTransform)root.Find(id);
                rect.gameObject.SetActive(true);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
                rect.anchoredPosition=new Vector2(x,y);
                rect.sizeDelta=new Vector2(w,h);
                rect.localScale=Vector3.one;
                return rect;
            }
            Text Label(string id,float x,float y,float w,float h,int size)
            {
                var t=Move(id,x,y,w,h).GetComponent<Text>();
                t.raycastTarget=false;
                t.alignment=TextAnchor.MiddleCenter;
                t.fontSize=t.resizeTextMaxSize=size;
                GameLanguage.Fit(t);
                return t;
            }
            Label("Quit_title",0,158,450,76,44).color=Amber;
            Label("Quit_message",0,help?-54:15,width-146,help?258:127,34);
            foreach(var side in new[]{-1,1})
            {
                string prefix=side<0?"CANCEL":"QUIT";
                float x=help?side*448:side*184;
                float y=help?158:-122;
                float w=help?104:302;
                var button=Move(prefix+"_Button",x,y,w,77).GetComponent<Button>();
                button.targetGraphic.color=Color.white;
                var colors=ColorBlock.defaultColorBlock;
                colors.normalColor=Color.clear;
                colors.selectedColor=colors.highlightedColor=new Color32(224,196,135,49);
                colors.pressedColor=new Color32(224,196,135,86);
                button.colors=colors;
                if(help)
                {
                    CornerIcon(button,side<0);
                }
                else Label(prefix+"_Text",x,y,w-8,68,33);
                if(!help) MetalRule(root,x,y-45,w-14);
            }
        }

        static void Track(Slider slider)
        {
            var rail=slider.transform;
            var hit=rail.GetComponent<Graphic>();
            if(!hit) hit=rail.gameObject.AddComponent<Image>();
            hit.color=Color.clear;
            hit.raycastTarget=true;
            var width=((RectTransform)rail).sizeDelta.x;
            Surface(rail,"Rail",0,0,width,3,new Color32(188,209,186,100)).transform.SetAsFirstSibling();
            RectTransform Area(string id)
            {
                return Surface(rail,id,0,0,width,4,Color.clear).rectTransform;
            }
            if(slider.fillRect) slider.fillRect.parent.gameObject.SetActive(false);
            if(slider.handleRect) slider.handleRect.parent.gameObject.SetActive(false);
            var fill=Surface(Area("Level"),"Gold",0,0,0,0,Amber);
            var handle=Surface(Area("Thumb"),"Diamond",0,0,16,12,Ivory);
            handle.transform.localRotation=Quaternion.Euler(0,0,45);
            slider.fillRect=fill.rectTransform;
            slider.handleRect=handle.rectTransform;
            slider.targetGraphic=handle;
        }

        void DifficultyRow(Transform root,float x,float y,bool pause,System.Action<GameDifficulty> onChange)
        {
            Caption(root,"Difficulty",x-215,y+(pause?13:0),210,30).alignment=TextAnchor.MiddleLeft;
            if(pause)
            {
                var hint=Caption(root,"Current round",x-215,y-17,210,20);
                hint.alignment=TextAnchor.MiddleLeft;
                hint.color=Amber;
            }
            var labels=new Text[3];
            var marks=new Image[3];
            var current=pause && pausedHud.PausedRound!=null ? pausedHud.PausedRound.Difficulty : HunterSettings.Difficulty;
            void Highlight(GameDifficulty selected)
            {
                for(int i=0;i<labels.Length;i++)
                {
                    bool active=i==(int)selected;
                    marks[i].enabled=active;
                    labels[i].color=active?Amber:Ivory;
                }
            }
            for(int i=0;i<3;i++)
            {
                var choice=(GameDifficulty)i;
                var labelKey=choice.ToString();
                var button=Action(root,labelKey,x-35+i*142,y,140,27,()=>{
                    if(choice==current) return;
                    current=choice;
                    if(pause) pausedHud.PausedRound?.ChangeDifficulty(choice);
                    if(Application.isPlaying) HunterSettings.SelectDifficulty(choice,pause);
                    onChange(choice);
                    Highlight(choice);
                });
                button.name=choice.ToString();
                labels[i]=button.GetComponentInChildren<Text>();
                marks[i]=Surface(button.transform,"Difficulty mark",0,-24,104,3,Amber);
            }
            Highlight(current);
        }

        void LayoutSettings()
        {
            var root=(RectTransform)SettingsLayout;
            root.localScale=Vector3.one;
            root.anchoredPosition=Vector2.zero;
            bool pause=pausedHud;
            float w=pause?900:1510;
            float x=pause?0:303;
            float top=pause?32:-20;
            float spacing=pause?70:56;
            var shade=settingsPanel.transform.Find("Backdrop - blocks clicks").GetComponent<Graphic>();
            shade.color=new Color32(2,15,16,pause?(byte)158:(byte)117);
            if(!pause)
            {
                var scenery=new GameObject("Woodland",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                scenery.transform.SetParent(settingsPanel.transform,false);
                scenery.transform.SetAsFirstSibling();
                scenery.rectTransform.anchorMin=Vector2.zero;
                scenery.rectTransform.anchorMax=Vector2.one;
                scenery.rectTransform.sizeDelta=Vector2.zero;
                scenery.texture=Resources.Load<Texture2D>("ForestSettings");
                scenery.uvRect=new Rect(.35f,.22f,.44f,.44f);
                scenery.raycastTarget=false;
            }
            foreach(Transform item in root) item.gameObject.SetActive(false);
            var panel=Surface(root,"Jade glass",0,0,w,872,new Color32(4,26,25,224));
            panel.transform.SetAsFirstSibling();
            Frame(root,w,872);
            if(!pause)
            {
                MetalRule(root,-319,361,245);
                MetalRule(root,319,361,245);
            }

            RectTransform Move(string id,float cx,float cy,float width,float height)
            {
                var rect=(RectTransform)root.Find(id);
                rect.gameObject.SetActive(true);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
                rect.localScale=Vector3.one;
                rect.sizeDelta=new Vector2(width,height);
                rect.anchoredPosition=new Vector2(cx,cy);
                return rect;
            }
            Text Label(string id,float cx,float cy,float width,int size=32,TextAnchor align=TextAnchor.MiddleCenter)
            {
                var t=Move(id,cx,cy,width,68).GetComponent<Text>();
                t.fontSize=t.resizeTextMaxSize=size;
                t.alignment=align;
                t.raycastTarget=false;
                GameLanguage.Fit(t);
                return t;
            }
            void Click(string id,float cx,float cy,float width)
            {
                var b=Move(id,cx,cy,width,66).GetComponent<Button>();
                b.targetGraphic.color=Color.white;
                var colors=ColorBlock.defaultColorBlock;
                colors.normalColor=Color.clear;
                colors.highlightedColor=colors.selectedColor=new Color32(230,196,109,45);
                colors.pressedColor=new Color32(230,196,109,90);
                b.colors=colors;
            }
            float nightY=top+2*spacing;
            var row=Surface(root,"TimedNight",x,nightY,640,spacing-4,Color.clear);
            row.raycastTarget=true;
            var toggle=row.gameObject.AddComponent<Toggle>();
            toggle.transition=Selectable.Transition.None;
            toggle.toggleTransition=Toggle.ToggleTransition.None;
            Caption(row.transform,"Automatic night",-70,0,500,31).alignment=TextAnchor.MiddleLeft;
            var box=Surface(row.transform,"Checkbox",294,0,34,34,Amber);
            Surface(box.transform,"Inside",0,0,28,28,new Color32(7,32,30,255));
            var tick=Surface(box.transform,"Check",0,0,28,28,Color.clear);
            Surface(tick.transform,"Short",-6,-2,11,4,Amber).rectTransform.localRotation=Quaternion.Euler(0,0,-45);
            Surface(tick.transform,"Long",4,1,20,4,Amber).rectTransform.localRotation=Quaternion.Euler(0,0,48);
            var round=pause ? pausedHud.PausedRound : null;
            var nightRule=Surface(root,"Hairline",x,nightY-spacing/2,640,1,new Color32(187,187,141,74));
            void ShowNight(GameDifficulty mode,bool enabled)
            {
                row.gameObject.SetActive(GameBalance.For(mode).CanToggleNight);
                nightRule.gameObject.SetActive(GameBalance.For(mode).CanToggleNight);
                toggle.SetIsOnWithoutNotify(enabled);
                tick.gameObject.SetActive(enabled);
            }
            System.Action<int> refreshGoal=null;
            ShowNight(round?.Difficulty ?? HunterSettings.Difficulty,round?.TimedNight ?? HunterSettings.TimedNight);
            DifficultyRow(root,x,top+3*spacing,pause,choice=>{
                bool enabled=HunterSettings.NightFor(choice);
                ShowNight(choice,enabled);
                round?.SetTimedNight(enabled);
                refreshGoal?.Invoke(HunterSettings.GoalFor(choice));
            });
            toggle.onValueChanged.AddListener(enabled=>{
                tick.gameObject.SetActive(enabled);
                round?.SetTimedNight(enabled);
                if(Application.isPlaying) HunterSettings.SetTimedNight(enabled);
            });
            float boxY=top+spacing;
            Caption(root,"Likes per box",x-188,boxY,264,32).alignment=TextAnchor.MiddleLeft;
            var boxValue=Caption(root,"",x+270,boxY,108,29);
            boxValue.alignment=TextAnchor.MiddleRight;
            boxValue.color=Amber;
            var boxes=Surface(root,"LikesPerBox",x+80,boxY,166,54,Color.clear).gameObject.AddComponent<Slider>();
            boxes.wholeNumbers=true;
            boxes.minValue=HunterSettings.MinLikes/HunterSettings.LikesStep;
            boxes.maxValue=HunterSettings.MaxLikes/HunterSettings.LikesStep;
            boxes.value=HunterSettings.LikesPerBox/HunterSettings.LikesStep;
            Track(boxes);
            boxValue.text=HunterSettings.LikesPerBox.ToString();
            boxes.onValueChanged.AddListener(v=>{
                HunterSettings.SetLikesPerBox((int)v*HunterSettings.LikesStep);
                boxValue.text=HunterSettings.LikesPerBox.ToString();
            });
            foreach(int step in new[]{-1,1})
                Action(root,"",x+80+step*112,boxY,48,36,()=>boxes.value+=step)
                    .GetComponentInChildren<Text>().text=step<0?"‹":"›";
            Surface(root,"Hairline",x,boxY-spacing/2,640,1,new Color32(187,187,141,74));
            Label("Settings_title",0,361,320,49).color=Ivory;
            for(int i=0;i<5;i++)
            {
                float y=top-i*spacing;
                string id=new[]{"music_note_Label","speaker_Label","Language_label","Graphics_label","Controls_label"}[i];
                Label(id,x-200,y,240,32,TextAnchor.MiddleLeft);
                if(i<4) Surface(root,"Hairline",x,y-spacing/2,640,1,new Color32(187,187,141,74));
                if(i>=2) continue;
                var sound=i==0?musicSlider:effectsSlider;
                Move(sound.name,x+78,y,248,56);
                sound.SetValueWithoutNotify(i==0?HunterSettings.Music:HunterSettings.Effects);
                Track(sound);
                Label(i==0?"music_note_Percent":"speaker_Percent",x+269,y,108,29,TextAnchor.MiddleRight).color=Amber;
            }
            Click("Graphics_left",x-15,top-3*spacing,60);
            Click("Graphics_right",x+315,top-3*spacing,60);
            Label("Graphics_value",x+150,top-3*spacing,254);
            Click("Controls_button",x+150,top-4*spacing,294);
            Label("Controls_button_text",x+150,top-4*spacing,280).color=Amber;
            MetalRule(root,0,-282,w-126);
            Click("Close_button",w*.5f-82,360,104);
            CornerIcon(root.Find("Close_button").GetComponent<Button>(),false);
            if(pause)
            {
                Click("BACK TO GAME_Button",82-w*.5f,360,104);
                CornerIcon(root.Find("BACK TO GAME_Button").GetComponent<Button>(),true);
                foreach(var pair in new[]{("MAIN MENU",-186),("QUIT GAME",186)})
                {
                    Click(pair.Item1+"_Button",pair.Item2,-351,305);
                    Label(pair.Item1+"_Text",pair.Item2,-351,295,31);
                }
                MetalRule(root,0,-351,42,true);
                return;
            }
            Brush(root,-13,-351,420);
            Action(root,"Start game",0,-351,380,40,StartGame);
            var back=Action(root,"",82-w*.5f,360,104,32,ClosePanels);
            back.name="Back";
            CornerIcon(back,true);
            MetalRule(root,-123,15,494,true);
            var card=Surface(root,"Flock options",-433,0,530,520,Color.clear).transform;
            outfitTitles=new[]{
                Caption(card,"Shepherdess",0,250,510,36),
                Caption(card,"Scarlet Dress, Silver Tail",0,250,510,36),
                Caption(card,"Wolf King of the Night",0,250,510,36),
                Caption(card,"Christmas Noelle",0,250,510,36)
            };
            foreach(var title in outfitTitles) title.color=Amber;
            costume=new GameObject("Shepherdess",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            costume.transform.SetParent(card,false);
            costume.raycastTarget=false;
            pageNumber=Caption(card,"",0,-230,200,26);
            outfitIndex=Application.isPlaying ? (IsSetup ? ToyDash.SheepHud.SetupOutfit : HunterSettings.SelectedOutfit) : 0;
            RefreshOutfit();

            Caption(root,"Sheep goal",x-200,262,240,33).alignment=TextAnchor.MiddleLeft;
            var number=Caption(root,"",x+150,268,210,50);
            number.color=Amber;
            var track=Surface(root,"Goal",x+150,211,333,44,Color.clear);
            var slider=track.gameObject.AddComponent<Slider>();
            slider.wholeNumbers=true;
            slider.minValue=SheepRound.MinGoal;
            slider.maxValue=SheepRound.MaxGoal;
            refreshGoal=value=>{
                SheepRound.SetGoal(value);
                slider.SetValueWithoutNotify(value);
                number.text=value.ToString();
            };
            refreshGoal(HunterSettings.GoalFor(HunterSettings.Difficulty));
            Track(slider);
            slider.onValueChanged.AddListener(v=>{
                number.text=((int)v).ToString();
                HunterSettings.Goal((int)v);
            });
            var range=Caption(root,"",x-200,213,240,22);
            range.text=$"{slider.minValue:0} – {slider.maxValue:0}";
            range.alignment=TextAnchor.MiddleLeft;
            range.color=new Color32(193,204,182,255);
            foreach(int step in new[]{-1,1})
            {
                string symbol=step<0?"‹":"›";
                Action(root,"",x+150+step*165,268,72,38,()=>slider.value+=step)
                    .GetComponentInChildren<Text>().text=symbol;
                var b=Action(card,"",step*211,0,70,45,()=>{
                    outfitIndex=(outfitIndex+step+Outfits.Length)%Outfits.Length;
                    RefreshOutfit();
                });
                b.name=step<0?"Previous outfit":"Next outfit";
                var arrow=b.GetComponentInChildren<Text>();
                arrow.text=symbol;
                arrow.color=Amber;
            }
        }

        void RefreshOutfit()
        {
            bool portrait=outfitIndex!=0;
            if(portrait)
            {
                if(!lockMaterial) lockMaterial=new Material(Resources.Load<Shader>("ForestLock"));
                lockMaterial.SetFloat("_Required",HunterSettings.WinsRequired(outfitIndex));
                lockMaterial.SetFloat("_Earned",Application.isPlaying ? HunterSettings.OutfitWins : 0);
            }
            costume.texture=Resources.Load<Texture2D>(Outfits[outfitIndex]);
            costume.material=portrait?lockMaterial:null;
            for(int i=0;i<outfitTitles.Length;i++)
                outfitTitles[i].gameObject.SetActive(i==outfitIndex);
            float maxHeight=portrait?390f:402f;
            var size=new Vector2(costume.texture.width,costume.texture.height);
            costume.rectTransform.sizeDelta=size*Mathf.Min(402f/size.x,maxHeight/size.y);
            pageNumber.text=$"{outfitIndex+1} / {Outfits.Length}";
        }

        void OnDestroy()
        {
            if(!lockMaterial) return;
            if(Application.isPlaying) Destroy(lockMaterial);
            else DestroyImmediate(lockMaterial);
        }
    }
}
