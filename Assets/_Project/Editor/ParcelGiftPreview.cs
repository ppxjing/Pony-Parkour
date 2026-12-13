using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ToyDash;

[InitializeOnLoad]
internal static class ParcelGiftPreview
{
    const string Pending = "ToyDash.ParcelPreview";
    static float start = -1;
    static int shot;
    static readonly float[] Times = { .48f, 1.04f, 1.47f, 1.82f, 2.45f, 10.5f };
    static ParcelGiftPreview() { EditorApplication.update += Tick; }
    [MenuItem("Tools/Toy Dash/Preview Parcel Trap")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if (File.Exists("Temp/parcel-preview-request") && Application.isPlaying && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            var game = Object.FindFirstObjectByType<SheepArena>();
            if (game && game.Round != null && game.Round.Status == RoundStatus.Setup && Time.timeSinceLevelLoad > 1)
            {
                File.Delete("Temp/parcel-preview-request");
                SessionState.SetBool(Pending,true);
            }
        }
        if (File.Exists("Temp/parcel-preview-request") && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying && !Application.isPlaying)
        {
            File.Delete("Temp/parcel-preview-request");
            Run();
            return;
        }
        if (!SessionState.GetBool(Pending, false) || !Application.isPlaying || Time.timeSinceLevelLoad < 1) return;
        var hud = Object.FindFirstObjectByType<SheepHud>();
        if (!hud) return;
        if (start < 0)
        {
            shot = 0;
            hud.StartRound();
            hud.ReceiveLiveGift("ParcelTrap", 1, "Preview", null);
            start = 0;
            return;
        }
        if (start == 0)
        {
            if (!GameObject.Find("Express Gate")) return;
            start = Time.time;
        }
        if (Time.time - start < Times[shot]) return;
        string label = "parcel-flight-" + shot;
        ToyDashSmoke.Capture(label);
        Debug.Log($"Parcel capture {shot}, age {Time.time-start:F2}, gate={GameObject.Find("Express Gate") != null}, box={GameObject.Find("Parcel Trap") != null}");
        if (++shot < Times.Length) return;
        SessionState.SetBool(Pending, false);
        start = -1;
        if (Application.isBatchMode) EditorApplication.Exit(0);
        else EditorApplication.ExitPlaymode();
    }
}
