using System;
using System.Collections.Generic;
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

        internal static Sprite ButtonShape()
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
        internal static string Code => codes == null || selected < 0 ? null : codes[selected];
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
            if(selected<0) selected=Match("zh-CN",codes);
            words.Clear();
            for(int i=2;i<rows.Length;i++)
            {
                var cells=rows[i].Split('\t');
                string key=cells[0], value=cells[selected];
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
            if(!words.TryGetValue(key,out var value)) return key;
            return key=="Bring all {0} sheep home!" || key=="Countdown stops below {0} sheep"
                ? string.Format(value,SheepRound.MaxSheep) : value;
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
            if(sceneName==HunterOrPrey.HunterStartPageController.SetupScene) sceneName="HunterStartPage";
            foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                if(sceneName=="HunterStartPage" && canvas.isRootCanvas && canvas.GetComponentInChildren<HunterOrPrey.HunterStartPageController>(true)) Menu(canvas);
            }
            if(sceneName=="ToyDash_Playtest")
            {
                foreach(var view in root.GetComponentsInChildren<HunterHudView>(true))
                    view.PrepareCaptions();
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
                if(!words.ContainsKey(key) && !key.StartsWith("WASD:")
                    && key!="QUIT GAME?" && key!="Set Up Next Round") continue;
                void Translate()
                {
                    if(!t) return;
                    if(key.StartsWith("WASD:")) t.text=$"WASD · {T("Move")}    |    {T("Mouse")} · {T("Look around")}\nSpace · {T("Jump")}\n{T("Bring all {0} sheep home!")}";
                    else if(key=="Comment KICK to send the streamer flying") t.text=T(key).Replace("KICK","<color=#76EFCB>KICK</color>");
                    else if(key=="QUIT GAME?") t.text=T("Quit game")+"?";
                    else if(key=="Set Up Next Round") t.text=T("Next round");
                    else t.text=T(key);
                    Fit(t);
                    // A pre-shaped RTL caption must not wrap in reverse line order.
                    if(key=="Comment KICK to send the streamer flying")
                        t.resizeTextMaxSize=codes[selected] switch
                        {
                            "he" => 29,
                            "my" or "fr" => 34,
                            _ => 53
                        };
                }
                Translate();
                refresh.Add((t,Translate));
                if(key.StartsWith("WASD:"))
                {
                    t.rectTransform.sizeDelta=new Vector2(914,258);

                    t.resizeTextMaxSize=34;
                    t.lineSpacing=.90f;
                }
                if(key=="Sound Effects") t.rectTransform.sizeDelta-=new Vector2(12,0);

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
        internal static void Bind(Text label,string key,Action afterTranslate=null)
        {
            void Translate()
            {
                label.text=T(key);
                Fit(label);
                afterTranslate?.Invoke();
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
            LiveMetrics.Current?.SettingsChanged();
            foreach(var t in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(t.font==old) Fit(t);
            refresh.RemoveAll(binding=>!binding.label);
            foreach(var binding in refresh) binding.update();
            if(old && Application.isPlaying) UnityEngine.Object.Destroy(old);
        }

        static void Menu(Canvas canvas)
        {
            var pine=new Color32(41,77,65,255);
            var selectedTint=new Color32(119,94,45,255);
            var controller=canvas.GetComponentInChildren<HunterOrPrey.HunterStartPageController>(true);
            controller.StyleForest();
            var layout=controller.SettingsLayout;
            var panel=new GameObject("Languages",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            panel.transform.SetParent(canvas.transform,false);
            panel.rectTransform.anchorMin=Vector2.zero;
            panel.rectTransform.anchorMax=Vector2.one;
            panel.rectTransform.offsetMin=panel.rectTransform.offsetMax=Vector2.zero;
            panel.color=new Color32(5,28,26,255);
            panel.gameObject.SetActive(false);
            const int toggle=-2;
            void Option(Transform parent,string title,float x,float y,int index)
            {
                var label=Plate(parent,"",x,y,index==toggle?292:268,index==toggle?56:64,index==toggle?30:32,index==toggle?Color.clear:index==selected?selectedTint:pine);
                label.text=title;
                label.color=new Color32(255,246,218,255);
                label.fontStyle=FontStyle.Normal;
                var face=label.transform.parent.GetComponent<Image>();
                refresh.Add((label,()=>{
                    Fit(label);
                    face.color=index==toggle?Color.clear:index==selected?selectedTint:pine;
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
            Option(layout,names[selected]+"   ▾",language.anchoredPosition.x+350,language.anchoredPosition.y,toggle);
            panel.transform.SetAsLastSibling();
            for(int i=0;i<codes.Length;i++) Option(panel.transform,names[i],(i%5-2)*284,205-i/5*82,i);
            foreach(bool back in new[]{true,false})
            {
                Option(panel.transform,"",back?-659:659,351,-1);
                var corner=panel.transform.GetChild(panel.transform.childCount-1);
                corner.name=back?"Back":"Close languages";
                HunterOrPrey.HunterStartPageController.CornerIcon(corner.GetComponent<Button>(),back);
            }
            var title=Plate(panel.transform,"Language",0,351,600,76,44,Color.clear);
            title.color=new Color32(245,211,137,255);
            HunterOrPrey.HunterStartPageController.MetalRule(panel.transform,0,284,1400);
            HunterOrPrey.HunterStartPageController.MetalRule(panel.transform,0,-284,1400);
        }
    }
}
