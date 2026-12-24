using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Invoke with -batchmode -executeMethod GameLanguageScreens.Run -quit (GPU required).
public static class GameLanguageScreens
{
    const string Dir="Logs/LanguageScreens/";
    static readonly Type Lang=typeof(ToyDash.SheepHud).Assembly.GetType("ToyDash.GameLanguage");
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Static;
    static object Call(string name,params object[] args)=>Lang.GetMethod(name,Flags).Invoke(null,args);
    static Camera camera;
    static RenderTexture target;
    static Texture2D frame;
    static StreamWriter report;
    static void Capture(GameObject root,string name)
    {
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active=target;
        frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
        frame.Apply();
        RenderTexture.active=null;
        File.WriteAllBytes(Dir+name+".png",frame.EncodeToPNG());
        foreach(var text in root.GetComponentsInChildren<Text>())
        {
            if(string.IsNullOrWhiteSpace(text.text)) continue;
            var gen=text.cachedTextGenerator;
            if(gen.characterCountVisible<text.text.Length && !text.text.Contains("<color"))
                report.WriteLine($"{name} possible clipping {gen.characterCountVisible}/{text.text.Length} {text.text}");
        }
    }
    static void CheckLikes(GameObject panel, string code, string screen)
    {
        var slider=panel.GetComponentsInChildren<Slider>().Single(s=>s.name=="LikesPerBox");
        if(!panel.GetComponentsInChildren<Text>().Any(t=>t.text==(string)Call("T","Likes per box")))
            throw new Exception("Missing likes setting "+code);
        panel.GetComponentsInChildren<Button>().Single(b=>b.name=="Easy").onClick.Invoke();
        var night=panel.GetComponentsInChildren<Toggle>().Single(t=>t.name=="TimedNight");
        if(!panel.GetComponentsInChildren<Text>().Any(t=>t.text==(string)Call("T","Automatic night")))
            throw new Exception("Missing timed night toggle");
        if(code!="zh-CN") return;
        night.isOn=false;
        Capture(panel,code+"-"+screen+"-night-off");
        night.isOn=true;
        const string key="forest-likes-per-box";
        bool saved=PlayerPrefs.HasKey(key);
        int old=PlayerPrefs.GetInt(key);
        float initial=slider.value;
        var host=new GameObject("Likes check");
        host.SetActive(false);
        try
        {
            var hud=host.AddComponent<ToyDash.SheepHud>();
            slider.value=slider.minValue;
            if(PlayerPrefs.GetInt(key)!=100 || slider.normalizedValue!=0)
                throw new Exception("Left endpoint must be 100 likes");
            Capture(panel,code+"-"+screen+"-likes-min");
            slider.normalizedValue=.5f;
            if(PlayerPrefs.GetInt(key)!=200)
                throw new Exception("Midpoint must be 200 likes");
            slider.value=slider.maxValue;
            hud.ReceiveGift("web_like",899);
            var queued=typeof(ToyDash.SheepHud).GetField("pendingLikeBoxes",BindingFlags.Instance|BindingFlags.NonPublic);
            if(PlayerPrefs.GetInt(key)!=300 || (long)queued.GetValue(hud)!=2 || hud.LabLikeRemainder!=299)
                throw new Exception("Incorrect likes at maximum");
            Capture(panel,code+"-"+screen+"-likes-max");
            slider.value=slider.minValue;
            typeof(ToyDash.SheepHud).GetMethod("AccumulateLikes",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,new object[]{0});
            if((long)queued.GetValue(hud)!=4 || hud.LabLikeRemainder!=99)
                throw new Exception("Incorrect likes after decreasing threshold");
            report.WriteLine("Likes threshold and queue passed");
        }
        finally
        {
            slider.value=initial;
            if(saved) PlayerPrefs.SetInt(key,old);
            else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            Object.DestroyImmediate(host);
        }
    }

    static void CheckDifficulty(GameObject root, string code, ToyDash.SheepArena arena=null)
    {
        var round=arena?.Round;
        foreach(var key in new[]{"Easy","Normal","Hard"})
        {
            var button=root.GetComponentsInChildren<Button>().Single(b=>b.name==key);
            if(button.GetComponentInChildren<Text>().text!=(string)Call("T",key))
                throw new Exception("Wrong difficulty label "+key);
            button.onClick.Invoke();
            var night=root.GetComponentsInChildren<Toggle>(true).Single(t=>t.name=="TimedNight");
            if(!night.gameObject.activeInHierarchy || !night.IsInteractable())
                throw new Exception("Wrong night toggle visibility "+key);
            bool expected=PlayerPrefs.GetInt("forest-timed-night-"+key,1)!=0;
            if(round==null)
            {
                int goal=Mathf.Clamp(PlayerPrefs.GetInt("forest-goal-"+key,key=="Easy"?3000:key=="Normal"?5000:8000),3000,20000);
                if(root.GetComponentsInChildren<Slider>().Single(s=>s.name=="Goal").value!=goal || ToyDash.SheepRound.MaxSheep!=goal)
                    throw new Exception("Incorrect goal "+key);
            }
            if(night.isOn!=expected || (round!=null && round.TimedNight!=expected))
                throw new Exception("Wrong automatic night setting "+key);
            if(code=="zh-CN")
                Capture(root,"zh-CN-"+key.ToLowerInvariant()+(round==null?"-setup":"-pause"));
            foreach(bool enabled in new[]{false,true})
            {
                night.isOn=enabled;
                button.onClick.Invoke();
                if(night.isOn!=enabled || (round!=null && round.TimedNight!=enabled))
                    throw new Exception("Night toggle ignored "+key);
            }
            night.isOn=expected;
            if(arena && arena.NightWhiteCount!=(key=="Easy"?400:key=="Normal"?280:210))
                throw new Exception("Night sheep population "+key);
            if(round!=null && (round.Difficulty.ToString()!=key || round.Status!=ToyDash.RoundStatus.Paused ||
                round.Side!=ToyDash.Polarity.Chase || round.Score!=ToyDash.SheepRound.StartingSheep))
                throw new Exception("Pause difficulty did not update in place "+key);
            if(!button.transform.Find("Difficulty mark").GetComponent<Image>().enabled ||
                root.GetComponentsInChildren<Image>().Count(i=>i.name=="Difficulty mark" && i.enabled)!=1)
                throw new Exception("Wrong difficulty selection "+key);
        }
    }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new Exception("Run in batch mode only");
        Directory.CreateDirectory(Dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        camera=new GameObject("Preview").AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color32(40,80,91,255);
        target=new RenderTexture(1280,720,24);
        camera.targetTexture=target;
        frame=new Texture2D(1280,720,TextureFormat.RGB24,false);
        var rows=Resources.Load<TextAsset>("GameLanguages").text.Replace("\r","").TrimEnd().Split('\n');
        using var log=new StreamWriter(Dir+"report.txt");
        report=log;
        foreach(ToyDash.GameDifficulty difficulty in Enum.GetValues(typeof(ToyDash.GameDifficulty)))
        {
            var r=new ToyDash.SheepRound();
            if(!r.TryStart(0,difficulty) || r.TryStart(0) || r.Difficulty!=difficulty)
                throw new Exception("Difficulty changed during a round");
            if(!r.TimedNight)
                throw new Exception("Incorrect night default "+difficulty);
            r.SetTimedNight(false);
            r.Tick(ToyDash.SheepRound.PhaseSeconds+1);
            if(!r.DayClockStopped || r.Side!=ToyDash.Polarity.Catch)
                throw new Exception("Automatic night still active "+difficulty);
            r.SetTimedNight(true);
            r.Tick(1);
            if(r.PhaseRemaining!=ToyDash.SheepRound.PhaseSeconds-1)
                throw new Exception("Night timer failed to restart "+difficulty);
            r.EnterPhase(ToyDash.Polarity.Chase);
            for(int hit=0;hit<8;hit++)
                if(!r.TryTakeHit()) throw new Exception("Early wave cap "+difficulty);
            r.Tick(new[]{2.375f,1.875f,1.375f}[(int)difficulty]);
            if(r.TryTakeHit()) throw new Exception("Early wave "+difficulty);
            r.Tick(.125f);
            if(!r.TryTakeHit()) throw new Exception("Late wave "+difficulty);
            report.WriteLine("Wave timing passed "+difficulty);
        }
        var codes=rows[0].Split('\t');
        foreach(string code in codes)
        {
            Call("Initialize",code);
            var font=(Font)Lang.GetField("font",Flags).GetValue(null);
            var sample=string.Concat(rows.Skip(1).Select(r=>r.Split('\t')[Array.IndexOf(codes,code)]));
            var glyphs=new string(sample.Distinct().Where(c=>!char.IsWhiteSpace(c)).ToArray());
            font.RequestCharactersInTexture(glyphs,24,FontStyle.Bold);
            var missing=glyphs.Where(c=>!font.GetCharacterInfo(c,out _,24,FontStyle.Bold)).ToArray();
            report.WriteLine(code+" missing glyphs "+missing.Length+" "+new string(missing));
            var menu=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/HunterStartPage/Prefabs/HunterStartPageUI.prefab"));
            var canvas=menu.GetComponent<Canvas>();
            canvas.worldCamera=camera;
            canvas.planeDistance=5;
            var controller=menu.GetComponent<HunterOrPrey.HunterStartPageController>();
            controller.ClosePanels();
            Call("ApplyRoot",menu,"HunterStartPage");
            Capture(menu,code+"-menu");
            var discord=menu.GetComponentsInChildren<Button>().Single(b=>b.name=="Discord");
            if(!discord.IsInteractable() || !discord.targetGraphic.raycastTarget ||
                discord.targetGraphic.mainTexture.name!="DiscordBanner")
                throw new Exception("Discord button missing or incomplete "+code);
            foreach(var key in new[]{"JOIN LORKULUP TT GAME","INVITE CODE"})
            {
                var discordCaption=discord.transform.Find(key);
                if(discordCaption.gameObject.activeSelf!=(code!="en") ||
                    discordCaption.GetComponentInChildren<Text>(true).text!=(string)Call("T",key))
                    throw new Exception("Wrong Discord caption "+code);
            }
            var corners=new Vector3[4];
            ((RectTransform)discord.transform).GetWorldCorners(corners);
            foreach(var point in corners)
                if(!new Rect(0,0,1,1).Contains(camera.WorldToViewportPoint(point)))
                    throw new Exception("Discord outside menu "+code);
            controller.OpenQuitConfirmation();
            Capture(menu,code+"-exit");
            controller.ClosePanels();
            controller.OpenSettings();
            menu.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>()?.text.EndsWith("▾")==true).onClick.Invoke();
            if(!menu.transform.Find("Languages").gameObject.activeSelf) throw new Exception("Language picker did not open");
            Capture(menu,code+"-languages");
            menu.transform.Find("Languages").gameObject.SetActive(false);
            controller.OpenSettings();
            if(menu.transform.Find("Forest/Forest actions").gameObject.activeSelf)
                throw new Exception("Setup must hide title actions");
            CheckDifficulty(menu,code);
            Capture(menu,code+"-settings");
            if (HunterOrPrey.HunterStartPageController.MapSelectionEnabled)
            {
                controller.ShowMaps();
                var maps=menu.transform.Find("Maps").gameObject;
                if(maps.GetComponentsInChildren<Button>().Length!=8 ||
                   maps.GetComponentsInChildren<RawImage>().Count(i=>i.texture)!=6)
                    throw new Exception("Missing map options");
                Capture(maps,code+"-maps");
                maps.GetComponentsInChildren<Button>().Single(b=>b.name=="Back").onClick.Invoke();
                if(maps.activeSelf) throw new Exception("Map back failed");
            }
            CheckLikes(menu,code,"setup");
            var nextOutfit=menu.GetComponentsInChildren<Button>().Single(b=>b.name=="Next outfit");
            var previousOutfit=menu.GetComponentsInChildren<Button>().Single(b=>b.name=="Previous outfit");
            var costume=menu.GetComponentsInChildren<RawImage>().Single(g=>g.name=="Shepherdess");
            var original=costume.texture;
            void CheckOutfitName(int index)
            {
                var labels=costume.transform.parent.GetComponentsInChildren<Text>();
                string[] keys={"Shepherdess","Scarlet Dress, Silver Tail","Wolf King of the Night","Christmas Noelle"};
                for(int i=0;i<keys.Length;i++)
                {
                    string expected=(string)Call("T",keys[i]);
                    if(labels.Count(t=>t.text==expected)!=(index==i?1:0))
                        throw new Exception($"{code} incorrect outfit name at index {index}: {expected}");
                }
            }
            CheckOutfitName(0);
            nextOutfit.onClick.Invoke();
            CheckOutfitName(1);
            if(!costume.texture || costume.texture.name!="ForestLocked" || !costume.material.shader.isSupported)
                throw new Exception("Missing locked preview");
            Capture(menu,code+"-locked");
            nextOutfit.onClick.Invoke();
            CheckOutfitName(2);
            if(!costume.texture || costume.texture.name!="ForestLockedWolf" || !costume.material.shader.isSupported)
                throw new Exception("Missing wolf preview");
            Capture(menu,code+"-wolf");
            nextOutfit.onClick.Invoke();
            CheckOutfitName(3);
            if(costume.texture.name!="ForestNoelle" || costume.material.GetFloat("_Required")!=5)
                throw new Exception("Incorrect Noelle preview");
            Capture(menu,code+"-noelle");
            previousOutfit.onClick.Invoke();
            CheckOutfitName(2);
            previousOutfit.onClick.Invoke();
            CheckOutfitName(1);
            if(costume.texture.name!="ForestLocked") throw new Exception("Wrong previous outfit");
            previousOutfit.onClick.Invoke();
            CheckOutfitName(0);
            if(costume.texture!=original) throw new Exception("Outfit preview did not reset");
            controller.OpenControls();
            Capture(menu,code+"-controls");
            Object.DestroyImmediate(menu);
            var board=new GameObject("HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            var hud=board.GetComponent<Canvas>();
            hud.renderMode=RenderMode.ScreenSpaceCamera;
            hud.worldCamera=camera;
            hud.planeDistance=5;
            var view=Object.Instantiate(Resources.Load<ToyDash.HunterHudView>("HunterHUD/HunterGameplayHUD"),board.transform,false);
            view.ConfigureFlockGoal();
            view.bar.gameObject.SetActive(false);
            foreach(var card in view.receipts) card.root.gameObject.SetActive(false);
            foreach(var face in view.faces) if(face && !face.texture) face.enabled=false;
            Call("ApplyRoot",board,"ToyDash_Playtest");
            Capture(board,code+"-forest-hud");
            var counter=(RectTransform)view.count.transform.parent;
            var dock=counter.anchoredPosition;
            var scale=counter.localScale;
            void Opening(string method,params object[] args) =>
                typeof(ToyDash.HunterHudView).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(view,args);
            void CheckDock()
            {
                if(counter.anchoredPosition!=dock || counter.localScale!=scale ||
                   counter.GetComponent<CanvasGroup>().alpha!=1)
                    throw new Exception("Opening displaced the counter: "+code);
            }
            Opening("StartOpening");
            Opening("AdvanceOpening",.45f);
            if(Vector3.Distance(counter.position,view.transform.position)>.01f)
                throw new Exception("Counter not centered: "+code);
            Capture(board,code+"-opening-center");
            Opening("AdvanceOpening",.49f);
            if(code=="zh-CN") Capture(board,code+"-opening-flight");
            Opening("AdvanceOpening",.86f);
            CheckDock();
            Capture(board,code+"-opening-goal");
            var goal=view.transform.Find("Opening goal");
            var caption=goal.GetComponentInChildren<Text>();
            if(!caption || !caption.text.Contains(ToyDash.SheepRound.MaxSheep.ToString()) ||
               caption.cachedTextGenerator.lineCount!=1 || caption.preferredWidth*caption.transform.localScale.x>637)
                throw new Exception("Opening goal does not fit: "+code);
            Opening("AdvanceOpening",1.5f);
            CheckDock();
            if(goal.gameObject.activeSelf) throw new Exception("Opening did not finish");
            int configured=ToyDash.SheepRound.MaxSheep;
            ToyDash.SheepRound.SetGoal(20000);
            Opening("StartOpening");
            Opening("AdvanceOpening",1.47f);
            if(!caption.text.Contains("20000")) throw new Exception("Stale opening goal");
            Capture(board,code+"-opening-limit");
            if(caption.cachedTextGenerator.lineCount!=1 ||
               caption.preferredWidth*caption.transform.localScale.x*goal.localScale.x>663)
                throw new Exception("Opening overlaps the ranks: "+code);
            ToyDash.SheepRound.SetGoal(configured);
            Opening("StartOpening");
            Opening("AdvanceOpening",.83f);
            Opening("FinishOpening");
            CheckDock();
            typeof(ToyDash.HunterHudView).GetMethod("Progress",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(view,new object[]{20000});
            view.count.text="20000";
            view.flockTarget.text="/ 20000";
            Capture(board,code+"-forest-limit");
            view.gameObject.SetActive(false);
            string[] keys={"Shepherdess","Bring all {0} sheep home!","Move","Victory countdown","Send Random Sheep Loss to prevent victory","Next round"};
            int[] widths={172,638,224,440,1000,350},sizes={24,29,22,36,30,36};
            for(int i=0;i<keys.Length;i++)
                Call("Plate",board.transform,keys[i],0f,145f-i*78,widths[i]*1f,63f,sizes[i],(Color)new Color32(255,234,189,255));
            Capture(board,code+"-hud-samples");
            foreach(Transform child in board.transform) child.gameObject.SetActive(false);
            var host=new GameObject("Inactive HUD",typeof(RectTransform));
            host.SetActive(false);
            var model=host.AddComponent<ToyDash.SheepHud>();
            const BindingFlags members=BindingFlags.NonPublic|BindingFlags.Instance;
            var type=model.GetType();
            var arena=host.AddComponent<ToyDash.SheepArena>();
            type.GetField("arena",members).SetValue(model,arena);
            arena.Round.TryStart(0);
            arena.Round.EnterPhase(ToyDash.Polarity.Chase);
            arena.Round.SetPaused(true);
            var template=host.AddComponent<Text>();
            template.font=font;
            type.GetField("result",members).SetValue(model,template);
            var panel=new GameObject("Pause",typeof(RectTransform),typeof(Image));
            panel.transform.SetParent(board.transform,false);
            type.GetField("pause",members).SetValue(model,panel);
            var build=type.GetMethod("BuildRoundPanel",members);
            build.Invoke(model,new object[]{panel,null});
            ((Text)type.GetField("pauseScore",members).GetValue(model)).text="0 / "+ToyDash.SheepRound.MaxSheep;
            ((RectTransform)type.GetField("pauseProgress",members).GetValue(model)).sizeDelta=new Vector2(216,5);
            Capture(board,code+"-pause");
            panel.SetActive(false);
            var confirmation=new GameObject("Confirmation",typeof(RectTransform),typeof(Image));
            confirmation.transform.SetParent(board.transform,false);
            foreach(var id in new[]{"Cancel","End Round"})
            {
                var option=new GameObject(id,typeof(RectTransform),typeof(Image),typeof(Button));
                option.transform.SetParent(confirmation.transform,false);
                option.GetComponent<Button>().targetGraphic=option.GetComponent<Image>();
            }
            type.GetField("endConfirmation",members).SetValue(model,confirmation);
            type.GetMethod("BuildEndConfirmation",members).Invoke(model,null);
            Capture(board,code+"-end-round");
            confirmation.SetActive(false);
            panel.SetActive(true);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/HunterStartPage/Prefabs/HunterStartPageUI.prefab").GetComponent<HunterOrPrey.HunterStartPageController>();
            type.GetField("settingsPrefab",members).SetValue(model,prefab);
            panel.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>()?.text==(string)Call("T","Settings")).onClick.Invoke();
            var overlay=(HunterOrPrey.HunterStartPageController)type.GetField("pauseSettings",members).GetValue(model);
            var settingsCanvas=overlay.GetComponent<Canvas>();
            settingsCanvas.renderMode=RenderMode.ScreenSpaceCamera;
            settingsCanvas.worldCamera=camera;
            settingsCanvas.planeDistance=2;
            CheckDifficulty(overlay.gameObject,code,arena);
            Capture(overlay.gameObject,code+"-pause-settings");
            CheckLikes(overlay.gameObject,code,"pause");
            var timed=overlay.GetComponentsInChildren<Toggle>().Single(t=>t.name=="TimedNight");
            timed.isOn=false;
            if(arena.Round.TimedNight) throw new Exception("Paused round ignored night toggle");
            timed.isOn=true;
            int next=(Array.IndexOf(codes,code)+1)%codes.Length;
            var picker=overlay.transform.Find("Languages");
            overlay.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>()?.text.EndsWith("▾")==true).onClick.Invoke();
            picker.GetComponentsInChildren<Button>()[next].onClick.Invoke();
            var switched=(Font)Lang.GetField("font",Flags).GetValue(null);
            if(picker.gameObject.activeSelf || !overlay.gameObject.activeSelf ||
                !overlay.GetComponentsInChildren<Text>().Any(t=>t.text==(string)Call("T","Language")) ||
                panel.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Flock").text!=(string)Call("T","SHEEP AT HOME"))
                throw new Exception("Language switch failed for "+code);
            CheckDifficulty(overlay.gameObject,codes[next],arena);
            Capture(overlay.gameObject,codes[next]+"-switched");
            Call("SwitchLanguage",code);
            Object.DestroyImmediate(switched);
            Object.DestroyImmediate(font);
            font=(Font)Lang.GetField("font",Flags).GetValue(null);
            typeof(HunterOrPrey.HunterStartPageController).GetMethod("Back",members).Invoke(overlay,null);
            if(overlay.gameObject.activeSelf) throw new Exception("Settings did not close");
            Object.DestroyImmediate(overlay.gameObject);
            panel.SetActive(false);
            var results=new GameObject("Results",typeof(RectTransform),typeof(Image));
            results.transform.SetParent(board.transform,false);
            var summary=type.GetField("compactResults",members).GetValue(model);
            build.Invoke(model,new object[]{results,summary});
            ((Text)summary.GetType().GetField("Title").GetValue(summary)).text=(string)Call("T","All sheep lost!");
            ((Text)summary.GetType().GetField("Score").GetValue(summary)).text="0 / "+ToyDash.SheepRound.MaxSheep;
            Capture(board,code+"-results");
            void Victory(int outfit)
            {
                ((Text)summary.GetType().GetField("Title").GetValue(summary)).text=(string)Call("T","VICTORY!");
                ((Text)summary.GetType().GetField("Score").GetValue(summary)).text="20000 / 20000";
                summary.GetType().GetMethod("ShowUnlock").Invoke(summary,new object[]{outfit});
            }
            Victory(1);
            Capture(board,code+"-unlocked");
            Victory(3);
            Capture(board,code+"-noelle-unlocked");
            summary=type.GetField("rankedResults",members).GetValue(model);
            build.Invoke(model,new object[]{results,summary});
            Victory(2);
            var rewardName=(Text)summary.GetType().GetField("Outfit").GetValue(summary);
            if(rewardName.text!=(string)Call("T","Wolf King of the Night"))
                throw new Exception("Incorrect wolf unlock name for "+code);
            Capture(board,code+"-ranked");
            Object.DestroyImmediate(host);

            Object.DestroyImmediate(board);
            Object.DestroyImmediate(font);
            log.Flush();
        }
        Debug.Log("Language screens complete");
    }
}
