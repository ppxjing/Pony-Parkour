using System;
using System.Collections.Generic;
using System.IO;
using ToyDash;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch-only verification. Never close an interactive editor.
[InitializeOnLoad]
internal static class SheepLabVerification
{
    const string Key="ToyDash.Lab.Verify";
    const string FieldKey="ToyDash.Lab.Field";
    const string StressKey="ToyDash.Lab.Stress";
    const string HammerKey="ToyDash.Lab.Hammer";
    const string StarKey="ToyDash.Lab.Star";
    const string DiceKey="ToyDash.Lab.Dice";
    static IEnumerator<string> checks;
    static double deadline;
    static int frame;
    static string stage;
    static SheepLabVerification()
    {
        EditorApplication.playModeStateChanged+=s=>{
            if(!Application.isBatchMode || s!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false))return;
            SessionState.SetBool(Key,false);
            deadline=EditorApplication.timeSinceStartup+(SessionState.GetBool("ToyDash.Lab.Drain",false)?620:SessionState.GetBool(StressKey,false)?390:SessionState.GetBool("ToyDash.Lab.PanelDrain",false)?1100:SessionState.GetBool(FieldKey,false)?720:220);
            EditorApplication.update+=Tick;
        };
    }
    public static void BuildAndCheck()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
        var output=Path.GetFullPath("Builds/SheepLabVerification/ToyDash.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report=BuildPipeline.BuildPlayer(new[]{SheepLabWindow.ScenePath},output,BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Player build failed");
        Debug.Log("LAB PLAYER BUILT "+output);
        Run();
    }
    public static void Run()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
        if(SheepLabChecks.Rules(Debug.Log)!=0)throw new Exception("Rule checks failed");
        EditorSceneManager.OpenScene(SheepLabWindow.ScenePath);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    public static void RunGiftBurstSuite()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
        SessionState.SetBool("ToyDash.Lab.BurstSuite", true);
        RunFieldParallel();
    }

    private static IEnumerator<string> BurstSuite(SheepArena arena, SheepHud hud)
    {
        for (int mode = 0; mode <= 5; mode++)
        {
            Debug.Log("BURST mode=" + mode);
            using var run = SheepLabChecks.Stress(arena, hud, mode, Debug.Log);
            while (run.MoveNext()) yield return run.Current;
            if (mode == 3)
            {
                // The legacy burst only samples the first second. Also verify that
                // the courier pipeline continues to complete grants under load.
                float until = Time.time + 30f;
                while (Time.time < until) yield return "Courier throughput";
                long done = hud.LabDone(1);
                if (done < 10 || done > hud.LabDispatched(1) || hud.LabDispatched(1) + hud.LabWaiting != 1000)
                    throw new Exception("Courier throughput or accounting");
                Debug.Log($"BURST courier 30s applied={done} dispatched={hud.LabDispatched(1)} waiting={hud.LabWaiting}");
            }
        }
    }

    private static IEnumerator<string> PanelChecks(SheepArena arena, SheepHud hud)
    {
        using var panel = SheepLabChecks.PanelDrain(arena, hud);
        while (panel.MoveNext()) yield return panel.Current;
        using var drain = SheepLabChecks.QueueDrain(arena, hud);
        while (drain.MoveNext()) yield return drain.Current;
    }

    public static void RunPanelDrain()
    {
        SessionState.SetBool("ToyDash.Lab.PanelDrain", true);
        RunFieldParallel();
    }

    public static void RunQueueDrain()
    {
        SessionState.SetBool("ToyDash.Lab.Drain", true);
        RunFieldParallel();
    }

    public static void RunPalm()
    {
        SessionState.SetBool("ToyDash.Lab.Palm", true);
        RunFieldParallel();
    }

    public static void RunGiftMix()
    {
        SessionState.SetBool("ToyDash.Lab.Mix", true);
        RunFieldParallel();
    }

    public static void RunFieldParallel()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
        EditorSceneManager.OpenScene(SheepLabWindow.ScenePath);
        SessionState.SetBool(FieldKey,true);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    public static void RunGiftStress()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
        EditorSceneManager.OpenScene(SheepLabWindow.ScenePath);
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-giftStressMode");
        int mode=index<0 ? 5 : int.Parse(args[index+1]);
        if (mode<0 || mode>5) throw new ArgumentOutOfRangeException(nameof(mode));
        SessionState.SetInt("ToyDash.Lab.StressMode",mode);
        SessionState.SetInt("ToyDash.Lab.ComparisonSlots",Array.IndexOf(args,"-compareOriginal26")>=0 ? 26 : 0);
        SessionState.SetBool(StressKey,true);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    public static void RunHammer()
    {
        SessionState.SetBool(HammerKey, true);
        Run();
    }

    public static void RunStar()
    {
        SessionState.SetBool(StarKey, true);
        Run();
    }

    public static void RunDice()
    {
        SessionState.SetBool(DiceKey, true);
        Run();
    }

    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(stage);
            if(frame==Time.frameCount)return;
            frame=Time.frameCount;
            var a=UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var h=UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            if(!a || !h)return;
            checks ??= SessionState.GetBool("ToyDash.Lab.BurstSuite", false) ? BurstSuite(a,h) :
                SessionState.GetBool("ToyDash.Lab.PanelDrain", false) ? PanelChecks(a,h) :
                SessionState.GetBool("ToyDash.Lab.Drain", false) ? SheepLabChecks.QueueDrain(a,h) :
                SessionState.GetBool("ToyDash.Lab.Palm", false) ? SheepLabChecks.Palm(a,h) :
                SessionState.GetBool("ToyDash.Lab.Mix", false) ? SheepLabChecks.GiftMix(a,h) :
                SessionState.GetBool(FieldKey,false) ? SheepLabChecks.FieldParallel(a,h) :
                SessionState.GetBool(StressKey,false) ? SheepLabChecks.Stress(a,h,SessionState.GetInt("ToyDash.Lab.StressMode",5),Debug.Log,SessionState.GetInt("ToyDash.Lab.ComparisonSlots",0)) :
                SessionState.GetBool(DiceKey, false) ? SheepLabChecks.DiceModels(a, h) :
                SessionState.GetBool(StarKey, false) ? SheepLabChecks.StarModel(a, h) :
                SessionState.GetBool(HammerKey, false) ? SheepLabChecks.HammerModel(a, h) : SheepLabChecks.Scene(a,h,Debug.Log);
            if(checks.MoveNext()){if(stage!=checks.Current)Debug.Log("LAB "+(stage=checks.Current));return;}
            SessionState.SetBool(HammerKey, false);
            SessionState.SetBool(StarKey, false);
            SessionState.SetBool(DiceKey, false);
            Debug.Log("LAB SCENE PASS");
            EditorApplication.update-=Tick;
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}
