using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Adventure.Player;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.AI;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class ToyDashClayGameplay
{
    private const string ScenePath = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
    private const string Pending = "ToyDash.ClayGameplay";
    private static bool UsePear => SessionState.GetBool("ToyDash.PearCozy", false);
    private static string Output => UsePear ? "Logs/ToyDash-Pear" : "Logs/ToyDash-Clay-Rewrite";
    private const int Width = 1280, Height = 720;
    private static MeshRenderer[] environment;
    private static Keyboard keyboard;
    private static double nextCapture;
    private static int shot;
    private static Vector3 firstCameraPosition;
    private static bool relocated;

    static ToyDashClayGameplay()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    [MenuItem("Tools/Toy Dash/Render Full Environment Clay Comparison")]
    public static void Run() => StartCapture(false);

    [MenuItem("Tools/Toy Dash/Render Pear Cozy Comparison")]
    public static void RunPear() => StartCapture(true);

    private static void StartCapture(bool usePear)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorSceneManager.OpenScene(ScenePath);
        SessionState.SetBool("ToyDash.PearCozy", usePear);
        Directory.CreateDirectory(Output);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Pending, false))
        {
            Cleanup();
            return;
        }
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false))
            return;

        try
        {
            var player = UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>();
            environment = player.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                .Where(renderer => renderer.enabled &&
                    !renderer.transform.IsChildOf(player.transform.root) &&
                    renderer.GetComponent<MeshFilter>()?.sharedMesh &&
                    renderer.sharedMaterials.Any(IsOpaqueEnvironmentMaterial))
                .ToArray();
            UnityEngine.Object.FindFirstObjectByType<SheepHud>().StartRound();
            if (UnityEngine.Object.FindFirstObjectByType<SheepArena>().Round.Status != RoundStatus.Playing)
                throw new InvalidOperationException("Toy Dash round failed to start.");

            keyboard = InputSystem.AddDevice<Keyboard>("Clay Preview Keyboard");
            shot = 0;
            relocated = false;
            nextCapture = Time.timeAsDouble + 2.0;
            File.WriteAllText(Path.Combine(Output, "capture.txt"),
                $"{Application.unityVersion} | {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceType}\n" +
                $"{environment.Length} active scene mesh renderers with eligible opaque material slots.\n");
            EditorApplication.update += Update;
        }
        catch (Exception error)
        {
            Finish(error);
        }
    }

    private static bool IsOpaqueEnvironmentMaterial(Material material)
    {
        return material && material.HasProperty("_MainTex") &&
            material.renderQueue <= (int)RenderQueue.GeometryLast &&
            material.GetTag("RenderType", false) == "Opaque";
    }

    private static void Update()
    {
        if (Time.timeAsDouble < nextCapture)
            return;

        try
        {
            if (shot == 1 && Vector3.Distance(firstCameraPosition, Camera.main.transform.position) < 2)
            {
                if (relocated)
                    throw new InvalidOperationException("The gameplay camera did not reach a distinct second viewpoint.");

                var player = UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>();
                var forward = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                var destination = player.transform.position + forward * 7;
                if (!NavMesh.SamplePosition(destination, out var ground, 3, NavMesh.AllAreas))
                    throw new InvalidOperationException("No navigable position for the second gameplay viewpoint.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                player.TeleportAndReset(ground.position + Vector3.up * .03f, player.transform.rotation);
                relocated = true;
                File.AppendAllText(Path.Combine(Output, "capture.txt"), "Second viewpoint used a NavMesh reset after movement left the camera near the start.\n");
                nextCapture = Time.timeAsDouble + .8;
                return;
            }

            CaptureComparison(++shot);
            if (shot == 1)
            {
                firstCameraPosition = Camera.main.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D));
                nextCapture = Time.timeAsDouble + 2.25;
                return;
            }

            Finish(null);
        }
        catch (Exception error)
        {
            Finish(error);
        }
    }

    private static void CaptureComparison(int index)
    {
        var camera = Camera.main;
        if (!camera || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("The real gameplay camera requires a graphics device.");

        var materials = environment.ToDictionary(renderer => renderer, renderer => renderer.sharedMaterials);
        var target = new RenderTexture(Width, Height, 24);
        var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        var activeBefore = RenderTexture.active;
        var targetBefore = camera.targetTexture;
        var aspectBefore = camera.aspect;
        var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .First(item => item.name == "Toy Dash Canvas");
        var modeBefore = canvas.renderMode;
        var canvasCameraBefore = canvas.worldCamera;
        var planeBefore = canvas.planeDistance;

        try
        {
            camera.targetTexture = target;
            camera.aspect = (float)Width / Height;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .5f;
            Canvas.ForceUpdateCanvases();
            Render(camera, target, pixels, index, "A-original");
            var baseline = pixels.GetPixels32();
            File.AppendAllText(Path.Combine(Output, "capture.txt"),
                $"Shot {index}: {camera.name} pos={camera.transform.position:F4} rot={camera.transform.eulerAngles:F4} FOV={camera.fieldOfView:F3}\n");

            foreach (string presetName in UsePear ? new[] {"Pear Cozy"} : new[] {"Soft Clay", "Painted Stylized"})
            {
                var preset = UsePear ? CreatePearCozy() :
                    AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/ClayPreview/{presetName}.mat");
                if (!preset || !preset.shader.isSupported || ShaderUtil.ShaderHasError(preset.shader))
                    throw new InvalidOperationException($"Unity cannot render {presetName}.");

                var temporary = new Dictionary<(Material, Vector2), Material>();
                int slots = 0;
                try
                {
                    foreach (var pair in materials)
                    {
                        var height = Vector2.zero;
                        if (!UsePear)
                        {
                            var bounds = pair.Key.GetComponent<MeshFilter>().sharedMesh.bounds;
                            height = new Vector2(bounds.min.y, 1 / Mathf.Max(bounds.size.y, .0001f));
                        }
                        var replacement = (Material[])pair.Value.Clone();
                        for (int slot = 0; slot < replacement.Length; slot++)
                        {
                            var original = replacement[slot];
                            if (!IsOpaqueEnvironmentMaterial(original))
                                continue;
                            var key = (original, height);
                            if (!temporary.TryGetValue(key, out var material))
                            {
                                material = new Material(preset);
                                temporary.Add(key, material);
                                string baseMap = UsePear ? "_BaseMap" : "_MainTex";
                                material.SetTexture(baseMap, original.mainTexture);
                                material.SetTextureScale(baseMap, original.mainTextureScale);
                                material.SetTextureOffset(baseMap, original.mainTextureOffset);
                                if (original.HasProperty("_Color"))
                                    material.SetColor(UsePear ? "_BaseColor" : "_Color", original.color);
                                if (UsePear && original.HasProperty("_BumpMap") && original.GetTexture("_BumpMap"))
                                    material.SetTexture("_NormalMap", original.GetTexture("_BumpMap"));
                                if (!UsePear)
                                    material.SetVector("_HeightRange", new Vector4(height.x, height.y, 0, 0));
                            }
                            replacement[slot] = material;
                            slots++;
                        }
                        pair.Key.sharedMaterials = replacement;
                    }

                    Render(camera, target, pixels, index, presetName);
                    if (ShaderUtil.ShaderHasError(preset.shader))
                        throw new InvalidOperationException($"Shader compilation failed for {presetName}.");
                    var rendered = pixels.GetPixels32();
                    int changed = CountChanged(rendered, baseline, 12);
                    File.AppendAllText(Path.Combine(Output, "capture.txt"),
                        $"{presetName}: {slots} swapped slots, {temporary.Count} preview instances, " +
                        $"{changed} pixels changed by more than 12 RGB levels.\n");
                    if (changed < Width * Height / 20)
                        throw new InvalidOperationException("The gameplay camera shows too little environment change.");

                    if (index == 2 && !UsePear)
                    {
                        foreach (var material in temporary.Values)
                            material.SetFloat("_Highlight", 0);
                        Render(camera, target, pixels, index, presetName + "-highlight-off");
                        int highlight = CountChanged(pixels.GetPixels32(), rendered, 6);

                        foreach (var material in temporary.Values)
                        {
                            material.SetFloat("_Highlight", preset.GetFloat("_Highlight"));
                            material.SetColor("_BottomTint", material.GetColor("_TopTint"));
                        }
                        Render(camera, target, pixels, index, presetName + "-gradient-off");
                        int gradient = CountChanged(pixels.GetPixels32(), rendered, 6);
                        File.AppendAllText(Path.Combine(Output, "capture.txt"),
                            $"{presetName} feature controls: highlight {highlight} px, gradient {gradient} px above 6 RGB levels.\n");
                    }
                }
                finally
                {
                    foreach (var pair in materials)
                        pair.Key.sharedMaterials = pair.Value;
                    foreach (var material in temporary.Values)
                        UnityEngine.Object.Destroy(material);
                    if (UsePear)
                        UnityEngine.Object.Destroy(preset);
                }
            }
        }
        finally
        {
            canvas.renderMode = modeBefore;
            canvas.worldCamera = canvasCameraBefore;
            canvas.planeDistance = planeBefore;
            camera.targetTexture = targetBefore;
            camera.aspect = aspectBefore;
            RenderTexture.active = activeBefore;
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(pixels);
        }
    }

    private static Material CreatePearCozy()
    {
        var shader = Shader.Find("Pear/BiRP/Toon");
        if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("The author release Pear/BiRP/Toon shader is unavailable.");

        var cozy = new Material(shader);
        PearPresetApplier.ApplySoftAnime(cozy);
        return cozy;
    }

    private static int CountChanged(Color32[] actual, Color32[] baseline, int threshold)
    {
        int count = 0;
        for (int i = 0; i < actual.Length; i++)
        {
            var color = actual[i];
            var before = baseline[i];
            if (Math.Abs(color.r - before.r) + Math.Abs(color.g - before.g) +
                Math.Abs(color.b - before.b) > threshold)
                count++;
        }

        return count;
    }

    private static void Render(Camera camera, RenderTexture target, Texture2D pixels, int index, string name)
    {
        camera.Render();
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
        pixels.Apply(false);
        File.WriteAllBytes(Path.Combine(Output, $"{index}-{name}.png"), pixels.EncodeToPNG());
    }

    private static void Cleanup()
    {
        EditorApplication.update -= Update;
        SessionState.SetBool(Pending, false);
        SessionState.EraseBool("ToyDash.PearCozy");
        if (keyboard != null && keyboard.added)
            InputSystem.RemoveDevice(keyboard);
        keyboard = null;
        environment = null;
    }

    private static void Finish(Exception error)
    {
        Cleanup();
        if (error == null)
            Debug.Log("Toy Dash full environment comparison complete.");
        else
            Debug.LogException(error);
        if (Application.isBatchMode)
            EditorApplication.Exit(error == null ? 0 : 1);
        else
            EditorApplication.ExitPlaymode();
    }
}



