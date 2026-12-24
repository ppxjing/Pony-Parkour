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
    static readonly float[] Times = { .24f, .65f, 1.3f, 1.94f, 5.45f, 5.9f, 6.35f, 7.9f, 8.95f, 9.4f, 12f };
    static TrainGiftPreview() { EditorApplication.update += Tick; }
    [MenuItem("Tools/Toy Dash/Preview Train Crossing")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }
    enum Response { Stationary, Immediate, Delayed }
    static Response response;
    static bool failed;
    static bool sheepAirborne;
    static float reactAt;
    static int passes, hits, startingSheep;
    static int peakTrains;
    static float deadline;
    static float firstHitAt;
    static float trainStartedAt;
    static int flightSample;
    static int approachSample;
    static readonly float[] ApproachTimes = { .24f, .36f, .56f, .76f };
    static readonly float[] FlightTimes = { .05f, .12f, .22f, .45f, .56f, .74f };
    static void CheckChase(SheepHud hud, SheepArena arena)
    {
        bool dodging = response != Response.Stationary;
        if (start < 0)
        {
            Time.captureFramerate = 60;
            if (dodging) hud.LabRestart();
            else hud.StartRound();
            arena.Round.Force(Polarity.Chase);
            arena.Round.LabSetSheep(1000);
            hud.ReceiveLiveGift("toy_train", 1, "Preview", null);
            start = Time.time;
            deadline = Time.realtimeSinceStartup + 180;
            passes = hits = 0;
            peakTrains = 0;
            sheepAirborne = false;
            firstHitAt = -1;
            trainStartedAt = -1;
            flightSample = 0;
            approachSample = 0;
        }
        if (Time.realtimeSinceStartup > deadline) { EditorApplication.Exit(2); return; }
        if (arena.LabTrainCount > 0)
        {
            if (trainStartedAt < 0) trainStartedAt = Time.time;
            if (!dodging && approachSample < ApproachTimes.Length &&
                Time.time - trainStartedAt >= ApproachTimes[approachSample])
                ToyDashSmoke.Capture($"train-approach-{approachSample++}");
            int running = arena.LabRunningTrains;
            failed |= running < peakTrains || running < arena.LabTrainHits;
            peakTrains = Mathf.Max(peakTrains, running);
            if (!sheepAirborne && arena.LabTrainSheepAirborne)
            {
                sheepAirborne = true;
                ToyDashSmoke.Capture($"train-sheep-{response}");
            }
            if (passes == 0) startingSheep = arena.Round.SheepCount;
            if (arena.LabTrainPasses != passes)
                reactAt = Time.time + (response == Response.Delayed ? .2f : 0);
            arena.LabDodgeTrain(dodging && Time.time >= reactAt);
            if (!dodging && arena.LabTrainHits > 0)
            {
                if (firstHitAt < 0) firstHitAt = Time.time;
                if (flightSample < FlightTimes.Length && Time.time - firstHitAt >= FlightTimes[flightSample])
                {
                    failed |= GameObject.Find("Lose white sheep") != null;
                    ToyDashSmoke.Capture($"train-flight-{flightSample++}");
                }
            }
            failed |= arena.Round.Side != Polarity.Chase || arena.Round.Combo > 0;
            if (arena.LabTrainPasses != passes || arena.LabTrainHits != hits)
            {
                passes = arena.LabTrainPasses;
                hits = arena.LabTrainHits;
                Debug.Log($"TRAIN response={response} t={Time.time-start:F2} pass={passes} hits={hits} sheep={arena.Round.SheepCount} combo={arena.Round.Combo} side={arena.Round.Side}");
                if (passes == 1 || passes == 5 || passes == 10)
                    ToyDashSmoke.Capture($"train-{response}-{passes}-{hits}");
            }
            return;
        }
        if (passes == 0) return;
        arena.LabDodgeTrain(false);
        float activeSeconds = Time.time - trainStartedAt;
        Debug.Log($"TRAIN END response={response} passes={passes} hits={hits} loss={startingSheep-arena.Round.SheepCount} activeSeconds={activeSeconds:F2} peak={peakTrains}");
        failed |= peakTrains != passes;
        failed |= activeSeconds < 9.9f || activeSeconds > 11.9f;
        failed |= !sheepAirborne || passes != 10 || hits != 10 || (startingSheep - arena.Round.SheepCount) is < 400 or > 600
            || (!dodging && flightSample != FlightTimes.Length);
        if (response == Response.Delayed) { SessionState.SetBool(Pending, false); EditorApplication.Exit(failed ? 3 : 0); return; }
        response++;
        start = -1;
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
        if (Application.isBatchMode)
        {
            CheckChase(hud, Object.FindFirstObjectByType<SheepArena>());
            return;
        }
        if (start < 0)
        {
            shot = 0;
            trainStartedAt = -1;
            hits = 0;
            Directory.CreateDirectory("outputs/train/timing");
            File.WriteAllText("outputs/train/timing/capture.txt", "");
            hud.StartRound();
            hud.ReceiveLiveGift("toy_train", 1, "Preview", null);
            start = Time.time;
        }
        var arena = Object.FindFirstObjectByType<SheepArena>();
        if (arena.LabTrainCount > 0)
        {
            if (trainStartedAt < 0) trainStartedAt = Time.time;
            hits = arena.LabTrainHits;
        }
        else if (trainStartedAt >= 0)
        {
            File.AppendAllText("outputs/train/timing/capture.txt", $"END hits={hits} activeSeconds={Time.time-trainStartedAt:F2}\n");
            trainStartedAt = -1;
        }
        if (Time.time - start < Times[shot]) return;
        int cars = 0, lanes = 0, wagons = 0, barriers = 0;
        foreach (var item in arena.GetComponentsInChildren<Transform>())
        {
            if (item.name == "Toy Locomotive") cars++;
            if (item.name == "Train warning") lanes++;
            if (item.name == "Express wagon") wagons++;
            if (item.name == "Train body" && item.GetComponent<BoxCollider>().enabled) barriers++;
        }
        File.AppendAllText("outputs/train/timing/capture.txt", $"{Time.time - start:F2}s cars={cars} lanes={lanes} wagons={wagons} barriers={barriers} gifts={hud.LabDone(17)} hits={arena.LabTrainHits} score={arena.Round.Score}\n");
        string label = "train-" + shot;
        ToyDashSmoke.Capture(label);
        File.Copy("Logs/ToyDash-Chase/" + label + ".png", "outputs/train/timing/" + label + ".png", true);
        if (++shot < Times.Length) return;
        SessionState.SetBool(Pending, false);
        start = -1;
        if (Application.isBatchMode) EditorApplication.Exit(0);
        else EditorApplication.ExitPlaymode();
    }
}
