using System;
using System.IO;
using System.Linq;
using HunterOrPrey;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class InstallHunterMenuAudio
{
    private const string Request = "Temp/HunterMenuAudio.install";
    private const string VerifyRequest = "Temp/HunterMenuAudio.verify";
    private const string ClipPath = "Assets/_Project/HunterStartPage/Audio/UIBubbleClick.wav";
    private const string PrefabPath = "Assets/_Project/HunterStartPage/Prefabs/HunterStartPageUI.prefab";
    static InstallHunterMenuAudio() { EditorApplication.update += Tick; }
    private static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (File.Exists(Request))
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            File.Delete(Request);
            try { Run(); } catch (Exception e) { Directory.CreateDirectory("Logs/HunterMenu"); File.WriteAllText("Logs/HunterMenu/audio-install.txt", e.ToString()); Debug.LogException(e); }
        }
        if (File.Exists(VerifyRequest) && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.Delete(VerifyRequest);
            try { HunterStartPageVerifier.Run(); } catch (Exception e) { File.WriteAllText("Logs/HunterMenu/audio-verification-error.txt", e.ToString()); Debug.LogException(e); }
        }
    }

    [MenuItem("Tools/Hunter or Prey/Install Menu Audio")]
    public static void Run()
    {
        Directory.CreateDirectory("Logs/HunterMenu");
        AssetDatabase.ImportAsset(ClipPath, ImportAssetOptions.ForceSynchronousImport);
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (!clip) throw new InvalidOperationException("Bubble click clip not imported");
        var audioImporter = (AudioImporter)AssetImporter.GetAtPath(ClipPath);
        var sample = audioImporter.defaultSampleSettings; sample.loadType = AudioClipLoadType.DecompressOnLoad; sample.compressionFormat = AudioCompressionFormat.PCM;
        audioImporter.defaultSampleSettings = sample; audioImporter.forceToMono = true; audioImporter.SaveAndReimport();
        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);

        // Read the actual current gameplay source, rather than guessing which soundtrack is used.
        const string gameplayPath = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
        var game = SceneManager.GetSceneByPath(gameplayPath);
        bool openedGame = !game.IsValid() || !game.isLoaded;
        if (openedGame) game = EditorSceneManager.OpenScene(gameplayPath, OpenSceneMode.Additive);
        var gameMusic = game.GetRootGameObjects().Where(r => r.name == "Level Background Music")
            .SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)).FirstOrDefault(a => a.clip);
        if (!gameMusic) throw new InvalidOperationException("Gameplay music AudioSource not found");

        var menu = SceneManager.GetSceneByPath(HunterStartPageBuilder.ScenePath);
        bool openedMenu = !menu.IsValid() || !menu.isLoaded;
        if (openedMenu) menu = EditorSceneManager.OpenScene(HunterStartPageBuilder.ScenePath, OpenSceneMode.Additive);
        var musicObject = menu.GetRootGameObjects().FirstOrDefault(r => r.name == "06_Menu Music - same as gameplay");
        if (!musicObject) { musicObject = new GameObject("06_Menu Music - same as gameplay"); SceneManager.MoveGameObjectToScene(musicObject, menu); }
        var music = musicObject.GetComponent<AudioSource>(); if (!music) music = musicObject.AddComponent<AudioSource>();
        EditorUtility.CopySerialized(gameMusic, music);
        music.playOnAwake = true; music.loop = true; music.spatialBlend = 0; music.enabled = true;
        string musicPath = AssetDatabase.GetAssetPath(music.clip);
        if (openedGame) EditorSceneManager.CloseScene(game, true);

        // Update the prefab's audio only: no rebuilding layout or applying scene layout overrides.
        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        int count;
        try { count = ConfigureCanvas(contents, clip); PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath); }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        var controller = menu.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<HunterStartPageController>(true)).Single();
        count = ConfigureCanvas(controller.gameObject, clip);
        EditorSceneManager.MarkSceneDirty(menu); EditorSceneManager.SaveScene(menu);
        AssetDatabase.SaveAssets();
        File.WriteAllText("Logs/HunterMenu/audio-install.txt", $"PASS: {count} menu buttons have persistent bubble-click listeners.\nBackground music: {musicPath}\nVolume: {music.volume}\nLoop and Play On Awake enabled; spatial blend 0.\nPreserved existing Canvas positions, prefab overrides, model and camera transforms.\n");
        File.WriteAllText(VerifyRequest, "verify");
    }

    private static int ConfigureCanvas(GameObject root, AudioClip clip)
    {
        var source = root.GetComponent<AudioSource>(); if (!source) source = root.AddComponent<AudioSource>();
        source.playOnAwake = false; source.loop = false; source.spatialBlend = 0; source.volume = 1; source.clip = clip;
        var audio = root.GetComponent<HunterMenuAudio>(); if (!audio) audio = root.AddComponent<HunterMenuAudio>();
        var so = new SerializedObject(audio); so.FindProperty("clickSource").objectReferenceValue = source; so.FindProperty("bubbleClip").objectReferenceValue = clip; so.ApplyModifiedPropertiesWithoutUndo();
        var buttons = root.GetComponentsInChildren<Button>(true);
        foreach (var button in buttons)
        {
            bool exists = Enumerable.Range(0, button.onClick.GetPersistentEventCount()).Any(i => button.onClick.GetPersistentTarget(i) == audio && button.onClick.GetPersistentMethodName(i) == nameof(HunterMenuAudio.PlayBubbleClick));
            if (!exists) UnityEventTools.AddPersistentListener(button.onClick, audio.PlayBubbleClick);
            EditorUtility.SetDirty(button);
        }
        return buttons.Length;
    }
}
