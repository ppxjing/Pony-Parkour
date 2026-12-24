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
        if (flock) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        else EditorSceneManager.OpenScene(SheepLabWindow.ScenePath);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    static readonly string capture = Environment.GetEnvironmentVariable("TOYDASH_SMOKE_FRAMES");
    static readonly bool audience = Environment.GetEnvironmentVariable("TOYDASH_AUDIENCE") == "1";
    static readonly bool flock = Environment.GetEnvironmentVariable("TOYDASH_FLOCK") == "1";
    static readonly bool creator = Environment.GetEnvironmentVariable("TOYDASH_CREATOR") == "1";
    static int purifyMovies, darkenMovies;
    static bool flockSceneLoaded;
    static double nextFlockReport;
    static string playing;
    static bool captured;

    static void CreatorTick(SheepHud hud, SheepArena arena)
    {
        const int slot = 29;
        string directory = capture ?? "Logs/CreatorSmoke";
        if (phase == 0)
        {
            if (!hud.ReceiveLiveGift("Creator Descends", 1, "CreatorCheck", null))
                throw new Exception("Creator gift rejected");
            phase = 1;
            return;
        }
        if (SheepHud.CinematicPlaying)
        {
            var player = GameObject.Find("Full screen gift").GetComponent<UnityEngine.Video.VideoPlayer>();
            if (Path.GetFileName(player.url) != "Creator.mp4" || arena.LabPremium || hud.LabDone(slot) != 0)
                throw new Exception("Creator intro out of order");
            if (phase == 1 && player.time >= 4 && player.texture &&
                player.transform.Find("Blackout/Movie").GetComponent<UnityEngine.UI.RawImage>().isActiveAndEnabled)
            {
                Directory.CreateDirectory(directory);
                canvas = player.GetComponent<Canvas>();
                RenderFrame("creator-intro", directory);
                canvas = null;
                phase = 2;
            }
            if (player.time >= 7.8 && phase == 2) phase = 3;
            return;
        }
        if (hud.LabDone(slot) == 0) return;
        if (phase < 3 || hud.LabDone(slot) != 1 || Time.timeScale <= 0 || AudioListener.pause)
            throw new Exception("Creator intro skipped or failed to resume gameplay");
        if (phase == 3)
        {
            if (!arena.LabPremium) throw new Exception("Creator effect missing");
            captureAt = Time.time + 3;
            phase = 4;
        }
        if (phase == 4 && Time.time >= captureAt)
        {
            RenderFrame("creator-effect", directory);
            phase = 5;
        }
        if (phase != 5 || !hud.LabShowsIdle) return;
        Debug.Log("TT CREATOR PASS: intro, effect once, resumed");
        EditorApplication.update -= Tick;
        EditorApplication.Exit(0);
    }

    static void FlockTick(SheepHud hud, SheepArena arena)
    {
        if (SheepHud.CinematicPlaying)
        {
            var player = GameObject.Find("Full screen gift").GetComponent<UnityEngine.Video.VideoPlayer>();
            if (playing == null)
            {
                playing = Path.GetFileName(player.url);
                captured = false;
                Debug.Log($"TT FLOCK START {playing} phase={phase}");
                if (playing == "PurifyL.mp4") purifyMovies++;
                else if (playing == "DarkenL.mp4") darkenMovies++;
                else throw new Exception("Unexpected video " + playing);
            }
            if (!captured && player.frame >= 5 && player.texture && player.transform.Find("Blackout/Movie").gameObject.activeInHierarchy)
            {
                Directory.CreateDirectory(capture);
                var previous = canvas;
                canvas = player.GetComponent<Canvas>();
                try { RenderFrame(playing); }
                finally { canvas = previous; }
                captured = true;
                Debug.Log($"TT FLOCK FRAME {playing} frame={player.frame}");
            }
            return;
        }
        if (playing != null)
        {
            if (!captured) throw new Exception("No visible frames for " + playing);
            playing = null;
        }
        int copies = (phase + 1) * 100;
        if (EditorApplication.timeSinceStartup >= nextFlockReport)
        {
            nextFlockReport = EditorApplication.timeSinceStartup + 20;
            Debug.Log($"TT FLOCK PROGRESS phase={phase} done={hud.LabDone(5)}/{hud.LabDone(6)} waiting={hud.LabWaiting} status={arena.Round.Status}");
        }
        if (hud.LabDone(5) < copies || hud.LabDone(6) < copies || hud.LabWaiting != 0) return;
        var r = arena.Round;
        Debug.Log($"TT FLOCK CHECK phase={phase} done={hud.LabDone(5)}/{hud.LabDone(6)} movies={purifyMovies}/{darkenMovies} points={r.CatchGiftScore}/{r.RunGiftScore} coins={arena.Gifts.TotalCoins}");
        foreach (int slot in new[]{5,6})
            if (hud.LabAccepted(slot)!=copies || hud.LabDispatched(slot)!=copies || hud.LabDone(slot)!=copies)
                throw new Exception("Incorrect gift count");
        if (purifyMovies!=phase || darkenMovies!=phase || hud.LabDone(15)!=0 || hud.LabDone(16)!=0 ||
            r.CatchGiftScore!=copies*10 || r.RunGiftScore!=copies*10 || arena.Gifts.TotalCoins!=copies*20)
            throw new Exception("Incorrect videos or settlement");
        RenderFrame("settled-"+phase);
        if (phase++ == 0)
        {
            // Each phase drains ten waves of frame-timed push clips.
            deadline = EditorApplication.timeSinceStartup + 210;
            Debug.Log("TT FLOCK SPLIT PASS");
        }
        else
        {
            Debug.Log("TT FLOCK COMBO PASS");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
    }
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
    static void RenderFrame(string name, string directory = null)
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
            File.WriteAllBytes(Path.Combine(directory ?? capture, name + ".jpg"), pixels.EncodeToJPG(90));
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

    // Expected slots are independent of the command resolver under test.
    static readonly int[] catalogSlots = {
        20,1,26,5,6,7,8,2,3,9,21,14,22,13,17,23,24,25,19,
        1,5,6,14,22,19
    };
    static int catalogIndex;
    static readonly string catalog = Environment.GetEnvironmentVariable("TOYDASH_CATALOG");
    static float captureAt;
    static void NextCatalogGift(SheepHud hud)
    {
        hud.LabRestart();
        captureAt = -1;
        phase = 6;
        deadline = EditorApplication.timeSinceStartup + 45;
        Debug.Log($"TT CATALOG READY {catalogIndex} slot={catalogSlots[catalogIndex]}");
    }

    static void Tick()
    {
        if (flock && !flockSceneLoaded && Application.isPlaying && Time.frameCount >= 2)
        {
            flockSceneLoaded = true;
            EditorSceneManager.LoadSceneInPlayMode(SheepLabWindow.ScenePath,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            return;
        }
        var hud = UnityEngine.Object.FindFirstObjectByType<SheepHud>();
        var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
        if (EditorApplication.timeSinceStartup > deadline)
        {
            if (flock)
            {
                Debug.LogError($"TT FLOCK timeout phase={phase} started={started} movies={purifyMovies}/{darkenMovies}");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(1);
                return;
            }
            if (audience && hud && arena)
                Debug.LogError($"TT audience timeout likes={hud.LabLikeRemainder} boxes={hud.LabLikeBoxes} catch={arena.Round.CatchTotal} run={arena.Round.RunTotal}");
            if (phase == 6 && hud)
            {
                int slot = catalogSlots[catalogIndex];
                Debug.LogError($"TT catalog timeout slot={slot} accepted={hud.LabAccepted(slot)} dispatched={hud.LabDispatched(slot)} applied={hud.LabDone(slot)} blocked={hud.LabBlocked(slot)}");
            }
            Debug.LogError($"TT timeout phase={phase} bubble={hud?.LabDone(3)} train={hud?.LabDone(17)} dryer={hud?.LabDone(21)} waiting={hud?.LabWaiting} accepted={hud?.LabAccepted(7)}/{hud?.LabAccepted(8)} done={hud?.LabDone(7)}/{hud?.LabDone(8)} coins={arena?.Gifts.TotalCoins}");
            EditorApplication.Exit(1);
            return;
        }
        if (!hud || !arena || Time.frameCount < 3) return;
        if (!started)
        {
            try { hud.LabRestart(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.update -= Tick; EditorApplication.Exit(1); return; }
            started = true;
            if (flock)
            {
                Directory.CreateDirectory(capture);
                deadline = EditorApplication.timeSinceStartup + 180;
            }
            Debug.Log("TT SCENE READY");
        }
        if (flock)
        {
            try { FlockTick(hud, arena); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.update -= Tick; EditorApplication.Exit(1); }
            return;
        }
        if (creator)
        {
            try { CreatorTick(hud, arena); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.update -= Tick; EditorApplication.Exit(1); }
            return;
        }
        if (audience)
        {
            if (phase == 0 && hud.LabLikeRemainder == 299 && hud.LabLikeBoxes == 0)
            {
                Directory.CreateDirectory(capture);
                RenderFrame("likes-299");
                Debug.Log("TT LIKES 299");
                phase = 1;
            }
            if (phase == 1 && hud.LabLikeRemainder == 2 && hud.LabLikeBoxes == 2)
            {
                Debug.Log("TT LIKES 602");
                phase = 2;
            }
            // Only the two legacy PREY comments score. RUN events trigger kicks.
            if (phase == 2 && arena.Round.CatchTotal == 18 && arena.Round.RunTotal == 2)
            {
                RenderFrame("comments-and-chest");
                phase = 3;
            }
            if (phase == 3 && hud.LabLikeBoxes == 0 && hud.LabLikeRemainder == 2 &&
                arena.Round.CatchTotal == 18 && arena.Round.RunTotal == 2 &&
                arena.Round.CatchGiftScore == 0 && arena.Round.RunGiftScore == 0 && arena.Gifts.TotalCoins == 0)
            {
                Debug.Log("TT AUDIENCE PASS likes=602 catch=18 run=2 coins=0");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
            return;
        }
        if (phase == 6)
        {
            int slot = catalogSlots[catalogIndex];
            if (hud.LabAccepted(slot) != 1 || hud.LabDispatched(slot) != 1) return;
            if (captureAt < 0) captureAt = Time.time + .75f;
            if (Time.time < captureAt || SheepHud.CinematicPlaying) return;
            if (captureAt > 0)
            {
                RenderFrame($"{catalogIndex:D2}-slot{slot}", catalog);
                captureAt = 0;
            }
            if (hud.LabDone(slot) != 1) return;
            Debug.Log($"TT CATALOG APPLIED {catalogIndex} slot={slot}");
            if (++catalogIndex < catalogSlots.Length) NextCatalogGift(hud);
            else
            {
                Debug.Log($"TT CATALOG PASS {catalogIndex}");
                phase = 7;
            }
            return;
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
                hud.StartRound(); // Continue the control test on the same arena.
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
                // Two intros and ten impacts per train now run sequentially.
                // Give this phase its own budget after dice and bubble carryover.
                deadline = EditorApplication.timeSinceStartup + 75;
                hud.ReceiveLiveGift("ToyTrain", 2, "Test", null, "t");
                phase = 4;
            }
            else if ((phase == 4 && hud.LabDone(17) == 2) || phase == 7)
            {
                if (phase == 4)
                {
                    Debug.Log($"TT HANDOFF PASS trains=2 prepared={prepared}");
                    if (!string.IsNullOrEmpty(catalog))
                    {
                        Directory.CreateDirectory(catalog);
                        NextCatalogGift(hud);
                        return;
                    }
                }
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
