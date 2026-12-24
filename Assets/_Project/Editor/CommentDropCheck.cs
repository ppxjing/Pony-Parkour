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
    static void Require(bool ok, string label)
    {
        if (!ok) throw new Exception($"Comment check failed at {label}, frame={frame}");
    }

    static bool Batch(int count, string text = " add ", string instruction = "web_comment") =>
        (bool)typeof(SheepHud).GetMethod("ReceiveLiveComment", Private)
            .Invoke(hud, new object[] { instruction, text, count });

    static IEnumerator Check()
    {
        Time.captureFramerate = 30;
        arena = Object.FindFirstObjectByType<SheepArena>();
        hud = Object.FindFirstObjectByType<SheepHud>();
        hud.StartRound();
        var round = arena.Round;
        while (round.Status != RoundStatus.Playing || arena.WildCount < arena.DayPopulation) yield return null;
        var motor = Field<Adventure.Player.ThirdPersonMotor>("player");
        var pose = Field<Adventure.Player.ShepherdAnimator>("shepherdPose");
        var anim = pose.GetComponentInChildren<Animator>();
        bool Kicked() => (bool)motor.GetType().GetProperty("Kicked", Private).GetValue(motor);
        for (int i=0;i<20;i++) yield return null;
        Require(!Batch(0) && !hud.ReceiveLiveComment("kickoff"), "reject");
        recording = true;
        float peak = 0;
        for (int sample=0; sample<3; sample++)
        {
            float floor = motor.FootPosition.y;
            if (sample == 2)
            {
                motor.GetType().GetProperty("TutorialMove", Private).SetValue(motor, Vector2.zero);
                motor.GetType().GetProperty("TutorialJump", Private).SetValue(motor, true);
            }
            else Require(sample==0 ? Batch(1,"KICK","RUN") : hud.ReceiveLiveComment(" kick "), "receive");
            for (int i=0; i<30 && motor.IsGrounded; i++) yield return null;
            Require(!motor.IsGrounded, "launch");
            if (sample<2)
            {
                Require(GameObject.Find("Comment kicker") && GameObject.Find("Comment stars"), "impact");
                ToyDashSmoke.Capture("kick-contact-"+sample);
            }
            float height = 0;
            while (!motor.IsGrounded)
            {
                Require(Kicked()==(sample<2), "reaction");
                if (sample<2) Require(!anim.GetCurrentAnimatorStateInfo(0).IsName("Jump") &&
                    !anim.GetNextAnimatorStateInfo(0).IsName("Jump"), "no jump clip");
                float y = motor.FootPosition.y-floor;
                if (y>height) height=y;
                else if (sample<2 && peak==0) { ToyDashSmoke.Capture("kick-air"); peak=height; }
                yield return null;
            }
            Debug.Log($"COMMENT sample={sample} height={height}");
            Require(!Kicked() && height>.01f && Mathf.Abs(height-peak)<.04f, "same height and recovery");
            for(int i=0;i<28;i++) yield return null;
            Require(!GameObject.Find("Comment kicker") && !GameObject.Find("Comment stars"), "cleanup");
        }
        recording = false;
    }
}
