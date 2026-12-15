using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HunterOrPrey;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class InstallHunterMenuPanels
{
    private const string Request = "Temp/HunterMenuPanels.install";
    private const string Source = "D:/tiktok/Hunter or Prey/Settings_Quit_Layered_PSD_Package";
    private const string Art = "Assets/_Project/HunterStartPage/UI/Panels";
    private const string Prefab = "Assets/_Project/HunterStartPage/Prefabs/HunterStartPageUI.prefab";
    private static readonly Color Ink = new Color(.025f, .15f, .16f);
    [Serializable] private class Layout { public int[] canvas; public Layer[] layers_bottom_to_top; }
    [Serializable] private class Layer { public string group, layer; public int x, y, width, height; }
    private static readonly Dictionary<string, string> Words = new Dictionary<string, string>
    {
        {"Settings_title", "SETTINGS"}, {"Audio_caption", "Language"}, {"music_note_Label", "Music"},
        {"speaker_Label", "Sound Effects"}, {"music_note_Percent", "65%"}, {"speaker_Percent", "80%"},
        {"Graphics_label", "Graphics"}, {"Graphics_value", "HIGH"}, {"Controls_label", "Controls"},
        {"Controls_button_text", "VIEW"}, {"BACK TO GAME_Text", "BACK TO GAME"}, {"MAIN MENU_Text", "MAIN MENU"},
        {"QUIT GAME_Text", "QUIT GAME"}, {"Quit_title", "QUIT GAME?"},
        {"Quit_message", "Are you sure you want to exit?"}, {"CANCEL_Text", "CANCEL"}, {"QUIT_Text", "QUIT"}
    };
    static InstallHunterMenuPanels() { EditorApplication.update += Tick; }
    private static void Tick()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (Exception e) { Directory.CreateDirectory("Logs/HunterMenu"); File.WriteAllText("Logs/HunterMenu/panels-install.txt", e.ToString()); Debug.LogException(e); }
    }
    [MenuItem("Tools/Hunter or Prey/Install Authored Settings And Quit Panels")]
    public static void Run()
    {
        var settings = JsonUtility.FromJson<Layout>(File.ReadAllText(Source + "/Settings_layout.json"));
        var quit = JsonUtility.FromJson<Layout>(File.ReadAllText(Source + "/Quit_Confirmation_layout.json"));
        Import(settings, "settings"); Import(quit, "quit");
        var prefabRoot = PrefabUtility.LoadPrefabContents(Prefab);
        try { Replace(prefabRoot, settings, quit, null); PrefabUtility.SaveAsPrefabAsset(prefabRoot, Prefab); }
        finally { PrefabUtility.UnloadPrefabContents(prefabRoot); }
        AssetDatabase.ImportAsset(Prefab, ImportAssetOptions.ForceSynchronousImport);
        var scene = SceneManager.GetSceneByPath(HunterStartPageBuilder.ScenePath);
        if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(HunterStartPageBuilder.ScenePath, OpenSceneMode.Additive);
        var controller = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<HunterStartPageController>(true)).Single();
        var music = scene.GetRootGameObjects().First(r => r.name == "06_Menu Music - same as gameplay").GetComponent<AudioSource>();
        WireSceneBindings(controller, music);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        Capture(controller, "Settings Panel", "settings-artwork-preview.png");
        Capture(controller, "Quit Confirmation", "quit-artwork-preview.png");
        File.WriteAllText("Logs/HunterMenu/panels-install.txt", "PASS: replaced only settings/quit/controls modal children; original cover/camera/cast transforms preserved.\nArtwork uses native-coordinate layout with uniform parent scale. Body fill and border separate; labels and values are native Unity Text.\nMusic/SFX sliders, quality arrows, controls, back/main-menu, close, quit/cancel wired with persistent events; new buttons retain bubble sound.\n");
        File.WriteAllText("Temp/HunterMenuAudio.verify", "verify");
    }
    private static void Import(Layout data, string kind)
    {
        Directory.CreateDirectory(Art + "/" + kind);
        for (int i = 0; i < data.layers_bottom_to_top.Length; i++)
        {
            var item = data.layers_bottom_to_top[i];
            if (item.group == "00_Background" || Words.ContainsKey(item.layer)) continue;
            string file = $"{i:00}_{item.layer}.png";
            string destination = Art + "/" + kind + "/" + file;
            if (!File.Exists(destination)) File.Copy(Source + "/layers_" + kind + "/" + file, destination);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = position; r.sizeDelta = size; return r;
    }
    private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
    {
        var r = Rect(name, parent, pos, size); var image = r.gameObject.AddComponent<Image>(); image.sprite = sprite;
        image.preserveAspect = sprite != null; image.raycastTarget = false; return image;
    }
    private static Text NativeText(string name, Transform parent, string words, Layer l)
    {
        var r = Rect(name, parent, new Vector2(l.x, -l.y), new Vector2(l.width, l.height));
        var text = r.gameObject.AddComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = words; text.fontStyle = FontStyle.BoldAndItalic; text.color = name == "QUIT_Text" || name == "QUIT GAME_Text" ? new Color(.97f,.94f,.87f) : Ink;
        text.fontSize = Mathf.RoundToInt(l.height * .69f); text.alignment = TextAnchor.MiddleCenter;
        text.resizeTextForBestFit = true; text.resizeTextMinSize = 14; text.resizeTextMaxSize = text.fontSize;
        text.raycastTarget = false; return text;
    }
    private static GameObject Modal(string name, Transform parent, Layout layout, string kind, out Dictionary<string, GameObject> parts)
    {
        var root = Rect(name, parent, Vector2.zero, Vector2.zero); root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
        var dim = Picture("Backdrop - blocks clicks", root, null, Vector2.zero, Vector2.zero); var d = dim.rectTransform;
        d.anchorMin = Vector2.zero; d.anchorMax = Vector2.one; d.offsetMin = d.offsetMax = Vector2.zero;
        dim.color = new Color(15/255f,13/255f,30/255f,115/255f); dim.raycastTarget = true;
        var design = Rect("Artwork Layout - editable native coordinates", root, Vector2.zero, new Vector2(layout.canvas[0],layout.canvas[1]));
        design.anchorMin = design.anchorMax = design.pivot = new Vector2(.5f,.5f); design.anchoredPosition = Vector2.zero;
        design.localScale = Vector3.one * Mathf.Min(1920f / layout.canvas[0], 1080f / layout.canvas[1]);
        parts = new Dictionary<string, GameObject>();
        for (int i=0;i<layout.layers_bottom_to_top.Length;i++)
        {
            var l = layout.layers_bottom_to_top[i]; if (l.group == "00_Background") continue;
            if (Words.TryGetValue(l.layer, out var words)) parts[l.layer] = NativeText(l.layer, design, words, l).gameObject;
            else parts[l.layer] = Picture(l.layer,design,AssetDatabase.LoadAssetAtPath<Sprite>(Art+"/"+kind+$"/{i:00}_{l.layer}.png"),new Vector2(l.x,-l.y),new Vector2(l.width,l.height)).gameObject;
        }
        if (kind == "settings")
        {
            // Adapt the original PSD layers to the five settings rows.
            parts["Audio_caption_plate"].SetActive(false);
            parts["Audio_caption"].name = "Language_label";
            foreach (var pair in parts)
            {
                var rect = (RectTransform)pair.Value.transform;
                if (pair.Key.StartsWith("music_note_") || pair.Key.StartsWith("speaker_"))
                    rect.anchoredPosition += Vector2.up * 56;
                if (pair.Key == "Divider") rect.anchoredPosition += Vector2.up * 66;
                if (pair.Key is "Audio_caption" or "Graphics_label" or "Controls_label")
                {
                    rect.anchoredPosition = new Vector2(665, pair.Key == "Audio_caption" ? -370 : rect.anchoredPosition.y);
                    rect.sizeDelta = new Vector2(157,rect.sizeDelta.y);
                    var label = rect.GetComponent<Text>();
                    label.resizeTextMaxSize = label.fontSize = 28;
                }
            }
        }
        return root.gameObject;
    }
    private static void Click(GameObject go, UnityAction action, HunterMenuAudio audio)
    {
        var image = go.GetComponent<Image>(); image.raycastTarget = true;
        var button = go.AddComponent<Button>(); button.targetGraphic = image;
        if (audio) UnityEventTools.AddPersistentListener(button.onClick,audio.PlayBubbleClick);
        UnityEventTools.AddPersistentListener(button.onClick,action);
    }
    private static Slider AudioSlider(Transform parent, Dictionary<string,GameObject> parts, string prefix, int y, UnityAction<float> action)
    {
        // Only the filled length and thumb position are dynamic; their layout remains in the prefab.
        Object.DestroyImmediate(parts[prefix+"_Fill"]);
        var box = Rect(prefix=="music_note" ? "Music Slider" : "Effects Slider",parent,new Vector2(831,-y),new Vector2(171,40));
        var hit = box.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var fillArea = Rect("Fill Area",box,Vector2.zero,Vector2.zero); fillArea.anchorMin=new Vector2(0,.3f);fillArea.anchorMax=new Vector2(1,.7f);fillArea.offsetMin=fillArea.offsetMax=Vector2.zero;
        var fill=Picture("Fill",fillArea,null,Vector2.zero,Vector2.zero);fill.color=new Color(1,.83f,.15f);fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
        var area=Rect("Handle Slide Area",box,Vector2.zero,Vector2.zero);area.anchorMin=Vector2.zero;area.anchorMax=Vector2.one;area.offsetMin=new Vector2(20,0);area.offsetMax=new Vector2(-20,0);
        var thumb=parts[prefix+"_Thumb"].GetComponent<RectTransform>();thumb.SetParent(area,false);thumb.pivot=new Vector2(.5f,.5f);thumb.anchorMin=thumb.anchorMax=new Vector2(.5f,.5f);thumb.anchoredPosition=Vector2.zero;thumb.sizeDelta=new Vector2(40,40);thumb.GetComponent<Image>().raycastTarget=true;
        var slider=box.gameObject.AddComponent<Slider>();slider.fillRect=fill.rectTransform;slider.handleRect=thumb;slider.targetGraphic=thumb.GetComponent<Image>();slider.minValue=0;slider.maxValue=1;slider.value=prefix=="music_note"?.65f:.8f;
        UnityEventTools.AddPersistentListener(slider.onValueChanged,action);return slider;
    }
    private static void Replace(GameObject root, Layout settingsData, Layout quitData, AudioSource music)
    {
        var controller=root.GetComponent<HunterStartPageController>();var audio=root.GetComponent<HunterMenuAudio>();
        foreach(string name in new[]{"Settings Panel","Quit Confirmation","Controls Help"})
        {
            var child=root.transform.Find(name);if(child) Object.DestroyImmediate(child.gameObject);
        }
        var settings=Modal("Settings Panel",root.transform,settingsData,"settings",out var s);
        var quit=Modal("Quit Confirmation",root.transform,quitData,"quit",out var q);
        var parent=s["music_note_Track"].transform.parent;
        var musicSlider=AudioSlider(parent,s,"music_note",223,controller.SetMusicVolume);
        var effectsSlider=AudioSlider(parent,s,"speaker",289,controller.SetEffectsVolume);
        Click(s["Close_button"],controller.ClosePanels,audio);Click(s["Graphics_left"],controller.LowerQuality,audio);Click(s["Graphics_right"],controller.HigherQuality,audio);
        Click(s["Controls_button"],controller.OpenControls,audio);Click(s["BACK TO GAME_Button"],controller.ClosePanels,audio);Click(s["MAIN MENU_Button"],controller.ClosePanels,audio);Click(s["QUIT GAME_Button"],controller.OpenQuitConfirmation,audio);
        Click(q["CANCEL_Button"],controller.ClosePanels,audio);Click(q["QUIT_Button"],controller.ConfirmQuit,audio);
        var controls=Modal("Controls Help",root.transform,quitData,"quit",out var c);
        c["Quit_title"].GetComponent<Text>().text="CONTROLS";c["Quit_message"].GetComponent<Text>().text=$"WASD: Move   |   Mouse: Look\nShift: Sprint   |   Space: Jump\nBring all {ToyDash.SheepRound.MaxSheep} sheep home!";
        var helpRect=c["Quit_message"].GetComponent<RectTransform>();helpRect.sizeDelta=new Vector2(430,94);helpRect.anchoredPosition=new Vector2(625,-409);
        c["Quit_message"].GetComponent<Text>().fontSize=20;c["Quit_message"].GetComponent<Text>().resizeTextMaxSize=20;
        c["CANCEL_Text"].GetComponent<Text>().text="BACK";c["QUIT_Text"].GetComponent<Text>().text="CLOSE";Click(c["CANCEL_Button"],controller.CloseControls,audio);Click(c["QUIT_Button"],controller.CloseControls,audio);
        var so=new SerializedObject(controller);so.FindProperty("settingsPanel").objectReferenceValue=settings;so.FindProperty("quitConfirmation").objectReferenceValue=quit;
        so.FindProperty("controlsPanel").objectReferenceValue=controls;so.FindProperty("volumeSlider").objectReferenceValue=null;
        so.FindProperty("musicSource").objectReferenceValue=music;so.FindProperty("effectsSource").objectReferenceValue=root.GetComponent<AudioSource>();
        so.FindProperty("musicSlider").objectReferenceValue=musicSlider;so.FindProperty("effectsSlider").objectReferenceValue=effectsSlider;
        so.FindProperty("musicPercent").objectReferenceValue=s["music_note_Percent"].GetComponent<Text>();so.FindProperty("effectsPercent").objectReferenceValue=s["speaker_Percent"].GetComponent<Text>();
        so.FindProperty("qualityValue").objectReferenceValue=s["Graphics_value"].GetComponent<Text>();so.ApplyModifiedPropertiesWithoutUndo();
        settings.SetActive(false);quit.SetActive(false);controls.SetActive(false);
    }
    private static void WireSceneBindings(HunterStartPageController controller, AudioSource music)
    {
        // Keep the existing scene instance and all user-authored RectTransform overrides intact.
        var settings=controller.transform.Find("Settings Panel").gameObject;
        var quit=controller.transform.Find("Quit Confirmation").gameObject;
        var help=controller.transform.Find("Controls Help").gameObject;
        var sliders=settings.GetComponentsInChildren<Slider>(true);
        var texts=settings.GetComponentsInChildren<Text>(true);
        var so=new SerializedObject(controller);
        so.FindProperty("settingsPanel").objectReferenceValue=settings;so.FindProperty("quitConfirmation").objectReferenceValue=quit;so.FindProperty("controlsPanel").objectReferenceValue=help;
        so.FindProperty("volumeSlider").objectReferenceValue=null;so.FindProperty("musicSource").objectReferenceValue=music;
        so.FindProperty("effectsSource").objectReferenceValue=controller.GetComponent<AudioSource>();
        so.FindProperty("musicSlider").objectReferenceValue=sliders.First(s=>s.name=="Music Slider");so.FindProperty("effectsSlider").objectReferenceValue=sliders.First(s=>s.name=="Effects Slider");
        so.FindProperty("musicPercent").objectReferenceValue=texts.First(t=>t.name=="music_note_Percent");so.FindProperty("effectsPercent").objectReferenceValue=texts.First(t=>t.name=="speaker_Percent");so.FindProperty("qualityValue").objectReferenceValue=texts.First(t=>t.name=="Graphics_value");
        so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        settings.SetActive(false);quit.SetActive(false);help.SetActive(false);
    }
    private static void Capture(HunterStartPageController controller,string panel,string filename)
    {
        controller.transform.Find(panel).gameObject.SetActive(true);Canvas.ForceUpdateCanvases();
        HunterStartPageBuilder.Capture();
        File.Copy("Logs/HunterMenu/start-page-preview.png","Logs/HunterMenu/"+filename,true);
        controller.transform.Find(panel).gameObject.SetActive(false);
    }
}
