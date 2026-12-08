using System;
using System.IO;
using System.Linq;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ToyDashReviewCapture
{
    private const string Pending = "ToyDash.ReviewCapture";
    private const int Width = 960, Height = 540, Fps = 10, Frames = 320;
    private static double start, next;
    private static int frame, stage;
    private static SheepArena arena;
    private static SheepHud hud;
    private static Camera camera;
    private static Canvas canvas;
    private static Keyboard keyboard;
    private static RenderTexture target;
    private static Texture2D pixels;
    private static string directory;

    static ToyDashReviewCapture()
    {
        EditorApplication.playModeStateChanged += PlayModeChanged;
        EditorApplication.update += CheckEmojiRequest;
    }

    private static void CheckEmojiRequest()
    {
        const string request = "Temp/ToyDashEmojiCloseup";
        if (!File.Exists(request) || EditorApplication.isCompiling) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        File.Delete(request);
        RecordEmoji();
    }

    private const string EmojiRecording = "ToyDash.EmojiRecording";

    public static void RecordEmoji()
    {
        SessionState.SetBool(EmojiRecording, true);
        Record();
    }

    public static void Record()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void PlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false))
            return;

        try
        {
            arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            hud = UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            camera = Camera.main;
            canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .First(item => item.name == "Toy Dash Canvas");
            directory = "E:/Codex/MigratedData/DocumentsCodex/ToyDash-Review-Frames";
            if (SessionState.GetBool(EmojiRecording, false))
                directory = "Logs/SheepEmoji/Frames";
            Directory.CreateDirectory(directory);
            target = new RenderTexture(Width, Height, 24);
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            keyboard = InputSystem.AddDevice<Keyboard>("RecordingKeyboard");
            start = EditorApplication.timeSinceStartup + 1;
            next = start;
            EditorApplication.update += Update;
        }
        catch (Exception error)
        {
            End(error);
        }
    }

    private static void Update()
    {
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < next)
                return;

            Drive(now - start);
            RenderFrame();
            next = Math.Max(next + 1d / Fps, now);
            if (++frame >= Frames)
                End(null);
        }
        catch (Exception error)
        {
            End(error);
        }
    }

    private static void Drive(double elapsed)
    {
        if (SessionState.GetBool(EmojiRecording, false))
        {
            if (stage == 0) { hud.StartRound(); stage++; }
            if (stage == 1 && frame >= 6 && StageEmojiGroup()) stage++;
            if (stage == 2 && frame >= 85)
            {
                camera.GetComponent<Adventure.Player.ThirdPersonOrbitCamera>().enabled = true;
                camera.GetComponent<Adventure.Player.ThirdPersonOrbitCamera>().RestorePlayerControl();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                stage++;
            }
            if (stage == 3 && frame >= 175)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                stage++;
            }
            if (stage == 4 && frame >= 245)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                stage++;
            }
            return;
        }
        switch (stage)
        {
            case 0 when elapsed >= 4:
                hud.StartRound();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                stage++;
                break;
            case 1 when elapsed >= 9:
                arena.Gifts.Apply(arena.Round, "demo:1", "viewer:1", "Milo", Polarity.Chase, 500);
                stage++;
                break;
            case 2 when elapsed >= 9.45:
                arena.Gifts.Apply(arena.Round, "demo:2", "viewer:2", "Ava", Polarity.Catch, 400);
                stage++;
                break;
            case 3 when elapsed >= 13:
                arena.Gifts.Apply(arena.Round, "demo:3", "viewer:3", "Luna", Polarity.Chase, 500);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                stage++;
                break;
            case 4 when elapsed >= 20:
                arena.SetPaused(true);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                stage++;
                break;
            case 5 when elapsed >= 23:
                hud.RequestEnd();
                stage++;
                break;
            case 6 when elapsed >= 26:
                hud.ConfirmEnd();
                stage++;
                break;
        }
    }

    private static bool StageEmojiGroup()
    {
        var sheep = arena.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>()
            .Where(a => a.transform.Find("Sheep Visual")).Take(6).ToArray();
        if (sheep.Length < 6) return false;
        var motor = UnityEngine.Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        var orbit = camera.GetComponent<Adventure.Player.ThirdPersonOrbitCamera>();
        var filter = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = sheep[0].agentTypeID, areaMask = sheep[0].areaMask };
        var mesh = UnityEngine.AI.NavMesh.CalculateTriangulation();
        Vector3 startPoint = motor.FootPosition, forward = Vector3.forward;
        float best = -1;
        for (int i = 0; i < mesh.indices.Length; i += 3)
        {
            Vector3 p = (mesh.vertices[mesh.indices[i]] + mesh.vertices[mesh.indices[i+1]] + mesh.vertices[mesh.indices[i+2]]) / 3;
            if (Mathf.Abs(p.y - motor.FootPosition.y) > .4f) continue;
            for (int j = 0; j < 8; j++)
            {
                Vector3 dir = Quaternion.Euler(0,j*45,0) * Vector3.forward;
                if (UnityEngine.AI.NavMesh.Raycast(p,p-dir*4, out _,filter)) continue;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float clear = 35;
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 from = p + side*k*2;
                    if (UnityEngine.AI.NavMesh.Raycast(p,from,out _,filter)) {clear=0; break;}
                    if (UnityEngine.AI.NavMesh.Raycast(from,from+dir*35,out var hit,filter))
                        clear = Mathf.Min(clear,Vector3.Distance(from,hit.position));
                    if (Physics.Raycast(from + Vector3.up,dir,out var wall,35,~0,QueryTriggerInteraction.Ignore))
                        clear = Mathf.Min(clear,wall.distance);
                }
                if (clear <= best) continue;
                best = clear; startPoint = p; forward = dir;
            }
            if (best >= 34) break;
        }
        motor.TeleportAndReset(startPoint + Vector3.up*.03f, Quaternion.LookRotation(forward));
        orbit.DistanceOverride = 4.8f;
        orbit.RestorePlayerControl();
        for (int i=0;i<sheep.Length;i++)
        {
            Vector3 spot = startPoint + forward*(14 + i%2) + Vector3.Cross(Vector3.up, forward)*(i-2.5f)*.9f;
            if (UnityEngine.AI.NavMesh.SamplePosition(spot,out var hit,2,filter))
            { sheep[i].Warp(hit.position); sheep[i].ResetPath(); }
        }
        orbit.enabled = false;
        Vector3 subject = startPoint + forward*14.5f + Vector3.up*.55f;
        camera.transform.position = subject - forward*5.5f + Vector3.up*2.5f;
        camera.transform.LookAt(subject);
        Debug.Log($"Emoji recording group staged, clear route {best:F1}m");
        return true;
    }
    private static void RenderFrame()
    {
        RenderTexture oldTarget = camera.targetTexture;
        RenderTexture oldActive = RenderTexture.active;
        try
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .5f;
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            pixels.Apply(false);
            File.WriteAllBytes(Path.Combine(directory, $"{frame:0000}.jpg"), pixels.EncodeToJPG(72));
        }
        finally
        {
            camera.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
        }
    }

    private static void End(Exception error)
    {
        EditorApplication.update -= Update;
        SessionState.SetBool(Pending, false);
        SessionState.SetBool(EmojiRecording, false);
        if (error == null)
            Debug.Log($"TOY DASH REVIEW CAPTURE COMPLETE: {frame} frames.");
        else
            Debug.LogException(error);
        if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
        else EditorApplication.ExitPlaymode();
    }
}
