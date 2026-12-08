using System;
using System.Collections.Generic;
using Adventure.AI;
using Adventure.Player;
using ToyDash;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class InstallToyDashPlaytest
{
    private const string ScenePath = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
    private const string ArtPath = "Assets/_Project/Art/ToyDash/";
    private static Font font;
    private static Sprite plate, green, red, pill;

    [MenuItem("Tools/Toy Dash/Assemble Playtest Scene")]
    public static void Install()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        if (GameObject.Find("Toy Dash Playtest") != null)
            throw new InvalidOperationException("The playtest is already assembled.");

        var player = Object.FindFirstObjectByType<ThirdPersonMotor>();
        var source = Object.FindFirstObjectByType<NavMeshLoopPatrol>();
        if (player == null || source == null)
            throw new InvalidOperationException("Bedroom player or navigation template is missing.");

        var sourceAgent = source.GetComponent<NavMeshAgent>();
        Vector3 spawn = source.transform.position;
        foreach (var item in Object.FindObjectsByType<KitchenRaceManager>(FindObjectsSortMode.None))
            item.gameObject.SetActive(false);
        foreach (var item in Object.FindObjectsByType<RaceStartCountdown>(FindObjectsSortMode.None))
            item.gameObject.SetActive(false);
        foreach (var item in Object.FindObjectsByType<NavMeshLoopPatrol>(FindObjectsSortMode.None))
            item.gameObject.SetActive(false);

        var root = new GameObject("Toy Dash Playtest");
        var point = new GameObject("Sheep Spawn").transform;
        point.SetParent(root.transform);
        point.position = spawn;
        NavMeshAgent sheep = CreateSheep(sourceAgent);
        var arena = root.AddComponent<SheepArena>();
        Wire(arena, ("player", player), ("sheepPrefab", sheep), ("spawnPoint", point),
            ("arenaFloor", GameObject.Find("Floor_Bedroom_Grp")?.transform));
        BuildUi(root, arena);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Toy Dash playtest scene assembled.");
    }

    public static void RepairLabels()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var root = GameObject.Find("Toy Dash Playtest");
        foreach (var label in root.GetComponentsInChildren<Text>(true))
        {
            if (label.name == "Dynamic Text" || !string.IsNullOrEmpty(label.text))
                continue;
            label.text = label.name;
        }
        var result = root.transform.Find("Toy Dash Canvas/Result/Dynamic Text")?.GetComponent<Text>();
        if (result != null)
            result.fontSize = 25;
        EditorSceneManager.SaveScene(scene);
    }

    private static NavMeshAgent CreateSheep(NavMeshAgent source)
    {
        string path = ArtPath + "Playtest Sheep.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<NavMeshAgent>(path);
        if (existing != null)
            return existing;

        var sheep = new GameObject("Playtest Sheep");
        var agent = sheep.AddComponent<NavMeshAgent>();
        agent.agentTypeID = source.agentTypeID;
        agent.areaMask = source.areaMask;
        agent.radius = 0.25f;
        agent.height = 0.55f;
        agent.acceleration = 12f;
        Part(sheep.transform, "Wool", new Vector3(0, .32f, 0), new Vector3(.52f, .43f, .63f));
        Part(sheep.transform, "Head", new Vector3(0, .34f, .28f), new Vector3(.27f, .26f, .29f));
        Part(sheep.transform, "Left ear", new Vector3(-.14f, .37f, .29f), new Vector3(.15f, .1f, .1f));
        Part(sheep.transform, "Right ear", new Vector3(.14f, .37f, .29f), new Vector3(.15f, .1f, .1f));
        var prefab = PrefabUtility.SaveAsPrefabAsset(sheep, path);
        Object.DestroyImmediate(sheep);
        return prefab.GetComponent<NavMeshAgent>();
    }

    private static void Part(Transform root, string name, Vector3 position, Vector3 scale)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(root, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
    }

    private static void BuildUi(GameObject root, SheepArena arena)
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        plate = Cut("Cream panel", new RectInt(26, 419, 716, 483));
        green = Cut("Green button", new RectInt(782, 548, 731, 223));
        red = Cut("Red outlined button", new RectInt(56, 104, 661, 199));
        pill = Cut("Score plate", new RectInt(826, 107, 651, 193));
        var canvasObject = new GameObject("Toy Dash Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(root.transform, false);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        if (Object.FindFirstObjectByType<EventSystem>() == null)
            new GameObject("Toy Dash Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var hud = root.AddComponent<SheepHud>();
        var canvas = canvasObject.transform;
        var setup = Box(canvas, "Round Setup", 0, 0, 540, 390, plate);
        Label(setup.transform, "Round Setup", 0, 128, 480, 60, 38);
        Label(setup.transform, "Starting Score", -110, 52, 220, 45, 25);
        var scoreField = Box(setup.transform, "Starting score", 110, 52, 155, 48, pill);
        var input = scoreField.AddComponent<InputField>();
        input.textComponent = Label(scoreField.transform, "0", 0, 0, 150, 45, 26);
        input.contentType = InputField.ContentType.IntegerNumber;
        input.text = "0";
        var sideSelection = Label(setup.transform, "Starting role: Catch Sheep", 0, 8, 420, 30, 20);
        var catchMode = Click(setup.transform, "Catch Sheep", -105, -40, 180, green, hud.ChooseCatch);
        var chaseMode = Click(setup.transform, "Run Away", 105, -40, 180, red, hud.ChooseChase);
        Click(setup.transform, "Start Round", 0, -123, 250, green, hud.PressStartRound);
        var error = Label(setup.transform, "", 0, -79, 480, 32, 19);

        var gameplay = Box(canvas, "Gameplay HUD", 0, 0, 1280, 720);
        var g = (RectTransform)gameplay.transform;
        g.anchorMin = g.anchorMax = new Vector2(.5f, 1f);
        g.anchoredPosition = new Vector2(0f, -360f);
        var score = Label(Box(g, "Score", 0, 225, 195, 44, pill).transform, "", 0, 0, 185, 42, 25);
        var side = Label(g, "", 0, 326, 380, 32, 24);
        var polarity = Bar(g, "Polarity", 0, 281, 500, green, red);
        var warning = Label(g, "", 0, 130, 260, 90, 34);
        var catchRanks = Label(Box(g, "Catch Top Three", -418, 265, 245, 145, plate).transform, "", 0, -8, 220, 95, 19);
        Label(catchRanks.transform.parent, "Catch Sheep Top 3", 0, 50, 220, 30, 22);
        var chaseRanks = Label(Box(g, "Chase Top Three", 418, 265, 245, 145, plate).transform, "", 0, -8, 220, 95, 19);
        Label(chaseRanks.transform.parent, "Run Away Top 3", 0, 50, 220, 30, 22);
        var combo = Label(g, "", 420, 80, 240, 45, 30);
        var comboTimer = Bar(g, "Combo Timer", 420, 40, 210, green, pill);
        var gifts = Box(g, "Gift Test", 430, -145, 290, 255, plate);
        gifts.tag = "EditorOnly";
        Label(gifts.transform, "Gift Test\nT  Close\n1  Catch Boost\n2  Run Boost\nCtrl+1  Catch Surge\nCtrl+2  Run Surge", 0, 0, 275, 240, 22);
        gifts.SetActive(false);

        var pause = Box(canvas, "Pause", 0, 0, 435, 330, plate);
        Label(pause.transform, "Paused", 0, 104, 380, 58, 42);
        var pauseScore = Label(Box(pause.transform, "Paused score", 0, 48, 165, 38, pill).transform, "", 0, 0, 150, 36, 22);
        Click(pause.transform, "Resume", 0, -23, 300, green, hud.Resume);
        Click(pause.transform, "End Round", 0, -100, 235, red, hud.RequestEnd);
        var confirm = Box(canvas, "End Confirmation", 0, 0, 560, 280, plate);
        Label(confirm.transform, "End this round?", 0, 71, 520, 55, 35);
        Label(confirm.transform, "This round will count as not cleared.", 0, 9, 520, 44, 23);
        Click(confirm.transform, "Cancel", -125, -66, 195, green, hud.CancelEnd);
        Click(confirm.transform, "End Round", 125, -66, 195, red, hud.ConfirmEnd);
        var results = Box(canvas, "Result", 0, 0, 555, 400, plate);
        var result = Label(results.transform, "", 0, 48, 515, 245, 35);
        Click(results.transform, "Set Up Next Round", 0, -130, 335, green, hud.NextRound);
        gameplay.SetActive(false);
        pause.SetActive(false);
        confirm.SetActive(false);
        results.SetActive(false);

        Wire(hud, ("arena", arena), ("setup", setup), ("gameplay", gameplay), ("pause", pause),
            ("endConfirmation", confirm), ("results", results), ("giftPanel", gifts), ("firstScore", input),
            ("setupError", error), ("score", score), ("sideLabel", side), ("warning", warning),
            ("combo", combo), ("catchRanks", catchRanks), ("chaseRanks", chaseRanks), ("result", result),
            ("polarity", polarity), ("comboTimer", comboTimer), ("setupSide", sideSelection), ("catchMode", catchMode), ("chaseMode", chaseMode), ("pauseScore", pauseScore));
    }

    private static Sprite Cut(string name, RectInt rect)
    {
        string path = ArtPath + name + ".png";
        var sourcePath = ArtPath + "PauseParts.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(sourcePath);
        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        var source = AssetDatabase.LoadAssetAtPath<Texture2D>(sourcePath);
        var cut = new Texture2D(rect.width, rect.height, TextureFormat.RGBA32, false);
        cut.SetPixels(source.GetPixels(rect.x, rect.y, rect.width, rect.height));
        cut.Apply();
        System.IO.File.WriteAllBytes(path, cut.EncodeToPNG());
        Object.DestroyImmediate(cut);
        AssetDatabase.ImportAsset(path);
        var sliced = (TextureImporter)AssetImporter.GetAtPath(path);
        sliced.textureType = TextureImporterType.Sprite;
        sliced.alphaIsTransparency = true;
        sliced.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameObject Box(Transform parent, string name, int x, int y, int w, int h, Sprite sprite = null)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        if (sprite != null)
            obj.AddComponent<Image>().sprite = sprite;
        return obj;
    }

    private static Text Label(Transform parent, string value, int x, int y, int w, int h, int size)
    {
        var text = Box(parent, value.Length == 0 ? "Dynamic Text" : value, x, y, w, h).AddComponent<Text>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(.31f, .15f, .09f);
        text.raycastTarget = false;
        return text;
    }

    private static Button Click(Transform parent, string title, int x, int y, int width, Sprite sprite,
        UnityEngine.Events.UnityAction action)
    {
        var go = Box(parent, title, x, y, width, 57, sprite);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        var text = Label(go.transform, title, 0, 0, width, 55, 24);
        if (sprite == green)
            text.color = Color.white;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    private static Slider Bar(Transform parent, string name, int x, int y, int width, Sprite fill, Sprite background)
    {
        var go = Box(parent, name, x, y, width, 25, background);
        var track = Box(go.transform, "Fill track", 0, 0, width, 25);
        var bar = Box(track.transform, "Fill", 0, 0, 0, 0, fill);
        var slider = go.AddComponent<Slider>();
        slider.fillRect = (RectTransform)bar.transform;
        slider.interactable = false;
        slider.value = .5f;
        return slider;
    }

    private static void Wire(Object target, params (string Name, Object Reference)[] values)
    {
        var properties = new SerializedObject(target);
        foreach (var pair in values)
            properties.FindProperty(pair.Name).objectReferenceValue = pair.Reference;
        properties.ApplyModifiedPropertiesWithoutUndo();
    }
}
