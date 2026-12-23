using System;
using System.Linq;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ToyDashSmoke
{
    private const string Pending = "ToyDash.Smoke.Pending";
    private static double deadline;
    private static int loadStage;
    private static int lastContactFrame = -1;
    private static readonly System.Collections.Generic.HashSet<int> approached = new System.Collections.Generic.HashSet<int>();
    private static double chaseStarted;
    private static readonly System.Collections.Generic.List<float> samples = new System.Collections.Generic.List<float>();

    private static int lastSampleFrame = -1;
    private static Vector3[] positions = Array.Empty<Vector3>();
    private static long closePairs, agentSamples;
    private static int chaseStartScore;
    private static float nearest = float.PositiveInfinity;

    static ToyDashSmoke()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    [MenuItem("Tools/Toy Dash/Run Chase Smoke")]
    public static void Run()
    {
        const string scene = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != scene)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(scene);
        }
        loadStage = 0;
        lastContactFrame = lastSampleFrame = -1;
        approached.Clear();
        samples.Clear();
        chaseStarted = 0;
        closePairs = agentSamples = 0;
        nearest = float.PositiveInfinity;
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayMode(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false))
            return;

        try
        {
            var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            Require(arena != null, "Scene is missing its arena");
            UnityEngine.Object.FindFirstObjectByType<SheepHud>().StartRound();
            Require(arena.Round.Status == RoundStatus.Playing, "Scene failed to start through HUD");
            var round = arena.Round;
            Require(round.Score == SheepRound.StartingSheep && round.GiftBalance == 0 && round.Meter == .5f && round.Side == Polarity.Catch, "Catch opening");
            Require(arena.Gifts.Apply(round, "a", "viewer", "Milo", Polarity.Chase, 100), "Chase gift");
            round.Tick(SheepRound.WarningSeconds);
            Require(round.Side == Polarity.Chase, "Countdown flip");
            Require(arena.Gifts.Apply(round, "b", "viewer", "Milo", Polarity.Catch, 420), "Catch gift");
            round.Tick(SheepRound.WarningSeconds);
            Require(round.Side == Polarity.Catch, "Countdown purification");
            Require(!arena.Gifts.Apply(round, "b", "viewer", "Milo", Polarity.Catch, 1), "Gift dedup");
            Require(arena.Gifts.TopThree(Polarity.Catch).Single().Contribution == 420 &&
                arena.Gifts.TopThree(Polarity.Chase).Single().Contribution == 100, "Independent rankings");
            var rules = new SheepRound();
            Require(rules.TryStart(-10), "Chase start");
            for (int i=0; i<SheepRound.WolvesPerWave; i++) Require(rules.TryCatch(), "Day pickup");
            rules.Force(Polarity.Chase);
            for (int i=0; i<SheepRound.WolvesPerWave; i++)
                Require(rules.TryTakeHit(), "Wolf attack");
            Require(!rules.TryTakeHit() && rules.Score == SheepRound.StartingSheep, "Wave limit");
            rules.Tick(SheepRound.WolfWaveInterval - .01f);
            Require(!rules.TryTakeHit(), "Between waves");
            rules.Tick(.02f);
            Require(rules.TryTakeHit() && rules.Combo == SheepRound.WolvesPerWave + 1 && rules.Score == SheepRound.StartingSheep, "Combo at loss cap");
            rules.SetPaused(true);
            Require(rules.TryEnd() && rules.FinishedRounds == 1 && rules.Wins == 0, "Ended result");
            Require(rules.TryStart(10) && rules.Score == SheepRound.StartingSheep && rules.GiftBalance == 10, "Catch start");
            for (int i = SheepRound.StartingSheep + 1; i < SheepRound.TargetScore; i++)
                Require(rules.TryCatch() && rules.Status == RoundStatus.Playing, "Early win");
            Require(rules.TryCatch() && rules.SettlementRemaining == 10 && rules.Wins == 0, "Pending win");
            rules.Tick(10);
            Require(rules.FinishedRounds == 2 && rules.Wins == 1, "Cleared result");
            deadline = EditorApplication.timeSinceStartup + 12;
            EditorApplication.update += CheckFlock;
        }
        catch (Exception error)
        {
            Finish(error);
        }
    }

    private static void CheckFlock()
    {
        try
        {
            var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var agents = arena.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(false)
                .Where(agent => agent.isActiveAndEnabled && agent.isOnNavMesh).ToArray();
            int count = agents.Length;
            if (EditorApplication.timeSinceStartup >= deadline)
                throw new InvalidOperationException($"Flock check timed out with {count} sheep on the NavMesh.");

            if (loadStage == 0)
            {
                if (arena.WildCount != arena.DayPopulation || count < arena.WildCount)
                    return;
                Capture("gameplay");
                loadStage = 1;
                deadline = EditorApplication.timeSinceStartup + 30;
                return;
            }

            if (loadStage == 1)
            {
                if (count - arena.WildCount < 30)
                {
                    var player = UnityEngine.Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
                    if (lastContactFrame == Time.frameCount)
                        return;
                    lastContactFrame = Time.frameCount;
                    var wild = agents.FirstOrDefault(agent => approached.Add(agent.GetInstanceID()));
                    if (wild == null)
                        return;
                    player.TeleportAndReset(wild.transform.position, player.transform.rotation);
                    return;
                }

                if (arena.WildCount != arena.DayPopulation)
                    return;

                Require(arena.Gifts.Apply(arena.Round, "load", "viewer", "Milo", Polarity.Chase, 500), "Load flip gift");
                loadStage = 2;
                deadline = EditorApplication.timeSinceStartup + 20;
                return;
            }

            if (arena.Round.Side != Polarity.Chase || Time.frameCount == lastSampleFrame)
                return;

            lastSampleFrame = Time.frameCount;
            double now = EditorApplication.timeSinceStartup;
            if (chaseStarted == 0)
            {
                chaseStarted = now;
                chaseStartScore = arena.Round.Score;
            }

            if (count > positions.Length)
                Array.Resize(ref positions, count);

            for (int i = 0; i < count; i++)
            {
                positions[i] = agents[i].transform.position;
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 position = positions[i];
                for (int j = i + 1; j < count; j++)
                {
                    Vector3 separation = position - positions[j];
                    if (Mathf.Abs(separation.y) >= .45f)
                        continue;
                    float distanceSquared = separation.x * separation.x + separation.z * separation.z;
                    if (distanceSquared < nearest * nearest)
                        nearest = Mathf.Sqrt(distanceSquared);
                    if (distanceSquared < .5f * .5f)
                        closePairs++;
                }
            }
            agentSamples += count;

            samples.Add(Time.unscaledDeltaTime * 1000);
            if (now - chaseStarted < 8)
                return;

            Require(arena.LabTotal - arena.LabNightWhites == arena.Round.ChaseCapacity, "Night wolf capacity");
            Require(arena.LabAttackers > 0 && arena.LabAttackers <= arena.Round.BaseCloseWolfLimit, "Close attacker limit");
            Capture("chase");
            samples.Sort();
            float p95 = samples[(int)Math.Min(samples.Count - 1, Math.Ceiling(samples.Count * .95) - 1)];
            Debug.Log($"TOY DASH SMOKE PASSED: {arena.WildCount} wild + {count - arena.WildCount} followers, {count} agents on NavMesh, 8s chase sample P95 {p95:0.0} ms ({samples.Count} samples). Round, gifts, rankings and outcomes passed.");
            Debug.Log($"TOY DASH CHASE: pairs under 0.50m / agents per frame {100.0 * closePairs / agentSamples:0.00}%; nearest {nearest:0.00}m; score {chaseStartScore} -> {arena.Round.Score}.");
            Require(arena.Round.Score < chaseStartScore, "Pursuit failed to land a hit");
            Finish(null);
        }
        catch (Exception error)
        {
            Finish(error);
        }
    }

    internal static void Capture(string name)
    {
        var camera = Camera.main;
        if (camera == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            return;

        const string evidence = "Logs/ToyDash-Chase";
        System.IO.Directory.CreateDirectory(evidence);
        var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .First(item => item.name == "Toy Dash Canvas");
        var target = new RenderTexture(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        RenderTexture oldActive = RenderTexture.active;
        RenderTexture oldTarget = camera.targetTexture;
        try
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .02f;
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            System.IO.File.WriteAllBytes($"{evidence}/{name}.png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            RenderTexture.active = oldActive;
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(image);
        }
    }

    private static void Require(bool passed, string description)
    {
        if (!passed)
            throw new InvalidOperationException(description);
    }

    private static void Finish(Exception error)
    {
        SessionState.SetBool(Pending, false);
        EditorApplication.update -= CheckFlock;
        if (error != null)
            Debug.LogException(error);
        if (Application.isBatchMode)
            EditorApplication.Exit(error == null ? 0 : 1);
        else
            EditorApplication.ExitPlaymode();
    }
}






