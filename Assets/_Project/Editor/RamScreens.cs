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
        var sky=new Material(Resources.Load<Shader>("ToyDash/BedroomSky"));
        cam.gameObject.AddComponent<Skybox>().material=sky;
        cam.targetTexture=new RenderTexture(1920,1080,24);
        var frame=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        var failures=new System.Collections.Generic.List<string>();
        void Draw(string file,Vector3 offset,string expected,float time=0,float pulse=0)
        {
            cam.transform.position=anchor+offset;
            cam.transform.LookAt(anchor+Vector3.up*(frame.height>frame.width?5.6f:3));
            typeof(SheepHud).GetMethod("UpdateMonument",flags).Invoke(hud,new object[]{cam});
            var statue=typeof(SheepHud).GetField("monument",flags).GetValue(hud);
            var guardian=((Component)statue).transform;
            float height=cam.WorldToViewportPoint(guardian.TransformPoint(Vector3.up*11.8f)).y
                -cam.WorldToViewportPoint(guardian.TransformPoint(Vector3.up*1.76f)).y;
            float range=Vector3.ProjectOnPlane(offset,Vector3.up).magnitude;
            float crown=cam.WorldToViewportPoint(guardian.TransformPoint(new Vector3(0,12.2f,1.8f))).y;
            if(height<.23f || height>.56f || crown>.96f || (range>=50 && height>.32f))
                failures.Add($"Unexpected size {file} {height} at {range}");
            if(file.StartsWith("RamRange"))
                Debug.Log($"{file} range={range:F1} scale={guardian.localScale.x:F2} height={height:P1}");
            statue.GetType().GetMethod("AnimateLight",flags).Invoke(statue,new object[]{time,pulse});
            var row=(SheepHud.RankRow)typeof(SheepHud).GetField("patron",flags).GetValue(hud);
            var prompt=(Text)typeof(SheepHud).GetField("giftInvitation",flags).GetValue(hud);
            if(prompt.isActiveAndEnabled!=(expected==null)) throw new Exception("Invitation state "+file);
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
            if(expected==null)
            {
                var mesh=prompt.canvasRenderer.GetMesh();
                var gen=prompt.cachedTextGenerator;
                if(!mesh || mesh.vertexCount==0 || gen.characterCountVisible<prompt.text.Length ||
                   mesh.bounds.size.x>592 || mesh.bounds.size.y>192)
                    failures.Add($"Invitation layout {file} {prompt.text} {gen.characterCountVisible}/{prompt.text.Length} {mesh?.bounds}");
                else Debug.Log("Invitation OK "+file+" "+gen.fontSizeUsedForBestFit+" "+prompt.text);
            }
            RenderTexture.active=cam.targetTexture;
            frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
            frame.Apply();
            RenderTexture.active=null;
            File.WriteAllBytes("Logs/"+file+".jpg",frame.EncodeToJPG(95));
        }
        void Give(string id,string name,long coins) => typeof(SheepGiftLedger).GetMethod("Credit",flags)
            .Invoke(arena.Gifts,new object[]{id,name,null,GiftCategory.OverallOnly,coins});
        Draw("RamStart",new Vector3(7,2,-18),null);
        Draw("RamRangeClose",new Vector3(0,2,-7),null);
        Draw("RamRangeNear",new Vector3(7,2,-18),null);
        Draw("RamRangeMid",new Vector3(30,2,0),null);
        Draw("RamRangeEast",new Vector3(57,2,0),null);
        Draw("RamRangeWest",new Vector3(-52,2,0),null);
        Draw("RamRangeNorth",new Vector3(0,2,54),null);
        Draw("RamRangeSouth",new Vector3(0,2,-56),null);
        Give("a","夜空中的星",12345);
        Draw("RamFront",new Vector3(7,2,-18),"a");
        Draw("RamRangeLeader",new Vector3(0,2,54),"a");
        sky.SetFloat("_Night",1);
        Draw("RamNight",new Vector3(7,2,-18),"a",3);
        Draw("RamFlare",new Vector3(7,2,-18),"a",3.65f,.5f);
        sky.SetFloat("_Night",0);
        Give("b","LongViewerName_123456789",12345);
        Draw("RamTie",new Vector3(0,2,-23),"a");
        Give("b","LongViewerName_123456789",11655);
        Draw("RamSide",new Vector3(15,2,0),"b");
        arena.Gifts.Reset();
        Draw("RamEmpty",new Vector3(0,2,-23),null);
        cam.targetTexture=new RenderTexture(768,1134,24);
        frame=new Texture2D(768,1134,TextureFormat.RGB24,false);
        Draw("RamRangePortrait",new Vector3(0,2,54),null);
        Draw("RamStars",new Vector3(6,1.6f,-14),null,4.4f);
        sky.SetFloat("_Night",1);
        Draw("RamStarsNight",new Vector3(6,1.6f,-14),null,5.1f);
        sky.SetFloat("_Night",0);
        foreach(string code in Resources.Load<TextAsset>("GameLanguages").text.Split('\n')[0].Trim().Split('\t'))
        {
            lang.GetMethod("SwitchLanguage",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{code});
            Draw("RamPortrait-"+code,new Vector3(6,1.6f,-14),null,2);
        }
        if(failures.Count>0) throw new Exception(string.Join("\n",failures));
    }
}

