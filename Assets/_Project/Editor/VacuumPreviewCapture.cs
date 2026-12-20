using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ToyDash;

[InitializeOnLoad]
internal static class VacuumPreviewCapture
{
    const string Qa = "VacuumPreview.QA";
    const string Folder = "Logs/VacuumScreens/";
    static int phase, before, collected;
    static float travelled, elapsed, peak;
    static Vector3 last, origin;
    static bool started, driving, captured;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch only");
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder+"check.txt","");
        SessionState.SetBool(Qa,true);
        EditorApplication.EnterPlaymode();
    }

    static VacuumPreviewCapture() => EditorApplication.update += Check;

    static void Check()
    {
        if (!SessionState.GetBool(Qa,false) || !Application.isPlaying) return;
        if (Time.realtimeSinceStartup > 120) { Debug.LogError("Vacuum timeout"); EditorApplication.Exit(2); return; }
        var arena = Object.FindFirstObjectByType<SheepArena>();
        var hud = Object.FindFirstObjectByType<SheepHud>();
        if (!arena || !hud || Time.frameCount < 3) return;
        var side = phase == 0 ? Polarity.Catch : Polarity.Chase;
        if (!started)
        {
            if (!Object.FindFirstObjectByType<Adventure.Player.ShepherdAnimator>())
                typeof(SelectedPlayerCharacter).GetMethod("ApplyToScene",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(null,new object[] { arena.gameObject.scene,LoadSceneMode.Single });
            Time.captureFramerate = 24;
            hud.StartRound();
            if (arena.Round.Status == RoundStatus.Paused) hud.Resume();
            started = true;
        }
        if (!driving)
        {
            if (arena.Round.Status != RoundStatus.Playing) return;
            arena.Round.Force(side);
            hud.ReceiveLiveGift("RobotVacuum",1,"Orange",null);
            driving = true;
            before = arena.Round.SheepCount;
            origin = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().transform.position;
            last = origin;
            travelled = elapsed = peak = 0;
            return;
        }
        if (arena.LabDuel)
        {
            var root = GameObject.Find("Robot Vacuum");
            var car = root.transform.Find("Shepherd Vacuum");
            travelled += Vector3.Distance(last,car.position);
            last = car.position;
            elapsed = arena.DuelAge;
            collected = arena.VacuumCollected;
            float t = arena.DuelAge;
            arena.PreviewDrive = arena.PreviewSteer();
            peak = Mathf.Max(peak,Mathf.Abs(arena.PreviewBounce));
            if (t<9.9f && arena.PreviewBallVisible) { Debug.LogError("Ball visible during drive"); EditorApplication.Exit(2); return; }
            if ((t>11 && t<11.05f) || (!captured && t > .75f) || (t > 4 && t < 4.05f))
            {

                if (!root || !Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().enabled || root.transform.Find("Sheep") || root.transform.Find("Viewer Vacuum") || root.transform.Find("Grain"))
                { Debug.LogError("Unexpected vacuum targets"); EditorApplication.Exit(2); return; }
                var cam = Camera.main;
                var previous = cam.targetTexture;
                var active = RenderTexture.active;
                var target = RenderTexture.GetTemporary(960,540,24);
                var pixels = new Texture2D(960,540,TextureFormat.RGB24,false);
                try
                {
                    cam.targetTexture = target;
                    cam.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0,0,960,540),0,0);
                    pixels.Apply();
                    File.WriteAllBytes(Folder+side+(t>10?"Return":captured?"Moving":"")+".png",pixels.EncodeToPNG());
                }
                finally
                {
                    cam.targetTexture = previous;
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(target);
                    Object.Destroy(pixels);
                }
                captured = true;
            }
            return;
        }
        if (elapsed == 0) return;
        collected = arena.VacuumCollected;
        before = arena.PreviewStartingScore;
        int gain = arena.Round.SheepCount-before;
        var motor = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        float offset = Vector3.Distance(motor.transform.position,origin);
        File.AppendAllText(Folder+"check.txt",$"{side} {before} -> {arena.Round.SheepCount} +{gain}, collected={collected}, elapsed={elapsed:F2}, travel={travelled:F2}, offset={offset:F3}, enabled={motor.enabled}, emitted={arena.PreviewLaunched}, landed={arena.PreviewLanded}, bounce={peak:F3}\n");
        if (gain!=(collected==0 ? 0 : System.Math.Min(349,248+collected)) || travelled < 1 || !motor.enabled || arena.VacuumPoints != gain || elapsed < 9.8f)
        { Debug.LogError("Vacuum drive, payout or return failed"); EditorApplication.Exit(2); return; }
        if (!captured || collected <= 0 || collected!=arena.PreviewLaunched || collected!=arena.PreviewLanded || peak<.01f || !arena.PreviewBallVisible) { EditorApplication.Exit(2); return; }
        arena.PreviewDrive = null;
        driving = captured = false;
        if (++phase == 2) { SessionState.SetBool(Qa,false); EditorApplication.Exit(0); }
    }
}
