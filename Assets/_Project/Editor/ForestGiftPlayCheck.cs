using System;
using System.Reflection;
using Adventure.Player;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run in GPU batch mode without -quit. The play-mode callback exits the editor.
[InitializeOnLoad]
public static class ForestGiftPlayCheck
{
    const string Active = "ForestGiftPlayCheck.Running";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly PropertyInfo Move = typeof(ThirdPersonMotor).GetProperty("TutorialMove",Private);
    static readonly float[] GustFrames = { .32f, .71f, 1.32f, 2.1f, 3.08f };
    static readonly float[] FootFrames = { .38f, .61f, 6.74f, 8.5f, 12.28f, 14.43f };
    static int frame = -1, stage, shot;
    static Vector3 start;
    static double began;

    static ForestGiftPlayCheck()
    {
        if (SessionState.GetBool(Active,false)) EditorApplication.update += Tick;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Requires batch mode");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Active,true);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Finish(int code)
    {
        SessionState.SetBool(Active,false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(code);
    }

    static void Tick()
    {
        if (!Application.isPlaying || Time.frameCount<5 || frame==Time.frameCount) return;
        frame = Time.frameCount;
        if (began==0) began = EditorApplication.timeSinceStartup;
        try
        {
            if (EditorApplication.timeSinceStartup-began>100) throw new Exception("Timed out at stage "+stage);
            var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var hud = UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            var motor = UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>();
            if (!arena || !motor || !hud) return;
            if (stage==0)
            {
                hud.StartRound();
                arena.Round.LabSetSheep(100);
                stage++;
                return;
            }
            if (stage==1)
            {
                start = motor.FootPosition;
                Move.SetValue(motor,new Vector2(.6f,.8f));
                if (!hud.ReceiveLiveGift("HairDryer",1,"Forest",null)) throw new Exception("Dryer rejected");
                stage++;
                return;
            }
            if (stage==2)
            {
                float age = (float)typeof(SheepArena).GetField("dryerAge",Private).GetValue(arena);
                if (shot<GustFrames.Length && age>=GustFrames[shot]) ToyDashSmoke.Capture("forest-gust-"+shot++);
                if (hud.LabDone(21)==0) return;
                Move.SetValue(motor,null);
                float travel = Vector3.Distance(start,motor.FootPosition);
                if (travel<1 || shot!=GustFrames.Length) throw new Exception("Dryer movement or capture failed: "+travel);
                Debug.Log("Forest dryer travel "+travel);
                arena.Round.LabSetSheep(3500);
                if (!hud.ReceiveLiveGift("GiantStomp",1,"Forest",null)) throw new Exception("Foot rejected");
                shot=0;
                stage++;
                return;
            }
            float clock = (float)typeof(SheepArena).GetProperty("FootClock",Private).GetValue(arena);
            if (shot<FootFrames.Length && clock>=FootFrames[shot]) ToyDashSmoke.Capture("forest-boot-"+shot++);
            if (hud.LabDone(19)==0) return;
            int combo = (int)typeof(SheepArena).GetProperty("FootCombo",Private).GetValue(arena);
            if (combo!=67 || arena.LabFootContacts!=20 || shot!=FootFrames.Length)
                throw new Exception($"Foot combo {combo}, contacts {arena.LabFootContacts}, captures {shot}");
            Debug.Log("Forest gifts passed: moving dryer, 20 main contacts, 67 combo");
            Finish(0);
        }
        catch(Exception ex)
        {
            Debug.LogException(ex);
            Finish(1);
        }
    }
}
