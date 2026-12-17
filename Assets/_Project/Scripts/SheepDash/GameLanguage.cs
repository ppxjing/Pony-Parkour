using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace ToyDash
{
    // Only authored captions enter this table. Never look up viewer names or wire commands.
    internal static class GameLanguage
    {
        const string Preference = "ToyDash.Language";
        static readonly Dictionary<string,string> words = new(StringComparer.OrdinalIgnoreCase);
        static string[] codes, names;
        static Font font;
        static readonly List<(Text label, Action update)> refresh = new();
        static Sprite rounded;

        static Sprite ButtonShape()
        {
            if(rounded) return rounded;
            const int size=40;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float edge=20-Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(20,20));
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(edge)));
            }
            texture.Apply(false,true);
            rounded=Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*19);
            return rounded;
        }
        static int selected;
        internal static bool English => selected == 0;
        internal static bool Burmese => codes != null && codes[selected] == "my";
        internal static bool RightToLeft => codes != null && codes[selected] is "ar" or "he";
        internal static Font Font => font;

        internal static int Match(string value, string[] languages)
        {
            var tag = (value ?? "").Trim().Replace('_','-').ToLowerInvariant();
            string code = tag.Split('-')[0];
            if (code == "zh") code = tag.Contains("hant") || tag.Contains("-tw") || tag.Contains("-hk") || tag.Contains("-mo") ? "zh-TW" : "zh-CN";
            if (code == "iw") code = "he";
            if (code == "in") code = "id";
            return Array.IndexOf(languages,code);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            Initialize(null);
            SceneManager.sceneLoaded -= Apply;
            SceneManager.sceneLoaded += Apply;
        }

        static void Initialize(string preview)
        {
            refresh.RemoveAll(binding => !binding.label);
            var rows = Resources.Load<TextAsset>("GameLanguages").text.Replace("\r","").TrimEnd().Split('\n');
            codes = rows[0].Split('\t');
            names = rows[1].Split('\t');
            selected = Match(preview ?? PlayerPrefs.GetString(Preference),codes);
            var args = Environment.GetCommandLineArgs();
            for(int i=0;selected<0 && i<args.Length;i++)
            {
                if(args[i]=="--language" && i+1<args.Length) selected=Match(args[i+1],codes);
                if(args[i].StartsWith("--language=",StringComparison.Ordinal)) selected=Match(args[i].Substring(11),codes);
            }
            if(selected<0) selected=Math.Max(0,Match(CultureInfo.CurrentUICulture.Name,codes));
            words.Clear();
            for(int i=2;i<rows.Length;i++)
            {
                var cells=rows[i].Split('\t');
                string key=cells[0], value=cells[selected];
                // Only static round goals can be formatted at load time. Rewards depend on the current flock.
                if(key=="{0} of our {1} sheep got loose!")
                    value=string.Format(value,SheepRound.TargetScore,SheepRound.MaxSheep);
                else if(key=="Bring all {0} sheep home!" || key=="Countdown stops below {0} sheep" ||
                        key=="Find all {0} sheep and you can clock out.")
                    value=string.Format(value,SheepRound.MaxSheep);
                bool cannon=key=="{0} cannon shots! A shot that hits adds {1} Purify points. Each black sheep hit adds {2} sheep to your flock.";
                if(cannon || key=="Left-click to fire your water gun! Each black sheep you hit adds {0} Purify point.")
                {
                    value=cannon ? string.Format(value,SheepRound.CannonCapacity,SheepRound.CannonShotPoints,SheepRound.CannonSheepPerHit)
                        : string.Format(value,SheepRound.WaterGunPoints);
                    // Legacy Text wraps the pre-shaped RTL string left to right.
                    // Keep the instruction above the reward instead of reversing the two sentences.
                    if (codes[selected] is "ar" or "he")
                    {
                        var sentences=value.Split(new[]{" !"},StringSplitOptions.None);
                        Array.Reverse(sentences);
                        value="!"+string.Join("\n!",sentences);
                        value=value.Replace("\n!.","\n.");
                    }
                    else if (cannon && (codes[selected] is "zh-CN" or "zh-TW"))
                        value=value.Replace("。","。\n");
                    else if (!cannon && (codes[selected] is "zh-CN" or "zh-TW" or "ja" or "en"))
                    {
                        int end=value.IndexOfAny(new[]{'!', '\uFF01'});
                        if (end>=0) value=value.Insert(end+1,"\n").Replace("\n ","\n");
                    }
                }
                words.Add(key,value);
            }
            string primary = codes[selected] switch {
                "ja"=>"Yu Gothic", "ko"=>"Malgun Gothic", "zh-TW"=>"Microsoft JhengHei",
                "zh-CN"=>"Microsoft YaHei", "th"=>"Leelawadee UI", "my"=>"Myanmar Text", _=>"Segoe UI"
            };

            font=UnityEngine.Font.CreateDynamicFontFromOSFont(new[]{primary,"Arial","Microsoft YaHei","Microsoft JhengHei","Yu Gothic","Malgun Gothic","Leelawadee UI","Myanmar Text","Noto Sans","Tahoma","PingFang SC"},42);
        }

        internal static string T(string key)
        {
            if(string.IsNullOrEmpty(key)) return key;
            return words.TryGetValue(key,out var value) ? value : key;
        }

        static void Apply(Scene scene,LoadSceneMode mode)
        {
            // Awake may already have registered captions in the new scene.
            refresh.RemoveAll(binding => !binding.label);
            foreach(var root in scene.GetRootGameObjects()) ApplyRoot(root,scene.name);
        }

        internal static void ApplySettings(GameObject root) => ApplyRoot(root,"HunterStartPage");

        static void ApplyRoot(GameObject root,string sceneName)
        {
            foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                if(sceneName=="HunterStartPage" && canvas.isRootCanvas && canvas.GetComponentInChildren<HunterOrPrey.HunterStartPageController>(true)) Menu(canvas);
            }
            if(sceneName=="ToyDash_Playtest")
            {
                foreach(var view in root.GetComponentsInChildren<HunterHudView>(true))
                {
                    var art=view.likes.transform.parent.Find("Layer 27");
                    if(!art) continue;
                    art.GetComponent<Graphic>().enabled=false;
                    Plate(art,"Likes",0,0,116,25,20,Color.clear);
                }
            }
            if(sceneName=="HunterStartPage")
            {
                foreach(var image in root.GetComponentsInChildren<Image>(true))
                {
                    if(image.name=="Quit_body_Fill_62pct" && image.transform.parent.GetComponentsInChildren<Text>(true).Length>0)
                        image.color = new Color(image.color.r,image.color.g,image.color.b,1);
                }
            }
            if(sceneName is not ("HunterStartPage" or "ToyDash_Playtest" or "MainMenuScene" or "StartScene")) return;
            foreach(var t in root.GetComponentsInChildren<Text>(true))
            {
                var key=t.text;
                if(t.name=="Localized" || key=="CATCH" || key=="RUN") continue;
                if(!words.ContainsKey(key) && !key.StartsWith("WASD:") && !key.StartsWith("Comment <color=")
                    && !key.StartsWith("or <color=") && key!="QUIT GAME?" && key!="Set Up Next Round") continue;
                void Translate()
                {
                    if(!t) return;
                    if(key.StartsWith("WASD:")) t.text=$"WASD · {T("Move")}    |    {T("Mouse")} · {T("Look around")}\nShift · {T("Sprint")}    |    Space · {T("Jump")}\n{T("Bring all {0} sheep home!")}";
                    else if(key.StartsWith("Comment <color=")) t.text=T("Comment")+" <color=#008FAB>CATCH</color> · "+T("Purify");
                    else if(key.StartsWith("or <color=")) t.text="<color=#ED174B>RUN</color> · "+T("Darken");
                    else if(key=="QUIT GAME?") t.text=T("Quit game")+"?";
                    else if(key=="Set Up Next Round") t.text=T("Next round");
                    else t.text=T(key);
                    Fit(t);
                }
                Translate();
                refresh.Add((t,Translate));
                if(key.StartsWith("WASD:"))
                {
                    t.rectTransform.sizeDelta=new Vector2(450,74);
                    t.rectTransform.anchoredPosition+=new Vector2(-10,-4);
                    t.resizeTextMaxSize=18;
                    t.lineSpacing=.90f;
                }
                if(codes[selected]=="my" && key.Contains("<color=")) t.resizeTextMaxSize=34;
                if(key=="Sound Effects") t.rectTransform.sizeDelta-=new Vector2(12,0);
                if(key=="CAUGHT")
                {
                    t.resizeTextMaxSize=Mathf.Min(38,t.resizeTextMaxSize);
                    t.rectTransform.sizeDelta=new Vector2(t.rectTransform.sizeDelta.x,53);
                }
            }
        }

        internal static void Fit(Text t)
        {
            t.font=font;
            t.alignByGeometry=true;
            if(codes[selected] is "my" or "ar" or "he" or "th") t.fontStyle=FontStyle.Bold;
            if(!t.resizeTextForBestFit) t.resizeTextMaxSize=t.fontSize;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Math.Min(t.resizeTextMaxSize,10);
        }
        internal static void Bind(Text label,string key)
        {
            void Translate()
            {
                label.text=T(key);
                Fit(label);
            }
            Translate();
            refresh.Add((label,Translate));
        }

        internal static Text Plate(Transform parent,string key,float x,float y,float w,float h,int size,Color color)
        {
            var bg=new GameObject("Caption "+key,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(parent,false);
            bg.rectTransform.sizeDelta=new Vector2(w,h);
            bg.rectTransform.anchoredPosition=new Vector2(x,y);
            bg.color=color;
            if(key=="Start game" || key.Length==0)
            {
                bg.sprite=ButtonShape();
                bg.type=Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier=key.Length==0 ? 1.2f : 1.65f;
            }
            bg.raycastTarget=false;
            var text=new GameObject("Localized",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(bg.transform,false);
            text.rectTransform.sizeDelta=new Vector2(w-8,h);
            text.alignment=TextAnchor.MiddleCenter;
            text.color=new Color32(3,36,40,255);
            text.fontStyle=FontStyle.Bold;
            text.fontSize=size;
            text.raycastTarget=false;
            void Translate()
            {
                text.text=T(key);
                text.resizeTextMaxSize=text.fontSize=size;
                Fit(text);
                if(codes[selected] is "ar" or "he" or "my")
                {
                    while(text.fontSize>10 && text.preferredWidth>w-10) text.fontSize--;
                    text.resizeTextMaxSize=text.fontSize;
                }
            }
            Translate();
            if(key.Length>0) refresh.Add((text,Translate));
            return text;
        }

        static void SwitchLanguage(string code)
        {
            var old=font;
            Initialize(code);
            foreach(var t in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(t.font==old) Fit(t);
            foreach(var binding in refresh) binding.update();
            if(old && Application.isPlaying) UnityEngine.Object.Destroy(old);
        }

        // A line icon avoids relying on emoji support in the active language font.
        static Sprite globe;
        static Sprite GlobeIcon()
        {
            if(globe) return globe;
            const int size=96;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float dx=x+.5f-size/2, dy=y+.5f-size/2;
                float radius=Mathf.Sqrt(dx*dx+dy*dy);
                float meridian=Mathf.Abs(Mathf.Sqrt(4*dx*dx+dy*dy)-43);
                float grid=Mathf.Max(3.5f-Mathf.Abs(dy),6-meridian);
                float edge=Mathf.Max(4-Mathf.Abs(radius-43),Mathf.Min(43-radius,grid));
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(edge+.5f)));
            }
            texture.Apply(false,true);
            globe=Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f);
            return globe;
        }

        static void Menu(Canvas canvas)
        {
            var cream=new Color32(253,233,198,255);
            foreach(var b in canvas.GetComponentsInChildren<Button>(true))
            {
                switch(b.name)
                {
                    case "Start_button":
                        Plate(b.transform,"Start game",-28,-36,366,106,68,new Color32(255,212,83,255)).transform.parent.localRotation=Quaternion.Euler(0,0,5);
                        break;
                    case "Settings_button": Plate(b.transform,"Settings",0,7,400,72,52,cream); break;
                    case "Quit_button": Plate(b.transform,"Quit",0,7,302,72,52,new Color32(145,222,219,255)); break;
                }
            }
            var controller=canvas.GetComponentInChildren<HunterOrPrey.HunterStartPageController>(true);
            var layout=controller.SettingsLayout;
            var panel=new GameObject("Languages",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            panel.transform.SetParent(canvas.transform,false);
            panel.rectTransform.anchorMin=Vector2.zero;
            panel.rectTransform.anchorMax=Vector2.one;
            panel.rectTransform.offsetMin=panel.rectTransform.offsetMax=Vector2.zero;
            panel.color=new Color32(8,27,38,238);
            panel.gameObject.SetActive(false);
            const int toggle=-2;
            void Option(Transform parent,string title,float x,float y,int index)
            {
                var label=Plate(parent,"",x,y,index==toggle?192:268,index==toggle?44:64,index==toggle?24:32,index==selected?new Color32(255,211,77,255):cream);
                label.text=title;
                var face=label.transform.parent.GetComponent<Image>();
                refresh.Add((label,()=>{
                    Fit(label);
                    face.color=index==selected?new Color32(255,211,77,255):cream;
                    if(index==toggle) label.text=names[selected]+"   ▾";
                }));
                face.raycastTarget=true;
                var button=face.gameObject.AddComponent<Button>();
                button.targetGraphic=face;
                button.onClick.AddListener(()=>{
                    if(index<0){panel.gameObject.SetActive(!panel.gameObject.activeSelf);return;}
                    panel.gameObject.SetActive(false);
                    if(index==selected) return;
                    if(Application.isPlaying)
                    {
                        PlayerPrefs.SetString(Preference,codes[index]);
                        PlayerPrefs.Save();
                    }
                    SwitchLanguage(codes[index]);
                    controller.RefreshLabels();
                });
            }
            controller.LanguagePanel=panel.gameObject;
            var language=(RectTransform)layout.Find("Language_label");
            var icon=new GameObject("Globe",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(language,false);
            icon.sprite=GlobeIcon();
            icon.color=language.GetComponent<Text>().color;
            icon.raycastTarget=false;
            icon.rectTransform.sizeDelta=new Vector2(40,40);
            icon.rectTransform.anchoredPosition=new Vector2(-110,0);
            float rowY=layout.GetComponent<RectTransform>().rect.height*.5f+language.anchoredPosition.y-language.rect.height*.5f;
            Option(layout,names[selected]+"   ▾",106,rowY,toggle);
            panel.transform.SetAsLastSibling();
            for(int i=0;i<codes.Length;i++) Option(panel.transform,names[i],(i%5-2)*284,205-i/5*82,i);
            Option(panel.transform,"×",568,-205,-1);
        }
    }
}
