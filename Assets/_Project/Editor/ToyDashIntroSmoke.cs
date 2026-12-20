using System.Reflection;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[InitializeOnLoad]
public static class ToyDashIntroSmoke
{
    const string Pending="ToyDash.IntroSmoke";
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static int stage;
    static float next, deadline;
    static Keyboard keyboard;
    static Mouse mouse;
    static bool click, atBox, warningShot, chaseShot;
    static KeyboardState held;
    static void FeedInput()
    {
        if(keyboard!=null && keyboard.added && InputState.currentUpdateType==InputUpdateType.Dynamic)
        {
            InputSystem.QueueStateEvent(keyboard,held);
            if(mouse!=null) InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left,click));
        }
    }
    static SheepHud hud;
    static SheepArena arena;
    static readonly float[] Lines={0,1.8f,4.5f,6.6f,8.7f,11,21.5f,23.5f,26,27.5f,34,35,35.5f,36,38,40.5f,41.8f,44,46.5f,48.5f,51,53,55.5f};
    static RectTransform Panel(string id) => (RectTransform)typeof(SheepHud).GetField(id,Flags).GetValue(hud);
    static void Press(string id)
    {
        var panel=Panel(id);
        if(!panel.gameObject.activeInHierarchy) throw new System.Exception("Inactive "+id);
        panel.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
    }
    static ToyDashIntroSmoke()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(!SessionState.GetBool(Pending,false)) return;
            Record("State "+state);
            if(state!=PlayModeStateChange.EnteredPlayMode) return;
            SessionState.EraseBool(Pending);
            EditorApplication.update+=Check;
        };
    }
    static void Record(string message)=>System.IO.File.AppendAllText("Logs/intro-scene.txt",message+"\n");
    static void Done(int code)
    {
        Record("Exit "+code);
        InputSystem.onBeforeUpdate-=FeedInput;
        if(keyboard!=null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        keyboard=null;
        if(mouse!=null && mouse.added) InputSystem.RemoveDevice(mouse);
        mouse=null;
        EditorApplication.update-=Check;
        if(Application.isBatchMode) EditorApplication.Exit(code);
        else EditorApplication.ExitPlaymode();
    }
    [MenuItem("Tools/Toy Dash/Run Intro Smoke")]
    public static void Run()
    {
        if(!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode ||
           UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="ToyDash_Playtest")) return;
        if(Application.isBatchMode) EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        stage=0;
        next=0;
        SessionState.SetBool(Pending,true);
        EditorApplication.EnterPlaymode();
    }
    static int approachFrame;
    static float sprintSeen, hitSeen;
    static Vector3 approachCamera;
    static float approachDrift;
    static void Check()
    {
        if(!EditorApplication.isPlaying || Time.time<next || Time.frameCount<5) return;
        next=Time.time+.22f;
        try
        {
            if(stage==0)
            {
                hud=Object.FindFirstObjectByType<SheepHud>();
                arena=Object.FindFirstObjectByType<SheepArena>();
            }
            else if(stage==1)
            {
                if(arena.WildCount!=6 || arena.Round.Status==RoundStatus.Playing) throw new System.Exception("Call setup");
                var phone=hud.GetComponentInChildren<IntroArt>();
                if(!phone || !phone.texture || phone.texture.width*2!=phone.texture.height*3)
                    throw new System.Exception("Missing RanchCall atlas");
                keyboard=InputSystem.AddDevice<Keyboard>("Intro Test");
                mouse=InputSystem.AddDevice<Mouse>("Intro test mouse");
                click=atBox=warningShot=chaseShot=false;
                sprintSeen=hitSeen=-1;
                held=default;
                if(Application.isBatchMode)
                {
                    // A hidden editor has no focused Game view to deliver device events.
                    InputSystem.settings=Object.Instantiate(InputSystem.settings);
                    InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.EnableDevice(keyboard);
                    InputSystem.EnableDevice(mouse);
                    keyboard.MakeCurrent();
                    mouse.MakeCurrent();
                    var orbit=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonOrbitCamera>();
                    typeof(Adventure.Player.ThirdPersonOrbitCamera).GetField("lockCursor",Flags).SetValue(orbit,false);
                }
                InputSystem.onBeforeUpdate+=FeedInput;
                Press("phoneHit");
                deadline=Time.time+10;
            }
            else if(stage-2<Lines.Length)
            {
                float expected=Lines[stage-2];
                float now=(float)typeof(SheepHud).GetField("callTime",Flags).GetValue(hud);
                if(arena.Round.Status==RoundStatus.Playing || arena.Round.Score!=SheepRound.StartingSheep) throw new System.Exception("Early start");
                if(now==11 || now==17)
                {
                    var labels=Panel("hintBar").GetComponentsInChildren<UnityEngine.UI.Text>();
                    if(!System.Array.Exists(labels,l=>l.text=="WASD") || !System.Array.Exists(labels,l=>l.text=="Shift"))
                        throw new System.Exception("Missing simultaneous movement prompts");
                }
                if(now>=21.5f && now<34)
                {
                    var flock=(System.Collections.IList)typeof(SheepArena).GetField("flock",Flags).GetValue(arena);
                    var lead=flock[0];
                    var halo=(Transform)lead.GetType().GetField("Halo").GetValue(lead);
                    var skin=(SkinnedMeshRenderer)lead.GetType().GetField("Model").GetValue(lead);
                    bool dressed=now<31.5f;
                    if(!halo || halo.gameObject.activeInHierarchy!=dressed ||
                       (skin.sharedMesh==Resources.Load<Mesh>("ToyDash/FollowerBonnet"))!=dressed ||
                       skin.sharedMaterials.Length!=(dressed?2:1))
                        throw new System.Exception("Unexpected follower outfit at "+now);
                }
                if(now>=29.5f && now<31.5f && !warningShot)
                {
                    if(!Panel("dialogue").gameObject.activeInHierarchy || !Panel("switchRoot").gameObject.activeInHierarchy ||
                       Panel("advanceArea").gameObject.activeInHierarchy || Panel("marker").anchoredPosition.x>=0)
                        throw new System.Exception("Missing automatic darkening warning");
                    warningShot=true;
                    ScreenCapture.CaptureScreenshot("Logs/intro-warning.png");
                }
                if(now>=31.5f && now<34)
                {
                    var key=(UnityEngine.UI.Text)typeof(SheepHud).GetField("actionKey",Flags).GetValue(hud);
                    if(!key.isActiveAndEnabled || key.text!="Shift") throw new System.Exception("Missing sprint prompt");
                    if(sprintSeen<0) sprintSeen=Time.time;
                    if(now>=32.3f && !chaseShot){chaseShot=true; ScreenCapture.CaptureScreenshot("Logs/intro-chase.png");}
                    if(hitSeen<0 && (bool)typeof(SheepArena).GetField("introHit",Flags).GetValue(arena))
                    {
                        hitSeen=Time.time;
                        ScreenCapture.CaptureScreenshot("Logs/intro-after-hit.png");
                    }
                }
                if(now==34)
                {
                    Record($"Sprint prompt observed {Time.time-sprintSeen:F2}s, after hit {Time.time-hitSeen:F2}s");
                    // Allow for the polling interval.
                    if(hitSeen<0 || Time.time-sprintSeen<2.7f || Time.time-hitSeen<1.2f || Panel("hintBar").gameObject.activeInHierarchy)
                        throw new System.Exception("Unexpected sprint prompt duration");
                }
                if(expected==44 && now<44 && !atBox)
                {
                    // Let the orbit settle against the starting crate before teleporting.
                    var cameraPosition=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonOrbitCamera>().transform.position;
                    if(approachFrame<0)
                    {
                        approachFrame=Time.frameCount;
                        approachCamera=cameraPosition;
                        approachDrift=0;
                    }
                    approachDrift=Mathf.Max(approachDrift,Vector3.Distance(cameraPosition,approachCamera));
                    if(Time.frameCount-approachFrame<30)
                    {
                        next=Time.time;
                        return;
                    }
                    Record($"Stationary intro camera drift {approachDrift:F4} m");
                    if(approachDrift>.08f) throw new System.Exception("Unstable intro camera at crate");
                    var station=(Transform)typeof(SheepArena).GetField("toyBase",Flags).GetValue(arena);
                    var motor=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
                    // Isolate station interaction from platform traversal.
                    motor.TeleportAndReset(station.position+Vector3.up*.04f,station.rotation);
                    atBox=true;
                    next=Time.time+.5f;
                    return;
                }
                if(expected==44 && now<44) held=new KeyboardState(Key.F);
                if(now==35.5f && expected==36 || now==44 && expected==46.5f) click=!click;
                if(now<expected && Time.time<deadline)
                {
                    if(Time.time>deadline-2)
                        Debug.Log($"Waiting at {now} move={Object.FindFirstObjectByType<Adventure.Player.PlayerInputReader>().Move} feet={Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().FootPosition}");
                    return;
                }
                if(now!=expected) throw new System.Exception($"Expected {expected}, got {now}");
                if((now==27.5f || now==48.5f) && !Panel("advanceArea").gameObject.activeInHierarchy && Time.time<deadline)
                    return;
                VerifyCue(now);
                if(now==41.8f) { approachFrame=-1; next=Time.time+.6f; }
                if(now==41.8f || now==44)
                {
                    var cam=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonOrbitCamera>();
                    var motor=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
                    var station=(Transform)typeof(SheepArena).GetField("toyBase",Flags).GetValue(arena);
                    Record($"Camera {cam.transform.position} feet {motor.FootPosition} station {station.position} angles {cam.transform.eulerAngles}");
                }
                if(now==35.5f || now==35 || now==46.5f || now==11 || now==21.5f || now==41.8f || now==44 || now==1.8f || now==38f)
                    ScreenCapture.CaptureScreenshot($"Logs/intro-{stage}.png");
                bool action=now==35.5f || now==11 || now==41.8f || now==44;
                if(Panel("advanceArea").gameObject.activeInHierarchy==action)
                    throw new System.Exception("Unexpected dialogue at "+now);
                held=now==11 ? new KeyboardState(Key.W) : default;
                click=now==44 || now==35.5f;
                if(!action) Press("advanceArea");
                if(now==38f) next=Time.time+1f;
                Record("Intro check "+now);
                deadline=Time.time+10;
                if(now==55.5f) next=Time.time+.8f;
            }
            else
            {
                if(arena.Round.Status!=RoundStatus.Playing || arena.Round.Side!=Polarity.Catch ||
                    arena.Round.CatchTotal!=0 || arena.Round.RunTotal!=0 ||
                    arena.Round.SheepCount!=SheepRound.StartingSheep || arena.Round.ToyAmmo!=5 || arena.Round.ToyReload!=0 ||
                    hud.GetComponentInChildren<IntroArt>() || typeof(SheepArena).GetProperty("IntroRound",Flags).GetValue(arena)!=null)
                    throw new System.Exception("Round restoration");
                Debug.Log("INTRO PASS");
                Done(0);
            }
            stage++;
        }
        catch(System.Exception e) { Record(e.ToString()); Debug.LogException(e); Done(1); }
    }

    static void VerifyCue(float cue)
    {
        var demo=(SheepRound)typeof(SheepArena).GetProperty("IntroRound",Flags).GetValue(arena);
        if(demo==null || demo.Side!=(cue<31.5f ? Polarity.Catch : Polarity.Chase))
            throw new System.Exception("Unexpected role at "+cue);
        int gain=demo.SheepCount-SheepRound.StartingSheep;
        if(cue>=41.8f && cue<51)
        {
            var score=(UnityEngine.UI.Text)typeof(SheepHud).GetField("score",Flags).GetValue(hud);
            if(!score.isActiveAndEnabled || score.text!=demo.SheepCount.ToString())
                throw new System.Exception($"Missing or stale sheep count at {cue}, expected {demo.SheepCount}");
        }
        if(cue>=46.5f ? gain<1 || gain>6 : gain!=(cue>=36 || cue>=21.5f && cue<31.5f ? 1 : 0))
            throw new System.Exception($"Unexpected flock at {cue}, gain={gain}");
        if(cue==46.5f) Record("Sheep recovered "+gain);
        if(demo.ToyAmmo!=(cue<45.5f ? 5 : 4) || demo.CatchTotal!=(cue<36 ? 0 : SheepRound.WaterGunPoints)+(cue<45.5f || gain==1 ? 0 : SheepRound.CannonShotPoints))
            throw new System.Exception("Missing toy demonstration at "+cue);
        var motor=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        bool controls=cue==35.5f || cue>=11 && cue<21.5f || cue==41.8f;
        if(!motor || motor.enabled!=controls) throw new System.Exception("Unexpected controls at "+cue);
        if(cue>=55.5f && !Object.FindFirstObjectByType<SleepingQuilt>())
            throw new System.Exception("Missing sleeping owner");
    }
}
