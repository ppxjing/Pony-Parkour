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
    static int phase, before, lastGain;
    static float initialHeight, ascentHeight;
    static bool swimming, checkedSwim;
    static bool started, driving, captured, active, sentBubbles, sawBubbles;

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

    static int lastFrame, arrivalStart;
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
        string label = phase == 2 ? "EffectsOnly" : side.ToString();
        if (!started)
        {
            if (!Object.FindFirstObjectByType<Adventure.Player.ShepherdAnimator>())
                typeof(SelectedPlayerCharacter).GetMethod("ApplyToScene",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(null,new object[] { arena.gameObject.scene,LoadSceneMode.Single });
            Time.captureFramerate = 24;
            hud.StartRound();
            if (arena.Round.Status == RoundStatus.Paused) hud.Resume();
            started = true;
            Debug.Log($"Ocean preview started {arena.Round.Status}");
            return;
        }
        if (arena.Round.Status == RoundStatus.Paused) hud.Resume();
        if (!driving)
        {
            if (arena.Round.Status != RoundStatus.Playing) return;
            if (!sentBubbles)
            {
                sentBubbles = hud.ReceiveLiveGift("BounceBubble", 10, "Bubble Tester", null);
                return;
            }
            if (arena.BubbleCombo > 0)
            {
                if (arena.BubbleCombo != 10 || arena.LabOceanActive || arena.ProtectionSeconds > 0)
                { Debug.LogError("Unexpected bubble tier"); EditorApplication.Exit(2); return; }
                sawBubbles = true;
                return;
            }
            if (!sawBubbles) return;
            // A full catch can finish before the shepherdess lands from the previous flight.
            if (phase > 0 && !Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().IsGrounded) return;
            if (phase == 0) File.AppendAllText(Folder+"check.txt","Bubble x10: ordinary only\n");
            arena.LabOceanEffectsOnly = phase == 2;
            arena.Round.Force(side);
            if (phase >= 1) arena.Round.LabSetSheep(Mathf.RoundToInt(SheepRound.MaxSheep * .78f));
            initialHeight = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().FootPosition.y;
            if (!hud.ReceiveLiveGift("RobotVacuum",1,phase == 0 ? "Orange" : "星河 · Luna",null,"charge-test-"+phase,paid:true))
            { Debug.LogError("Ocean rejected"); EditorApplication.Exit(2); return; }
            arrivalStart = arena.LabOceanArrivals;
            driving = true;
            before = arena.Round.SheepCount;
            return;
        }
        if (arena.LabDuel)
        {
            if (!active)
            {
                before = arena.Round.SheepCount - arena.VacuumPoints;
                if (arena.BubbleFlightSeconds < 9.8f || arena.BubbleFlightSeconds > 10)
                { Debug.LogError("Unexpected ocean duration"); EditorApplication.Exit(2); return; }
            }
            active = true;
            if (!arena.LabOceanActive || arena.ProtectionSeconds <= 0 || arena.VacuumPoints < lastGain ||
                arena.PreviewGain != arena.VacuumPoints || arena.VacuumPoints > arena.LabOceanArrivals - arrivalStart ||
                arena.LabOceanPulls + arena.LabOceanArrivals - arrivalStart != arena.VacuumCollected || !GameObject.Find("Ocean World") ||
                !GameObject.Find("Charge gain/Charge sender"))
            { Debug.LogError("Ocean state mismatch"); EditorApplication.Exit(2); return; }
            lastGain = arena.VacuumPoints;
            var sphere = GameObject.Find("Ocean catch sphere");
            // The shader normalizes the mesh. Measure the rendered axes, excluding import bounds padding.
            if (!sphere || !sphere.GetComponent<MeshFilter>().sharedMesh ||
                (sphere.transform.lossyScale - Vector3.one * 6f).sqrMagnitude > .000001f)
            { Debug.LogError("Ocean sphere diameter mismatch: " + (sphere ? sphere.transform.lossyScale.ToString() : "absent")); EditorApplication.Exit(2); return; }
            if (!captured && arena.BubbleFlightSeconds < 6)
            {
                Capture(label+"Ocean");
                ascentHeight = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().FootPosition.y;
                File.AppendAllText(Folder+"check.txt",$"{side} rise={ascentHeight-initialHeight:F2} diameter={arena.LabBallDiameter:F2} nearHeight={arena.LabAtBallHeight()} fish={arena.LabFishVisible}\n");
                if (ascentHeight-initialHeight < 6 || arena.LabAtBallHeight() < 5 || arena.LabFishVisible < 15)
                { Debug.LogError("Ocean height or density"); EditorApplication.Exit(2); return; }
                var lens = Camera.main.transform;
                if (!arena.LabOceanWorldSpace())
                { Debug.LogError("Camera changed school pose or pull path"); EditorApplication.Exit(2); return; }
                var saved = lens.position;
                var facing = lens.rotation;
                try
                {
                    lens.RotateAround(sphere.transform.position, Vector3.up, 93);
                    Capture(label+"Side");
                    lens.rotation = facing;
                    lens.position = sphere.transform.position - lens.forward * 10;
                    Capture(label+"Outside");
                    lens.position = sphere.transform.position - lens.forward * 2.5f;
                    Capture(label+"Inside");
                }
                finally { lens.SetPositionAndRotation(saved, facing); }
                captured = true;
            }
            if (phase == 1 && captured && !checkedSwim)
            {
                if (!swimming) { arena.LabSwim(true); swimming = true; }
                if (arena.BubbleFlightSeconds < 4.3f)
                {
                    float rise = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>().FootPosition.y - ascentHeight;
                    float angle = Mathf.Asin(Camera.main.transform.forward.y) * Mathf.Rad2Deg;
                    Capture("BigBallUp");
                    File.AppendAllText(Folder+"check.txt",$"lookUp={angle:F1} swimRise={rise:F2} nearHeight={arena.LabAtBallHeight()} fish={arena.LabFishVisible}\n");
                    arena.LabSwim(false);
                    checkedSwim = true;
                    if (angle < 30 || rise < 1 || arena.LabAtBallHeight() < 5)
                    { Debug.LogError("Large flock upward swim"); EditorApplication.Exit(2); return; }
                }
            }
            return;
        }
        if (!active) return;
        int gain = arena.VacuumPoints, delta = arena.Round.SheepCount - before;
        File.AppendAllText(Folder+"check.txt",$"{label} target={arena.LabOceanTarget}, effects={arena.VacuumCollected-arena.LabScenePulls}, arrived={arena.LabOceanArrivals-arrivalStart}, gift=+{gain}, shown={arena.PreviewGain}, delta={delta}, scene={arena.LabScenePulls}, cameraRotation=passed\n");
        Capture(label+"Gain");
        if (!captured || arena.LabOceanActive || GameObject.Find("Ocean catch sphere") ||
            arena.LabOceanTarget < 350 || arena.LabOceanTarget > 450 || gain != arena.LabOceanTarget || arena.PreviewGain != gain ||
            gain != arena.VacuumCollected || delta != gain || arena.LabOceanPulls != 0 ||
            arena.LabOceanArrivals - arrivalStart != gain || (phase == 2 ? arena.LabScenePulls != 0 : arena.LabScenePulls == 0))
        { Debug.LogError("Ocean payout mismatch"); EditorApplication.Exit(2); return; }
        driving = captured = active = false;
        lastGain = 0;
        if (++phase == 3) { SessionState.SetBool(Qa,false); EditorApplication.Exit(0); }
    }
}
