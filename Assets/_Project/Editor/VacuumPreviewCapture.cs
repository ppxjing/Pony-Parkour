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
    static int phase, collected, props, trees;
    static TerrainData original;
    static float finishedAt;
    static float travelled, elapsed, peak;
    static Vector3 last, origin;
    static bool started, driving, captured, sawIcon;
    static GameObject[] propsBefore;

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

    static int airborne, particles, lastFrame;
    static float requestAt;
    static bool totalShown, midRestore, checkedLeader;
    static void Capture(string label)
    {
        var cam = Camera.main;
        var previous = cam.targetTexture;
        var active = RenderTexture.active;
        var target = RenderTexture.GetTemporary(960,540,24);
        var pixels = new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,960,540),0,0);
            pixels.Apply();
            File.WriteAllBytes(Folder+label+".png",pixels.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = previous;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }

    static void Check()
    {
        if (!SessionState.GetBool(Qa,false) || !Application.isPlaying) return;
        if (EditorApplication.isPaused) EditorApplication.isPaused = false;
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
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
            Debug.Log($"Charge preview started {arena.Round.Status}");
            return;
        }
        if (arena.Round.Status == RoundStatus.Paused) hud.Resume();
        if (!driving)
        {
            if (arena.Round.Status != RoundStatus.Playing) return;
            arena.Round.Force(side);
            if (phase==1) arena.PreviewFaceTree();
            propsBefore = System.Array.FindAll(Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None),
                item => item.name.StartsWith("P_tdFF_spruce_",System.StringComparison.OrdinalIgnoreCase) ||
                    item.name=="Tree trunk" || item.name.StartsWith("P_rock_") || item.name.StartsWith("P_Grass_Tall_"));
            if (!hud.ReceiveLiveGift("RobotVacuum",1,phase == 0 ? "Orange" : "星河 · Luna",null,"charge-test-"+phase,paid:true))
            { Debug.LogError("Charge rejected"); EditorApplication.Exit(2); return; }
            requestAt = Time.realtimeSinceStartup;
            Debug.Log($"Charge queued {side}, waiting={hud.LabWaiting}, status={arena.Round.Status}");
            driving = true;
            origin = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().transform.position;
            original = Terrain.activeTerrain ? Terrain.activeTerrain.terrainData : null;
            finishedAt = 0;
            airborne = particles = 0;
            totalShown = midRestore = checkedLeader = false;
            last = origin;
            travelled = elapsed = peak = 0;
            return;
        }
        if (arena.LabDuel)
        {
            var root = GameObject.Find("Sheep Charge");
            if (!root || root.transform.childCount<19) { EditorApplication.Exit(2); return; }
            props = arena.PreviewTrailProps;
            trees = arena.PreviewTrailTrees;
            var runner = root.transform.GetChild(9);
            if (arena.PreviewGain!=299) { Debug.LogError("Charge gain should be fixed from launch"); EditorApplication.Exit(2); return; }
            particles = Mathf.Max(particles,arena.PreviewDust);
            if (arena.PreviewAirborne>0 && airborne==0) Capture(side+"Launch");
            airborne = Mathf.Max(airborne,arena.PreviewAirborne);
            travelled += Vector3.Distance(last,runner.position);
            last = runner.position;
            elapsed = arena.DuelAge;
            collected = arena.VacuumCollected;
            float t = arena.DuelAge;
            if (!checkedLeader && t > 1f)
            {
                Capture(side+"Riders");
                checkedLeader = true;
                for (int i=0; i<19; i++)
                    if (!root.transform.GetChild(i).Find("Shepherdess"))
                    { Debug.LogError("Charge rider missing"); EditorApplication.Exit(2); return; }
                var colors = new MaterialPropertyBlock();
                runner.GetComponent<Renderer>().GetPropertyBlock(colors);
                var tag = GameObject.Find("Charge gain/Charge sender");
                if (colors.GetVector("_StarBody").z <= 0 || !tag ||
                    !tag.GetComponentInChildren<UnityEngine.UI.RawImage>().texture ||
                    tag.GetComponentInChildren<UnityEngine.UI.Text>().text != (phase == 0 ? "Orange" : "星河 · Luna"))
                {
                    Debug.LogError($"Charge leader or sender missing: {colors.GetVector("_StarBody")} tag={tag} sender={tag?.GetComponentInChildren<UnityEngine.UI.Text>().text} screen={Camera.main.WorldToViewportPoint(runner.position)}");
                    EditorApplication.Exit(2);
                    return;
                }
            }

            if (!sawIcon && t>.1f)
                foreach (var image in Object.FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsSortMode.None))
                    if (image.texture && image.texture.name=="Happy_sheep") { sawIcon = true; break; }
            peak = Mathf.Max(peak,Mathf.Abs(arena.PreviewBounce));
            if (arena.PreviewLanded>0 && !arena.PreviewBallVisible) { Debug.LogError("Missing ball after landing"); EditorApplication.Exit(2); return; }
            if ((!captured && t > .48f) || (t > 1.25f && t < 1.31f) || (t > arena.PreviewChargeDuration+.7f && t < arena.PreviewChargeDuration+.76f))
            {

                if (!root || !Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().enabled || root.transform.Find("Sheep") || root.transform.Find("Viewer Vacuum") || root.transform.Find("Grain"))
                { Debug.LogError("Unexpected vacuum targets"); EditorApplication.Exit(2); return; }
                Capture(side+(t>arena.PreviewChargeDuration?"Return":captured?"Moving":""));
                captured = true;
            }
            return;
        }
        if (elapsed == 0)
        {
            if (Time.realtimeSinceStartup-requestAt>20)
            {
                Debug.LogError($"Charge failed to start: {arena.Round.Status}, pending={hud.LabWaiting}, reason={hud.LabBlocked(22)}, scale={Time.timeScale}");
                EditorApplication.Exit(2);
            }
            return;
        }
        if (finishedAt==0) finishedAt = Time.time;
        if (GameObject.Find("Hoofprints"))
        {
            if (!totalShown && Time.time-finishedAt>.25f)
            {
                if (GameObject.Find("Charge gain/Charge sender"))
                { Debug.LogError("Charge sender still visible"); EditorApplication.Exit(2); return; }
                if (arena.PreviewGain!=arena.VacuumPoints) { Debug.LogError("Incorrect gain"); EditorApplication.Exit(2); return; }
                Capture(side+"Gain");
                totalShown = true;
            }
            if (!midRestore && Time.time-finishedAt>1.65f)
            {
                Capture(side+"Regrowing");
                midRestore = true;
            }
            if (arena.Round.Status!=RoundStatus.Playing) EditorApplication.Exit(2);
            return;
        }
        Capture(side+"Restored");
        if (original && (Terrain.activeTerrain.terrainData!=original || Time.time-finishedAt<2.8f))
        { Debug.LogError("Trail restore failed"); EditorApplication.Exit(2); return; }
        foreach (var prop in propsBefore)
            if (!prop || !prop.activeInHierarchy) { Debug.LogError("Prop not restored"); EditorApplication.Exit(2); return; }
        collected = arena.VacuumCollected;
        // Wolves and ordinary captures can change the round total while the trail recovers.
        int gain = arena.VacuumPoints;
        var motor = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        float offset = Vector3.Distance(motor.transform.position,origin);
        File.AppendAllText(Folder+"check.txt",$"{side} gift=+{gain}, sheepIcon={sawIcon}, trees={trees}, airborne={airborne}, particles={particles}, totalShown={totalShown}, props={props}, restoredAfter={Time.time-finishedAt:F2}, collected={collected}, elapsed={elapsed:F2}, front={arena.PreviewFront:F2}/{arena.PreviewChargeEnd:F2}, travel={travelled:F2}, offset={offset:F3}, enabled={motor.enabled}, emitted={arena.PreviewLaunched}, landed={arena.PreviewLanded}, bounce={peak:F3}\n");
        if (gain!=299 || Mathf.Abs(arena.PreviewFront-arena.PreviewChargeEnd)>.01f || travelled < 1 || !motor.enabled || elapsed < 3f)
        { Debug.LogError("Charge travel, payout or return failed"); EditorApplication.Exit(2); return; }
        if (!totalShown || !midRestore || particles<100 || (phase==1 && original && airborne==0) || !captured || collected <= 0 || collected!=arena.PreviewLaunched || collected!=arena.PreviewLanded || peak<.01f || !arena.PreviewBallVisible) { EditorApplication.Exit(2); return; }
        driving = captured = false;
        if (++phase == 2) { SessionState.SetBool(Qa,false); EditorApplication.Exit(0); }
    }
}
