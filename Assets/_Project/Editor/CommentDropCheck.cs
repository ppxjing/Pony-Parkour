using System;
using System.Collections;
using System.Reflection;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Batch Play Mode check. Run without -quit so the scene can advance.
[InitializeOnLoad]
static class CommentDropCheck
{
    const string Key = "ToyDash.CommentDropCheck";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static SheepArena arena;
    static SheepHud hud;
    static IEnumerator steps;
    static double deadline;
    static int frame;
    static readonly bool Record = Environment.GetEnvironmentVariable("RECORD_COMMENT_DROPS") == "1";
    static int recorded;
    static bool recording;
    static CommentDropCheck()
    {
        if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(Key, false)) return;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + (Record ? 300 : 150);
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Comment check");
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (frame == Time.frameCount || Time.frameCount < 4) return;
            frame = Time.frameCount;
            if (Record && recording) ToyDashSmoke.Capture($"comment-frame-{recorded++:D4}");
            steps ??= Check();
            if (steps.MoveNext()) return;
            Debug.Log("COMMENT DROP PASS");
            SessionState.SetBool(Key, false);
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            SessionState.SetBool(Key, false);
            EditorApplication.Exit(1);
        }
    }

    static T Field<T>(string name) => (T)typeof(SheepArena).GetField(name, Private).GetValue(arena);
    static long Pending => Field<long>("queuedAnimals") + Field<IList>("commentDrops").Count;
    static void Require(bool ok, string label)
    {
        if (!ok) throw new Exception($"Comment check failed at {label}, pending={Pending}, frame={frame}");
    }

    static bool Batch(int count) => (bool)typeof(SheepHud).GetMethod("ReceiveLiveComment", Private)
        .Invoke(hud, new object[] { "web_comment", " add ", count });

    static IEnumerator Check()
    {
        Time.captureFramerate = 30;
        arena = Object.FindFirstObjectByType<SheepArena>();
        hud = Object.FindFirstObjectByType<SheepHud>();
        hud.StartRound();
        var round = arena.Round;
        while (round.Status != RoundStatus.Playing || arena.WildCount < arena.DayPopulation) yield return null;
        recording = true;
        for (int f = 0; f < 24; f++) yield return null;
        Require(!hud.ReceiveLiveComment("address") && !Batch(0), "reject");
        decimal before = round.Darkness;
        int day = arena.WildCount;
        for (int tier = 1; tier <= 3; tier++)
        {
            Require(tier == 1 ? hud.ReceiveLiveComment(" aDd ") : Batch(2), "receive");
            float start = Time.time;
            while (Field<int>("starTier") != tier || !GameObject.Find("Comment stars"))
            {
                Require(Time.time - start < 1.3f, $"day tier {tier}");
                yield return null;
            }
            Debug.Log($"COMMENT day tier={tier} delay={Time.time-start:F2} pending={Pending}");
            for (int f = 0; f < 24; f++)
            {
                if (f == 3 || f == 8 || f == 16) ToyDashSmoke.Capture($"comment-day-{tier}-{f}");
                yield return null;
            }
        }
        for (int f = 0; f < 90; f++)
        {
            if (f == 18) recording = false;
            yield return null;
        }
        Require(Pending == 0 && arena.WildCount == day + 5 && round.Darkness == before,
            $"day population {day} -> {arena.WildCount}");
        Require(!GameObject.Find("Comment stars"), "stars expired");
        round.LabSetSheep(500);
        round.Force(Polarity.Chase);
        for (int f = 0; f < 48; f++) yield return null;
        int capacity = round.ChaseCapacity;
        recording = true;
        Require(Batch(1), "night");
        for (int f = 0; f < 35 && !GameObject.Find("Comment stars"); f++) yield return null;
        Require(Field<int>("starTier") == 1 && GameObject.Find("Comment stars"), "streak reset");
        for (int f = 0; f < 3; f++) yield return null;
        ToyDashSmoke.Capture("comment-night");
        recording = false;
        arena.SetPaused(true);
        long paused = Pending;
        Require(!Batch(1) && paused == 1, "paused");
        for (int f = 0; f < 20; f++) yield return null;
        Require(Pending == paused && round.ChaseCapacity == capacity, "pause freeze");
        arena.SetPaused(false);
        recording = true;
        Require(Batch(10), "burst");
        bool nightBonk = false;
        for (int f = 0; f < 210 && Pending > 0; f++)
        {
            Require(Field<IList>("commentDrops").Count <= 8, "airborne budget");
            if (!nightBonk && Field<int>("starTier") == 3 && GameObject.Find("Comment stars"))
            {
                nightBonk = true;
                ToyDashSmoke.Capture("comment-night-burst");
            }
            yield return null;
        }
        Require(nightBonk && Pending == 0 && round.ChaseCapacity == capacity + 11, "wolf count");
        recording = false;
        Debug.Log($"COMMENT day={day}+5, night={capacity}+11, pending={Pending}");
        Require(hud.ReceiveLiveComment("RUN"), "RUN");
        yield return null;
        Require(round.Darkness == before + 1 && hud.ReceiveLiveComment("CATCH"), "CATCH");
        yield return null;
        Require(round.Darkness == before && Pending == 0, "directional comments");
        Require(Batch(100), "reset batch");
        yield return null;
        arena.SetPaused(true);
        arena.EndRound();
        Require(Pending == 0 && !GameObject.Find("Comment stars") && !Batch(1), "clear on end");
    }
}
