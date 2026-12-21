using System;
using System.IO;
using System.Linq;
using HunterOrPrey;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class HunterStartPageBuilder
{
    public const string ScenePath = "Assets/_Project/Scenes/HunterStartPage.unity";
    const string SetupPath = "Assets/_Project/Scenes/" + HunterStartPageController.SetupScene + ".unity";

    public static void CreateSetupScene()
    {
        if (File.Exists(SetupPath)) throw new InvalidOperationException("Setup scene already exists");
        var scene = EditorSceneManager.OpenScene(ScenePath);
        foreach(var root in scene.GetRootGameObjects())
            if (!root.GetComponent<Camera>() && !root.GetComponent<Canvas>() &&
                !root.GetComponent<EventSystem>() && !root.GetComponent<AudioSource>())
                Object.DestroyImmediate(root);
        var canvas = scene.GetRootGameObjects().Single(r => r.GetComponent<Canvas>());
        canvas.name = "Round settings";
        var forest=canvas.transform.Find("Forest").GetComponent<RawImage>();
        forest.uvRect = new Rect(.35f,.22f,.44f,.44f);
        forest.transform.Find("Forest actions").gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(forest);
        PrefabUtility.RecordPrefabInstancePropertyModifications(forest.transform.Find("Forest actions").gameObject);
        if(!EditorSceneManager.SaveScene(scene,SetupPath,true)) throw new IOException(SetupPath);
        var scenes=EditorBuildSettings.scenes.Where(s=>s.path!=SetupPath).ToList();
        scenes.Insert(1,new EditorBuildSettingsScene(SetupPath,true));
        EditorBuildSettings.scenes=scenes.ToArray();
    }

    private const string Dir = "Assets/_Project/HunterStartPage";
    private const string UiDir = Dir + "/UI";
    private const string Source = "D:/tiktok/Hunter or Prey/Cover_PSD_Package";
    private static readonly Color Ink = new Color(.025f, .15f, .16f);
    [Serializable] private class CoverLayout { public CoverLayer[] layers_bottom_to_top; }
    [Serializable] private class CoverLayer { public string name, file; public int x, y, width, height; }

    [MenuItem("Tools/Hunter or Prey/Create Start Page (once)")]
    public static void Build()
    {
        if (File.Exists(ScenePath)) throw new InvalidOperationException("Start page already exists. Edit it directly; rebuild would discard edits.");
        Directory.CreateDirectory(UiDir);
        Directory.CreateDirectory(Dir + "/Animation");
        Directory.CreateDirectory(Dir + "/Prefabs");
        var layout = JsonUtility.FromJson<CoverLayout>(File.ReadAllText(Source + "/layout.json"));
        foreach (var item in layout.layers_bottom_to_top)
        {
            string destination = UiDir + "/" + Path.GetFileName(item.file);
            File.Copy(Source + "/" + item.file, destination, false);
        }
        AssetDatabase.Refresh();
        foreach (var item in layout.layers_bottom_to_top)
        {
            string path = UiDir + "/" + Path.GetFileName(item.file);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.spritePixelsPerUnit = 100;
            importer.SaveAndReimport();
        }

        Scene oldActive = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var environment = new GameObject("01_Environment - editable bedroom props");
        SceneManager.MoveGameObjectToScene(environment, scene);
        const string sourcePath = "Assets/_Project/Scenes/SheepArena.unity";
        var source = SceneManager.GetSceneByPath(sourcePath);
        bool opened = !source.IsValid() || !source.isLoaded;
        if (opened) source = EditorSceneManager.OpenScene(sourcePath, OpenSceneMode.Additive);
        foreach (var root in source.GetRootGameObjects())
        {
            if (!(root.name.StartsWith("Bedroom_Lighting") || root.name.StartsWith("Room_") || root.name == "SheepArena_Layout")) continue;
            var copy = Object.Instantiate(root);
            SceneManager.MoveGameObjectToScene(copy, scene);
            copy.name = root.name;
            copy.transform.SetParent(environment.transform, true);
            foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(behaviour);
            foreach (var camera in copy.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(camera.gameObject);
            foreach (var audio in copy.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(audio);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                if (t && (t.name.Contains("Template_REF") || t.name.Contains("Spawn"))) t.gameObject.SetActive(false);
        }
        if (opened) EditorSceneManager.CloseScene(source, true);
        SceneManager.SetActiveScene(scene);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.68f, .73f, .83f);
        RenderSettings.ambientEquatorColor = new Color(.66f, .59f, .51f);
        RenderSettings.ambientGroundColor = new Color(.33f, .29f, .29f);
        RenderSettings.ambientIntensity = 1.2f;

        var stage = new GameObject("02_Cast - move each actor here");
        stage.transform.position = new Vector3(-8, .17f, 0);
        var shepherdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/PlayerCharacterPrefabs/shepherd.prefab");
        var shepherd = (GameObject)PrefabUtility.InstantiatePrefab(shepherdPrefab, scene);
        shepherd.name = "Shepherdess - foreground - gesture animation";
        shepherd.transform.SetParent(stage.transform, false);
        shepherd.transform.localRotation = Quaternion.Euler(0, 180, 0);
        foreach (var behaviour in shepherd.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        var shepherdController = MakeLoop("ShepherdGesture", "Assets/ToyDashShepherd/Shepherd.fbx", "PointLoop");
        var anim = shepherd.GetComponentInChildren<Animator>();
        anim.runtimeAnimatorController = shepherdController;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.Rebind(); anim.Update(0);
        Ground(shepherd, stage.transform.position.y);

        var flock = new GameObject("V Formation - 10 individually editable sheep").transform;
        flock.SetParent(stage.transform, false);
        var sheepPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ToyDashSheep/Sheep_Fixed.prefab");
        var sheepController = MakeLoop("SheepShowcase", "Assets/ToyDashSheep/kindSheep.fbx", "Walk");
        for (int row = 1; row <= 5; row++)
        for (int side = -1; side <= 1; side += 2)
        {
            var sheep = (GameObject)PrefabUtility.InstantiatePrefab(sheepPrefab, scene);
            sheep.name = $"Sheep_{(side < 0 ? "L" : "R")}{row:00}";
            sheep.transform.SetParent(flock, false);
            sheep.transform.localPosition = new Vector3(side * row * .62f, 0, .75f + row * .65f);
            sheep.transform.localScale = Vector3.one * .32f;
            sheep.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var a = sheep.GetComponentInChildren<Animator>();
            if (!a) a = sheep.AddComponent<Animator>();
            a.runtimeAnimatorController = sheepController; a.applyRootMotion = false; a.speed = .35f + row * .025f;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Rebind(); a.Update(0);
            Ground(sheep, stage.transform.position.y);
        }
        var cameraObject = new GameObject("03_Menu Camera - adjust framing here", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        var cam = cameraObject.GetComponent<Camera>();
        cam.fieldOfView = 33; cam.nearClipPlane = .05f; cam.farClipPlane = 150;
        cam.transform.position = stage.transform.position + new Vector3(-2.1f, 2.45f, -8);
        cam.transform.LookAt(stage.transform.position + new Vector3(-2.1f, 1.0f, 2));
        cam.backgroundColor = new Color(.56f, .49f, .60f);
        var fill = new GameObject("Portrait Softbox - editable", typeof(Light));
        fill.transform.SetParent(stage.transform, false); fill.transform.localPosition = new Vector3(0, 3, -3);
        var light = fill.GetComponent<Light>(); light.type = LightType.Point; light.intensity = 1.5f; light.range = 14;
        light.color = new Color(1, .87f, .72f);
        BuildUi(scene, cam, layout);
        new GameObject("05_EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        EditorSceneManager.SaveScene(scene, ScenePath);
        var existing = EditorBuildSettings.scenes.Where(s => s.path != ScenePath && s.path != SetupPath && s.path != "Assets/_Project/Scenes/ToyDash_Playtest.unity").ToList();
        existing.Insert(0, new EditorBuildSettingsScene("Assets/_Project/Scenes/ToyDash_Playtest.unity", true));
        existing.Insert(0, new EditorBuildSettingsScene(SetupPath, true));
        existing.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = existing.ToArray();
        AssetDatabase.SaveAssets();
        // Never discard any dirty pre-existing user scene.
        bool otherDirty = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s != scene && s.isDirty);
        if (!otherDirty) EditorSceneManager.OpenScene(ScenePath);
        Capture();
        Selection.activeGameObject = scene.IsValid() && scene.isLoaded ? cameraObject : Object.FindFirstObjectByType<Camera>()?.gameObject;
        Debug.Log("[HunterMenu] Created editable start page: " + ScenePath);
    }

    private static AnimatorController MakeLoop(string name, string fbx, string clipName)
    {
        var source = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().First(c => c.name == clipName);
        var clip = Object.Instantiate(source); clip.name = name;
        var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, Dir + "/Animation/" + name + ".anim");
        var controller = AnimatorController.CreateAnimatorControllerAtPath(Dir + "/Animation/" + name + ".controller");
        var sm = controller.layers[0].stateMachine; var state = sm.AddState("ShowcaseLoop"); state.motion = clip; sm.defaultState = state;
        return controller;
    }
    private static void Ground(GameObject go, float y)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        float bottom = renderers.Min(r => r.bounds.min.y);
        go.transform.position += Vector3.up * (y - bottom);
    }
    private static Image Image(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>(); image.sprite = sprite; image.preserveAspect = sprite;
        var rt = image.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = pos; rt.sizeDelta = size; image.raycastTarget = false; return image;
    }
    private static Text Label(string name, Transform parent, string text, Vector2 pos, Vector2 size, int fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos; rt.sizeDelta = size;
        var label = go.GetComponent<Text>(); label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = text; label.fontSize = fontSize; label.fontStyle = FontStyle.Bold; label.color = Ink;
        label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false; return label;
    }
    private static Button ActionButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        var image = Image(name, parent, null, pos, size); image.color = new Color(1, .84f, .40f); image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        Label("Text", image.transform, label, Vector2.zero, size, 27); UnityEventTools.AddPersistentListener(button.onClick, action); return button;
    }
    // Bake the dry-brush mask and the four-point light together, keeping one movable highlight.
    public static void BakeForestSelection()
    {
        const int width=932, height=192;
        var ink=new Texture2D(width,height,TextureFormat.RGBA32,false);
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            float dy=Mathf.Abs(y-96), dx=Mathf.Abs(x-66);
            float grain=Mathf.PerlinNoise(x*.007f,y*.48f);
            float end=Mathf.Abs(x-503f)/408f;
            float edge=1-(dy+grain*7+10*end*end)/82f;
            float brush=Mathf.Clamp01(edge*12)*Mathf.Clamp01((1-end+.42f*(grain-.6f)-.17f*Mathf.Pow(end,6))*10);
            float radius=Mathf.Sqrt(dx*dx+dy*dy);
            float glow=.88f*Mathf.Exp(-radius/18);
            float ray=Mathf.Exp(-Mathf.Min(dx,dy)*.58f)*Mathf.Clamp01(1-radius/66);
            float core=Mathf.Clamp01(1-(dx*dy+radius*.5f)/42);
            float light=Mathf.Clamp01(glow+ray+core);
            var color=Color.Lerp(new Color(.82f,.64f,.21f,brush*(.22f+.2f*grain)),new Color(1,.73f,.24f,1),light);
            ink.SetPixel(x,y,Color.Lerp(color,new Color(1,1,.87f,1),Mathf.Clamp01(core*2+ray*.7f)));
        }
        const string art="Assets/_Project/Resources/ForestStroke.png";
        File.WriteAllBytes(art,ink.EncodeToPNG());
        Object.DestroyImmediate(ink);
        AssetDatabase.ImportAsset(art,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(art);
        importer.npotScale=TextureImporterNPOTScale.None;
        importer.alphaIsTransparency=true;
        importer.mipmapEnabled=false;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    public static void UpdateForestMenu()
    {
        BakeForestSelection();
        using var scope=new PrefabUtility.EditPrefabContentsScope(Dir+"/Prefabs/HunterStartPageUI.prefab");
        var root=scope.prefabContentsRoot;
        var cover=root.transform.Find("Forest");
        if(cover) Object.DestroyImmediate(cover.gameObject);
        root.GetComponent<HunterStartPageController>().BuildForestCover();
    }

    private static void BuildUi(Scene scene, Camera cam, CoverLayout layout)
    {
        var root = new GameObject("04_Start Page UI - editable Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(HunterStartPageController));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = .5f;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var controller = root.GetComponent<HunterStartPageController>();
        controller.BuildForestCover();
        var settings = Image("Settings Panel", root.transform, null, new Vector2(660, -220), new Vector2(600, 640)); settings.color = new Color(.97f, .94f, .87f, .97f); settings.raycastTarget = true;
        Label("Title", settings.transform, "SETTINGS", new Vector2(40, -25), new Vector2(520, 65), 40);
        Label("Volume label", settings.transform, "VOLUME", new Vector2(40, -128), new Vector2(520, 50), 28);
        var track = Image("Volume Slider", settings.transform, null, new Vector2(80, -205), new Vector2(440, 28)); track.color = new Color(.28f, .22f, .3f); track.raycastTarget = true;
        var handle = Image("Handle", track.transform, null, Vector2.zero, new Vector2(32, 40)); handle.color = new Color(1, .83f, .35f); handle.raycastTarget = true;
        handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(.8f, .5f); handle.rectTransform.pivot = new Vector2(.5f, .5f); handle.rectTransform.anchoredPosition = Vector2.zero;
        var slider = track.gameObject.AddComponent<Slider>(); slider.handleRect = handle.rectTransform; slider.targetGraphic = handle; slider.minValue = 0; slider.maxValue = 1; slider.value = .8f;
        UnityEventTools.AddPersistentListener(slider.onValueChanged, controller.SetVolume);
        ActionButton("Back", settings.transform, "BACK TO MENU", new Vector2(80, -345), new Vector2(440, 78), controller.ClosePanels);
        ActionButton("Quit", settings.transform, "QUIT GAME", new Vector2(80, -460), new Vector2(440, 78), controller.OpenQuitConfirmation);
        var quit = Image("Quit Confirmation", root.transform, null, new Vector2(650, -330), new Vector2(620, 360)); quit.color = new Color(.97f, .94f, .87f, .97f); quit.raycastTarget = true;
        Label("Title", quit.transform, "QUIT GAME?", new Vector2(40, -30), new Vector2(540, 70), 40);
        Label("Message", quit.transform, "Are you sure you want to exit?", new Vector2(40, -120), new Vector2(540, 55), 27);
        ActionButton("Cancel", quit.transform, "CANCEL", new Vector2(40, -230), new Vector2(250, 75), controller.ClosePanels);
        ActionButton("Confirm", quit.transform, "QUIT", new Vector2(330, -230), new Vector2(250, 75), controller.ConfirmQuit);
        var so = new SerializedObject(controller); so.FindProperty("settingsPanel").objectReferenceValue = settings.gameObject;
        so.FindProperty("quitConfirmation").objectReferenceValue = quit.gameObject; so.FindProperty("volumeSlider").objectReferenceValue = slider; so.ApplyModifiedPropertiesWithoutUndo();
        settings.gameObject.SetActive(false); quit.gameObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root, Dir + "/Prefabs/HunterStartPageUI.prefab");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, Dir + "/Prefabs/HunterStartPageUI.prefab", InteractionMode.AutomatedAction);
    }

    [MenuItem("Tools/Hunter or Prey/Capture Start Page")]
    public static void Capture()
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var cam = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First();
        foreach (var a in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Animator>(true))) { a.Rebind(); a.Update(.85f); }
        Canvas.ForceUpdateCanvases();
        var target = new RenderTexture(1920, 1080, 24); var previous = RenderTexture.active;
        cam.targetTexture = target; cam.Render(); RenderTexture.active = target;
        var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply();
        Directory.CreateDirectory("Logs/HunterMenu"); File.WriteAllBytes("Logs/HunterMenu/start-page-preview.png", image.EncodeToPNG());
        RenderTexture.active = previous; cam.targetTexture = null; Object.DestroyImmediate(target); Object.DestroyImmediate(image);
    }

    [MenuItem("Tools/Hunter or Prey/Refine Initial Framing")]
    public static void Refine()
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var stage = all.First(t => t.name.StartsWith("02_Cast"));
        var shepherd = all.First(t => t.name.StartsWith("Shepherdess -"));
        shepherd.localScale = Vector3.one * 1.25f;
        Ground(shepherd.gameObject, stage.position.y);
        foreach (var t in all.Where(t => t.name.StartsWith("Sheep_L") || t.name.StartsWith("Sheep_R")))
        {
            int row = int.Parse(t.name.Substring(t.name.Length - 2));
            int side = t.name.StartsWith("Sheep_L") ? -1 : 1;
            t.localPosition = new Vector3(side * row * .42f, t.localPosition.y, .85f + row * .60f);
        }
        foreach (var l in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true)))
            if (l.type == LightType.Directional) { l.intensity = .65f; l.color = new Color(1, .91f, .80f); }
        EditorSceneManager.SaveScene(scene);
        Capture();
    }
}
