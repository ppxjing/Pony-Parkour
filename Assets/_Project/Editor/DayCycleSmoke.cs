using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ToyDash;
using System.IO;

[InitializeOnLoad]
public static class DayCycleSmoke
{
    const string Key="DayCycleSmoke.Active";
    static int frame, previousFrame=-1;
    static double start;
    static float slotFinished;
    static int sample;
    static float beforeImpact;
    static float sampleStart;
    static readonly int[] samples={3,100,2000};
    static DayCycleSmoke()
    {
        if (SessionState.GetBool(Key,false)) EditorApplication.update+=Step;
    }

    public static void Run()
    {
        if (SheepLabChecks.Rules(message=>Debug.Log(message))!=0)
            throw new System.Exception("Round rule regression");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Step;
        EditorApplication.update+=Step;
        EditorApplication.EnterPlaymode();
    }

    static void Step()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(Key,false)) return;
        if(start==0) start=EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup-start>100) { Debug.LogError($"Timeout at {frame}, Unity frame {Time.frameCount}, pause {EditorApplication.isPaused}"); Finish(1); return; }
        if (Time.frameCount==previousFrame) return;
        previousFrame=Time.frameCount;
        try
        {
            var a=Object.FindFirstObjectByType<SheepArena>();
            if (!a || a.Round.Status!=RoundStatus.Playing) return;
            // Spawn sites are sampled over multiple frames and must be out of view.
            if(frame==29 && a.WildCount<SheepRound.WildSheepCount && Time.frameCount<500) return;
            if(frame==17 && sample<samples.Length)
            {
                a.Round.LabSetSheep(samples[sample]);
                if(sampleStart==0) sampleStart=Time.time;
                if(Time.time-sampleStart<2.5f) return;
                if(samples[sample]==2000 && SheepArena.FlockDiameter(2000)!=6f) { Finish(14); return; }
                Capture($"Flock-{samples[sample]}");
                Debug.Log($"Size sample {samples[sample]}: {SheepArena.FlockDiameter(samples[sample])}, parts={GameObject.Find("Rolling flock").GetComponentsInChildren<MeshRenderer>().Length}");
                sample++;
                sampleStart=0;
                a.Round.LabSetSheep(1900);
                return;
            }
            int f=++frame;
            if(f==10) a.LabTouchFlock(1);
            if(f==15)
            {
                if(a.Round.SheepCount<=0) { Finish(5); return; }
                a.Round.LabSetSheep(1900);
            }
            if(f==34)
            {
                if(a.Round.SwitchRemaining<=0) { Finish(7); return; }
                a.Round.Tick(3);
            }
            if(f==40)
            {
                var wolf=GameObject.Find("Night Wolf");
                Debug.Log("Night population "+a.WildCount);
                if(a.WildCount!=100 || !wolf || wolf.transform.localScale.x!=2) { Finish(12); return; }
                var shell=GameObject.Find("Rolling flock").transform;
                beforeImpact=shell.GetChild(0).localPosition.magnitude;
                Capture("BeforeWolfHit");
                a.LabTouchFlock(12);
            }
            if(f==41)
            {
                var shell=GameObject.Find("Rolling flock").transform;
                float after=shell.GetChild(0).localPosition.magnitude;
                Debug.Log($"Wolf impact: scale={shell.localScale.x}, radius before={beforeImpact}, after={after}");
                if(shell.localScale!=Vector3.one || after>=beforeImpact) { Finish(13); return; }
                Capture("WolfHit");
            }
            if(f==50 && a.Round.SheepCount!=1897) { Finish(6); return; }
            if(f==30 || f==60 || f==90)
            {
                var ball=GameObject.Find("Rolling flock");
                Debug.Log($"Flock smoke {f} {a.Round.Side} count={a.Round.SheepCount} parts={(ball?ball.GetComponentsInChildren<MeshRenderer>().Length:0)} time={a.Round.PhaseRemaining}");
                if (f==30 && !ball) { Finish(2); return; }
                Capture($"DayCycle{f}");
                if(f==30)
                {
                    Debug.Log("Day population "+a.WildCount);
                    if(a.WildCount!=200) { Finish(11); return; }
                    var hud=Object.FindFirstObjectByType<SheepHud>();
                    if(!hud.ReceiveLiveGift("MeadowMusicBox",1,"Smoke",null,"test",paid:true)) { Finish(8); return; }
                }
                if(f==60) a.Round.LabSetSheep(-5);
                if(f==90)
                {
                    if(ball) { Finish(3); return; }
                    a.Round.LabSetSheep(2400);
                    Time.timeScale=3;
                }
            }
            if(f>90)
            {
                var hud=Object.FindFirstObjectByType<SheepHud>();
                if(a.Round.Side!=Polarity.Chase || a.Round.SwitchRemaining>0) { Finish(9); return; }
                if(hud.LabDone(14)==1 && slotFinished==0) slotFinished=Time.time;
                if(slotFinished>0 && Time.time-slotFinished>1.2f)
                {
                    var ball=GameObject.Find("Rolling flock");
                    int parts=ball ? ball.GetComponentsInChildren<MeshRenderer>().Length : 0;
                    Debug.Log($"After slot: dispatch={hud.LabDispatched(14)}, done={hud.LabDone(14)}, side={a.Round.Side}, count={a.Round.SheepCount}, shell={parts}");
                    Finish(hud.LabDispatched(14)==1 && parts==SheepArena.ShellLimit ? 0 : 10);
                }
            }
        }
        catch(System.Exception e) { Debug.LogException(e); Finish(4); }
    }

    static void Capture(string file)
    {
        var cam=Camera.main;
        var rt=RenderTexture.GetTemporary(960,540,24);
        var old=cam.targetTexture;
        var active=RenderTexture.active;
        cam.targetTexture=rt;
        cam.Render();
        RenderTexture.active=rt;
        var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,960,540),0,0);
        File.WriteAllBytes($"Logs/{file}.png",tex.EncodeToPNG());
        RenderTexture.active=active;
        cam.targetTexture=old;
        RenderTexture.ReleaseTemporary(rt);
        Object.Destroy(tex);
    }

    static void Finish(int code)
    {
        Debug.Log("Day cycle result "+code);
        SessionState.SetBool(Key,false);
        EditorApplication.update-=Step;
        EditorApplication.Exit(code);
    }
}
