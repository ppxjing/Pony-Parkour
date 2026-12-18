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
            arena.Round.TryStart(-1);
            int before=arena.Round.SheepCount;
            var head=camera.ScreenToWorldPoint(new Vector3(Screen.width*.5f,Screen.height*.5f,5));
            var type=typeof(SheepArena).GetNestedType("GiftEffect",BindingFlags.NonPublic);
            var gift=Activator.CreateInstance(type);
            type.GetField("DarkClones",Private).SetValue(gift,true);
            var credit=typeof(SheepArena).GetMethod("CreditCloneDelivery",Private);
            for(int i=0;i<9;i++) credit.Invoke(arena,new object[]{gift,3,head-Vector3.up*.9f});
            if(arena.Round.SheepCount!=before || board.GetComponentsInChildren<RawImage>().Length!=0)
                throw new Exception("Prey clone credited before handoff");
            credit.Invoke(arena,new object[]{gift,3,head-Vector3.up*.9f});
            var icons=board.GetComponentsInChildren<RawImage>();
            if(icons.Length!=30 || icons.Any(x=>!x.texture || x.uvRect.x!=0) || arena.Round.SheepCount!=before+30)
                throw new Exception("Prey clone must show one positive icon per credited sheep");
            var icon=icons[0];
            prefix=$"prey-{w}x{h}";
            Check(board,"cloneCatch",true,icon);
        }
        finally { Object.DestroyImmediate(host); Object.DestroyImmediate(board); }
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
        Set("sideLabel",label);
        Invoke("BuildReceiptDocks",view);
        if(code=="zh-CN" && (w==1920 || w==1080))
        {
            var arena=host.AddComponent<SheepArena>();
            Set("arena",arena);
            arena.Round.TryStart(0);
            Invoke("BindRanks",view);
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
            if(view.rows[0].Amount!=3229 || view.rows[3].Amount!=3219 ||
                arena.Gifts.TotalCoins!=8812 || arena.Gifts.OverallTopThree().Single().Contribution!=8812)
                throw new Exception("Mixed gift ranks failed");
            Check(board,"gift-ranks",true);
            arena.Gifts.Reset();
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
                long sign=index==0 ? -1L : 1L;
                Put("A",sign*(triple?600:1100));
                Put("B",sign*(triple?600:1200));
                Put("C",sign*(triple?600:1300));
                Put("Points",sign*3600);
                Put("Age",age-Time.deltaTime);
                Invoke("QueueReceipt",14,3,name,"slot"+index);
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
        Language("ApplyRoot",board,"ToyDash_Playtest");
        if(w==960)
        {
            Invoke("BuildPushButtons",bounds,view);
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
            foreach(var button in Field<Array>("pushButtons")) button.GetType().GetMethod("Reset").Invoke(button,null);
            foreach(var number in numbers) number.gameObject.SetActive(false);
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
                typeof(SheepArena).GetMethod("FrameDryer",Private).Invoke(arena,new object[]{0f,0f,0f});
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
            PutArena("clawTotal",375);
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
            if(slot is not (2 or 5 or 6 or 11 or 12 or 20)) Invoke("AdvanceReceipt",slot,1);
            Invoke("RefreshReceipts",slot==13?9f:0f);
            if(slot is 14 or 21 or 23 or 24 or 25) continue; // Checked with active models above.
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
        Send(2,5,"Lee");
        Send(2,10,"Leo");
        Send(3,1,viewer);
        Invoke("RefreshReceipts",0f);
        Expect("Eva",10);
        Expect("Test viewer",10);
        Expect("Ann",5);
        Expect("Lee",10);
        Expect("Leo",30);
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
            view.count.text=full?"4000":"0";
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

    static void CheckDiceScores()
    {
        var combo = typeof(SheepHud).GetMethod("DiceCombo", Static);
        var award = typeof(SheepHud).GetMethod("DieAward", Static);
        var type = combo.GetParameters()[0].ParameterType;
        var hand = Activator.CreateInstance(type);
        var dice = ((int, string, string, int)[])type.GetField("rolls").GetValue(hand);
        var count = type.GetField("count");
        var multiplier = type.GetField("tenths");
        count.SetValue(hand, 1);
        for (int face=0; face<6; face++)
        {
            dice[0]=(7,null,null,face);
            if ((int)award.Invoke(null, new object[]{hand,0}) != 10+face*4)
                throw new Exception("Wrong single die award");
        }
        count.SetValue(hand, 5);
        int min=int.MaxValue, max=0, total=0;
        for (int n=0; n<7776; n++)
        {
            int k=n, points=0;
            for (int j=0; j<5; j++, k/=6) dice[j]=(7,null,null,k%6);
            var result = ((string,int,int,int))combo.Invoke(null, new[]{hand});
            multiplier.SetValue(hand, result.Item2);
            for (int j=0; j<5; j++) points+=(int)award.Invoke(null,new object[]{hand,j});
            min=Math.Min(min,points);
            max=Math.Max(max,points);
            total+=points;
        }
        if (min!=89 || max!=750 || total!=1137000)
            throw new Exception($"Five dice range {min}-{max}, total {total}");
        log.WriteLine($"All 7776 hands passed, range {min}-{max}, sum {total}");
    }

    static void CheckSlotScores()
    {
        var roll=typeof(SheepHud).GetMethod("RollSlot",Static);
        var settle=typeof(SheepRound).GetMethod("ApplyAudienceFrame",Private);
        var type=roll.GetParameters()[0].ParameterType;
        var machine=Activator.CreateInstance(type);
        long Read(string key)=>(long)type.GetField(key,Private).GetValue(machine);
        var saved=UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(3600);
            int triples=0,draws=0;
            foreach(int sign in new[]{-1,1})
            foreach(long gap in new long[]{0,1,299,300,599,2000,3599,6000,12000,10000000000})
            for(int i=0;i<256;i++)
            {
                var round=new SheepRound();
                round.TryStart(sign);
                typeof(SheepRound).GetMethod("SetLead",Private).Invoke(round,new object[]{-sign*gap});
                roll.Invoke(null,new object[]{machine,round});
                long a=Read("A"),b=Read("B"),c=Read("C"),points=Read("Points");
                bool triple=a==b && b==c;
                bool Valid(long n)=>n%100==0 && Math.Sign(n)==sign;
                if(!Valid(a)||!Valid(b)||!Valid(c)||(!triple && (a==b||b==c||a==c))||
                    points!=(a+b+c)*(triple?2:1))
                    throw new Exception($"Slot {sign} gap {gap}: {a},{b},{c} => {points}");
                settle.Invoke(round,new object[]{Math.Max(0L,points),Math.Max(0L,-points),0L,0L,true});
                float travel=-sign*PkGradient.DividerX(round)/PkGradient.Travel;
                if(travel<.28f || travel>.41f || round.RunLead!=points-sign*gap || round.SwitchRemaining<=0)
                    throw new Exception($"Slot landing {gap}: {points} => {travel}");
                if(triple) triples++;
                draws++;
            }
            if(Math.Abs(triples*2-draws)>draws/15) throw new Exception("Slot split");
            log.WriteLine($"Slot scores: {draws} draws, {triples} triples, {draws-triples} distinct, travel OK");
        }
        finally { UnityEngine.Random.state=saved; }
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
        var probe = new GameObject("Flock intro checks");
        probe.SetActive(false);
        try { probe.AddComponent<SheepHud>().LabCheckFlockIntros(); }
        finally { Object.DestroyImmediate(probe); }
        log.WriteLine("Flock intros passed: single interaction only, both sides, no carryover, original counts");
        var water = new SheepRound();
        water.TryStart(-2);
        for (int hits = 1; hits <= 10; hits++)
        {
            water.AwardWaterGunHit();
            if (water.CatchTotal != hits / 10m || water.CatchGiftScore != 0 || water.RunLead != 2 - hits / 10m)
                throw new Exception($"Water gun pressure failed at hit {hits}");
        }
        log.WriteLine("Water gun passed: 0.1 per wolf, 1 after ten, no gift credit");
        var cannon = new SheepRound();
        cannon.TryStart(0);
        cannon.Force(Polarity.Chase);
        var beforeShot = cannon.CatchTotal;
        for(int shot=1; shot<=5; shot++)
        {
            if(!cannon.UseToyShot()) throw new Exception("Cannon did not fire");
            int hits=shot-1;
            if(cannon.ResolveCannonHit(hits)!=(hits>0) ||
                cannon.CatchTotal!=beforeShot+10*hits || cannon.CatchGiftScore!=0 ||
                cannon.SheepCount!=SheepRound.StartingSheep+shot*hits/2)
                throw new Exception("Cannon must reward each successful blast once and count individual sheep");
        }
        if(cannon.UseToyShot() || cannon.CatchTotal!=beforeShot+40)
            throw new Exception("Empty cannon awarded pressure");
        cannon.Tick(1f);
        if(cannon.ChaseCapacity!=SheepRound.ChaseSheepCount-10) throw new Exception("Early respawn");
        cannon.Tick(.5f);
        if(cannon.ChaseCapacity!=SheepRound.ChaseSheepCount) throw new Exception("Missing respawn");
        log.WriteLine("Cannon passed: miss 0, hits 10 per blast, sheep per hit, empty trigger, respawns");
        CheckDiceScores();
        var clawProbe = new GameObject("Claw limits");
        clawProbe.SetActive(false);
        var clawArena = clawProbe.AddComponent<SheepArena>();
        clawArena.LabCheckNaming();
        log.WriteLine("Named sheep passed: 1/5/10/30 tiers, batch parity, separate expiry, 50 slots, oldest replacement and renewal");
        var clawTarget = typeof(SheepArena).GetMethod("ClawTarget",Private);
        int Grab(int total,int locked,bool gold,int room=4000) =>
            (int)clawTarget.Invoke(clawArena,new object[]{total,locked,gold,room});
        foreach(int low in new[]{295,305})
        foreach(int high in new[]{365,375})
        {
            typeof(SheepArena).GetField("clawMinimum",Private).SetValue(clawArena,low);
            typeof(SheepArena).GetField("clawMaximum",Private).SetValue(clawArena,high);
            for (int total=0; total<=250; total++)
            for (int locked=0; locked<=160; locked++)
            {
                int result=total+Grab(total,locked,true);
                if (result<low || result>high || Grab(total,locked,false)!=Math.Min(locked,250-total))
                    throw new Exception($"Invalid claw range {total}, {locked}");
            }
            if (Grab(0,0,true)!=low || Grab(250,25,true)!=100 || Grab(250,50,true)!=high-250 ||
                Grab(0,0,true,7)!=7 || Grab(0,12,false,3)!=3)
                throw new Exception("Claw bounds or remaining capacity");
        }
        Object.DestroyImmediate(clawProbe);
        log.WriteLine("Claw target passed: normal cap 250, low 295-305, high 365-375, remaining capacity");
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
            round.TryStart(dark ? -1 : 0);
            var gift = Activator.CreateInstance(giftType);
            giftType.GetField("DarkClones", Private).SetValue(gift, dark);
            int initial = round.SheepCount;
            for (int i = 1; i <= 11; i++)
            {
                if (i == 6) typeof(SheepRound).GetProperty("Side").SetValue(round, dark ? Polarity.Catch : Polarity.Chase);
                delivery.Invoke(null, new object[]{round,gift,3});
                int expected = dark && i < 10 ? 0 : Math.Min(30, 3*i);
                if (round.SheepCount != initial + expected) throw new Exception("Incorrect clone delivery " + i);
            }
        }
        log.WriteLine("Shadow clone handoff passed: 10 x 3, dark deferred, switch and duplicate");
        var parcelType = typeof(SheepArena).GetNestedType("Parcel", BindingFlags.NonPublic);
        var scoreParcel = typeof(SheepArena).GetMethod("ScoreParcel", Static);
        foreach (int start in new[]{0,-1})
        foreach (var (packed, room, expected) in new[]{(0,2000,0),(174,2000,0),(175,2000,175),(175,8,8)})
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
        log.WriteLine("Parcel scoring passed: both modes, empty/partial/full, cap and duplicate after switch");
        var codes=Resources.Load<TextAsset>("GameLanguages").text.Split('\n')[0].Trim().Split('\t');
        foreach(var (w,h) in new[]{(1920,1080),(960,540),(1024,768),(2560,1080),(1080,1920),(1366,768),(2560,1440)})
        {
            var target=new RenderTexture(w,h,24);
            camera.targetTexture=target;
            frame=new Texture2D(w,h,TextureFormat.RGB24,false);
            CheckPreyClone(w,h);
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
