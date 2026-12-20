using System;
using System.IO;
using System.Reflection;
using ToyDash;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class RamScreens
{
    public static void Run()
    {
        if(!Application.isBatchMode) throw new Exception("Batch only");
        UnityEditor.ShaderUtil.allowAsyncCompilation=false;
        // A QA copy can import forest shaders before their shared sightline include.
        foreach(var guid in UnityEditor.AssetDatabase.FindAssets("t:Shader",new[]{"Assets/TriForge Assets"}))
        {
            string path=UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if(path.EndsWith(".shader"))
                UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceUpdate);
        }

        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        var arena=UnityEngine.Object.FindFirstObjectByType<SheepArena>();
        var host=new GameObject("Preview");
        host.SetActive(false);
        var hud=host.AddComponent<SheepHud>();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var lang=typeof(SheepHud).Assembly.GetType("ToyDash.GameLanguage");
        lang.GetMethod("Initialize",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{"zh-CN"});
        typeof(SheepHud).GetField("arena",flags).SetValue(hud,arena);
        typeof(SheepHud).GetField("rankRows",flags).SetValue(hud,Array.Empty<SheepHud.RankRow>());
        var anchor=((Transform)typeof(SheepArena).GetField("forestPond",flags).GetValue(arena)).position;
        var cam=new GameObject("Preview camera").AddComponent<Camera>();
        cam.gameObject.AddComponent<Skybox>().material=new Material(Resources.Load<Shader>("ToyDash/BedroomSky"));
        cam.targetTexture=new RenderTexture(1920,1080,24);
        var frame=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        void Draw(string file,Vector3 offset,string expected)
        {
            cam.transform.position=anchor+offset;
            cam.transform.LookAt(anchor+Vector3.up*3);
            typeof(SheepHud).GetMethod("UpdateMonument",flags).Invoke(hud,new object[]{cam});
            var row=(SheepHud.RankRow)typeof(SheepHud).GetField("patron",flags).GetValue(hud);
            if(row.Id!=expected || row.Name.gameObject.activeInHierarchy!=(expected!=null)) throw new Exception(file);
            if(file=="RamFront")
            {
                var avatar=Resources.Load<Texture2D>("RoundResults/Avatar_1");
                typeof(SheepHud).GetMethod("ShowRankPhoto",BindingFlags.Static|BindingFlags.NonPublic)
                    .Invoke(null,new object[]{row,avatar});
                if(!avatar || row.Photo.texture!=avatar || !row.Photo.enabled || row.Initial.enabled)
                    throw new Exception("Portrait binding");
            }
            if(file=="RamSide" && (row.Photo.enabled || !row.Initial.enabled || row.Amount!=24000))
                throw new Exception("Stale leader");
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=cam.targetTexture;
            frame.ReadPixels(new Rect(0,0,1920,1080),0,0);
            frame.Apply();
            RenderTexture.active=null;
            File.WriteAllBytes("Logs/"+file+".jpg",frame.EncodeToJPG(95));
        }
        void Give(string id,string name,long coins) => typeof(SheepGiftLedger).GetMethod("Credit",flags)
            .Invoke(arena.Gifts,new object[]{id,name,null,GiftCategory.OverallOnly,coins});
        Give("a","夜空中的星",12345);
        Draw("RamFront",new Vector3(7,2,-18),"a");
        Give("b","LongViewerName_123456789",12345);
        Draw("RamTie",new Vector3(0,2,-23),"a");
        Give("b","LongViewerName_123456789",11655);
        Draw("RamSide",new Vector3(15,2,0),"b");
        arena.Gifts.Reset();
        Draw("RamEmpty",new Vector3(0,2,-23),null);
    }
}

