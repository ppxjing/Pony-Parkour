using System.Reflection;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ToyDashIntroSmoke
{
    const string Pending="ToyDash.IntroSmoke";
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static int stage;
    static float next;
    static SheepHud hud;
    static SheepArena arena;
    static readonly float[] Times={5,12,16,18,21.6f,27,30,32,34.2f,41,44.5f,45.5f,47,49,52,56};
    static ToyDashIntroSmoke()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending,false)) return;
            SessionState.EraseBool(Pending);
            EditorApplication.update+=Check;
        };
    }
    static void Done(int code)
    {
        EditorApplication.update-=Check;
        if(Application.isBatchMode) EditorApplication.Exit(code);
        else EditorApplication.ExitPlaymode();
    }
    [MenuItem("Tools/Toy Dash/Run Intro Smoke")]
    public static void Run()
    {
        if(!Application.isBatchMode && (EditorApplication.isPlayingOrWillChangePlaymode ||
           UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="ToyDash_Playtest")) return;
        if(Application.isBatchMode) EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        stage=0;
        next=0;
        SessionState.SetBool(Pending,true);
        EditorApplication.EnterPlaymode();
    }
    static void Check()
    {
        if(!EditorApplication.isPlaying || Time.time<next || Time.frameCount<5) return;
        next=Time.time+.22f;
        try
        {
            if(stage==0)
            {
                hud=Object.FindFirstObjectByType<SheepHud>();
                arena=Object.FindFirstObjectByType<SheepArena>();
            }
            else if(stage==1)
            {
                if(arena.WildCount!=6 || arena.Round.Status==RoundStatus.Playing) throw new System.Exception("Call setup");
                var phone=hud.GetComponentInChildren<IntroArt>();
                if(!phone || !phone.texture || phone.texture.width*2!=phone.texture.height*3)
                    throw new System.Exception("Missing RanchCall atlas");
                typeof(SheepHud).GetMethod("AnswerIntro",Flags).Invoke(hud,null);
            }
            else if(stage-2<Times.Length)
            {
                float t=Times[stage-2];
                if(arena.Round.Status==RoundStatus.Playing || arena.Round.Score!=0) throw new System.Exception("Early start");
                if(stage>2) VerifyCue(Times[stage-3]);
                typeof(SheepHud).GetField("callTime",Flags).SetValue(hud,t);
                Debug.Log("Intro check "+t);
            }
            else
            {
                if(arena.Round.Status!=RoundStatus.Playing || arena.Round.Side!=Polarity.Catch ||
                    arena.Round.SheepCount!=SheepRound.StartingSheep || arena.Round.ToyAmmo!=5 || arena.Round.ToyReload!=0 ||
                    hud.GetComponentInChildren<IntroArt>() || typeof(SheepArena).GetProperty("IntroRound",Flags).GetValue(arena)!=null)
                    throw new System.Exception("Round restoration");
                Debug.Log("INTRO PASS");
                Done(0);
            }
            stage++;
        }
        catch(System.Exception e) { Debug.LogException(e); Done(1); }
    }

    static void VerifyCue(float cue)
    {
        var demo=(SheepRound)typeof(SheepArena).GetProperty("IntroRound",Flags).GetValue(arena);
        if(demo==null || demo.Side!=(cue<31.5f ? Polarity.Catch : Polarity.Chase))
            throw new System.Exception("Unexpected role at "+cue);
        if(cue>=21.5f && demo.SheepCount!=SheepRound.StartingSheep+(cue<34 ? 1 : 0))
            throw new System.Exception("Unexpected flock at "+cue);
        if(cue>=45.5f && (demo.ToyAmmo!=4 || demo.CatchTotal!=5))
            throw new System.Exception("Missing toy demonstration at "+cue);
        var motor=Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        bool controls=cue>=11 && cue<24 || cue>=31.5f && cue<38;
        if(!motor || motor.enabled!=controls) throw new System.Exception("Unexpected controls at "+cue);
        if(cue>=52 && !Object.FindFirstObjectByType<SleepingQuilt>())
            throw new System.Exception("Missing sleeping owner");
    }
}
