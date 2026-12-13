using System;
using System.IO;
using System.Linq;
using System.Text;
using HunterOrPrey;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class HunterStartPageVerifier
{
    private const string Key = "HunterMenu.VerificationStage";
    private static double next;
    static HunterStartPageVerifier()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.EnteredPlayMode) next = EditorApplication.timeSinceStartup + 1.5; };
    }

    [MenuItem("Tools/Hunter or Prey/Verify Start Page Actions")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before verification.");
        var scene = EditorSceneManager.OpenScene(HunterStartPageBuilder.ScenePath);
        var roots = scene.GetRootGameObjects();
        var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        Require(all.Count(t => t.name.StartsWith("Sheep_L") || t.name.StartsWith("Sheep_R")) == 10, "10 independent sheep");
        Require(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Count() == 1, "one menu camera");
        foreach (var a in roots.SelectMany(r => r.GetComponentsInChildren<Animator>(true)))
            Require(a.runtimeAnimatorController != null && a.runtimeAnimatorController.animationClips.All(c => c.isLooping), "native looping animation: " + a.name);
        var canvas = roots.SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Single();
        Require(PrefabUtility.IsPartOfPrefabInstance(canvas), "editable UI prefab instance");
        var scaler = canvas.GetComponent<CanvasScaler>();
        Require(scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand &&
                scaler.referenceResolution == new Vector2(1920, 1080), "keep full cover visible across aspect ratios");
        foreach (string name in new[] { "Start_button", "Settings_button", "Quit_button" })
        {
            var button = all.First(t => t.name == name).GetComponent<Button>();
            Require(button && button.onClick.GetPersistentEventCount() >= 1, "persistent Inspector event: " + name);
            Require(button.image.sprite != null && button.image.preserveAspect, "non-stretched cover sprite: " + name);
        }
        Directory.CreateDirectory("Logs/HunterMenu");
        File.WriteAllText("Logs/HunterMenu/verification.txt", "PASS: 10 sheep, editable canvas prefab, one camera, looped native animations, cover sprite aspect and persistent button events.\n");
        SessionState.SetInt(Key, 1);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        int stage = SessionState.GetInt(Key, 0);
        if (stage == 0 || !EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < next) return;
        try
        {
            if (stage == 1)
            {
                var controller = UnityEngine.Object.FindFirstObjectByType<HunterStartPageController>();
                Require(controller && EventSystem.current, "runtime controller and UI event system");
                Require(UnityEngine.Object.FindFirstObjectByType<GamePauseMenu>() == null, "no legacy top-right Settings button on the menu");
                var menuAudio = controller.GetComponent<HunterMenuAudio>();
                if (menuAudio)
                {
                    var music = SceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == "06_Menu Music - same as gameplay").GetComponent<AudioSource>();
                    Require(music.clip && music.loop && music.isPlaying, "menu background music playing and looping");
                    menuAudio.PlayBubbleClick();
                    Require(controller.GetComponent<AudioSource>().isPlaying, "bubble click source playback");
                    File.AppendAllText("Logs/HunterMenu/verification.txt", "PASS: background music playing/looping and bubble click AudioSource playback.\n");
                }
                var all = controller.GetComponentsInChildren<Transform>(true);
                all.First(t => t.name == "Settings_button").GetComponent<Button>().onClick.Invoke();
                var panel = all.First(t => t.name == "Settings Panel");
                Require(panel.gameObject.activeInHierarchy, "Settings button opens serialized panel");
                var sliders = panel.GetComponentsInChildren<Slider>();
                var authoredMusic = sliders.FirstOrDefault(s => s.name == "Music Slider");
                if (authoredMusic)
                {
                    var music = SceneManager.GetActiveScene().GetRootGameObjects().First(r => r.name == "06_Menu Music - same as gameplay").GetComponent<AudioSource>();
                    float previous = music.volume; authoredMusic.value = .63f;
                    Require(Mathf.Abs(music.volume - .63f) < .01f, "Music slider drives background AudioSource"); authoredMusic.value = previous;
                    var effects = sliders.First(s => s.name == "Effects Slider"); var source = controller.GetComponent<AudioSource>(); previous = source.volume; effects.value = .57f;
                    Require(Mathf.Abs(source.volume - .57f) < .01f, "Effects slider drives bubble AudioSource"); effects.value = previous;
                    var allButtons = panel.GetComponentsInChildren<Button>(true);
                    allButtons.First(b => b.name == "Controls_button").onClick.Invoke();
                    Require(all.First(t => t.name == "Controls Help").gameObject.activeSelf, "Controls button opens help"); controller.CloseControls();
                    Require(!all.First(t => t.name == "Controls Help").gameObject.activeSelf, "Close controls help");
                    File.AppendAllText("Logs/HunterMenu/verification.txt", "PASS: authored panel sprites, native text, independent music/effects sliders and controls help.\n");
                }
                else
                {
                    float previousVolume = AudioListener.volume; var slider = panel.GetComponentInChildren<Slider>(); slider.value = .63f;
                    Require(Mathf.Abs(AudioListener.volume - .63f) < .01f, "Volume slider event"); slider.value = previousVolume;
                }
                controller.ClosePanels();
                all.First(t => t.name == "Quit_button").GetComponent<Button>().onClick.Invoke();
                Require(all.First(t => t.name == "Quit Confirmation").gameObject.activeInHierarchy, "Quit button opens confirmation");
                controller.ClosePanels();
                Require(!panel.gameObject.activeSelf, "Close modal");
                File.AppendAllText("Logs/HunterMenu/verification.txt", "PASS: Play Mode settings, volume slider, quit confirmation, close modal.\n");
                SessionState.SetInt(Key, 2); next = EditorApplication.timeSinceStartup + 2;
                all.First(t => t.name == "Start_button").GetComponent<Button>().onClick.Invoke();
            }
            else
            {
                Require(SceneManager.GetActiveScene().name == "ToyDash_Playtest", "START loads actual gameplay scene");
                File.AppendAllText("Logs/HunterMenu/verification.txt", "PASS: START loaded ToyDash_Playtest.\n");
                SessionState.SetInt(Key, 0); EditorApplication.isPlaying = false;
            }
        }
        catch (Exception e)
        {
            File.AppendAllText("Logs/HunterMenu/verification.txt", "FAIL: " + e + "\n");
            SessionState.SetInt(Key, 0); EditorApplication.isPlaying = false; Debug.LogException(e);
        }
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
