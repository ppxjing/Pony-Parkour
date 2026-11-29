using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Stopwatch = System.Diagnostics.Stopwatch;

public static class ToyDashClayPreview
{
    private const string Folder = "Assets/_Project/ClayPreview";
    private const string ScenePath = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
    private const string Output = "Logs/ToyDash-Clay";
    private const int Width = 960, Height = 540;

    [MenuItem("Tools/Toy Dash/Render Clay A-B Preview")]
    public static void Capture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before capturing the preview.");

        Directory.CreateDirectory(Output);
        var originalScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
        bool openedForCapture = !scene.isLoaded;
        if (openedForCapture)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);

        var shader = Shader.Find("Toy Dash/Clay Garden Study");
        var cameraObject = new GameObject("Clay Preview Camera", typeof(Camera));
        var target = new RenderTexture(Width, Height, 24);
        var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        var previousTarget = RenderTexture.active;
        try
        {
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Clay shader is unavailable on " + SystemInfo.graphicsDeviceType);

            var soft = Preset(shader, "Soft Clay", new Color(.79f,.64f,.69f),
                new Color(1,.98f,.9f), new Color(.83f,.75f,.88f), .48f,.21f,.10f,10);
            var painted = Preset(shader, "Painted Stylized", new Color(.68f,.61f,.83f),
                new Color(1,.97f,.77f), new Color(.73f,.69f,.95f), .21f,.15f,.24f,33);
            AssetDatabase.SaveAssetIfDirty(soft);
            AssetDatabase.SaveAssetIfDirty(painted);

            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.renderingPath = RenderingPath.Forward;
            camera.targetTexture = target;
            camera.fieldOfView = 42;
            camera.farClipPlane = 350;
            camera.nearClipPlane = .08f;

            var renderers = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<MeshRenderer>()).Where(renderer =>
                renderer.enabled && renderer.sharedMaterials.Length == 1 &&
                renderer.sharedMaterial && renderer.GetComponent<MeshFilter>()?.sharedMesh &&
                renderer.name.StartsWith("Book_0", StringComparison.Ordinal))
                .ToArray();
            var report = new System.Text.StringBuilder();
            report.AppendLine(Application.unityVersion + " | " + SystemInfo.graphicsDeviceName +
                " | " + SystemInfo.graphicsDeviceType + " | " + QualitySettings.activeColorSpace +
                " | " + Width + "x" + Height);
            var selected = renderers
                .OrderBy(renderer => renderer.bounds.center.sqrMagnitude).Take(2).ToArray();
            if (selected.Length != 2)
                throw new InvalidOperationException("Expected two book renderers in Toy Dash.");

            for (int i = 0; i < selected.Length; i++)
            {
                var renderer = selected[i];
                var source = renderer.sharedMaterial;
                var bounds = renderer.bounds;
                var localBounds = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
                var direction = new Vector3(.7f,1.1f,-1).normalized;
                camera.transform.position = bounds.center + direction * Mathf.Max(bounds.size.magnitude * 1.45f, 1);
                camera.transform.LookAt(bounds.center);
                report.AppendLine($"{i + 1} {renderer.name} at {bounds.center} | {source.name} | baked lightmap={renderer.lightmapIndex}");
                var presets = new[] {soft, painted};
                CaptureFrame(camera, target, pixels, $"{i + 1}-A-original");
                var originalPixels = pixels.GetPixels32();
                try
                {
                    foreach (var preset in presets)
                    {
                        var sample = new Material(preset);
                        try
                        {
                            if (source.HasProperty("_MainTex"))
                            {
                                sample.mainTexture = source.mainTexture;
                                sample.mainTextureOffset = source.mainTextureOffset;
                                sample.mainTextureScale = source.mainTextureScale;
                            }
                            if (source.HasProperty("_Color"))
                                sample.color = source.color;

                            sample.SetVector("_HeightRange", new Vector4(localBounds.min.y,
                                1 / Mathf.Max(localBounds.size.y, .0001f), 0, 0));
                            renderer.sharedMaterial = sample;
                            CaptureFrame(camera, target, pixels, $"{i + 1}-B-{preset.name}");
                            int changed = pixels.GetPixels32().Where((color, index) =>
                                !color.Equals(originalPixels[index])).Count();
                            report.AppendLine($"{preset.name}: {changed} pixels differ from original.");
                            if (changed < 100)
                                throw new InvalidOperationException("The comparison prop is obscured.");
                            report.AppendLine($"{preset.name} CPU Camera.Render A/B/B/A medians (ms): " +
                                string.Join(", ", new[] {source, sample, sample, source}.Select(material =>
                                {
                                    renderer.sharedMaterial = material;
                                    return Measure(camera).ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
                                })));
                        }
                        finally
                        {
                            renderer.sharedMaterial = source;
                            UnityEngine.Object.DestroyImmediate(sample);
                        }
                    }
                }
                finally
                {
                    renderer.sharedMaterial = source;
                }
            }

            if (ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Clay reported shader errors after rendering.");

            VerifyShadows(camera, target, pixels, soft, painted, report);
            File.WriteAllText(Path.Combine(Output, "results.txt"), report.ToString());
            Debug.Log("Toy Dash clay capture complete. " + Output);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(pixels);
            if (originalScene.IsValid() && originalScene.isLoaded)
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(originalScene);
            if (openedForCapture)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Material Preset(Shader shader, string name, Color bottom, Color top, Color shadow,
        float wrap, float fill, float highlight, float gloss)
    {
        var path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material)
            return material;

        material = new Material(shader);
        material.SetColor("_BottomTint", bottom);
        material.SetColor("_TopTint", top);
        material.SetColor("_ShadowTint", shadow);
        material.SetFloat("_Wrap", wrap);
        material.SetFloat("_ShadowFill", fill);
        material.SetFloat("_Highlight", highlight);
        material.SetFloat("_Gloss", gloss);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void CaptureFrame(Camera camera, RenderTexture target, Texture2D pixels, string name)
    {
        camera.Render();
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
        pixels.Apply(false);
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), pixels.EncodeToPNG());
    }

    private static double Measure(Camera camera)
    {
        for (int i = 0; i < 8; i++)
            camera.Render();
        var samples = new double[40];
        var timer = new Stopwatch();
        for (int i = 0; i < samples.Length; i++)
        {
            timer.Restart();
            camera.Render();
            timer.Stop();
            samples[i] = timer.Elapsed.TotalMilliseconds;
        }

        Array.Sort(samples);
        return (samples[19] + samples[20]) * .5;
    }

    private static void VerifyShadows(Camera camera, RenderTexture target, Texture2D pixels,
        Material soft, Material painted, System.Text.StringBuilder report)
    {
        var receiver = GameObject.CreatePrimitive(PrimitiveType.Plane);
        var caster = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var lightObject = new GameObject("Clay shadow verification light", typeof(Light));
        var oldShadows = QualitySettings.shadows;
        var oldDistance = QualitySettings.shadowDistance;
        var oldMask = camera.cullingMask;
        try
        {
            var position = new Vector3(12000, 0, 0);
            const int layer = 31;
            receiver.layer = caster.layer = layer;
            receiver.transform.position = position;
            caster.transform.position = position + Vector3.up;
            camera.cullingMask = 1 << layer;
            camera.transform.position = position + new Vector3(2,4,-6);
            camera.transform.LookAt(position + Vector3.up * .3f);
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << layer;
            light.intensity = .85f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55,-35,0);
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 30;
            var casterRenderer = caster.GetComponent<Renderer>();
            var receiverRenderer = receiver.GetComponent<Renderer>();
            foreach (var material in new[] {soft, painted})
            {
                casterRenderer.sharedMaterial = receiverRenderer.sharedMaterial = material;
                casterRenderer.shadowCastingMode = ShadowCastingMode.On;
                CaptureFrame(camera, target, pixels, material.name + "-shadow-on");
                var withShadow = pixels.GetPixels32();
                casterRenderer.shadowCastingMode = ShadowCastingMode.Off;
                CaptureFrame(camera, target, pixels, material.name + "-shadow-off");
                var withoutShadow = pixels.GetPixels32();
                int darkened = withShadow.Where((color, index) =>
                    color.r + color.g + color.b + 24 <
                    withoutShadow[index].r + withoutShadow[index].g + withoutShadow[index].b).Count();
                report.AppendLine($"{material.name} shadow test: {darkened} pixels darkened with caster enabled.");
                if (darkened < 100)
                    throw new InvalidOperationException("Shadow test did not show a cast shadow for " + material.name);
            }
        }
        finally
        {
            camera.cullingMask = oldMask;
            QualitySettings.shadows = oldShadows;
            QualitySettings.shadowDistance = oldDistance;
            UnityEngine.Object.DestroyImmediate(lightObject);
            UnityEngine.Object.DestroyImmediate(caster);
            UnityEngine.Object.DestroyImmediate(receiver);
        }
    }
}


