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
            Capture(menu,code+"-settings");
            var nextOutfit=menu.GetComponentsInChildren<Button>().Single(b=>b.name=="Next outfit");
            var previousOutfit=menu.GetComponentsInChildren<Button>().Single(b=>b.name=="Previous outfit");
            var costume=menu.GetComponentsInChildren<RawImage>().Single(g=>g.name=="Shepherdess");
            var original=costume.texture;
            nextOutfit.onClick.Invoke();
            if(!costume.texture || costume.texture.name!="ForestLocked" || !costume.material.shader.isSupported)
                throw new Exception("Missing locked preview");
            Capture(menu,code+"-locked");
            nextOutfit.onClick.Invoke();
            if(!costume.texture || costume.texture.name!="ForestLockedWolf" || !costume.material.shader.isSupported)
                throw new Exception("Missing wolf preview");
            Capture(menu,code+"-wolf");
            previousOutfit.onClick.Invoke();
            if(costume.texture.name!="ForestLocked") throw new Exception("Wrong previous outfit");
            previousOutfit.onClick.Invoke();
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
            typeof(ToyDash.HunterHudView).GetMethod("Progress",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(view,new object[]{20000});
            view.count.text="20000";
            view.flockTarget.text="/ 20000";
            Capture(board,code+"-forest-limit");
            view.gameObject.SetActive(false);
            string[] keys={"Shepherdess","Bring all {0} sheep home!","Move","Victory countdown","Send Giant's Foot to remove sheep and prevent victory","Next round"};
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
            Capture(overlay.gameObject,code+"-pause-settings");
            int next=(Array.IndexOf(codes,code)+1)%codes.Length;
            var picker=overlay.transform.Find("Languages");
            overlay.GetComponentsInChildren<Button>().Single(b=>b.GetComponentInChildren<Text>()?.text.EndsWith("▾")==true).onClick.Invoke();
            picker.GetComponentsInChildren<Button>()[next].onClick.Invoke();
            var switched=(Font)Lang.GetField("font",Flags).GetValue(null);
            if(picker.gameObject.activeSelf || !overlay.gameObject.activeSelf ||
                !overlay.GetComponentsInChildren<Text>().Any(t=>t.text==(string)Call("T","Language")) ||
                panel.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Flock").text!=(string)Call("T","SHEEP AT HOME"))
                throw new Exception("Language switch failed for "+code);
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
            summary=type.GetField("rankedResults",members).GetValue(model);
            build.Invoke(model,new object[]{results,summary});
            ((Text)summary.GetType().GetField("Title").GetValue(summary)).text=(string)Call("T","Victory!");
            ((Text)summary.GetType().GetField("Score").GetValue(summary)).text="20001 / 20000";
            Capture(board,code+"-ranked");
            Object.DestroyImmediate(host);

            Object.DestroyImmediate(board);
            Object.DestroyImmediate(font);
            log.Flush();
        }
        Debug.Log("Language screens complete");
    }
}
