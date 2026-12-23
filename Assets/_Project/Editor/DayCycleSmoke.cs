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
    static int expectedBites;
    static float impactTime;
    static float catchTime;
    static float sampleStart;
    static float sheepSize, compressedDistance;
    static readonly int[] samples={1,3,100,SheepRound.MaxSheep};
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
        if (Application.isBatchMode && EditorApplication.isPaused) EditorApplication.isPaused = false;
        if(start==0) start=EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup-start>100) { Debug.LogError($"Timeout at {frame}, Unity frame {Time.frameCount}, pause {EditorApplication.isPaused}"); Finish(1); return; }
        if (Time.frameCount==previousFrame) return;
        previousFrame=Time.frameCount;
        try
        {
            var a=Object.FindFirstObjectByType<SheepArena>();
            if (a && a.Round.Status == RoundStatus.Setup && Time.frameCount > 3)
            {
                var hud = Object.FindFirstObjectByType<SheepHud>();
                if (hud) hud.StartRound();
                return;
            }
            if (!a || a.Round.Status!=RoundStatus.Playing) return;
            // Spawn sites are sampled over multiple frames and must be out of view.
            if(frame==29 && a.WildCount<a.DayPopulation && Time.frameCount<500) return;
            if(frame==17 && sample<samples.Length)
            {
                a.Round.LabSetSheep(samples[sample]);
                if(sampleStart==0) sampleStart=Time.time;
                if(sample==1)
                {
                    var settings=new SerializedObject(a);
                    settings.FindProperty("flockSizeMultiplier").floatValue=Time.time-sampleStart<1 ? .5f : 1f;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    if(Time.time-sampleStart>.4f && Time.time-sampleStart<1)
                        compressedDistance=GameObject.Find("Rolling flock").transform.GetChild(0).localPosition.magnitude;
                }
                if(Time.time-sampleStart<2.5f) return;
                var shell=GameObject.Find("Rolling flock").transform;
                if(samples[sample]<=3 && (shell.GetComponentsInChildren<MeshRenderer>().Length!=samples[sample]
                    || shell.localScale!=Vector3.one)) { Finish(16); return; }
                if(sample==0 && GameObject.Find("Catch +1")) { Finish(21); return; }
                var first=shell.GetChild(0);
                if(sample==0) sheepSize=first.lossyScale.x;
                if(sample==1 && (compressedDistance<=0 || first.localPosition.magnitude<=compressedDistance)) { Finish(15); return; }
                var partsNow=shell.GetComponentsInChildren<MeshRenderer>();
                foreach(var part in partsNow)
                    if(Mathf.Abs(part.transform.lossyScale.x-sheepSize)>.001f) { Finish(14); return; }
                if(partsNow.Length!=Mathf.Min(samples[sample],SheepArena.ShellLimit)) { Finish(22); return; }
                Capture($"Flock-{samples[sample]}");
                if(samples[sample]==SheepRound.MaxSheep)
                {
                    var motor=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
                    var feet=motor.FootPosition;
                    var ahead=Vector3.ProjectOnPlane(shell.position-feet,Vector3.up);
                    float h=motor.GetComponent<CharacterController>().bounds.size.y;
                    var cam=Camera.main.transform;
                    var pos=cam.position;
                    var rot=cam.rotation;
                    var focus=feet+Vector3.up*h*.7f+ahead.normalized*h*.4f;
                    cam.position=focus+Vector3.Cross(Vector3.up,ahead.normalized)*h*1.9f;
                    cam.LookAt(focus);
                    Capture("Flock-PushSide");
                    cam.SetPositionAndRotation(pos,rot);
                    Debug.Log($"Push distance={ahead.magnitude} radius={shell.position.y-feet.y} body={h}");
                }
                Debug.Log($"Size sample {samples[sample]}: sheep={sheepSize}, diameter={first.localPosition.magnitude*2+sheepSize}, parts={partsNow.Length}");
                sample++;
                sampleStart=0;
                a.Round.LabSetSheep(1900);
                return;
            }
            if(frame==11 && Time.time-catchTime<.48f) return;
            if(frame==58 && Time.time-impactTime<.48f) return;
            if(frame==59 && Time.time-impactTime<1.15f) return;
            int f=++frame;
            if(f==9)
            {
                var openingBall=GameObject.Find("Rolling flock");
                if(a.Round.Score!=SheepRound.StartingSheep || !openingBall ||
                   openingBall.GetComponentsInChildren<MeshRenderer>().Length==0) { Finish(23); return; }
                Capture("OpeningFlock");
            }
            if(f==10) a.LabTouchFlock(1);
            if(f==11 && (GameObject.Find("Rolling flock").transform.localScale!=Vector3.one || GameObject.Find("Sheep contact"))) { Finish(17); return; }
            if(f==11) catchTime=Time.time;
            if(f==12)
            {
                var label=GameObject.Find("Catch +1");
                if(!label || label.GetComponent<UnityEngine.UI.Text>().text!="+1" ||
                   GameObject.Find("Catch fleece") || GameObject.Find("Sheep contact")) { Finish(20); return; }
                Capture("CatchAmount");
            }
            if(f==15)
            {
                if(a.Round.SheepCount<=SheepRound.StartingSheep) { Finish(5); return; }
                a.Round.LabSetSheep(1900);
            }
            if(f==34)
            {
                if(a.Round.SwitchRemaining<=0) { Finish(7); return; }
                a.Round.Tick(3);
            }
            if(f>=40 && f<=60) a.LabCheckPack();
            if(f==40)
            {
                var wolf=GameObject.Find("Night Wolf");
                Debug.Log("Night population "+a.WildCount);
                float wolfScale = 3.2f * SheepArena.WolfModelScale / SheepArena.ShepherdModelScale;
                if(a.WildCount-a.LabNightWhites!=a.Round.ChaseCapacity || !wolf || wolf.transform.localScale != Vector3.one * wolfScale ||
                    !Mathf.Approximately(wolf.transform.localPosition.y, -.017f * wolfScale)) { Finish(12); return; }
                var shell=GameObject.Find("Rolling flock").transform;
                beforeImpact=shell.GetChild(0).localPosition.magnitude;
                Capture("BeforeWolfHit");
                expectedBites = Mathf.Min(a.Round.BaseCloseWolfLimit, SheepRound.WolvesPerWave);
                a.LabTouchFlock(12);
            }
            if(f==41)
            {
                var shell=GameObject.Find("Rolling flock").transform;
                float after=shell.GetChild(0).localPosition.magnitude;
                Debug.Log($"Wolf impact: scale={shell.localScale.x}, radius before={beforeImpact}, after={after}");
                if(shell.localScale != Vector3.one || after>=beforeImpact) { Finish(13); return; }
                Debug.Log($"Dropped sheep: {a.ActiveWolfDrops}");
                impactTime=Time.time;
                a.LabBlockRepeatHits();
                if(a.ActiveWolfDrops!=0 || a.WildCount-a.LabNightWhites!=a.Round.ChaseCapacity) { Finish(18); return; }
                Capture("WolfHit");
            }
            // Both close slots and the independent wave cap constrain a pile-up.
            if(f==50 && a.Round.SheepCount!=1900-expectedBites) { Finish(6); return; }
            if(f==51)
            {
                if(a.LabNightWhites!=a.NightWhiteCount) { Finish(21); return; }
                a.LabTouchFlock(1, nightWhite:true);
            }
            if(f==52 && a.Round.SheepCount!=1901-expectedBites) { Finish(22); return; }
            if(f==59) Capture("WolfRest");
            if(f==30 || f==60 || f==90)
            {
                var ball=GameObject.Find("Rolling flock");
                Debug.Log($"Flock smoke {f} {a.Round.Side} count={a.Round.SheepCount} parts={(ball?ball.GetComponentsInChildren<MeshRenderer>().Length:0)} time={a.Round.PhaseRemaining}");
                if (f==30 && !ball) { Finish(2); return; }
                Capture($"DayCycle{f}");
                if(f==30)
                {
                    Debug.Log("Day population "+a.WildCount);
                    if(a.WildCount!=a.DayPopulation) { Finish(11); return; }
                    var hud=Object.FindFirstObjectByType<SheepHud>();
                    if(!hud.ReceiveLiveGift("MeadowMusicBox",1,"Smoke",null,"test",paid:true)) { Finish(8); return; }
                }
                if(f==60)
                {
                    if(a.ActiveWolfDrops!=0 || ball.transform.localScale!=Vector3.one) { Finish(19); return; }
                    a.Round.LabSetSheep(-5);
                }
                if(f==90)
                {
                    if(ball || a.Round.Score!=0) { Finish(3); return; }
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
