using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// GPU batch test. Replays the real receipt queue and presentation methods without a live connection.
public static class GameGiftScreens
{
    const string Dir="Logs/GiftScreens/";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    const BindingFlags Static=BindingFlags.Static|BindingFlags.NonPublic;
    static readonly Type Lang=typeof(SheepHud).Assembly.GetType("ToyDash.GameLanguage");
    static SheepHud model;
    static Camera camera;
    static StreamWriter log;
    static Texture2D frame;
    static string prefix;
    static int passes, issues;
    static bool panelOnly, volcanoOnly;
    // Independent expectations from the LIVE instruction sheet, in display order.
    static readonly (string catalog, string title, string command, int price)[] Catalog = {
        ("Blue Lightning", "Banana Slip", "BananaPeel", 1),
        ("Yellow Lightning", "Sheep Delivery", "StarBoost", 1),
        ("Red Lightning", "Giant Slap", "Palm", 1),
        ("Banana Peel", "Bubble Blast", "BounceBubble", 10),
        ("Magic Feather", "Summon a Wolf", "NameaSheep", 10),
        ("Traffic Cone", "Random Sheep Gain", "LightDice", 20),
        ("Mushroom", "Random Sheep Loss", "DarkDice", 20),
        ("Energy Capsule", "Clone Catchers", "ShadowClones", 30),
        ("Energy Drop", "Sweep Sheep Away", "HairDryer", 30),
        ("Power Chip", "Summon Daytime", "EnterDay", 100),
        ("Wooden Box", "Summon Night", "EnterNight", 100),
        ("Scroll", "Sheep Gain Pro Max", "HealthPotion", 299),
        ("Bell", "Sheep Loss Pro Max", "PullRod", 299),
        ("Health Potion", "Deep Sea Sheep Catch", "RobotVacuum", 399),
        ("Pull Rod", "Lava Inferno", "RocketSupport", 399),
        ("Mystery Box", "Train Crash", "ToyTrain", 500),
        ("Iron Anchor", "Sheep Grabber", "ClawMachine", 500),
        ("Magic Potion", "Be Their God", "CreatorDescends", 1000),
        ("Summoning Horn", "Party Sheep Overload", "WaketheOwner", 3000),
        ("Rotary Backpack", "Titan Trample", "GiantStomp", 3000),
    };
    static T Field<T>(string name)=>(T)typeof(SheepHud).GetField(name,Private).GetValue(model);
    static void Set(string name,object value)=>typeof(SheepHud).GetField(name,Private).SetValue(model,value);
    static object Invoke(string name,params object[] values)=>typeof(SheepHud).GetMethod(name,Private).Invoke(model,values);
    static void Language(string name,params object[] values)=>Lang.GetMethod(name,Static).Invoke(null,values);
    static void Warn(string state,string reason)
    {
        issues++;
        log.WriteLine(prefix+" "+state+" "+reason);
    }

    static void Check(GameObject root,string state,bool save,Graphic atlasGraphic=null)
    {
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var target=camera.targetTexture;
        var rects=new List<(Rect bounds,Text label)>();
        foreach(var t in root.GetComponentsInChildren<Text>())
        {
            if(!t.enabled || string.IsNullOrWhiteSpace(t.text)) continue;
            var mesh=t.canvasRenderer.GetMesh();
            if(!mesh || mesh.vertexCount==0){Warn(state,"blank "+t.text);continue;}
            var b=mesh.bounds;
            var lo=camera.WorldToScreenPoint(t.transform.TransformPoint(b.min));
            var hi=camera.WorldToScreenPoint(t.transform.TransformPoint(b.max));
            var r=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
            int length=t.text.Length;
            if(t.supportRichText && t.text.Contains("<size="))
                length=System.Text.RegularExpressions.Regex.Replace(t.text,@"</?size(?:=\d+)?>","").Length;
            if(!t.text.Contains("<color") && t.cachedTextGenerator.characterCountVisible<length)
                Warn(state,"clip "+t.text);
            if(r.xMin < -1 || r.yMin < -1 || r.xMax>target.width+1 || r.yMax>target.height+1)
                Warn(state,"outside "+t.text+" "+r);
            foreach(var other in rects)
            {
                var a=other.bounds;
                if(Math.Min(r.xMax,a.xMax)-Math.Max(r.xMin,a.xMin)>2 &&
                   Math.Min(r.yMax,a.yMax)-Math.Max(r.yMin,a.yMin)>2)
                    Warn(state,"intersection "+other.label.text+" / "+t.text);
            }
            rects.Add((r,t));
        }
        if(atlasGraphic!=null)
        {
            var mesh=atlasGraphic.canvasRenderer.GetMesh();
            if(!atlasGraphic.mainTexture || !mesh || mesh.vertexCount==0)
                throw new Exception("Missing atlas or mesh for "+prefix+" "+state);
        }
        else if(rects.Count==0) throw new Exception("No text meshes for "+prefix+" "+state);
        passes++;
        if(!save) return;
        RenderTexture.active=target;
        frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
        frame.Apply();
        RenderTexture.active=null;
        File.WriteAllBytes(Dir+prefix+"-"+state+".jpg",frame.EncodeToJPG(92));
    }

    static void Size(Canvas canvas,int w,int h,float referenceWidth,float referenceHeight)
    {
        // Batch mode's Screen size is unrelated to the camera target. Reproduce CanvasScaler.Expand.
        var scaler=canvas.GetComponent<CanvasScaler>();
        if(scaler) scaler.enabled=false;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=camera;
        canvas.planeDistance=5;
        canvas.scaleFactor=Mathf.Min(w/referenceWidth,h/referenceHeight);
        Canvas.ForceUpdateCanvases();
    }

    static void CheckPreyClone(int w,int h)
    {
        var board=new GameObject("Toy Dash Canvas",typeof(RectTransform),typeof(Canvas));
        var host=new GameObject("Prey clone check");
        host.SetActive(false);
        try
        {
            Size(board.GetComponent<Canvas>(),w,h,1280,720);
            var arena=host.AddComponent<SheepArena>();
            typeof(SheepArena).GetField("view",Private).SetValue(arena,camera);
            arena.Round.TryStart(0);
            arena.Round.Force(Polarity.Chase);
            int before=arena.Round.SheepCount;
            var head=camera.ScreenToWorldPoint(new Vector3(Screen.width*.5f,Screen.height*.5f,5));
            var type=typeof(SheepArena).GetNestedType("GiftEffect",BindingFlags.NonPublic);
            var gift=Activator.CreateInstance(type);
            type.GetField("DarkClones",Private).SetValue(gift,true);
            var credit=typeof(SheepArena).GetMethod("CreditCloneDelivery",Private);
            for(int i=0;i<2;i++) credit.Invoke(arena,new object[]{gift,10,head});
            if(arena.Round.SheepCount!=before || board.GetComponentsInChildren<RawImage>().Length!=0)
                throw new Exception("Prey clone credited before handoff");
            credit.Invoke(arena,new object[]{gift,10,head});
            var icons=board.GetComponentsInChildren<RawImage>();
            if(icons.Length!=30 || icons.Any(x=>!x.texture || x.uvRect.x!=0) || arena.Round.SheepCount!=before+30)
                throw new Exception("Prey clone must show one positive icon per credited sheep");
            var icon=icons[0];
            prefix=$"prey-{w}x{h}";
            Check(board,"cloneCatch",true,icon);
            foreach(var caught in icons) caught.gameObject.SetActive(false);
            var origin = new Vector3(Screen.width*.37f,Screen.height*.5f,5);
            typeof(SheepArena).GetMethod("FlyGiftSheep",Private).Invoke(arena,
                new object[]{origin,true,1,head,int.MaxValue});
            var loss=board.GetComponentsInChildren<RawImage>().Single();
            if(loss.texture!=icon.texture || loss.texture!=Resources.Load<Texture2D>("ForestSheep") || loss.uvRect!=new Rect(0,0,1,1) ||
                board.GetComponentsInChildren<Text>().Single().text!="-1")
                throw new Exception("A lost sheep must use the white portrait and a negative amount");
            Check(board,"white-loss",true,loss);
        }
        finally { Object.DestroyImmediate(host); Object.DestroyImmediate(board); }
    }

    static void CheckSpeakerFlights(int w,int h)
    {
        var host=new GameObject("Speaker flight check");
        var stageRoot=new GameObject("Test stage");
        host.SetActive(false);
        var type=typeof(SheepArena);
        var arena=host.AddComponent<SheepArena>();
        void Put(string key,object value)=>type.GetField(key,Private).SetValue(arena,value);
        object Read(string key)=>type.GetField(key,Private).GetValue(arena);
        var wool=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/ToyDashSheep/Sheep_Normal.mat"));
        try
        {
            Put("view",camera);
            Put("sheepModel",AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ToyDashSheep/Sheep_Fixed.prefab"));
            Put("wildModelMaterial",wool);
            type.GetMethod("BuildShell",Private).Invoke(arena,null);
            var ball=(Transform)Read("ball");
            ball.position=camera.ViewportToWorldPoint(new Vector3(.62f,.22f,7));
            Put("radius",.6f);
            var stageType=type.GetField("disco",Private).FieldType;
            var stage=stageRoot.AddComponent(stageType);
            stageRoot.transform.localScale=Vector3.one*.1f;
            stageRoot.transform.rotation=camera.transform.rotation;
            Transform[] Parts(string key)=>(Transform[])stageType.GetField(key,Private).GetValue(stage);
            var stacks=Parts("flyingStacks");
            for(int side=0;side<2;side++)
            {
                var speaker=new GameObject("Floating speaker").transform;
                speaker.SetParent(stageRoot.transform,false);
                speaker.position=camera.ViewportToWorldPoint(new Vector3(side==0?.16f:.84f,.86f,9));
                stacks[side]=speaker;
            }
            var flyers=Parts("flyingSheep");
            Put("disco",stage);
            stageType.GetField("arena",Private).SetValue(stage,arena);
            var waves=(System.Collections.IList)Read("slotWaves");
            arena.Round.TryStart(0);
            arena.Round.LabSetSheep(SheepRound.MaxSheep);
            arena.Round.Tick(8);
            bool blocked=(bool)type.GetProperty("SettlementBlocked",Private).GetValue(arena);
            arena.Round.Tick(1,blocked);
            if (!blocked || arena.Round.SettlementRemaining!=10) throw new Exception("Disco failed to interrupt victory");
            arena.Round.LabSetSheep(SheepRound.StartingSheep);
            arena.Round.Force(Polarity.Catch);
            int start=arena.Round.SheepCount;
            void Tick(float time,int credited,int airborne)
            {
                stageType.GetField("age",Private).SetValue(stage,time);
                stageType.GetMethod("TickRewards",Private).Invoke(stage,null);
                type.GetMethod("DrawSlotWaves",Private).Invoke(arena,new object[]{0f});
                if(waves.Count!=0 || flyers.Count(f=>f && f.gameObject.activeInHierarchy)!=airborne ||
                    arena.Round.SheepCount-start!=credited || arena.Round.CatchGiftScore!=credited)
                    throw new Exception($"Speaker flight at {time}, portals {waves.Count}, sheep {arena.Round.SheepCount-start}, points {arena.Round.CatchGiftScore}");
            }
            Tick(.5f,0,0);
            Tick(.751f,0,2);
            for(int side=0;side<2;side++)
                if(Vector3.Distance(flyers[side].position,stacks[side].TransformPoint(0,-3.03f,-2.05f))>.02f)
                    throw new Exception("Sheep missed floating speaker "+side);
            Tick(1.6f,0,12);
            prefix=$"wake-{w}x{h}";
            camera.Render();
            RenderTexture.active=camera.targetTexture;
            frame.ReadPixels(new Rect(0,0,w,h),0,0);
            frame.Apply();
            RenderTexture.active=null;
            File.WriteAllBytes(Dir+prefix+"-speakers.jpg",frame.EncodeToJPG(92));
            ball.position=camera.ViewportToWorldPoint(new Vector3(.38f,.28f,7));
            Tick(1.649f,0,12);
            if(Vector3.Distance(flyers[0].position,ball.position)>.6f || Vector3.Distance(flyers[1].position,ball.position)>.6f)
                throw new Exception("Speaker sheep missed moving flock");
            Tick(1.66f,50,12);
            Tick(1.66f,50,12);
            Tick(10.49f,2950,2);
            Tick(10.51f,3000,0);
            Tick(11,3000,0);
            Tick(18,3000,0);
            log.WriteLine(prefix+" speaker flights passed, 3000 sheep and points once");
            foreach (int delta in new[]{400,-400})
            {
                // RenderMesh submissions survive until frame end in this synchronous check.
                var spinCamera = new GameObject("Spin capture").AddComponent<Camera>();
                spinCamera.transform.SetParent(host.transform,false);
                spinCamera.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);
                spinCamera.CopyFrom(camera);
                spinCamera.enabled=false;
                Put("view",spinCamera);
                type.GetMethod("FlySlotSheep",Private).Invoke(arena,new object[]{delta,0});
                var wave = waves[0];
                wave.GetType().GetField("Age",Private).SetValue(wave,.28f);
                type.GetMethod("DrawSlotWaves",Private).Invoke(arena,new object[]{0f});
                spinCamera.Render();
                RenderTexture.active=camera.targetTexture;
                frame.ReadPixels(new Rect(0,0,w,h),0,0);
                frame.Apply();
                RenderTexture.active=null;
                File.WriteAllBytes(Dir+prefix+(delta>0?"-gain.jpg":"-loss.jpg"),frame.EncodeToJPG(92));
                waves.Clear();
            }
        }
        finally
        {
            Object.DestroyImmediate(stageRoot);
            foreach(var key in new[]{"slotPortal","shellMaterial","shellMesh"})
                Object.DestroyImmediate((Object)Read(key));
            Object.DestroyImmediate(wool);
            Object.DestroyImmediate(host);
        }
    }

    static void RecordSkyGifts(SheepArena arena, GameObject clock, GameObject reminder)
    {
        Directory.CreateDirectory(Dir+"Sky/");
        var queue=new ToyGiftQueue();
        // Render the production sky and post effect behind the ungraded HUD.
        var skyCamera=new GameObject("Sky preview").AddComponent<Camera>();
        skyCamera.enabled=false;
        skyCamera.cullingMask=0;
        skyCamera.clearFlags=CameraClearFlags.Skybox;
        skyCamera.transform.rotation=Quaternion.Euler(-14,83,0);
        var sky=new Material(Resources.Load<Shader>("ToyDash/BedroomSky"));
        skyCamera.gameObject.AddComponent<Skybox>().material=sky;
        var grade=new Material(Resources.Load<Shader>("ToyDash/ColorGrade"));
        if(!grade.shader.isSupported || ShaderUtil.ShaderHasError(grade.shader))
            throw new Exception("ColorGrade shader failed");
        grade.SetFloat("_Saturation",1.14f);
        grade.SetVector("_WorldFlip",new Vector4(2,0,0,0));
        var source=RenderTexture.GetTemporary(frame.width,frame.height,24);
        var graded=RenderTexture.GetTemporary(frame.width,frame.height);
        skyCamera.targetTexture=source;
        var backdrop=new GameObject("Backdrop",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        backdrop.transform.SetParent(clock.transform.parent,false);
        backdrop.transform.SetAsFirstSibling();
        backdrop.rectTransform.anchorMin=Vector2.zero;
        backdrop.rectTransform.anchorMax=Vector2.one;
        backdrop.rectTransform.sizeDelta=Vector2.zero;
        backdrop.texture=graded;
        float blend=0;
        const int fps=24;
        arena.Round.Tick(90);
        for(int i=0;i<fps*16;i++)
        {
            if(i>0) arena.Round.Tick(1f/fps);
            if(i is 0 or 48 or 102 or 150 or 246 or 294)
            {
                bool day=i is 0 or 102 or 294;
                queue.Enqueue(day ? "EnterDay" : "EnterNight",1,day?"Luna":"Mia");
            }
            if(i is 60 or 63 or 66) queue.Enqueue("EnterNight",1,"Mia");
            queue.DispatchNamed(8,(slot,name,url)=>Invoke("Schedule",slot,name,url,name));
            var round=arena.Round;
            blend=Mathf.MoveTowards(blend,round.NightProgress,1f/(fps*.65f));
            float night=Mathf.SmoothStep(0,1,blend);
            sky.SetFloat("_Night",night);
            grade.SetFloat("_Night",night);
            grade.SetVector("_Renewal",new Vector4(round.RenewalAge/SheepRound.RenewalDuration,
                round.RenewalSide==Polarity.Chase ? 1 : 0,0,0));
            skyCamera.Render();
            Graphics.Blit(source,graded,grade);
            clock.SetActive(true);
            reminder.SetActive(true);
            Invoke("DrawPhaseClock",arena.Round);
            Invoke("DrawSkyGift",Field<float>("skyAge")+1f/fps);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active=camera.targetTexture;
            frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
            frame.Apply();
            RenderTexture.active=null;
            File.WriteAllBytes(Dir+"Sky/"+i.ToString("D4")+".jpg",frame.EncodeToJPG(95));
        }
        skyCamera.targetTexture=null;
        Object.DestroyImmediate(backdrop.gameObject);
        Object.DestroyImmediate(skyCamera.gameObject);
        Object.DestroyImmediate(sky);
        Object.DestroyImmediate(grade);
        RenderTexture.ReleaseTemporary(source);
        RenderTexture.ReleaseTemporary(graded);
        reminder.SetActive(false);
        Invoke("DrawSkyGift",2f);
        arena.Round.Force(Polarity.Catch);
    }

    static void CheckVolcanoToast(bool save)
    {
        Invoke("BuildSpectacleToast");
        Invoke("ShowSpectacleToast",13,"Mia_直播_Test");
        var quakeToast = Field<Text>("spectacleToast");
        Check(quakeToast.gameObject,"volcano-warning",save);
        quakeToast.gameObject.SetActive(false);
    }

    static void Replay(string code,int w,int h)
    {
        prefix=$"{code}-{w}x{h}";
        bool save=w==1920 || code is "ar" or "de" or "my" or "zh-CN" or "th" or "he";
        var menu=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/HunterStartPage/Prefabs/HunterStartPageUI.prefab"));
        Size(menu.GetComponent<Canvas>(),w,h,1920,1080);
        var controller=menu.GetComponent<HunterOrPrey.HunterStartPageController>();
        controller.ClosePanels();
        Language("ApplyRoot",menu,"HunterStartPage");
        Check(menu,"menu",save);
        menu.transform.Find("Languages").gameObject.SetActive(true);
        Check(menu.transform.Find("Languages").gameObject,"languages",save);
        Object.DestroyImmediate(menu);
        var board=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
        Size(board.GetComponent<Canvas>(),w,h,1280,720);
        var host=new GameObject("Inactive",typeof(RectTransform));
        host.SetActive(false);
        model=host.AddComponent<SheepHud>();
        var game=new GameObject("Gameplay",typeof(RectTransform));
        var rect=(RectTransform)game.transform;
        rect.SetParent(board.transform,false);
        rect.anchorMin=Vector2.zero;
        rect.anchorMax=Vector2.one;
        rect.sizeDelta=Vector2.zero;
        var view=Object.Instantiate(Resources.Load<HunterHudView>("HunterHUD/HunterGameplayHUD"),rect,false);
        var bounds=(RectTransform)view.transform;
        bounds.anchorMin=Vector2.zero;
        bounds.anchorMax=Vector2.one;
        bounds.sizeDelta=Vector2.zero;
        foreach(var face in view.faces) if(face && !face.texture) face.enabled=false;
        var font=(Font)Lang.GetField("font",Static).GetValue(null);
        var label=new GameObject("Template",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
        label.font=font;
        Set("score",view.count);
        Set("countFont",font);
        Set("gameplay",game);
        if (volcanoOnly)
        {
            Set("sideLabel",label);
            view.ConfigureFlockGoal();
            Invoke("BindPhaseClock",view);
            Language("ApplyRoot",board,"ToyDash_Playtest");
            CheckVolcanoToast(save);
            Object.DestroyImmediate(board);
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(label.gameObject);
            return;
        }
        // Selecting Earthshaker prepares a video receipt before playback.
        Invoke("BuildReceiptDocks",view);
        if (panelOnly || w == 1920)
        {
            // The exported test player has no EditorOnly scene placeholder.
            Set("giftPanel", null);
            Invoke("BuildGiftPanel");
            var lab = Field<GameObject>("giftPanel");
            lab.SetActive(true);
            Invoke("RefreshGiftLabels");
            Check(lab, "gift-lab", !panelOnly || code == "zh-CN" || w == 1920);
            if (panelOnly)
            {
                int[] panelSlots = SheepHud.LabPanelSlots();
                var tiles = lab.GetComponentsInChildren<Button>().Where(b => b.transform.Find("Selected")).ToArray();
                if (tiles.Length != panelSlots.Length) throw new Exception("Panel tile count");
                if (code == "zh-CN" && w == 1920)
                {
                    for (int i = 0; i < panelSlots.Length; i++)
                    {
                        int slot = panelSlots[i];
                        var tile = tiles[i];
                        tile.onClick.Invoke();
                        var price = SheepHud.LabGiftPrice(slot);
                        if (!tile.interactable || tile.name != ToyGiftQueue.Effects[slot] ||
                            !price.HasValue || Field<Text>("giftTotal").text != price.Value.ToString() ||
                            !tile.transform.Find("Selected").GetComponent<Image>().enabled)
                            throw new Exception("Panel selection " + slot);
                        Check(lab, "selected-" + ToyGiftQueue.Commands[slot], true);
                        log.WriteLine($"PANEL selection {slot} {ToyGiftQueue.Commands[slot]} price={price}");
                    }
                    var overlay = Field<RawImage>("videoFrame");
                    if (overlay) Object.DestroyImmediate(overlay.transform.parent.gameObject);
                }
                Object.DestroyImmediate(label.gameObject);
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(board);
                return;
            }
            var active = SheepHud.LabPanelSlots();
            var tilesBySlot = lab.GetComponentsInChildren<Button>().Where(b=>b.transform.Find("Selected")).ToArray();
            if (active.Length != Catalog.Length || tilesBySlot.Length != active.Length) throw new Exception("Active gift count");
            for (int i=0; i<active.Length; i++)
            {
                int slot=active[i];
                var (catalog, title, command, price)=Catalog[i];
                var tile=tilesBySlot[i];
                if (ToyGiftQueue.Commands[slot]!=command || ToyGiftQueue.Effects[slot]!=title || tile.name!=title ||
                    !tile.GetComponentsInChildren<Text>().Any(t=>t.text==catalog) || SheepHud.LabGiftPrice(slot)!=price)
                    throw new Exception("Gift binding mismatch for "+catalog);
                tile.onClick.Invoke();
                if (!tile.interactable || Field<Text>("giftTotal").text!=price.ToString() ||
                    !Field<Text>("giftSummary").text.Contains((string)Lang.GetMethod("T",Static).Invoke(null,new object[]{ToyGiftQueue.Effects[slot]})))
                    throw new Exception("Gift panel selection failed for "+ToyGiftQueue.Commands[slot]);
                Check(lab,"selected-"+ToyGiftQueue.Commands[slot],code=="zh-CN");
            }
            var preview = Field<RawImage>("videoFrame");
            if (preview) Object.DestroyImmediate(preview.transform.parent.gameObject);
            Object.DestroyImmediate(lab);
        }
        Invoke("BuildLikeBox");
        var reward=(Text)typeof(SheepHud).GetField("likeBoxLabel",Private).GetValue(model);
        reward.gameObject.SetActive(true);
        reward.rectTransform.anchorMin=reward.rectTransform.anchorMax=reward.rectTransform.pivot=Vector2.one*.5f;
        reward.rectTransform.anchoredPosition=Vector2.zero;
        reward.rectTransform.sizeDelta=new Vector2(335,32);
        reward.rectTransform.localScale=Vector3.one*.8f;
        reward.font=font;
        reward.resizeTextForBestFit=true;
        foreach(var key in new[]{"Like Mystery Box","Banana Peel","Star Accelerator"})
        {
            reward.text=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{key});
            Check(reward.gameObject,"like-"+key,save);
        }
        reward.gameObject.SetActive(false);
        Set("sideLabel",label);
        view.ConfigureFlockGoal();
        Invoke("BindPhaseClock",view);
        Language("ApplyRoot",board,"ToyDash_Playtest");
        var goal=(int)typeof(SheepHud).GetProperty("LikesPerBox",Static).GetValue(null);
        if(view.likeTitle.text!=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{"Like to open a mystery box"}))
            throw new Exception("Incorrect like progress caption "+code);
        var initialLikes=view.likes.text;
        view.likes.text=$"{goal-1} / {goal}";
        Check(view.likePanel.gameObject,"like-progress",save);
        view.likes.text=initialLikes;
        Set("pkBar",view.bar);
        Invoke("BuildSkyGift");
        if(code=="zh-CN" && (w==1920 || w==1080))
        {
            if(Array.IndexOf(Font.GetOSInstalledFontNames(),"Comic Sans MS")>=0)
                view.count.font=Font.CreateDynamicFontFromOSFont("Comic Sans MS",44);
            Set("goalFace",view.plate);
            Set("scoreBase",Activator.CreateInstance(typeof(SheepHud).GetNestedType("HudPose",BindingFlags.NonPublic),new object[]{view.count}));
            var round=new SheepRound();
            round.TryStart(0);
            Invoke("DrawPhaseClock",round);
            var apply=typeof(SheepRound).GetMethod("ApplyGiftSheep",Private);
            if(round.FlockCount!=10 || round.Score!=10) throw new Exception("Opening flock");
            apply.Invoke(round,new object[]{-100});
            if(round.FlockCount!=0) throw new Exception("Excess loss must empty the ball");
            Invoke("DrawFlockCount",round);
            foreach(int expected in new[]{5,10,15})
            {
                apply.Invoke(round,new object[]{5});
                if(round.FlockCount!=expected) throw new Exception("Lost gifted sheep at "+expected);
                Invoke("DrawFlockCount",round);
                Set("countJumpStart",Time.time-.15f);
                Invoke("DrawFlockCount",round);
                if(view.count.text!=expected.ToString() || view.count.color.g<=view.count.color.r)
                    throw new Exception("Missing flock gain feedback at "+expected);
                Check(view.count.gameObject,"gain-"+expected,true);
                var center=camera.WorldToScreenPoint(view.count.transform.position);
                if(!frame.GetPixels((int)center.x-30,(int)center.y-16,60,32).Any(p=>p.g>p.r+.25f && p.g>p.b+.2f))
                    Warn("gain-"+expected,"No green digits at "+center);
                Set("countJumpStart",Time.time-1f);
                Invoke("DrawFlockCount",round);
                if(view.count.color==Color.red) throw new Exception("Wrong resting flock color");
            }
            apply.Invoke(round,new object[]{-15});
            if(round.FlockCount!=0 || round.SheepCount!=0) throw new Exception("Flock loss mismatch");
            Invoke("DrawFlockCount",round);
            Set("countJumpStart",Time.time-.08f);
            Invoke("DrawFlockCount",round);
            if(view.count.text!="0" || view.count.color.r<=view.count.color.g)
                throw new Exception("Missing flock loss feedback");
            Check(view.count.gameObject,"loss-zero",true);
            apply.Invoke(round,new object[]{SheepRound.MaxSheep});
            Invoke("DrawFlockCount",round);
            Set("countJumpStart",Time.time-.08f);
            Invoke("DrawFlockCount",round);
            Check(view.count.gameObject,"gain-target",true);
            Set("shownCount",null);
            Invoke("DrawFlockCount",new SheepRound());
        }
        var reminder=view.phaseReminder;
        var normalScale=reminder.rectTransform.localScale;
        var normalColor=reminder.color;
        var phase=new SheepRound();
        phase.TryStart(0,GameDifficulty.Easy);
        phase.Tick(SheepRound.PhaseSeconds-1);
        phase.SetTimedNight(false);
        phase.Tick(SheepRound.PhaseSeconds+1);
        Invoke("DrawPhaseClock",phase);
        if(!phase.DayClockStopped || phase.SwitchRemaining!=0 || view.phaseReminder.enabled || view.phaseTime.enabled)
            throw new Exception("Disabled night still counts down");
        if(save && w==1920) Check(view.clock.gameObject,"night-off",true);
        phase.ApplyModeGift(Polarity.Chase);
        Invoke("DrawPhaseClock",phase);
        if(!reminder.enabled || !view.phaseTime.enabled || reminder.rectTransform.localScale.x<=normalScale.x ||
            reminder.color.g>=reminder.color.r*.5f) throw new Exception("Missing gifted night countdown");
        phase.Tick(SheepRound.WarningSeconds);
        if(phase.Side!=Polarity.Chase) throw new Exception("Gifted night blocked");
        phase.Tick(SheepRound.PhaseSeconds+1);
        if(!phase.DayClockStopped) throw new Exception("Day clock restarted after gifted night");
        phase.SetTimedNight(true);
        phase.Tick(SheepRound.PhaseSeconds);
        if(phase.Side!=Polarity.Chase) throw new Exception("Timed night did not restart");
        foreach(var side in new[]{Polarity.Catch,Polarity.Chase})
        {
            phase.Force(side);
            float start=side==Polarity.Catch?180f:0f;
            for(int i=0;i<4;i++)
            {
                Invoke("DrawPhaseClock",phase);
                float expectedAngle=start-i*45f;
                if((view.phaseName.rectTransform.anchoredPosition.x<0)!=(side==Polarity.Catch))
                    throw new Exception("Phase label on wrong half");
                if(save && i==2 && w==1920) Check(view.clock.gameObject,"midpoint-"+side,true);
                if(Mathf.Abs(Mathf.DeltaAngle(view.clockHand.localEulerAngles.z,expectedAngle))>.01f)
                    throw new Exception($"Clock sweep {side} step {i}");
                phase.Tick(SheepRound.PhaseSeconds/4f);
            }
            if(phase.Side==side || phase.PhaseRemaining!=SheepRound.PhaseSeconds)
                throw new Exception("Clock did not change phase after three minutes");
            phase.Force(side);
            if(side==Polarity.Chase) phase.Tick(SheepRound.PhaseSeconds-2);
            Invoke("DrawPhaseClock",phase);
            Check(view.clock.gameObject,"clock-"+side,save);
            var strip=reminder.transform.parent;
            if(strip.GetComponent<Graphic>()) throw new Exception("Unexpected phase reminder background "+prefix);
            Check(strip.gameObject,"transition-"+side,false);
            phase.Force(side);
            phase.Tick(SheepRound.PhaseSeconds-11);
            Invoke("DrawPhaseClock",phase);
            if(reminder.color!=normalColor || reminder.rectTransform.localScale!=normalScale)
                throw new Exception("Early phase warning "+prefix);
            bool capture=code=="zh-CN" && w==1920;
            if(capture) Check(strip.gameObject,"countdown-"+side+"-11",true);
            phase.Tick(1);
            for(int second=10;second>0;second--)
            {
                Invoke("DrawPhaseClock",phase);
                var peakScale=reminder.rectTransform.localScale.x;
                var peakColor=reminder.color;
                if(!reminder.enabled || !reminder.text.Contains(">"+second+"</size>") ||
                    reminder.text.Contains("<color") || peakColor.g>=peakColor.r*.5f || peakScale<=normalScale.x)
                    throw new Exception("Incorrect countdown "+prefix);
                Check(strip.gameObject,"countdown-"+side+"-"+second,capture || (second==10 && save));
                phase.Tick(.5f);
                Invoke("DrawPhaseClock",phase);
                if(reminder.rectTransform.localScale.x>=peakScale || reminder.rectTransform.localScale.x<=normalScale.x ||
                    reminder.color==peakColor || reminder.color.g>=reminder.color.r*.5f)
                    throw new Exception("Missing phase pulse "+prefix);
                if(capture && second==10) Check(strip.gameObject,"countdown-"+side+"-pulse",true);
                phase.Tick(.5f);
            }
            Invoke("DrawPhaseClock",phase);
            if(!reminder.text.Contains("<color=#FFD66C>") || phase.Side==side ||
                reminder.color!=normalColor || reminder.rectTransform.localScale!=normalScale)
                throw new Exception("Stale countdown "+prefix);
        }
        var sky=Field<RectTransform>("skyLayer");
        if (w==1920 && code=="zh-CN")
        {
            Invoke("ShowSkyGift",true,false,false,"小雨",null,"first");
            Invoke("DrawSkyGift",.48f);
            var first=Field<RawImage>("skyFace").texture;
            if (!(first is RenderTexture)) throw new Exception("Missing sky gift initial");
            Check(sky.gameObject,"initial-cn",true);
            Invoke("ShowSkyGift",false,false,false,"alice",null,"second");
            Invoke("DrawSkyGift",.48f);
            var second=Field<RawImage>("skyFace").texture;
            if (!(second is RenderTexture) || first==second) throw new Exception("Stale sky gift initial");
            Check(sky.gameObject,"initial-latin",true);
            Invoke("DrawSkyGift",2f);
        }
        for(int k=0;k<8;k++)
        {
            bool day=k%2==0;
            Invoke("ShowSkyGift",day,k/2 is 0 or 2,k>=4,"Rainbow_123456789012345","","viewer");
            Invoke("ShowSkyGift",day,k/2 is 0 or 2,k>=4,"Rainbow_123456789012345","","viewer");
            Invoke("DrawSkyGift",.48f);
            var card=Field<RectTransform>("skyCard");
            var reminderRect=(RectTransform)view.phaseReminder.transform.parent;
            if(reminderRect.InverseTransformPoint(card.TransformPoint(Vector3.up*50)).y > reminderRect.rect.yMin)
                throw new Exception("Sky gift covers phase reminder " + prefix);
            Check(sky.gameObject,"sky-"+k, w==1920 && code is ("zh-CN" or "ar" or "he" or "de" or "my"));
            Invoke("DrawSkyGift",2f);
        }
        var guide = (string)Lang.GetMethod("T",Static).Invoke(null,new object[]{"Comment KICK to send the streamer flying"});
        if (!view.commentCommand.isActiveAndEnabled ||
            view.commentCommand.text != guide.Replace("KICK","<color=#76EFCB>KICK</color>"))
            throw new Exception("Incorrect KICK guide "+prefix);
        Check(view.gameObject,"empty-hud", w==960 || code=="zh-CN");
        view.clock.gameObject.SetActive(false);
        view.phaseReminder.transform.parent.gameObject.SetActive(false);
        CheckVolcanoToast(save);
        if(code=="zh-CN" && (w==1920 || w==1080))
        {
            var arena=host.AddComponent<SheepArena>();
            Set("arena",arena);
            arena.Round.TryStart(0);
            Invoke("BindRanks",view);
            Invoke("RefreshGiftRanks",true);
            if(view.rows.Any(r=>!r.Content.gameObject.activeInHierarchy || r.Name.text!="-" || r.CoinIcon.enabled))
                throw new Exception("Missing empty ranking slots");
            arena.Round.LabSetSheep(SheepRound.MaxSheep);
            arena.Round.Tick(8);
            model.ReceiveLiveGift("CalmCell10",1,"Mia",null,"a",paid:true);
            if (arena.Round.SettlementRemaining != 10) throw new Exception("Instant gift failed to reset victory");
            Invoke("LateUpdate");
            if (!(bool)typeof(SheepArena).GetProperty("SettlementBlocked",Private).GetValue(arena))
                throw new Exception("Waiting gift allowed victory");
            arena.Round.LabSetSheep(SheepRound.StartingSheep);
            arena.Round.Force(Polarity.Catch);
            Invoke("LateUpdate");
            model.ReceiveLiveGift("ToyTrain",2,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("Toy Train",1,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("StarBoost",3,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("BounceBubble",2,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("LightDice",1,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("DarkDice",1,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("MeadowMusicBox",1,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("WaketheOwner",1,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("GiantStomp",1,"Mia",null,"a",paid:true);
            model.ReceiveLiveGift("ClawMachine",1,"Mia",null,"a",paid:true);
            Invoke("RefreshGiftRanks",true);
            const int expectedSpend = 10 + 3*500 + 3*1 + 2*10 + 2*20 + 199 + 2*3000 + 500;
            if(view.rows[0].Amount!=3543 || view.rows[3].Amount!=4520 ||
                arena.Gifts.TotalCoins!=expectedSpend || arena.Gifts.OverallTopThree().Single().Contribution!=expectedSpend)
                throw new Exception($"Mixed gift ranks failed: {view.rows[0].Amount}, {view.rows[3].Amount}, {arena.Gifts.TotalCoins}");
            model.ReceiveLiveGift("NameaSheep",3,"Leo",null,"b",paid:true);
            model.ReceiveLiveGift("RobotVacuum",2,"Leo",null,"b",paid:true);
            model.ReceiveLiveGift("StarBoost",798,"Ada",null,"c",paid:true);
            model.ReceiveLiveGift("BananaPeel",61,"Ada",null,"c",paid:true);
            model.ReceiveLiveGift("StarBoost",1,"Kai",null,"d",paid:true);
            model.ReceiveLiveGift("GiantStomp",2,"Host",null,"host");
            Invoke("RefreshGiftRanks",true);
            if (!view.rows.Select(r=>r.Id).SequenceEqual(new[]{"a","b","c","a","c","b"}) ||
                !view.rows.Select(r=>r.Amount).SequenceEqual(new long[]{3543,798,798,4520,61,30}))
                throw new Exception("Sheep gift categories, tie order or paid filter failed");
            var topReminder=view.phaseReminder.transform.parent.gameObject;
            var dial=view.clock.gameObject;
            dial.SetActive(true);
            topReminder.SetActive(true);
            Check(board,"gift-ranks",true);
            dial.SetActive(false);
            topReminder.SetActive(false);
            if(view.rows.Any(r=>!r.CoinIcon.isActiveAndEnabled || !r.CoinIcon.texture))
                throw new Exception("Missing rank coin");
            model.ReceiveLiveGift("StarBoost",800,"Kai",null,"d",paid:true);
            Invoke("RefreshGiftRanks",true);
            if(view.rows[1].Id!="d" || view.rows[2].Id!="b" || view.rows[4].Id!="c")
                throw new Exception("Independent sheep rank replacement failed");
            model.ReceiveLiveGift("ClawMachine",24691,"LongViewerName_1234567890",null,"d",paid:true);
            Invoke("RefreshGiftRanks",false);
            Invoke("AnimateRanks");
            Invoke("RefreshGiftRanks",true);
            Check(board,"gift-rank-coins",true);
            arena.Gifts.Reset();
            Invoke("RefreshGiftRanks",true);
            if(view.rows.Any(r=>r.CoinIcon.enabled || !r.Content.gameObject.activeInHierarchy ||
                r.Name.text!="-" || r.Coins.text!="" || r.Fallback.enabled || r.Photo.enabled))
                throw new Exception("Ranking placeholders did not reset");
            var clock = view.clock.gameObject;
            clock.SetActive(true);
            if(w==1920 && Environment.GetEnvironmentVariable("RECORD_SKY_GIFTS")=="1")
                RecordSkyGifts(arena,clock,view.phaseReminder.transform.parent.gameObject);
            var phases = new ToyGiftQueue();
            void SendPhase(string command)
            {
                if (!phases.Enqueue(command, 1) || phases.Dispatch(1, slot => Invoke("Schedule", slot, "Mia", "", "test")) != 1)
                    throw new Exception("Phase dispatch failed " + command);
            }
            arena.Round.LabSetSheep(250);
            foreach (string command in new[] { "EnterDay", "EnterNight", "EnterNight", "EnterDay" })
            {
                var expected = command == "EnterDay" ? Polarity.Catch : Polarity.Chase;
                var before = arena.Round.Side;
                // The settlement check above already advanced this round's clock.
                arena.Round.Tick(before == expected ? arena.Round.PhaseRemaining - 2 : 10);
                int expectedCount=arena.Round.FlockCount;
                SendPhase(command);
                if (arena.Round.FlockGiftAge != 0 || arena.Round.FlockCount != expectedCount)
                    throw new Exception("Missing immediate flock reaction " + command);
                if (arena.Round.RenewalAge!=0 || arena.Round.RenewalSide!=expected || !Field<RawImage>("skyRipple").isActiveAndEnabled)
                    throw new Exception("Missing or wrong sky gift effect " + command);
                if (before != expected)
                {
                    if (arena.Round.Side != before || arena.Round.SwitchRemaining != SheepRound.WarningSeconds)
                        throw new Exception("Missing phase countdown " + command);
                    arena.Round.Tick(1);
                    float expectedNight=before==Polarity.Catch ? 1f/SheepRound.WarningSeconds : 1-1f/SheepRound.WarningSeconds;
                    if(!Mathf.Approximately(arena.Round.NightProgress, expectedNight))
                        throw new Exception("Wrong sky transition " + command);
                    SendPhase(command);
                    if (arena.Round.FlockGiftAge != 0 || arena.Round.FlockCount != expectedCount)
                        throw new Exception("Missing repeated flock reaction " + command);
                    if (arena.Round.RenewalAge!=1 || arena.Round.RenewalSide!=expected)
                        throw new Exception("Repeated gift restarted the sweep " + command);
                    if (arena.Round.Side != before || arena.Round.SwitchRemaining != SheepRound.WarningSeconds - 1)
                        throw new Exception("Repeated gift changed countdown " + command);
                    Invoke("DrawPhaseClock", arena.Round);
                    var reminderStrip = reminder.transform.parent.gameObject;
                    reminderStrip.SetActive(true);
                    Check(reminderStrip, "countdown-" + command, save);
                    reminderStrip.SetActive(false);
                    arena.Round.Tick(SheepRound.WarningSeconds - 1);
                }
                if (before != expected && arena.Round.FlockGiftAge != SheepRound.WarningSeconds - 1)
                    throw new Exception("Mode switch replayed flock reaction " + command);
                if (arena.Round.FlockCount!=expectedCount)
                    throw new Exception("Phase gift changed flock total " + command);
                if (arena.Round.Side != expected || arena.Round.PhaseRemaining != SheepRound.PhaseSeconds || arena.Round.SwitchRemaining != 0)
                    throw new Exception("Phase gift failed " + command);
                Invoke("DrawPhaseClock", arena.Round);
                float startAngle=expected==Polarity.Catch?180f:0f;
                if(Mathf.Abs(Mathf.DeltaAngle(view.clockHand.localEulerAngles.z,startAngle))>.01f)
                    throw new Exception("Clock did not reset for "+command);
                Check(clock, "gift-" + command, save);
            }
            clock.SetActive(false);
            Invoke("RefreshGiftRanks",true);
            Invoke("ClearReceipts");
            Set("arena",null);
        }
        if(w==1920 || (w==1080 && code=="zh-CN"))
        {
            var arena=host.GetComponent<SheepArena>() ?? host.AddComponent<SheepArena>();
            Set("arena",arena);
            Set("hudRect",rect);
            Invoke("BuildAudienceEffects");
            Invoke("BuildSlotMachines");
            void Capture(string state,bool saveAll=false)
            {
                var preview=Field<Camera>("diceCamera");
                preview.Render();
                if(!preview.enabled || !Field<Text>("tableCombo").gameObject.activeSelf)
                    throw new Exception("Missing shared dice table combo");
                Check(board,state,saveAll || code=="zh-CN");
            }
            void ShowHand(int index,string name,int[] values,float age)
            {
                int spin=index==0 ? ToyGiftQueue.GainSpin : ToyGiftQueue.LossSpin;
                Invoke("QueueReceipt",spin,3,name,"dice"+index);
                Invoke("QueueSlotMachine",name,null,"dice"+index,spin);
                model.LabSetCrown(values,age);
                Set("giantLayout",1f);
                Invoke("UpdateSlotMachines",arena.Round);
                Invoke("RefreshReceipts",0f);
                var card=Field<SheepHud.Receipt[]>("machineCards")[index];
                if(!card.gift.text.Contains("×1/3") || Field<SheepHud.Receipt[]>("receipts").Any(c=>c.root.gameObject.activeSelf))
                    throw new Exception("D12 sender progress missing or duplicated");
                Invoke("ClearReceipts");
                if(Field<int>("tableStreak")!=(index==2?7:3+index))
                    throw new Exception("Wrong shared dice table combo");
            }
            model.LabStartTable(0);
            ShowHand(0,"Mia",new[]{30,30,31,55,55},.42f);
            model.LabCheckCrown(0,.42f,0);
            model.LabDrawTable(.42f);
            Capture("d12-shake");
            for(int n=1;n<=5;n++) model.LabCheckCrown(0,1.04f+(n-1)*.2912f,n);
            model.LabCheckCrown(0,3.1f,5);
            model.LabDrawTable();
            Capture("d12-combo");
            ShowHand(1,"Rainbow_123456789012345",new[]{29,30,31,32,33},1.7f);
            model.LabCheckCrown(1,1.7f,3);
            model.LabDrawTable(1.7f);
            Capture("d12-rolling");
            model.LabDrawTable();
            model.LabCheckCrown(1,3.1f,5);
            Capture("d12-pair",true);
            if(w==1920 && code=="zh-CN" && Environment.GetCommandLineArgs().Contains("-recordDice"))
            {
                Directory.CreateDirectory(Dir+"Dice");
                for(int i=0;i<120;i++)
                {
                    model.LabReplayTable(i/30f);
                    Field<Camera>("diceCamera").Render();
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active=camera.targetTexture;
                    frame.ReadPixels(new Rect(0,0,w,h),0,0);
                    frame.Apply();
                    RenderTexture.active=null;
                    File.WriteAllBytes(Dir+"Dice/"+i.ToString("D4")+".jpg",frame.EncodeToJPG(96));
                }
                model.LabReplayTable(3.1f);
            }
            model.LabStartTable(1);
            ShowHand(2,"Nia",new[]{13,13,13,13,13},3.1f);
            model.LabDrawTable();
            Capture("d12-full");
            log.WriteLine(prefix+" D12 shared table, shake, five releases, face orientation, combo and sender passed");
            Invoke("ResetSlotMachines",false);
            model.LabCloseTable();
            Set("arena",null);
        }
        Object.DestroyImmediate(label.gameObject);
        if(w==960)
        {
            Invoke("BuildPushFlights",bounds);
            var totals=Field<Text[]>("pkScore");
            var numbers=new Text[2];
            var flights=new object[2];
            for(int side=0;side<2;side++)
            {
                totals[side]=view.totals[side];
                var flight=flights[side]=Invoke("LaunchPush",side==0?-4L:4L,null,null,true);
                var number=numbers[side]=(Text)flight.GetType().GetField("Label").GetValue(flight);
                number.gameObject.SetActive(true);
            }
            foreach(var (age,state) in new[]{(.245f,"pop"),(.34f,"push")})
            for(int side=0;side<2;side++)
            {
                var flight=flights[side];
                var number=numbers[side];
                flight.GetType().GetField("Age").SetValue(flight,age);
                Invoke("DrawFlight",flight,side);
                Check(number.gameObject,state+side,save && side==1);
                if(number.cachedTextGenerator.fontSizeUsedForBestFit*number.rectTransform.localScale.x*
                    board.GetComponent<Canvas>().scaleFactor<32) Warn(state,"small "+number.text);
            }
            foreach(var number in numbers) number.gameObject.SetActive(false);
            var hands=new (int tenths,string key)[]{
                (50,"Five of a Kind"),(30,"Four of a Kind"),(25,"Full House"),(20,"Straight"),
                (18,"Three of a Kind"),(15,"Two Pair"),(12,"One Pair"),(10,"High Card")};
            for(int k=0;k<hands.Length;k++)
            {
                int side=k%2;
                var hand=hands[k];
                Invoke("ShowDiceHandBurst",side*10,numbers[side],side==0?"+30":"-30",hand.tenths,hand.key);
                var burst=Field<RawImage[]>("bonusBursts")[side*2];
                burst.rectTransform.anchoredPosition=new Vector2(side==0?-195:195,50);
                burst.material.SetFloat("_Age",.5f);
                var name=Field<Text[]>("handNames")[side*2];
                Check(burst.gameObject,"dice-hand-"+k,save && side==1);
                if(name.cachedTextGenerator.lineCount!=1) Warn("dice-hand","wrap "+name.text);
            }
            foreach(var burst in Field<RawImage[]>("bonusBursts")) if(burst) burst.gameObject.SetActive(false);
        }
        const string viewer="Mia_牧羊女_12345678901234567890";
        var cards=Field<SheepHud.Receipt[]>("receipts");
        const int rows=4;
        if(cards.Length!=rows+6) throw new Exception("Expected four left and six right receipts");
        for(int i=0;i<=cards.Length;i++)
            Invoke("QueueReceipt",3,1,"Guest"+i,"guest"+i);
        Invoke("RefreshHunterBoard",new SheepRound());
        for(int i=0;i<cards.Length;i++)
        {
            var card=cards[(i+rows)%cards.Length];
            if(!card.root.gameObject.activeSelf || card.sender.text!="Guest"+i)
                throw new Exception("Incorrect right-to-left receipt order at "+i);
        }
        Check(board,"overflow",save);
        cards[0].until=0;
        Invoke("RefreshReceipts",0f);
        if(cards[0].sender.text!="Guest"+cards.Length) throw new Exception("Left vacancy skipped waiting sender");
        Invoke("QueueReceipt",3,1,"Guest"+cards.Length,"guest"+cards.Length);
        Invoke("RefreshReceipts",0f);
        if(!cards[0].gift.text.Contains("×2")) throw new Exception("Overflow combo did not update in place");
        Invoke("ClearReceipts");
        int[] slots={5,11,15,5,3,19,19,8,3,3};
        for(int i=0;i<slots.Length;i++)
            Invoke("QueueReceipt",slots[i],i%2==0?10:999,i%2==0?"Mia":viewer,"test"+i);
        Invoke("RefreshHunterBoard",new SheepRound());
        if(cards.Any(c=>!c.root.gameObject.activeSelf)) throw new Exception("Receipt queue not populated");
        Check(board,"receipts",save);
        for(int first=0;first<ToyGiftQueue.Effects.Length;first+=cards.Length)
        {
            for(int i=0;i<cards.Length;i++)
            {
                int slot=(first+i)%ToyGiftQueue.Effects.Length;
                Invoke("ShowReceipt",cards[i],slot,(long?)9999,i%2==0?viewer:"Mia",3f,9998L);
                string expected=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{ToyGiftQueue.Effects[slot]});
                if(!cards[i].gift.text.Contains(expected))
                    throw new Exception($"Gift title mismatch for {code} slot {slot}: {cards[i].gift.text}");
            }
            Check(board,"combo"+first,save && (first==0 || w==1920));
        }
        Invoke("ClearReceipts");
        int creatorSlot=Array.IndexOf(ToyGiftQueue.Commands,"CreatorDescends");
        Invoke("QueueReceipt",creatorSlot,2,viewer,"creator");
        for(int started=0;started<=2;started++)
        {
            if(started>0) Invoke("AdvanceReceipt",creatorSlot,1);
            Invoke("RefreshReceipts",0f);
            if(cards.Any(c=>c.root.gameObject.activeSelf))
                throw new Exception("Creator sender duplicated in side dock");
            var line=(System.Collections.ICollection)Field<Array>("playback").GetValue(creatorSlot);
            if(line.Count!=(started<2 ? 1 : 0)) throw new Exception("Creator combo playback mismatch");
        }
        Check(board,"creator-no-dock",save && code=="zh-CN");
        Invoke("ClearReceipts");
        Invoke("QueueReceipt",25,3,viewer,"wake");
        Invoke("AdvanceReceipt",25,1);
        Invoke("BindDiscoReceipt",viewer);
        Invoke("PositionDiscoReceipt",new Vector3(.5f,.72f,1));
        Invoke("RefreshReceipts",0f);
        var disco=Field<SheepHud.Receipt>("discoReceipt");
        if(!disco.root.gameObject.activeSelf || disco.sender.text!=viewer ||
            !disco.gift.text.Contains("×1/3") || cards.Any(c=>c.root.gameObject.activeSelf))
            throw new Exception("WakeOwner sender missing or duplicated");
        Check(board,"disco",save);
        Invoke("PositionDiscoReceipt",Vector3.zero);
        if(disco.root.gameObject.activeSelf) throw new Exception("WakeOwner sender remained after exit");
        Invoke("ClearReceipts");
        Invoke("QueueReceipt",13,3,viewer,"A");
        Invoke("RefreshReceipts",0f);
        foreach(var card in cards) card.until=-1;
        Invoke("RefreshReceipts",0f);
        for(int i=0;i<4;i++) Invoke("QueueReceipt",21,5,"Mia","dryer"+i);
        Invoke("RefreshReceipts",0f);
        for(int n=1;n<=3;n++)
        {
            Invoke("AdvanceReceipt",13,1);
            Invoke("RefreshReceipts",9.9f);
            var current=Field<SheepHud.Receipt>("rocketReceipt");
            if(!current.root.gameObject.activeSelf || !current.gift.text.Contains($"×{n}/3") || cards.Any(c=>c.root.gameObject.activeSelf))
                throw new Exception("Rocket sender missing or duplicated");
            if(current.sender.text!=viewer || current.seconds.gameObject.activeSelf) throw new Exception("Rocket sender or timer");
            Invoke("RefreshReceipts",1.2f);
            if(current.seconds.gameObject.activeSelf) throw new Exception("Unexpected volcano timer");
            if(n==2) Check(current.root.gameObject,"rocket",save);
            Invoke("RefreshReceipts",0f);
            if(current.root.gameObject.activeSelf) throw new Exception("Stale rocket sender");
        }
        Invoke("ClearReceipts");
        if(w==960 || (code=="zh-CN" && (w==1920 || w==1080 || w==1024)))
        {
            var stage=new GameObject("Broom test");
            var arena=stage.AddComponent<SheepArena>();
            var player=new GameObject("Target").AddComponent<Adventure.Player.ThirdPersonMotor>();
            player.transform.position=Vector3.forward*4;
            typeof(Adventure.Player.ThirdPersonMotor).GetField("controller",Private).SetValue(player,player.GetComponent<CharacterController>());
            typeof(SheepArena).GetField("player",Private).SetValue(arena,player);
            typeof(SheepArena).GetField("view",Private).SetValue(arena,camera);
            Set("arena",arena);
            var light=stage.AddComponent<Light>();
            light.type=LightType.Directional;
            light.intensity=1.5f;
            Invoke("QueueReceipt",21,2,"Mia","A");
            Invoke("QueueReceipt",21,2,"Luna","B");
            var dryer=Field<SheepHud.Receipt>("dryerReceipt");
            var broomIcon=Resources.Load<Texture2D>("HunterHUD/g21");
            string broomName=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{"Sweep Sheep Away"});
            for(int i=0;i<4;i++)
            {
                typeof(SheepArena).GetMethod("BuildDryer",Private).Invoke(arena,null);
                int lost = i==1 ? 4 : i==2 ? 0 : 30;
                typeof(SheepArena).GetField("dryerAge",Private).SetValue(arena,i==3 ? 2.73f : i==1 ? 1.705f : .68f);
                typeof(SheepArena).GetField("gustApplied",Private).SetValue(arena,true);
                typeof(SheepArena).GetField("dryerLost",Private).SetValue(arena,lost);
                typeof(SheepArena).GetMethod("FrameDryer",Private).Invoke(arena,null);
                Invoke("AdvanceReceipt",21,1);
                Invoke("RefreshReceipts",0f);
                if(!dryer.root.gameObject.activeSelf || dryer.sender.text!=(i<2?"Mia":"Luna") ||
                   !dryer.gift.text.Contains(broomName) || !dryer.gift.text.Contains("×"+(i%2+1)+"/2") || cards.Any(c=>c.root.gameObject.activeSelf))
                    throw new Exception("Incorrect dryer sender");
                if (!broomIcon || !dryer.icon.isActiveAndEnabled || dryer.icon.texture != broomIcon)
                    throw new Exception("Missing broom receipt icon");
                Check(dryer.root.gameObject,"broom"+i,i==0 || code=="zh-CN");
                var loss=Field<Text>("broomLoss");
                if(loss.isActiveAndEnabled != (lost>0) || (lost>0 && loss.text!=(i==1 ? "-1" : "-10")))
                    throw new Exception("Incorrect broom loss "+i);
                if(lost>0) Check(loss.gameObject,"broom-loss"+i,false);
                typeof(SheepArena).GetMethod("ClearDryer",Private).Invoke(arena,new object[]{false});
                Invoke("RefreshReceipts",0f);
                if(loss.isActiveAndEnabled) throw new Exception("Stale broom loss");
                if(dryer.root.gameObject.activeSelf) throw new Exception("Stale dryer sender");
            }
            Invoke("ClearReceipts");
            if (w!=960)
            {
                game.SetActive(false);
                var oldPosition=camera.transform.position;
                var oldRotation=camera.transform.rotation;
                float oldFov=camera.fieldOfView;
                camera.fieldOfView=46;
                void PutArena(string key,object value)=>typeof(SheepArena).GetField(key,Private).SetValue(arena,value);
                typeof(SheepArena).GetMethod("BuildClaw",Private).Invoke(arena,null);
                var cabinet=typeof(SheepArena).GetField("cabinet",Private).GetValue(arena);
                PutArena("usingClaw",true);
                PutArena("entry",1f);
                PutArena("clawSeconds",12f);
                Invoke("BuildClawGoal");
                if(!(bool)Invoke("PlaceClawGoal",RoundStatus.Playing)) throw new Exception("Missing claw goal");
                Invoke("QueueReceipt",24,2,"Mia","A");
                Invoke("QueueReceipt",24,1,viewer,"B");
                var claw=Field<SheepHud.Receipt>("clawReceipt");
                for(int i=0;i<3;i++)
                {
                    var at=new Vector3(i==1?-10:-2.29f,.15f,8);
                    cabinet.GetType().GetMethod("Pose").Invoke(cabinet,new object[]{at,0f,0f,true,false,0f,Vector3.zero,5f,0f});
                    typeof(SheepArena).GetMethod("FrameClaw",Private).Invoke(arena,new object[]{0f});
                    typeof(SheepArena).GetMethod("PresentClaw",Private).Invoke(arena,null);
                    Size(stage.GetComponentInChildren<Canvas>(),w,h,w,h);
                    Invoke("AdvanceReceipt",24,1);
                    Invoke("RefreshClawReceipt",true);
                    if(!claw.root.gameObject.activeInHierarchy || claw.sender.text!=(i<2?"Mia":viewer) ||
                        (i<2 && !claw.gift.text.Contains($"×{i+1}/2"))) throw new Exception("Incorrect claw sender");
                    Check(claw.root.gameObject,"claw"+i,true);
                }
                PutArena("summary",1.4f);
                PutArena("clawTotal",550);
                PutArena("clawBest",125);
                typeof(SheepArena).GetMethod("PresentClaw",Private).Invoke(arena,null);
                if((bool)Invoke("PlaceClawGoal",RoundStatus.Playing) || view.count.gameObject.activeInHierarchy)
                    throw new Exception("Goal overlaps claw summary");
                Invoke("RefreshClawReceipt",false);
                // ClawShow draws the result digits directly from its atlas.
                Check(stage,"clawResult",true,(Graphic)typeof(SheepArena).GetField("clawShow",Private).GetValue(arena));
                if(claw.root.gameObject.activeSelf) throw new Exception("Stale claw sender");
                camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
                camera.fieldOfView=oldFov;
                game.SetActive(true);
            }
            Object.DestroyImmediate(player.gameObject);
            Object.DestroyImmediate(stage);
            Invoke("ClearReceipts");
        }
        if(code=="zh-CN")
        {
            var stage=new GameObject("Parcel test");
            var arena=stage.AddComponent<SheepArena>();
            typeof(SheepArena).GetField("view",Private).SetValue(arena,camera);
            Set("arena",arena);
            stage.AddComponent<Light>().type=LightType.Directional;
            var list=(System.Collections.IList)typeof(SheepArena).GetField("parcels",Private).GetValue(arena);
            var type=list.GetType().GetGenericArguments()[0];
            Invoke("QueueReceipt",23,2,"Mia","A");
            Invoke("QueueReceipt",23,3,viewer,"B");
            for(int i=0;i<3;i++)
            {
                var box=Activator.CreateInstance(type);
                var tr=new GameObject("Box").transform;
                tr.SetParent(stage.transform);
                tr.localScale=Vector3.one*3.8f;
                tr.rotation=Quaternion.Euler(15,160,0);
                type.GetField("Root").SetValue(box,tr);
                typeof(SheepArena).GetMethod("BuildTrapCarton",Private).Invoke(arena,new[]{box});
                list.Add(box);
                Invoke("AdvanceReceipt",23,1);
                var card=Field<SheepHud.Receipt[]>("parcelCards")[i];
                foreach(float x in new[]{.5f,.97f,-.2f,1.2f})
                {
                    tr.position=camera.ViewportToWorldPoint(new Vector3(x,x>1?1.15f:x<0?-.2f:.5f,w<h?22:10))-tr.TransformVector(Vector3.up*.36f);
                    Invoke("RefreshReceipts",0f);
                    if(!card.root.gameObject.activeSelf || card.sender.text!=(i<2?"Mia":viewer) ||
                       !card.gift.text.Contains(new[]{"×1/2","×2/2","×1/3"}[i]) || cards.Any(c=>c.root.gameObject.activeSelf))
                        throw new Exception("Incorrect parcel attribution");
                    foreach(var other in Field<SheepHud.Receipt[]>("parcelCards").Take(i))
                    {
                        var gap=other.root.anchoredPosition-card.root.anchoredPosition;
                        if(Mathf.Abs(gap.x)<card.root.rect.width*card.root.localScale.x &&
                           Mathf.Abs(gap.y)<card.root.rect.height*card.root.localScale.y)
                            throw new Exception("Parcel senders overlap");
                    }
                    Check(card.root.gameObject,"parcel"+i+"-"+x,true);
                    var corners=new Vector3[4];
                    foreach(var r in new[]{card.root,card.icon.rectTransform})
                    {
                        r.GetWorldCorners(corners);
                        foreach(var v in corners)
                        {
                            var pt=camera.WorldToViewportPoint(v);
                            if(pt.x<0 || pt.x>1 || pt.y<0 || pt.y>1) throw new Exception("Parcel card outside "+pt);
                        }
                    }
                }
            }
            Object.DestroyImmediate(stage);
            Invoke("RefreshReceipts",0f);
            if(Field<SheepHud.Receipt[]>("parcelCards").Any(c=>c.root.gameObject.activeSelf))
                throw new Exception("Stale parcel sender");
            Invoke("ClearReceipts");
        }
        Invoke("QueueReceipt",22,2,"Mia","A");
        Invoke("QueueReceipt",22,3,"Mia","B");
        Invoke("AdvanceReceipt",22,1);
        Invoke("RefreshReceipts",0f);
        foreach(var card in cards) card.until=-1;
        Invoke("RefreshReceipts",0f);
        Invoke("AdvanceReceipt",22,1);
        Invoke("AdvanceReceipt",22,1);
        Invoke("RefreshReceipts",0f);
        foreach(string progress in new[]{"×2/2","×1/3"})
            if(!cards.Any(c=>c.root.gameObject.activeSelf && c.gift.text.Contains(progress)))
                throw new Exception("Delayed gift lost or merged across viewers");
        Check(board,"repeat",save);
        Invoke("ClearReceipts");
        Invoke("QueueReceipt",4,2,"A","first");
        Invoke("DispatchReceipt",4,1);
        Invoke("DispatchReceipt",4,1);
        Invoke("QueueReceipt",4,10,"B","second");
        Invoke("DispatchReceipt",4,10);
        Invoke("AdvanceReceipt",4,10);
        Invoke("AdvanceReceipt",4,1);
        Invoke("RefreshReceipts",0f);
        if(!cards.Any(c=>c.sender.text=="B" && c.gift.text.Contains("×10/10")) ||
           !cards.Any(c=>c.sender.text=="A" && c.gift.text.Contains("×1/2")))
            throw new Exception("Pillow previews reordered sender attribution");
        Invoke("ClearReceipts");
        for(int copy=0;copy<3;copy++)
        {
            Invoke("QueueReceipt",11,1,"Mia","same");
            Invoke("DispatchReceipt",11,1);
            Invoke("RefreshReceipts",0f);
        }
        if(cards.Count(c=>c.root.gameObject.activeSelf)!=1 || !cards[0].gift.text.Contains("×3/3"))
            throw new Exception("Repeated single gifts did not update in place");
        for(int slot=0;slot<ToyGiftQueue.Effects.Length;slot++)
        {
            Invoke("ClearReceipts");
            Invoke("QueueReceipt",slot,3,"Mia","single");
            Invoke("DispatchReceipt",slot,1);
            // Creator advances when the intro hands off to the in-game effect.
            if(slot is not (2 or 5 or 6 or 11 or 12 or 20 or 27 or 28)) Invoke("AdvanceReceipt",slot,1);
            Invoke("RefreshReceipts",slot==13?9f:0f);
            if (slot == 2) Check(board,"named-wolf",save);
            if (slot is 7 or 8) Check(board,ToyGiftQueue.Commands[slot],save);
            if(slot == creatorSlot || slot is 14 or ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin or 21 or 23 or 24 or 25) continue; // Checked separately above.
            if(cards.Append(Field<SheepHud.Receipt>("rocketReceipt")).Count(c=>c.root.gameObject.activeSelf && c.gift.text.Contains("×1/3"))!=1)
                throw new Exception("Missing or duplicate playback for "+ToyGiftQueue.Effects[slot]);
        }
        Invoke("ClearReceipts");
        Invoke("RefreshReceipts",0f);
        var intake = Field<ToyGiftQueue>("giftQueue");
        // The rank replay above also sends flock gifts in Chinese.
        var clearStreaks = typeof(ToyGiftQueue).GetMethod("ClearFlockStreaks",Private);
        clearStreaks.Invoke(intake,null);
        void Send(int slot, int count, string name)
        {
            if (!intake.Enqueue(ToyGiftQueue.Commands[slot],count,name,null,name))
                throw new Exception("Preview gift rejected");
            Invoke("QueueReceipt",slot,count,name,name);
        }
        void Expect(string name,int target)
        {
            var card=cards.Single(c=>c.root.gameObject.activeSelf && c.sender.text==name);
            string template=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{"Special effect at {0} combo"});
            string expected=code=="zh-CN" ?  $"{target}连击有特殊效果" : string.Format(template,target);
            if(!card.nextEffect.gameObject.activeSelf || card.nextTarget!=target || card.nextEffect.text!=expected)
                throw new Exception("Wrong next combo for "+name+" "+card.nextEffect.text);
        }
        Send(5,1,"Eva");
        Send(6,1,"Test viewer");
        Send(2,1,"Ann");
        Send(2,10,"Lee");
        Send(2,20,"Leo");
        Send(3,1,viewer);
        Invoke("RefreshReceipts",0f);
        Expect("Eva",10);
        Expect("Test viewer",10);
        Expect("Ann",10);
        Expect("Lee",20);
        if (cards.Single(c=>c.root.gameObject.activeSelf && c.sender.text=="Leo").nextEffect.gameObject.activeSelf)
            throw new Exception("Thunder wolf is the final tier");
        if (cards.Any(c=>c.root.gameObject.activeSelf && c.sender.text==viewer && c.nextEffect.gameObject.activeSelf))
            throw new Exception("Unexpected bubble combo hint");
        Check(board,"next-effect",save);
        Send(11,1,"Max");
        Invoke("RefreshReceipts",0f);
        Expect("Eva",10);
        Expect("Max",50);
        Send(5,49,"Eva");
        Invoke("RefreshReceipts",0f);
        Expect("Eva",100);
        Expect("Max",50);
        Check(board,"personal-combo",save);
        Invoke("ClearReceipts");
        Send(2,30,"Sky");
        Send(3,10,"Ocean");
        Invoke("RefreshReceipts",0f);
        if (cards.Any(c=>c.root.gameObject.activeSelf && c.sender.text=="Ocean" && c.nextEffect.gameObject.activeSelf))
            throw new Exception("Unexpected bubble combo hint");
        Send(3,9,"Ocean");
        Invoke("RefreshReceipts",0f);
        if (cards.Any(c=>c.root.gameObject.activeSelf && c.sender.text=="Ocean" && c.nextEffect.gameObject.activeSelf))
            throw new Exception("Unexpected bubble combo hint");
        Send(3,1,"Ocean");
        clearStreaks.Invoke(intake,null);
        Send(5,100,"Light");
        Invoke("RefreshReceipts",0f);
        if(cards.Any(c=>c.root.gameObject.activeSelf && c.nextEffect.gameObject.activeSelf))
            throw new Exception("Max combo retained a preview");
        Invoke("ClearReceipts");
        Invoke("RefreshReceipts",0f);
        Invoke("SetSettlementVisible",true);
        if (view.commentCommand.isActiveAndEnabled) throw new Exception("KICK guide during countdown "+prefix);
        Canvas.ForceUpdateCanvases();
        foreach(bool full in new[]{true,false})
        {
            if (view.flockTarget.text != "/ " + SheepRound.MaxSheep) throw new Exception("HUD target mismatch");
            view.count.text=full?SheepRound.MaxSheep.ToString():"0";
            Set("struckSecond",10);
            Invoke("DrawSettlement",9.35f,full,false);
            Check(board,full?"full-rule":"empty-rule",save);
            Set("struckSecond",3);
            Invoke("DrawSettlement",2.65f,full,true);
            Check(board,full?"victory":"defeat",save);
            if ((code is "ar" or "he") && Field<Text>("appeal").cachedTextGenerator.lineCount != 1)
                Warn("countdown", "RTL gift prompt wrapped: " + Field<Text>("appeal").text);
        }
        Invoke("SetSettlementVisible",false);
        if (!view.commentCommand.isActiveAndEnabled) throw new Exception("KICK guide not restored "+prefix);
        Object.DestroyImmediate(Field<Material>("countdownInk"));
        Object.DestroyImmediate(Field<AudioClip>("countdownSlam"));
        Object.DestroyImmediate(host);
        Object.DestroyImmediate(board);
    }

    static void CheckForestGrowth()
    {
        var host=new GameObject("Growth test");
        host.SetActive(false);
        int saved=SheepRound.MaxSheep;
        try
        {
            var model=host.AddComponent<SheepArena>();
            var radius=typeof(SheepArena).GetMethod("FlockRadius",BindingFlags.Instance|BindingFlags.NonPublic);
            typeof(SheepArena).GetField("unitSize",Private).SetValue(model,.6f);
            float R(int n)=>(float)radius.Invoke(model,new object[]{n});
            SheepRound.SetGoal(2999);
            if (SheepRound.MaxSheep != 3000) throw new Exception("Minimum goal");
            SheepRound.SetGoal(20001);
            if (SheepRound.MaxSheep != 20000) throw new Exception("Unreachable saved goal");
            foreach(int goal in new[]{3000,5000,11500,12345,20000})
            {
                SheepRound.SetGoal(goal);
                float cap = 5f + (goal - 3000) / 6800f;
                double Growth(int n) => Math.Log(1 + (n - 1) / 500.0);
                double opening = .3 + (cap - .3) * Growth(SheepRound.StartingSheep) / Growth(goal);
                double doubled = Math.Min(cap, 2 * opening);
                // Reference radii at 2500 for the smooth 50-sheep doubling curve.
                double expected = goal switch
                {
                    3000 => 4.7290340,
                    5000 => 4.3546450,
                    11500 => 4.2294825,
                    12345 => 4.2466413,
                    20000 => 4.4982994,
                    _ => throw new Exception("Missing growth reference")
                };
                if(R(-2)!=0 || R(0)!=0 || R(1)!=.3f || Math.Abs(R(SheepRound.StartingSheep)-opening)>.0001 ||
                    Math.Abs(R(50)-doubled)>.0001 || Math.Abs(R(2500)-expected)>.0001 ||
                    R(goal-1)>=cap || Mathf.Abs(R(goal)-cap)>.0001f || R(goal+1)!=R(goal)) throw new Exception("Ball growth mismatch at goal "+goal);
                var round=new SheepRound();
                round.TryStart(0);
                round.LabSetSheep(goal-1);
                if(round.SettlementRemaining>0) throw new Exception("Early settlement");
                round.LabSetSheep(goal);
                if(round.SettlementRemaining<=0) throw new Exception("Missing settlement");
                round.LabSetSheep(int.MaxValue);
                if(round.SheepCount!=int.MaxValue || round.TryCatch()) throw new Exception("Score overflow");
                round.Tick(8);
                round.Tick(24,true);
                if(round.SettlementRemaining!=10) throw new Exception("Gift did not restart victory");
                round.Tick(9.9f);
                round.Tick(1,true);
                round.Tick(9);
                if(round.SettlementRemaining!=1 || round.IsComplete) throw new Exception("Late gift lost");
                round.LabSetSheep(goal+500);
                if(round.SheepCount!=goal+500 || round.SettlementRemaining!=1) throw new Exception("Lost surplus");
                round.LabSetSheep(goal-1);
                if(round.SettlementRemaining!=0) throw new Exception("Victory not interrupted");
            }
        }
        finally { SheepRound.SetGoal(saved); Object.DestroyImmediate(host); }
    }

    static void CheckDiceScores()
    {
        var award=typeof(SheepHud).GetMethod("DiceAward",Static);
        for(int roll=0;roll<7776;roll++)
        {
            int n=roll;
            var faces=new int[5];
            for(int i=0;i<5;i++,n/=6) faces[i]=n%6;
            var groups=faces.GroupBy(x=>x).Select(g=>g.Count()).OrderByDescending(x=>x);
            int multiplier=string.Concat(groups) switch
            {
                "5"=>50,"41"=>30,"32"=>25,"311"=>18,"221"=>15,"2111"=>12,
                _=>faces.Max()-faces.Min()==4 ? 20 : 10
            };
            int original=Mathf.Clamp((int)Math.Round(faces.Sum(x=>2+x)*multiplier/10.0, MidpointRounding.AwayFromZero),20,45);
            int expected=(int)Math.Round(original*2.0/3.0, MidpointRounding.AwayFromZero);
            var result=((int,int,int,int,string))award.Invoke(null,faces.Cast<object>().ToArray());
            string hand=multiplier switch
            {
                50=>"Five of a Kind",30=>"Four of a Kind",25=>"Full House",20=>"Straight",
                18=>"Three of a Kind",15=>"Two Pair",12=>"One Pair",_=>"High Card"
            };
            var matches=faces.GroupBy(x=>x).Where(g=>g.Count()>1)
                .OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).Select(g=>1<<g.Key).ToArray();
            int primary=multiplier==20 ? 63 : matches.ElementAtOrDefault(0);
            if(result.Item3!=primary || result.Item4!=matches.ElementAtOrDefault(1))
                throw new Exception("Dice highlight groups "+roll);
            if(result.Item1!=expected || result.Item2!=multiplier || result.Item5!=hand) throw new Exception("Dice roll "+roll);
        }
        log.WriteLine("7776 five-dice outcomes and highlight groups passed at 2/3 payout");
    }

    static void CheckSlotScores()
    {
        log.WriteLine(SheepHud.LabCrownBalance());
        var roll=typeof(SheepHud).GetMethod("RollSlot",Static);
        var machine=Activator.CreateInstance(roll.GetParameters()[0].ParameterType);
        void Require(bool ok,string label) { if (!ok) throw new Exception(label); }
        var waveType = typeof(SheepArena).GetNestedType("SlotWave", BindingFlags.NonPublic);
        var wave = Activator.CreateInstance(waveType);
        int Pending(int delta, float age)
        {
            waveType.GetField("Delta",Private).SetValue(wave,delta);
            waveType.GetField("Age",Private).SetValue(wave,age);
            return (int)waveType.GetProperty("Pending",Private).GetValue(wave);
        }
        var portal = Resources.Load<Shader>("ToyDash/SlotPortal");
        var lights = Resources.Load<Shader>("ToyDash/SpinLights");
        Require(lights && lights.isSupported && !ShaderUtil.ShaderHasError(lights),"Spin light shader");
        Require(portal && portal.isSupported && !ShaderUtil.ShaderHasError(portal),"Slot portal shader");
        Require(Pending(-500,-.1f)==-500 && Pending(500,-.1f)==500,"No transfer while portal opens");
        Require(Pending(500,.54f)==500 && Pending(500,.56f) is >0 and <500,"Slot arrival timing");
        foreach (int n in new[]{1,2,10,300,500})
        {
            float end = .32f + (n-1)*(.85f/n + .00065f);
            Require(Pending(n,end-.0001f)==1 && Pending(n,end+.0001f)==0,"Slot last arrival");
            Pending(-n,0);
            Require(Mathf.Approximately((float)waveType.GetProperty("End",Private).GetValue(wave),end),"Slot loss duration");
        }
        Require(Pending(-10,0f)==-9 && Pending(-10,.45f) is >-10 and <0,"Slot departure timing");
        Require(Pending(500,2f)==0 && Pending(-500,2f)==0,"Slot flight completion");
        Require(Pending(500,.5f)+Pending(-500,.5f)>0,"Overlapping slot waves");
        log.WriteLine("Slot arrival, departure, completion and overlap passed");
        var round = new SheepRound();
        round.TryStart(0);
        Require(SheepRound.PhaseSeconds==180 && round.SheepCount==10 && round.PhaseRemaining==SheepRound.PhaseSeconds && round.Side==Polarity.Catch,"Initial day");
        round.Tick(SheepRound.PhaseSeconds-SheepRound.WarningSeconds);
        Require(round.SwitchRemaining==3 && !round.TryCatch(),"Natural warning");
        round.Tick(3);
        Require(round.PhaseRemaining==SheepRound.PhaseSeconds && round.Side==Polarity.Chase && round.SheepCount==10,"Natural night");
        Require(round.TryTakeHit() && round.TryTakeHit() && round.SheepCount==10,"No daytime pickups, no wolf losses");
        round.Tick(SheepRound.PhaseSeconds);
        Require(round.Side==Polarity.Catch && round.Status==RoundStatus.Playing,"No defeat");
        foreach (var side in new[]{Polarity.Catch,Polarity.Chase})
        {
            round.Force(side);
            round.Push(100000,0);
            round.Tick(12);
            Require(round.Side==side && round.PhaseRemaining==SheepRound.PhaseSeconds-12,"No PK override");
            roll.Invoke(null,new object[]{machine,round});
            long points=(long)machine.GetType().GetField("Points",Private).GetValue(machine);
            Require(points==(side==Polarity.Catch?6000:-6000),"Full slot");
            var kind = machine.GetType().GetField("Slot",Private);
            long Value(string key) => (long)machine.GetType().GetField(key,Private).GetValue(machine);
            foreach (int spin in new[]{ToyGiftQueue.GainSpin,ToyGiftQueue.LossSpin})
            {
                kind.SetValue(machine,spin);
                int sign = spin == ToyGiftQueue.GainSpin ? -1 : 1;
                Require(SheepHud.LabGiftPrice(spin)==299,"Spin price");
                for (int i=0;i<128;i++)
                {
                    roll.Invoke(null,new object[]{machine,round});
                    var faces=(int[])machine.GetType().GetField("Faces",Private).GetValue(machine);
                    Require(faces.Length==5 && faces.All(f=>f>=0 && f<12),"Invalid D12 face");
                    int[] values=faces.Select(f=>CrownDie.Values[f]).ToArray();
                    var runs=values.GroupBy(x=>x).Select(g=>g.Count()).OrderByDescending(n=>n).ToArray();
                    int tenths=runs[0] switch
                    {
                        5=>50,4=>30,3=>runs[1]==2?25:18,2=>runs[1]==2?15:12,
                        _=>values.Max()-values.Min()==4?20:10
                    };
                    Require(Value("Points")*sign is >=260 and <=325,"D12 price range");
                    Require(Value("Points")*sign==(values.Sum()*tenths+5)/10,"D12 multiplier");
                }
                Require(round.Side==side && round.PhaseRemaining==SheepRound.PhaseSeconds-12,"Spin changed phase");
            }
            kind.SetValue(machine,14);
            int beforeFlip=round.SheepCount;
            round.ReversePhase();
            round.Tick(1);
            Require(round.SwitchRemaining==2 && !round.TryTakeHit() && !round.TryCatch(),"Frozen");
            round.ReversePhase();
            Require(round.Side==side && round.PhaseRemaining==SheepRound.PhaseSeconds-12,"Counter slot");
            round.ReversePhase();
            round.Tick(3);
            Require(round.Side!=side && round.PhaseRemaining==SheepRound.PhaseSeconds && round.SheepCount==beforeFlip,"Slot flip");
        }
        round.LabSetSheep(SheepRound.MaxSheep);
        round.Tick(4);
        round.LabSetSheep(SheepRound.MaxSheep+500);
        Require(round.SettlementRemaining==6,"Extra sheep do not reset victory");
        round.LabSetSheep(SheepRound.MaxSheep-1);
        Require(round.SettlementRemaining==0,"Victory interrupted");
        round.LabSetSheep(SheepRound.MaxSheep+200);
        round.ReversePhase();
        round.Tick(10);
        Require(round.Status==RoundStatus.Cleared,"Victory");
        log.WriteLine("Day/night, slot reversal, starting flock, overflow and victory passed");
    }

    public static void RunCreator()
    {
        if(!Application.isBatchMode) throw new Exception("Batch mode required");
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        camera=new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color32(40,80,91,255);
        CheckCreator();
        Debug.Log("Creator sheep and wolf checks passed");
    }

    static void CheckCreator()
    {
        Language("Initialize","zh-CN");
        var creator = new GameObject("Creator checks");
        try { creator.AddComponent<SheepArena>().LabCheckCreator(camera, Dir); }
        finally { Object.DestroyImmediate(creator); }
    }

    public static void Run()
    {
        if(!Application.isBatchMode) throw new Exception("Batch mode required");
        Directory.CreateDirectory(Dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        camera=new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color32(40,80,91,255);
        using var writer=new StreamWriter(Dir+"checks.txt");
        log=writer;
        volcanoOnly=Environment.GetCommandLineArgs().Contains("-volcanoOnly");
        panelOnly=Environment.GetCommandLineArgs().Contains("-giftPanelOnly");
        if (!panelOnly) CheckGiftModels();
        CheckLayouts();
    }

    static void CheckGiftModels()
    {
        var quake = new GameObject("Volcano World");
        try { quake.AddComponent<SheepArena>().LabCheckQuake(camera,Dir); }
        finally { Object.DestroyImmediate(quake); }
        log.WriteLine("Volcano World passed: instant warning, matching radius, dodge, old vent and 10 eruptions");
        if (volcanoOnly) return;
        CheckCreator();
        log.WriteLine("Creator portrait, nickname and restoration passed");
        var dryerStage = new GameObject("Broom sweep");
        try { dryerStage.AddComponent<SheepArena>().LabCheckDryer(camera,Dir); }
        finally { Object.DestroyImmediate(dryerStage); }
        log.WriteLine("Broom contact, outward sweep, return, count, resume and empty flock passed");
        var courier = new GameObject("Courier checks");
        try { courier.AddComponent<SheepArena>().LabCheckCouriers(camera, Dir); }
        finally { Object.DestroyImmediate(courier); }
        log.WriteLine("Courier arrivals and counts passed");
        CheckForestGrowth();
        log.WriteLine("Goal-relative logarithmic growth and 3000/5000/12345/20000 goals, cap, late gifts and countdown restart passed");
        var probe = new GameObject("Flock intro checks");
        probe.SetActive(false);
        try { probe.AddComponent<SheepHud>().LabCheckFlockIntros(); }
        finally { Object.DestroyImmediate(probe); }
        log.WriteLine("Flock intros passed: single interaction only, both sides, no carryover, original counts");
        CheckDiceScores();
        var peelProbe = new GameObject("Peel checks");
        peelProbe.SetActive(false);
        try { peelProbe.AddComponent<SheepArena>().LabCheckPeelContact(); }
        finally { Object.DestroyImmediate(peelProbe); }
        log.WriteLine("Peel contact passed: flock edge, miss, airborne, 12 full-ball directions, empty flock and feet");
        var clawProbe = new GameObject("Claw limits");
        clawProbe.SetActive(false);
        var clawArena = clawProbe.AddComponent<SheepArena>();
        clawArena.LabCheckGiftBudgets();
        log.WriteLine("Gift splits and ocean rewards passed");
        clawArena.LabCheckNaming();
        log.WriteLine("Named wolf: empty flock, dodge, recoil and three bites across both phases passed. Legacy naming: 1/5/10/30 tiers, batch parity, separate expiry, 50 slots, oldest replacement and renewal");
        var clawTarget = typeof(SheepArena).GetMethod("ClawTarget",Private);
        int Grab(int total,int locked,bool gold,int room=4000) =>
            (int)clawTarget.Invoke(clawArena,new object[]{total,locked,gold,room});
        {
            var rollTarget=typeof(SheepArena).GetMethod("RollClawTarget",Private);
            int previous=0;
            for (int i=0; i<1000; i++)
            {
                rollTarget.Invoke(clawArena,null);
                int result=Grab(0,0,true);
                if (result<400 || result>600 || result==previous || 250+Grab(250,160,true)!=result)
                    throw new Exception($"Invalid claw totals {previous}, {result}");
                previous=result;
            }
            for (int total=0; total<=250; total++)
            for (int locked=0; locked<=160; locked++)
                if (Grab(total,locked,false)!=Math.Min(locked,250-total) || total+Grab(total,locked,true)!=previous)
                    throw new Exception($"Invalid claw range {total}, {locked}");
            if (Grab(0,0,true,7)!=7 || Grab(0,12,false,3)!=3)
                throw new Exception("Claw bounds or remaining capacity");
        }
        Object.DestroyImmediate(clawProbe);
        log.WriteLine("Claw target passed: normal cap 250, round total 400-600, no consecutive repeats, remaining capacity");
        CheckSlotScores();
        var due = typeof(SheepArena).GetMethod("ClonesDue", Static);
        foreach (float age in new[] { 0f, .999f, 1f, 1.999f, 2f, 3f, 19f })
            if ((int)due.Invoke(null, new object[]{age}) != Math.Min(3, 1 + (int)age))
                throw new Exception("Incorrect shadow clone cadence at " + age);
        log.WriteLine("Shadow clone cadence passed (0-2 seconds, three total)");
        var delivery = typeof(SheepArena).GetMethod("ScoreCloneDelivery", Static);
        var giftType = typeof(SheepArena).GetNestedType("GiftEffect", BindingFlags.NonPublic);
        foreach (bool dark in new[]{false,true})
        {
            var round = new SheepRound();
            round.TryStart(0);
            if(dark) round.Force(Polarity.Chase);
            var gift = Activator.CreateInstance(giftType);
            giftType.GetField("DarkClones", Private).SetValue(gift, dark);
            int initial = round.SheepCount;
            for (int i = 1; i <= 4; i++)
            {
                if (i == 2) typeof(SheepRound).GetProperty("Side").SetValue(round, dark ? Polarity.Catch : Polarity.Chase);
                delivery.Invoke(null, new object[]{round,gift,10});
                int expected = dark && i < 3 ? 0 : Math.Min(30, 10*i);
                if (round.SheepCount != initial + expected) throw new Exception("Incorrect clone delivery " + i);
            }
        }
        log.WriteLine("Shadow clone handoff passed: 3 x 10, dark deferred, switch and duplicate");
        var parcelType = typeof(SheepArena).GetNestedType("Parcel", BindingFlags.NonPublic);
        var scoreParcel = typeof(SheepArena).GetMethod("ScoreParcel", Static);
        foreach (int start in new[]{0,-1})
        foreach (var (packed, room, expected) in new[]{(0,2000,0),(174,2000,0),(175,2000,500),(175,8,500)})
        {
            var test = new SheepRound();
            test.TryStart(start);
            test.LabSetSheep(SheepRound.MaxSheep-room);
            int before = test.SheepCount;
            var box = Activator.CreateInstance(parcelType);
            parcelType.GetField("Packed").SetValue(box, packed);
            scoreParcel.Invoke(null,new[]{test,box});
            typeof(SheepRound).GetProperty("Side").SetValue(test,start==0 ? Polarity.Chase : Polarity.Catch);
            scoreParcel.Invoke(null,new[]{test,box});
            if (test.SheepCount-before != expected || (int)parcelType.GetField("Points").GetValue(box) != expected)
                throw new Exception($"Parcel settlement failed: {start}, {packed}, {room}");
        }
        log.WriteLine("Parcel scoring passed: both modes, empty/partial/full, overflow and duplicate after switch");
    }

    static void CheckLayouts()
    {
        var codes=Resources.Load<TextAsset>("GameLanguages").text.Split('\n')[0].Trim().Split('\t');
        codes=codes.OrderByDescending(code=>code=="zh-CN").ToArray();
        foreach(var (w,h) in new[]{(1920,1080),(960,540),(1024,768),(2560,1080),(1080,1920),(1366,768),(2560,1440)})
        {
            var target=new RenderTexture(w,h,24);
            camera.targetTexture=target;
            frame=new Texture2D(w,h,TextureFormat.RGB24,false);
            if (!panelOnly && !volcanoOnly)
            {
                CheckPreyClone(w,h);
                CheckSpeakerFlights(w,h);
            }
            foreach(var code in codes)
            {
                Language("Initialize",code);
                Replay(code,w,h);
                Object.DestroyImmediate((Font)Lang.GetField("font",Static).GetValue(null));
                log.Flush();
            }
            camera.targetTexture=null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(frame);
            log.WriteLine($"Complete {w}x{h}, {codes.Length} locales, cumulative {passes} checks, {issues} warnings");
            log.Flush();
        }
        if(issues>0) throw new Exception($"Review {issues} display warnings in {Dir}checks.txt");
        Debug.Log($"Gift display complete {passes} checks {issues} warnings");
    }
}
