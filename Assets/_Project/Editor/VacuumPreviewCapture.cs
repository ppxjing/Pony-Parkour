using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ToyDash;

[InitializeOnLoad]
internal static class VacuumPreviewCapture
{
    const string Request = "Temp/vacuum-preview-request";
    const string Folder = "outputs/vacuum/finale/";
    static bool entry, hit, result, landing;
    static int battle, captureFrame, lastFrame;
    static bool record;

    static Vector3 origin;
    static Quaternion facing;
    static bool tracking, placed, verdict;
    static VacuumPreviewCapture() { EditorApplication.update += Check; }

    // Place each side at a known disadvantage for the final half-second.
    static void PreviewFinalPositions(SheepArena arena, bool hostLeads)
    {
        var host = GameObject.Find("Shepherd Vacuum").transform;
        var rival = GameObject.Find("Viewer Vacuum").transform;
        host.localPosition = Vector3.left*(hostLeads ? .55f : 4.7f);
        rival.localPosition = Vector3.right*(hostLeads ? 4.7f : .55f);
        typeof(SheepArena).GetField("vacuumSeconds",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(arena,.48f);
    }

    static void Check()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (!EditorApplication.isPlaying)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPaused) EditorApplication.isPlaying = true;
            return;
        }
        if (!Application.isPlaying || Time.timeSinceLevelLoad < 1) return;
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
        if (File.ReadAllText(Request).Trim() == "start")
        {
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
                Directory.CreateDirectory("Temp/VacuumFinaleShots");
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
            if (!tracking) return;
            File.AppendAllText(Folder+"check.txt",$"Return {motor.transform.position:F3} distance={Vector3.Distance(origin,motor.transform.position):F4} angle={Quaternion.Angle(facing,motor.transform.rotation):F2} motor={motor.enabled} score={arena.Round.Score}\n");
            tracking = false;
            if (++battle == 3)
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
            verdict = landing = placed = false;
            var music = stage.GetComponent<AudioSource>();
            File.AppendAllText(Folder+"check.txt",$"Track={music.clip.name} playing={music.isPlaying} duration={music.clip.length}\n");
            origin = arena.DuelOrigin;
            facing = arena.DuelFacing;
            File.AppendAllText(Folder+"check.txt",$"From {origin:F3} yaw={facing.eulerAngles.y:F2} center={stage.transform.position:F3} forward={stage.transform.forward:F2}\n");
        }
        float age = arena.DuelAge;
        if (record && battle == 0 && lastFrame != Time.frameCount)
        {
            lastFrame = Time.frameCount;
            if (arena.DuelHit > 0) File.AppendAllText(Folder+"hits.txt",$"{captureFrame} {arena.DuelHit}\n");
            ScreenCapture.CaptureScreenshot($"Temp/VacuumFinaleShots/shot{captureFrame++:D4}.png");
        }
        if (battle > 0 && !placed && age >= 1)
        {
            PreviewFinalPositions(arena,battle==1);
            placed = true;
        }

        arena.PreviewDrive = battle == 0 ? Vector3.right : Vector3.zero;
        if (!entry && age>.66f) { entry=true; ScreenCapture.CaptureScreenshot(Folder+"arrival.png"); }
        if (!hit && arena.DuelHit>.2f && arena.DuelHit<.75f && arena.DuelResult==null) { hit=true; ScreenCapture.CaptureScreenshot(Folder+"impact.png"); }
        if (!verdict && arena.DuelResult != null && arena.ResultTime < 1.85f)
        {
            verdict = true;
            ScreenCapture.CaptureScreenshot(Folder+"verdict"+battle+".png");
        }
        if (!landing && arena.DuelResult != null && arena.ResultTime < .29f)
        {
            landing = true;
            ScreenCapture.CaptureScreenshot(Folder+"landing"+battle+".png");
        }
        if (!result && arena.DuelResult!=null && arena.ResultTime < .81f)
        {
            result=true;
            File.AppendAllText(Folder+"check.txt",(battle==0 ? "Hold right " : "Timeout fixture ")+battle+" "+arena.DuelResult+" time="+age+" margins="+arena.DuelMargins+" score before="+arena.Round.Score+"\n");
            ScreenCapture.CaptureScreenshot(Folder+"finish"+battle+".png");
        }
    }
}
