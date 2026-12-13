using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ToyDash;

[InitializeOnLoad]
internal static class VacuumPreviewCapture
{
    const string Request = "Temp/vacuum-preview-request";
    static bool testHandling;
    static string Folder => testHandling ? "outputs/vacuum/handling/" : "outputs/vacuum/survival/";
    static bool entry, hit, result, landing;
    static int battle, captureFrame, lastFrame, lastCount;
    static bool record, dashSent, dashSeen, dashReady;

    static Vector3 origin;
    static Quaternion facing;
    static bool tracking, placed, verdict;
    static VacuumPreviewCapture() { EditorApplication.update += Check; }

    // Survive nearer the edge, then verify both ring-outs after six full seconds.
    static void PreviewFinalPositions(SheepArena arena, int fixture)
    {
        var host = GameObject.Find("Shepherd Vacuum").transform;
        var rival = GameObject.Find("Viewer Vacuum").transform;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        float radius = (float)typeof(SheepArena).GetField("arenaRadius",flags).GetValue(arena);
        host.localPosition = Vector3.left*radius*(fixture == 3 ? 1.05f : fixture == 1 ? .83f : .4f);
        rival.localPosition = Vector3.right*radius*(fixture == 2 ? 1.05f : .1f);
        typeof(SheepArena).GetField("vacuumSeconds",flags).SetValue(arena,fixture == 1 ? .48f : 3.5f);
    }
    static void Check()
    {
        if (!File.Exists(Request)) return;
        if (!EditorApplication.isPlaying && (EditorApplication.isCompiling || EditorApplication.isUpdating)) return;
        if (!EditorApplication.isPlaying)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPaused) EditorApplication.isPlaying = true;
            return;
        }
        if (EditorApplication.isPaused) EditorApplication.isPaused = false;
        if (!Application.isPlaying || Time.unscaledTime < 1) return;
        if (Time.timeScale == 0 && File.ReadAllText(Request).Trim()=="start") Time.timeScale = 1;
        if (File.ReadAllText(Request).Trim()=="restart")
        {
            File.WriteAllText(Request,"start");
            EditorApplication.ExitPlaymode();
            return;
        }
        var hud = Object.FindFirstObjectByType<SheepHud>();
        if (!hud || SceneManager.GetActiveScene().name != "ToyDash_Playtest")
        {
            if (SceneManager.GetActiveScene().name == "ToyDash_Playtest") return;
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/ToyDash_Playtest.unity", new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
        var arena = Object.FindFirstObjectByType<SheepArena>();
        if (!arena) return;
        if (arena.Round == null)
        {
            File.WriteAllText(Request,"start");
            EditorApplication.isPlaying = false;
            return;
        }
        string mode = File.ReadAllText(Request).Trim();
        if (mode == "start" || mode == "handling")
        {
            testHandling = mode == "handling";
            EditorApplication.isPaused = false;
            if (!Object.FindFirstObjectByType<Adventure.Player.ShepherdAnimator>())
                typeof(SelectedPlayerCharacter).GetMethod("ApplyToScene",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(null,new object[] { arena.gameObject.scene,LoadSceneMode.Single });
            hud.StartRound();
            if (arena.Round.Status == RoundStatus.Paused) hud.Resume();
            hud.ReceiveLiveGift("RobotVacuum",1,"Orange",null);
            tracking = false;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder+"check.txt","Start "+arena.Round.Score+"\n");
            File.WriteAllText(Request,"capture");
            battle = 0;
            record = File.Exists("Temp/record-vacuum");
            if (record)
            {
                File.WriteAllText(Folder+"hits.txt","");
                Directory.CreateDirectory("Temp/VacuumSurvivalShots");
                Time.captureFramerate = 30;
                captureFrame = 0;
            }

            entry = hit = result = false;
            return;
        }
        var motor = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        var stage = GameObject.Find("Robot Vacuum Duel");
        if (!stage)
        {
            if (!tracking)
            {
                if (Time.frameCount%60==0) File.AppendAllText(Folder+"check.txt",$"Waiting {arena.Round.Status} panel={SheepHud.GiftPanelOpen} scale={Time.timeScale} frame={Time.frameCount}\n");
                return;
            }
            File.AppendAllText(Folder+"check.txt",$"Return {motor.transform.position:F3} distance={Vector3.Distance(origin,motor.transform.position):F4} angle={Quaternion.Angle(facing,motor.transform.rotation):F2} motor={motor.enabled} score={arena.Round.Score}\n");
            tracking = false;
            if (++battle == 4)
            {
                if (record)
                {
                    Time.captureFramerate = 0;
                    File.Delete("Temp/record-vacuum");
                }
                arena.PreviewDrive = null;
                File.Delete(Request);
                return;
            }
            motor.TeleportAndReset(new Vector3(-6.7f,.21f,.3f),Quaternion.Euler(0,120*battle,0));
            hud.ReceiveLiveGift("RobotVacuum",1,"Orange",null);
            result = false;
            return;
        }
        if (!tracking)
        {
            tracking = true;
            lastCount = 4;
            dashSent = dashSeen = dashReady = false;
            verdict = landing = placed = false;
            var music = stage.GetComponent<AudioSource>();
            File.AppendAllText(Folder+"check.txt",$"Track={music.clip.name} playing={music.isPlaying} duration={music.clip.length}\n");
            origin = arena.DuelOrigin;
            facing = arena.DuelFacing;
            File.AppendAllText(Folder+"check.txt",$"From {origin:F3} yaw={facing.eulerAngles.y:F2} center={stage.transform.position:F3} forward={stage.transform.forward:F2}\n");
        }
        float age = arena.DuelAge;
        float driving = age-arena.DuelStartTime;
        int count = Mathf.Max(0,Mathf.CeilToInt(-driving));
        if (battle == 0 && count < lastCount)
        {
            lastCount = count;
            var host = stage.transform.Find("Shepherd Vacuum");
            var viewer = stage.transform.Find("Viewer Vacuum");
            File.AppendAllText(Folder+"check.txt",$"count={count} age={age:F3} clock={arena.DuelSecondsLeft:F3} host={host.localPosition:F3} viewer={viewer.localPosition:F3}\n");
            ScreenCapture.CaptureScreenshot(Folder+"count"+count+".png",count==0 ? 3 : 1);
        }
        if (record && battle == 0 && lastFrame != Time.frameCount)
        {
            lastFrame = Time.frameCount;
            if (arena.DuelHit > 0) File.AppendAllText(Folder+"hits.txt",$"{captureFrame} {arena.DuelHit}\n");
            ScreenCapture.CaptureScreenshot($"Temp/VacuumSurvivalShots/shot{captureFrame++:D4}.png");
        }
        if (battle > 0 && !placed && driving >= 0)
        {
            PreviewFinalPositions(arena,battle);
            placed = true;
        }

        arena.PreviewDrive = battle == 0 ? Vector3.right : Vector3.zero;
        if (battle == 0 && !testHandling && arena.DuelResult == null)
        {
            if (!dashSent && driving >= .42f)
            {
                arena.PreviewDash = true;
                dashSent = true;
            }
            if (!dashSeen && arena.DuelCooldown > 0)
            {
                dashSeen = true;
                File.AppendAllText(Folder+"check.txt",$"dash {driving:F3} cooldown={arena.DuelCooldown:F3} difficulty={arena.DuelDifficulty:F2}\n");
                ScreenCapture.CaptureScreenshot(Folder+"dash.png");
            }
            if (dashSeen && !dashReady && arena.DuelCooldown <= 0)
            {
                dashReady = true;
                File.AppendAllText(Folder+"check.txt",$"ready {driving:F3}\n");
            }
        }
        if (testHandling && battle == 0 && driving < 1.3f)
        {
            arena.PreviewDrive = driving < .4f ? Vector3.forward :
                driving < .7f ? Vector3.zero : driving < 1.08f ? Vector3.back : Vector3.forward;
            var car = stage.transform.Find("Shepherd Vacuum");
            File.AppendAllText(Folder+"check.txt",$"age={age:F3} z={car.localPosition.z:F4} input={arena.PreviewDrive.Value.z}\n");
        }
        if (!entry && age>.66f) { entry=true; ScreenCapture.CaptureScreenshot(Folder+"arrival.png"); }
        if (!hit && arena.DuelHit>.2f && arena.DuelHit<.75f && arena.DuelResult==null) { hit=true; ScreenCapture.CaptureScreenshot(Folder+"impact.png"); }
        if (!verdict && arena.DuelResult != null && arena.ResultTime < 2.48f)
        {
            verdict = true;
            ScreenCapture.CaptureScreenshot(Folder+"verdict"+battle+".png");
        }
        if (!landing && arena.DuelResult != null && arena.ResultTime < .76f)
        {
            landing = true;
            ScreenCapture.CaptureScreenshot(Folder+"landing"+battle+".png");
        }
        if (!result && arena.DuelResult!=null && arena.ResultTime < 1.46f)
        {
            result=true;
            File.AppendAllText(Folder+"check.txt",(battle==0 ? (testHandling ? "Handling " : "Hold right ") : "Survival fixture ")+battle+" "+arena.DuelResult+" time="+age+" margins="+arena.DuelMargins+" score before="+arena.Round.Score+"\n");
            ScreenCapture.CaptureScreenshot(Folder+"finish"+battle+".png");
        }
    }
}
