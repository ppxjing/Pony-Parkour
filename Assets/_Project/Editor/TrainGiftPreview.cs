using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ToyDash;

[InitializeOnLoad]
internal static class TrainGiftPreview
{
    const string Pending = "ToyDash.TrainPreview";
    static float start = -1;
    static int shot;
    static readonly float[] Times = { .24f, 1.14f, 2.32f, 3.44f, 9.65f, 10.45f, 11.25f, 14f };
    static TrainGiftPreview() { EditorApplication.update += Tick; }
    [MenuItem("Tools/Toy Dash/Preview Train Crossing")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if (File.Exists("Temp/train-preview-request") && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying && !Application.isPlaying)
        {
            File.Delete("Temp/train-preview-request");
            Run();
            return;
        }
        if (!SessionState.GetBool(Pending, false) || !Application.isPlaying || Time.timeSinceLevelLoad < 1) return;
        var hud = Object.FindFirstObjectByType<SheepHud>();
        if (!hud) return;
        if (start < 0)
        {
            shot = 0;
            Directory.CreateDirectory("outputs/train");
            File.WriteAllText("outputs/train/capture.txt", "");
            hud.StartRound();
            hud.ReceiveLiveGift("toy_train", 1, "Preview", null);
            start = Time.time;
        }
        if (Time.time - start < Times[shot]) return;
        var arena = Object.FindFirstObjectByType<SheepArena>();
        int cars = 0, lanes = 0, wagons = 0, barriers = 0;
        foreach (var item in arena.GetComponentsInChildren<Transform>())
        {
            if (item.name == "Toy Locomotive") cars++;
            if (item.name == "Train warning") lanes++;
            if (item.name == "Express wagon") wagons++;
            if (item.name == "Train body" && item.GetComponent<BoxCollider>().enabled) barriers++;
        }
        File.AppendAllText("outputs/train/capture.txt", $"{Time.time - start:F2}s cars={cars} lanes={lanes} wagons={wagons} barriers={barriers} gifts={hud.LabDone(17)} score={arena.Round.Score}\n");
        string label = "train-" + shot;
        ToyDashSmoke.Capture(label);
        File.Copy("Logs/ToyDash-Chase/" + label + ".png", "outputs/train/" + label + ".png", true);
        if (++shot < Times.Length) return;
        SessionState.SetBool(Pending, false);
        start = -1;
        if (Application.isBatchMode) EditorApplication.Exit(0);
        else EditorApplication.ExitPlaymode();
    }
}
