using System;
using System.IO;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class TikTokGiftSmoke
{
    const string Key = "ToyDash.TikTokGiftSmoke";
    static double deadline;
    static bool started;
    static int phase;
    static bool prepared;

    static TikTokGiftSmoke()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (!Application.isBatchMode || state != PlayModeStateChange.EnteredPlayMode ||
                !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            deadline = EditorApplication.timeSinceStartup + 100;
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
        EditorSceneManager.OpenScene(SheepLabWindow.ScenePath);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    static readonly string capture = Environment.GetEnvironmentVariable("TOYDASH_SMOKE_FRAMES");
    static readonly int[][] groups = {
        new[] {17, 21, 23, 3, 9, 13, 20, 1, 4},
        new[] {17, 21, 23, 3},
        new[] {19, 17, 21, 23}
    };
    static int group, lastFrame, shot;
    static bool joined, overlap;
    static float finishAt;
    static void BeginGroup(SheepHud hud)
    {
        hud.LabRestart();
        joined = overlap = false;
        finishAt = 0;
        shot = 0;
        Time.captureFramerate = 12;
        Debug.Log($"TT GROUP {group} READY");
    }

    // Editor batch mode has no Game View back buffer. Render the gameplay HUD with its camera.
    static RenderTexture target;
    static Texture2D pixels;
    static Canvas canvas;
    static void RenderFrame(string name)
    {
        var cam = Camera.main;
        if (!canvas) canvas = GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();
        if (!target)
        {
            target = new RenderTexture(1280,720,24);
            pixels = new Texture2D(1280,720,TextureFormat.RGB24,false);
        }
        var active = RenderTexture.active;
        var oldTarget = cam.targetTexture;
        var mode = canvas.renderMode;
        var world = canvas.worldCamera;
        float distance = canvas.planeDistance;
        try
        {
            cam.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + .02f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0,false);
            pixels.Apply(false);
            File.WriteAllBytes(Path.Combine(capture, name + ".jpg"), pixels.EncodeToJPG(90));
        }
        finally
        {
            cam.targetTexture = oldTarget;
            RenderTexture.active = active;
            canvas.planeDistance = distance;
            canvas.worldCamera = world;
            canvas.renderMode = mode;
        }
    }

    static void VisualTick(SheepHud hud, SheepArena a)
    {
        if (lastFrame == Time.frameCount || SheepHud.CinematicPlaying) return;
        lastFrame = Time.frameCount;
        if (!joined && (group == 2 ? a.LabPremium : hud.LabDone(17) > 0))
        {
            joined = true;
            Debug.Log($"TT GROUP {group} JOIN");
        }
        if (!joined) return;
        int mask = a.LabMixMask;
        if (group == 2 && a.LabPremium && a.LabFieldBusy) throw new Exception("Stomp interrupted");
        int required = group == 0 ? 895 : group == 1 ? 15 : 7;
        overlap |= (mask & required) == required;
        string name = $"g{group}-{shot++:D4}";
        if ((mask & 2) != 0 && !a.LabCoatedTrain) throw new Exception("Train sightline shader unavailable");
        RenderFrame(name);
        File.AppendAllText(Path.Combine(capture,"frames.csv"),FormattableString.Invariant($"{name},{lastFrame},{mask},{a.LabPremium},{a.LabTrainHit},{hud.LabWaiting},{a.LabCameraDistance:F3},{a.LabRocketView},{a.LabBlockedView}\n"));
        if (a.LabFieldBusy || a.LabPremium || hud.LabWaiting > 0) return;
        int coins = 0;
        foreach (int slot in groups[group])
        {
            int count = slot == 3 ? (group == 1 ? 50 : 5) : 1;
            if (hud.LabAccepted(slot) != count || hud.LabDone(slot) != count) return;
            coins += (SheepHud.LabGiftPrice(slot) ?? 0) * count;
        }
        if (finishAt == 0) finishAt = Time.time + .6f;
        if (Time.time < finishAt) return;
        Debug.Log($"TT GROUP {group} END frames={shot} overlap={overlap} paid={a.Gifts.TotalCoins}/{coins} boxes={a.LabBoxesSent} packed={a.LabPacked} trainHit={a.LabTrainHit}");
        if (coins != a.Gifts.TotalCoins || !overlap || a.LabBoxesSent != 1 || a.LabPacked == 0)
            throw new Exception("Visual smoke settlement mismatch");
        if (++group < groups.Length) BeginGroup(hud);
        else
        {
            Debug.Log("TT VISUAL PASS");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }

    static void Tick()
    {
        var hud = UnityEngine.Object.FindFirstObjectByType<SheepHud>();
        var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
        if (EditorApplication.timeSinceStartup > deadline)
        {
            Debug.LogError($"TT timeout phase={phase} bubble={hud?.LabDone(3)} train={hud?.LabDone(17)} dryer={hud?.LabDone(21)} waiting={hud?.LabWaiting} accepted={hud?.LabAccepted(7)}/{hud?.LabAccepted(8)} done={hud?.LabDone(7)}/{hud?.LabDone(8)} coins={arena?.Gifts.TotalCoins}");
            EditorApplication.Exit(1);
            return;
        }
        if (!hud || !arena || Time.frameCount < 3) return;
        if (!started)
        {
            hud.LabRestart();
            started = true;
            Debug.Log("TT SCENE READY");
        }
        if (phase == 5)
        {
            try { VisualTick(hud, arena); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
            return;
        }
        if (phase > 0)
        {
            prepared |= hud.LabPreparedVideo;
            if (phase == 1)
            {
                if (hud.LabDone(3) != 50 || hud.LabRetries == 0 || hud.LabDone(8) != 1) return;
                if (hud.LabWaiting != 1 || hud.LabDispatched(21) != 1 || !arena.LabConcurrentControls) throw new Exception("Control isolation failed");
                arena.SetPaused(true);
                arena.EndRound();
                hud.NextRound();
                Debug.Log("TT CONTROL PASS waiting=1 overlap=true");
                phase = 2;
            }
            else if (phase == 2 && hud.LabDone(3) == 51 && hud.LabDone(21) == 1)
            {
                if (hud.LabWaiting != 0 || arena.Gifts.TotalCoins != 0) throw new Exception("Double credit");
                Debug.Log("TT CARRY PASS bubble=51 dryer=1");
                hud.ReceiveLiveGift("BounceBubble", 3, "Test", null, "t");
                phase = 3;
            }
            else if (phase == 3 && hud.LabDone(3) == 54)
            {
                hud.ReceiveLiveGift("ToyTrain", 2, "Test", null, "t");
                phase = 4;
            }
            else if (phase == 4 && hud.LabDone(17) == 2)
            {
                Debug.Log($"TT HANDOFF PASS trains=2 prepared={prepared}");
                if (!string.IsNullOrEmpty(capture))
                {
                    Directory.CreateDirectory(capture);
                    deadline = EditorApplication.timeSinceStartup + 300;
                    phase = 5;
                    BeginGroup(hud);
                    return;
                }
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
            return;
        }
        if (hud.LabDone(7) != 12 || hud.LabDone(8) != 3 || hud.LabWaiting != 0 ||
            hud.LabAccepted(7) != 12 || hud.LabAccepted(8) != 3 || arena.Gifts.TotalCoins != 300) return;
        Debug.Log("TT SCENE PASS purify=12 darken=3 coins=300 waiting=0");
        hud.LabRestart();
        hud.ReceiveLiveGift("BounceBubble", 51, "Test", null, "t", paid:true);
        hud.ReceiveLiveGift("HairDryer", 1, "Test", null, "t", paid:true);
        hud.ReceiveLiveGift("DarkDice", 1, "Test", null, "t", paid:true);
        phase = 1;
    }
}
