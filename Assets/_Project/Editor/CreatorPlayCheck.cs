using System.IO;
using ToyDash;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CreatorPlayCheck
{
    const string Key="Creator.Check";
    const string Dir="Logs/CreatorLive/";
    static int after,phase,frame,peak,wait,protectedCount,resumeFrames;
    static bool started,requested,seen;
    static double start;
    static int lastFrame=-1;
    static Texture2D pixels;
    static CreatorPlayCheck() => EditorApplication.update+=Check;
    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Dir+"checks.txt","");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Finish(int code)
    {
        SessionState.SetBool(Key,false);
        EditorApplication.Exit(code);
    }
    static void Check()
    {
        if (!SessionState.GetBool(Key,false) || !Application.isPlaying) return;
        if (start==0) start=EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup-start>240) { Finish(2); return; }
        if (Time.frameCount<4 || lastFrame==Time.frameCount) return;
        lastFrame=Time.frameCount;
        try
        {
            var arena=Object.FindFirstObjectByType<SheepArena>();
            var hud=Object.FindFirstObjectByType<SheepHud>();
            if (!arena || !hud) return;
            var side=phase==0?Polarity.Catch:Polarity.Chase;
            if (!started)
            {
                if (!Object.FindFirstObjectByType<Adventure.Player.ShepherdAnimator>())
                    typeof(SelectedPlayerCharacter).GetMethod("ApplyToScene",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)
                        .Invoke(null,new object[]{arena.gameObject.scene,LoadSceneMode.Single});
                Time.captureFramerate=30;
                hud.StartRound();
                if (arena.Round.Status==RoundStatus.Paused) hud.Resume();
                started=true;
                pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
            }
            if (arena.Round.Status!=RoundStatus.Playing) return;
            if (resumeFrames > 0)
            {
                if (arena.LabCreatorPursuit && !arena.LabCreatorWolfIdle)
                {
                    File.AppendAllText(Dir+"checks.txt","Night pursuit and named wolf resumed after handoff\n");
                    Finish(0);
                }
                else if (++resumeFrames > 60) Finish(6);
                return;
            }
            if (!requested)
            {
                if (wait++==0) { arena.Round.Force(side); typeof(SheepRound).GetMethod("ApplyGiftSheep",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(arena.Round,new object[]{32}); }
                if (phase==1 && wait==51) arena.LabQueueCreatorWolf();
                if (wait<60) return;
                requested=hud.ReceiveLiveGift("CreatorDescends",1,"Aurora_888",null);
                return;
            }
            float t=arena.CreatorShotTime;
            if (t>=0 || seen)
            {
                if (phase==1 && t>=0)
                {
                    if (!seen) protectedCount=arena.Round.SheepCount;
                    if (arena.LabCreatorPursuit || !arena.LabCreatorWolfIdle || arena.Round.SheepCount!=protectedCount)
                        throw new System.Exception($"Wolf ceasefire failed at {t}, pursuit={arena.LabCreatorPursuit}, idle={arena.LabCreatorWolfIdle}, sheep={arena.Round.SheepCount}/{protectedCount}");
                }
                seen=true;
                if (t>=6f) arena.CheckCreatorCluster();

                if (t<0) peak=Mathf.Max(peak,arena.MovingVisitors());
                var cam=Camera.main;
                var old=cam.targetTexture;
                var active=RenderTexture.active;
                var rt=RenderTexture.GetTemporary(960,540,24);
                try
                {
                    cam.targetTexture=rt;
                    cam.Render();
                    RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,960,540),0,0);
                    pixels.Apply();
                    File.WriteAllBytes(Dir+side+"-"+frame.ToString("D4")+".jpg",pixels.EncodeToJPG(94));
                }
                finally { cam.targetTexture=old; RenderTexture.active=active; RenderTexture.ReleaseTemporary(rt); }
                frame++;
                if (t>=0 || ++after < 18) return;
                after=0;
                File.AppendAllText(Dir+"checks.txt",$"{side} frames={frame} landed={arena.CreatorLanded} moving={peak}\n");
                if (peak==0 || arena.CreatorLanded==0) { Finish(3); return; }
                if (++phase==2) { resumeFrames=1; return; }
                arena.SetPaused(true);
                arena.EndRound();
                hud.StartRound();
                if (arena.Round.Status==RoundStatus.Paused) hud.Resume();
                seen=requested=false;
                peak=wait=frame=0;
            }
        }
        catch(System.Exception ex) { Debug.LogException(ex); Finish(4); }
    }
}

