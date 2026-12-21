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
            if(!t.text.Contains("<color") && t.cachedTextGenerator.characterCountVisible<t.text.Length)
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
            for(int i=0;i<9;i++) credit.Invoke(arena,new object[]{gift,2,head-Vector3.up*.9f});
            if(arena.Round.SheepCount!=before || board.GetComponentsInChildren<RawImage>().Length!=0)
                throw new Exception("Prey clone credited before handoff");
            credit.Invoke(arena,new object[]{gift,2,head-Vector3.up*.9f});
            var icons=board.GetComponentsInChildren<RawImage>();
            if(icons.Length!=20 || icons.Any(x=>!x.texture || x.uvRect.x!=0) || arena.Round.SheepCount!=before+20)
                throw new Exception("Prey clone must show one positive icon per credited sheep");
            var icon=icons[0];
            prefix=$"prey-{w}x{h}";
            Check(board,"cloneCatch",true,icon);
            foreach(var caught in icons) caught.gameObject.SetActive(false);
            var origin = new Vector3(Screen.width*.37f,Screen.height*.5f,5);
            typeof(SheepArena).GetMethod("FlyGiftSheep",Private).Invoke(arena,
                new object[]{origin,true,1,head});
            var loss=board.GetComponentsInChildren<RawImage>().Single();
            if(loss.texture!=icon.texture || loss.texture!=Resources.Load<Texture2D>("ForestSheep") || loss.uvRect!=new Rect(0,0,1,1) ||
                board.GetComponentsInChildren<Text>().Single().text!="-1")
                throw new Exception("A lost sheep must use the white portrait and a negative amount");
            Check(board,"white-loss",true,loss);
        }
        finally { Object.DestroyImmediate(host); Object.DestroyImmediate(board); }
    }

    static void CheckWakeRain(int w,int h)
    {
        var board=new GameObject("Toy Dash Canvas",typeof(RectTransform),typeof(Canvas));
        var host=new GameObject("Wake rain check");
        host.SetActive(false);
        var ball=new GameObject("Moving target");
        try
        {
            Size(board.GetComponent<Canvas>(),w,h,1280,720);
            var arena=host.AddComponent<SheepArena>();
            var type=typeof(SheepArena);
            var field=type.GetField("disco",Private);
            var stage=host.AddComponent(field.FieldType);
            field.SetValue(arena,stage);
            type.GetField("view",Private).SetValue(arena,camera);
            type.GetField("ball",Private).SetValue(arena,ball.transform);
            ball.transform.position=camera.ViewportToWorldPoint(new Vector3(.5f,.2f,7));
            var age=field.FieldType.GetField("age",Private);
            var update=type.GetMethod("UpdateCatchPops",Private);
            var launch=type.GetMethod("LaunchDiscoSheep",Private);
            for(int batch=0;batch<7;batch++)
                launch.Invoke(arena,new object[]{batch*1000/60,(batch+1)*1000/60,1.65f+.15f*batch});
            var icons=board.GetComponentsInChildren<RawImage>();
            if(icons.Length!=116 || icons.Any(x=>x.rectTransform.anchorMin.y<=1) ||
               icons.Min(x=>x.rectTransform.anchorMin.x)>.04f || icons.Max(x=>x.rectTransform.anchorMin.x)<.96f)
                throw new Exception("Wake rain must span the top edge");
            age.SetValue(stage,1.6f);
            update.Invoke(arena,null);
            prefix=$"wake-{w}x{h}";
            Check(board,"rain",true,icons[16]);
            var goal=new Vector2(.68f,.28f);
            ball.transform.position=camera.ViewportToWorldPoint(new Vector3(goal.x,goal.y,7));
            age.SetValue(stage,2.549f);
            update.Invoke(arena,null);
            var last=board.GetComponentsInChildren<RawImage>();
            if(last.Length!=16 || last.Any(x=>Vector2.Distance(x.rectTransform.anchorMin,goal)>.005f))
                throw new Exception("Wake rain missed moving ball");
            age.SetValue(stage,2.6f);
            update.Invoke(arena,null);
            if(board.GetComponentsInChildren<RawImage>().Length!=0) throw new Exception("Wake rain did not clear");
        }
        finally { Object.DestroyImmediate(host); Object.DestroyImmediate(board); Object.DestroyImmediate(ball); }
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
        if (w == 1920)
        {
            // The exported test player has no EditorOnly scene placeholder.
            Set("giftPanel", null);
            Invoke("BuildGiftPanel");
            var lab = Field<GameObject>("giftPanel");
            lab.SetActive(true);
            Invoke("RefreshGiftLabels");
            Check(lab, "gift-lab", true);
            foreach (int slot in new[]{7,8})
            {
                // Dice and wheel gifts share effect titles. Select the actual dice command.
                var command = (string)Lang.GetMethod("T",Static).Invoke(null,new object[]{ToyGiftQueue.Commands[slot]});
                var tile = lab.GetComponentsInChildren<Button>().Single(b=>b.name==ToyGiftQueue.Effects[slot] &&
                    b.GetComponentsInChildren<Text>().Any(t=>t.text==command));
                tile.onClick.Invoke();
                if (!tile.interactable || Field<Text>("giftTotal").text!="30" ||
                    !Field<Text>("giftSummary").text.Contains((string)Lang.GetMethod("T",Static).Invoke(null,new object[]{ToyGiftQueue.Effects[slot]})))
                    throw new Exception("Gift panel selection failed for "+ToyGiftQueue.Commands[slot]);
                Check(lab,"selected-"+ToyGiftQueue.Commands[slot],code=="zh-CN");
            }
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
        foreach(var key in new[]{"Banana Peel","Star Accelerator"})
        {
            reward.text=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{key});
            Check(reward.gameObject,"like-"+key,save);
        }
        reward.gameObject.SetActive(false);
        Set("sideLabel",label);
        view.ConfigureFlockGoal();
        Invoke("BindPhaseClock",view);
        Language("ApplyRoot",board,"ToyDash_Playtest");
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
        var phase=new SheepRound();
        phase.TryStart(0);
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
            var strip=view.phaseReminder.transform.parent;
            var reminder=Field<Text>("phaseReminder");
            if(strip.GetComponent<Graphic>() || (phase.SwitchRemaining>0)!=(reminder.text.Contains("<size=") && !reminder.text.Contains("<size=78>")))
                throw new Exception("Incorrect phase reminder styling "+prefix);
            Check(strip.gameObject,"transition-"+side,false);
            phase.Force(side);
            phase.Tick(SheepRound.PhaseSeconds-SheepRound.WarningSeconds);
            for(int second=(int)SheepRound.WarningSeconds;second>0;second--)
            {
                Invoke("DrawPhaseClock",phase);
                if(!reminder.enabled || !reminder.text.Contains(">"+second+"</size>"))
                    throw new Exception("Incorrect countdown "+prefix);
                Check(strip.gameObject,"countdown-"+side+"-"+second,code=="zh-CN" && w==1920);
                phase.Tick(1);
            }
            Invoke("DrawPhaseClock",phase);
            if(!reminder.text.Contains("<size=78>") || phase.Side==side) throw new Exception("Stale countdown "+prefix);
        }
        var sky=Field<RectTransform>("skyLayer");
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
        if (!view.commentCommand.text.Contains("add</color>") ||
            view.commentEffect.text!=(string)Lang.GetMethod("T",Static).Invoke(null,new object[]{"to add sheep or wolves"}))
            throw new Exception("Incorrect add guide "+prefix);
        Check(view.gameObject,"empty-hud", w==960 || code=="zh-CN");
        view.clock.gameObject.SetActive(false);
        view.phaseReminder.transform.parent.gameObject.SetActive(false);
        Invoke("BuildSpectacleToast");
        Invoke("ShowSpectacleToast",13,"Mia_直播_Test");
        var rainToast = Field<Text>("spectacleToast");
        Check(rainToast.gameObject,"bomb-rain-warning",save);
        rainToast.gameObject.SetActive(false);
        Invoke("BuildReceiptDocks",view);
        if(code=="zh-CN" && (w==1920 || w==1080))
        {
            var arena=host.AddComponent<SheepArena>();
            Set("arena",arena);
            arena.Round.TryStart(0);
            Invoke("BindRanks",view);
            Invoke("RefreshGiftRanks",true);
            if(view.rows.Any(r=>!r.Content.gameObject.activeInHierarchy || r.Name.text!="-" || r.CoinIcon.enabled))
                throw new Exception("Missing empty ranking slots");
            model.ReceiveLiveGift("CalmCell10",1,"Mia",null,"a",paid:true);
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
            const int expectedSpend = 10 + 3*500 + 3*1 + 2*10 + 2*30 + 199 + 2*3000 + 500;
            if(view.rows[0].Amount!=3553 || view.rows[3].Amount!=4530 ||
                arena.Gifts.TotalCoins!=expectedSpend || arena.Gifts.OverallTopThree().Single().Contribution!=expectedSpend)
                throw new Exception($"Mixed gift ranks failed: {view.rows[0].Amount}, {view.rows[3].Amount}, {arena.Gifts.TotalCoins}");
            model.ReceiveLiveGift("NameaSheep",3,"Leo",null,"b",paid:true);
            model.ReceiveLiveGift("RobotVacuum",2,"Leo",null,"b",paid:true);
            model.ReceiveLiveGift("StarBoost",598,"Ada",null,"c",paid:true);
            model.ReceiveLiveGift("BananaPeel",61,"Ada",null,"c",paid:true);
            model.ReceiveLiveGift("StarBoost",1,"Kai",null,"d",paid:true);
            model.ReceiveLiveGift("GiantStomp",2,"Host",null,"host");
            Invoke("RefreshGiftRanks",true);
            if (!view.rows.Select(r=>r.Id).SequenceEqual(new[]{"a","b","c","a","c","b"}) ||
                !view.rows.Select(r=>r.Amount).SequenceEqual(new long[]{3553,598,598,4530,61,30}))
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
            model.ReceiveLiveGift("StarBoost",600,"Kai",null,"d",paid:true);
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
                arena.Round.Tick(before == expected ? SheepRound.PhaseSeconds - 2 : 10);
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
                    var reminder = view.phaseReminder.transform.parent.gameObject;
                    reminder.SetActive(true);
                    Check(reminder, "countdown-" + command, save);
                    reminder.SetActive(false);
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
            Invoke("BuildSlotMachines");
            var machines=Field<Array>("machines");
            void ShowSlot(int index,string name,bool triple,float age,string state)
            {
                var type=machines.GetType().GetElementType();
                var machine=Activator.CreateInstance(type);
                machines.SetValue(machine,index);
                void Put(string key,object value)=>type.GetField(key,Private).SetValue(machine,value);
                Put("Name",name);
                int spin = index == 0 ? ToyGiftQueue.GainSpin : index == 1 ? ToyGiftQueue.LossSpin : 14;
                Put("Slot",spin);
                long sign=index==0 ? -1L : 1L;
                Put("A",sign*(triple?83:150));
                Put("B",sign*(triple?83:182));
                Put("C",sign*(triple?83:168));
                Put("Points",sign*(triple?498:500));
                Put("Age",age-Time.deltaTime);
                Invoke("QueueReceipt",spin,3,name,"slot"+index);
                Invoke("BindSlotReceipt",index,machine);
                Invoke("RefreshReceipts",0f);
                var card=Field<SheepHud.Receipt[]>("machineCards")[index];
                if(!card.gift.text.Contains("×1/3") || Field<SheepHud.Receipt[]>("receipts").Any(c=>c.root.gameObject.activeSelf))
                    throw new Exception("Slot sender progress missing or duplicated");
                Invoke("ClearReceipts");
                Invoke("UpdateSlotMachines",new object[]{null});
                Check(board,state,true);
            }
            ShowSlot(0,"Mia",false,1.3f,"slot");
            ShowSlot(0,"Mia",true,3.9f,"slot-double");
            ShowSlot(1,"Rainbow_123456789012345",false,1.3f,"slot-pair");
            ShowSlot(2,"小羊牧场",false,3f,"slot-three");
            foreach(var plate in Field<Image[]>("machinePlates")) plate.gameObject.SetActive(false);
            Field<Image>("slotShade").enabled=false;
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
                Invoke("ShowDiceHandBurst",side*10,numbers[side],side==0?"+45":"-45",hand.tenths,hand.key);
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
            if(current.sender.text!=viewer || current.seconds.text!="10s") throw new Exception("Rocket sender or timer");
            Invoke("RefreshReceipts",1.2f);
            if(current.seconds.text!="2s") throw new Exception("Rocket timer did not follow effect");
            if(n==2) Check(current.root.gameObject,"rocket",save);
            Invoke("RefreshReceipts",0f);
            if(current.root.gameObject.activeSelf) throw new Exception("Stale rocket sender");
        }
        Invoke("ClearReceipts");
        if(code=="zh-CN" && (w==1920 || w==1080 || w==1024))
        {
            var stage=new GameObject("Dryer test");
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
            for(int i=0;i<4;i++)
            {
                typeof(SheepArena).GetMethod("BuildDryer",Private).Invoke(arena,null);
                typeof(SheepArena).GetField("dryerAge",Private).SetValue(arena,2f);
                typeof(SheepArena).GetMethod("FrameDryer",Private).Invoke(arena,null);
                Invoke("AdvanceReceipt",21,1);
                Invoke("RefreshReceipts",0f);
                if(!dryer.root.gameObject.activeSelf || dryer.sender.text!=(i<2?"Mia":"Luna") ||
                   !dryer.gift.text.Contains("×"+(i%2+1)+"/2") || cards.Any(c=>c.root.gameObject.activeSelf))
                    throw new Exception("Incorrect dryer sender");
                Check(dryer.root.gameObject,"dryer"+i,true);
                Object.DestroyImmediate(stage.transform.GetChild(0).gameObject);
                Invoke("RefreshReceipts",0f);
                if(dryer.root.gameObject.activeSelf) throw new Exception("Stale dryer sender");
            }
            Invoke("ClearReceipts");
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
            if(slot is not (2 or 5 or 6 or 11 or 12 or 20 or 27 or 28 or 29)) Invoke("AdvanceReceipt",slot,1);
            Invoke("RefreshReceipts",slot==13?9f:0f);
            if (slot == 2) Check(board,"named-wolf",save);
            if (slot is 7 or 8) Check(board,ToyGiftQueue.Commands[slot],save);
            if(slot is 14 or ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin or 21 or 23 or 24 or 25) continue; // Checked with active models above.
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
            string expected=code=="zh-CN" ? $"{target}连击有特殊效果" : string.Format(template,target);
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
        Expect(viewer,10);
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
        clearStreaks.Invoke(intake,null);
        Send(5,100,"Light");
        Invoke("RefreshReceipts",0f);
        if(cards.Any(c=>c.root.gameObject.activeSelf && c.nextEffect.gameObject.activeSelf))
            throw new Exception("Max combo retained a preview");
        Invoke("ClearReceipts");
        Invoke("RefreshReceipts",0f);
        Invoke("BuildCountdown");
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
        }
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
            float R(int n)=>(float)radius.Invoke(model,new object[]{n,3.9f});
            foreach(int goal in new[]{3000,5000,20000})
            {
                SheepRound.SetGoal(goal);
                if(R(-2)!=0 || R(0)!=0 || Mathf.Abs(R(2500)-3.9f*2499/4999)>.0001f ||
                    R(5000)!=3.9f || R(20000)!=R(5000)) throw new Exception("Ball growth changed with goal");
                var round=new SheepRound();
                round.TryStart(0);
                round.LabSetSheep(goal-1);
                if(round.SettlementRemaining>0) throw new Exception("Early settlement");
                round.LabSetSheep(goal);
                if(round.SettlementRemaining<=0) throw new Exception("Missing settlement");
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
            int expected=Mathf.Clamp((int)Math.Round(faces.Sum(x=>2+x)*multiplier/10.0, MidpointRounding.AwayFromZero),20,45);
            var result=((int,int,int,int,string))award.Invoke(null,faces.Cast<object>().ToArray());
            string hand=multiplier switch
            {
                50=>"Five of a Kind",30=>"Four of a Kind",25=>"Full House",20=>"Straight",
                18=>"Three of a Kind",15=>"Two Pair",12=>"One Pair",_=>"High Card"
            };
            if(result.Item1!=expected || result.Item2!=multiplier || result.Item5!=hand) throw new Exception("Dice roll "+roll);
        }
        log.WriteLine("7776 five-dice outcomes passed");
    }

    static void CheckSlotScores()
    {
        var roll=typeof(SheepHud).GetMethod("RollSlot",Static);
        var machine=Activator.CreateInstance(roll.GetParameters()[0].ParameterType);
        void Require(bool ok,string label) { if (!ok) throw new Exception(label); }
        var round = new SheepRound();
        round.TryStart(0);
        Require(SheepRound.PhaseSeconds==180 && round.SheepCount==10 && round.PhaseRemaining==SheepRound.PhaseSeconds && round.Side==Polarity.Catch,"Initial day");
        round.Tick(SheepRound.PhaseSeconds-SheepRound.WarningSeconds);
        Require(round.SwitchRemaining==3 && !round.TryCatch(),"Natural warning");
        round.Tick(3);
        Require(round.PhaseRemaining==SheepRound.PhaseSeconds && round.Side==Polarity.Chase && round.SheepCount==10,"Natural night");
        Require(round.TryTakeHit() && round.TryTakeHit() && round.SheepCount==8,"Independent attacks");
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
                Require(SheepHud.LabGiftPrice(spin)==399,"Spin price");
                for (int i=0;i<128;i++)
                {
                    roll.Invoke(null,new object[]{machine,round});
                    long a=Value("A"), b=Value("B"), c=Value("C");
                    Require(a*sign>0 && b*sign>0 && c*sign>0,"Spin direction");
                    Require(Value("Points")*sign is >= 300 and <= 500,"Spin sheep range");
                    Require(Value("Points")==(a+b+c)*(a==b && b==c ? 2 : 1),"Spin multiplier");
                }
                Require(round.Side==side && round.PhaseRemaining==SheepRound.PhaseSeconds-12,"Spin changed phase");
            }
            kind.SetValue(machine,14);
            round.ReversePhase();
            round.Tick(1);
            Require(round.SwitchRemaining==2 && !round.TryTakeHit() && !round.TryCatch(),"Frozen");
            round.ReversePhase();
            Require(round.Side==side && round.PhaseRemaining==SheepRound.PhaseSeconds-12,"Counter slot");
            round.ReversePhase();
            round.Tick(3);
            Require(round.Side!=side && round.PhaseRemaining==SheepRound.PhaseSeconds && round.SheepCount==8,"Slot flip");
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
        CheckCreator();
        log.WriteLine("Creator portrait, nickname and restoration passed");
        var dryerStage = new GameObject("Dryer gust");
        try { dryerStage.AddComponent<SheepArena>().LabCheckDryer(camera,Dir); }
        finally { Object.DestroyImmediate(dryerStage); }
        log.WriteLine("Dryer scatter, return, count, resume and empty flock passed");
        var courier = new GameObject("Courier checks");
        try { courier.AddComponent<SheepArena>().LabCheckCouriers(camera, Dir); }
        finally { Object.DestroyImmediate(courier); }
        log.WriteLine("Courier arrivals and counts passed");
        CheckForestGrowth();
        log.WriteLine("Fixed linear growth and 3000/5000/20000 goals passed");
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
        log.WriteLine("Peel contact passed: flock edge, miss, airborne, empty flock and feet");
        var clawProbe = new GameObject("Claw limits");
        clawProbe.SetActive(false);
        var clawArena = clawProbe.AddComponent<SheepArena>();
        clawArena.LabCheckGiftBudgets();
        log.WriteLine("Gift splits and vacuum rewards passed");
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
        foreach (float age in new[] { 0f, .999f, 1f, 2.4f, 8.999f, 9f, 10f, 19f })
            if ((int)due.Invoke(null, new object[]{age}) != Math.Min(10, 1 + (int)age))
                throw new Exception("Incorrect shadow clone cadence at " + age);
        log.WriteLine("Shadow clone cadence passed (0-9 seconds, ten total)");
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
            for (int i = 1; i <= 11; i++)
            {
                if (i == 6) typeof(SheepRound).GetProperty("Side").SetValue(round, dark ? Polarity.Catch : Polarity.Chase);
                delivery.Invoke(null, new object[]{round,gift,2});
                int expected = dark && i < 10 ? 0 : Math.Min(20, 2*i);
                if (round.SheepCount != initial + expected) throw new Exception("Incorrect clone delivery " + i);
            }
        }
        log.WriteLine("Shadow clone handoff passed: 10 x 2, dark deferred, switch and duplicate");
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
        var codes=Resources.Load<TextAsset>("GameLanguages").text.Split('\n')[0].Trim().Split('\t');
        if (Environment.GetEnvironmentVariable("RECORD_SKY_GIFTS")=="1")
            codes=codes.OrderByDescending(code=>code=="zh-CN").ToArray();
        foreach(var (w,h) in new[]{(1920,1080),(960,540),(1024,768),(2560,1080),(1080,1920),(1366,768),(2560,1440)})
        {
            var target=new RenderTexture(w,h,24);
            camera.targetTexture=target;
            frame=new Texture2D(w,h,TextureFormat.RGB24,false);
            CheckPreyClone(w,h);
            CheckWakeRain(w,h);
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
