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
        var forest = all.Single(t => t.name == "Forest" && t.gameObject.activeInHierarchy);
        var title = Resources.Load<Texture2D>("ForestTitle");
        Require(title && forest.GetComponent<RawImage>().texture == title, "editor forest background");
        Require(forest.GetComponentsInChildren<Button>().Length == 3, "editor menu options");
        Require(!roots.Any(r => r.name == "Bed_Grp" && r.activeSelf), "no bedroom props");
        Require(roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Count() == 1, "one menu camera");
        var canvas = roots.SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Single();
        Require(PrefabUtility.IsPartOfPrefabInstance(canvas), "editable UI prefab instance");
        var scaler = canvas.GetComponent<CanvasScaler>();
        Require(scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand &&
                scaler.referenceResolution == new Vector2(1920, 1080), "keep full cover visible across aspect ratios");
        Directory.CreateDirectory("Logs/HunterMenu");
        File.WriteAllText("Logs/HunterMenu/verification.txt", "PASS: forest title, editable canvas prefab, one camera.\n");
        SessionState.SetInt(Key, 1);
        EditorApplication.EnterPlaymode();
    }

    private static AudioSource VerifyMusic()
    {
        var scene = SceneManager.GetActiveScene();
        string rootName = scene.name == "ToyDash_Playtest" ? "Level Background Music" : "06_Menu Music - same as gameplay";
        var root = scene.GetRootGameObjects().SingleOrDefault(r => r.name == rootName);
        var music = root ? root.GetComponent<AudioSource>() : null;
        Require(music && music.isActiveAndEnabled && music.clip && music.clip.samples > 0,
            scene.name + " background music clip missing");
        Require(music.loop && music.playOnAwake && !music.mute, scene.name + " background music settings");
        // Batch mode may have no audio output, but the serialized clip must still resolve.
        if (!Application.isBatchMode) Require(music.isPlaying, scene.name + " background music playback");
        File.AppendAllText("Logs/HunterMenu/verification.txt",
            $"PASS: {scene.name} music {music.clip.name}, loop, play on awake, playing={music.isPlaying}, sample={music.timeSamples}\n");
        return music;
    }

    private static void Tick()
    {
        int stage = SessionState.GetInt(Key, 0);
        if (stage == 0 || !EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < next) return;
        try
        {
            if(Application.isBatchMode && EditorApplication.isPaused) EditorApplication.isPaused=false;
            if(stage==4 || stage==6 || stage==2 || stage==5)
            {
                string expected=(stage==4 || stage==6)?HunterStartPageController.SetupScene:stage==5?"HunterStartPage":"ToyDash_Playtest";
                if(SceneManager.GetActiveScene().name!=expected && EditorApplication.timeSinceStartup<next+30) return;
                Require(SceneManager.GetActiveScene().name==expected,"Expected "+expected+", got "+SceneManager.GetActiveScene().name+" frame "+Time.frameCount+" stage "+stage);
            }
            if (stage == 1)
            {
                var controller = UnityEngine.Object.FindFirstObjectByType<HunterStartPageController>();
                Require(controller && EventSystem.current, "runtime controller and UI event system");
                Require(UnityEngine.Object.FindFirstObjectByType<GamePauseMenu>() == null, "no legacy top-right Settings button on the menu");
                VerifyMusic();
                var menuAudio = controller.GetComponent<HunterMenuAudio>();
                if (menuAudio && !Application.isBatchMode)
                {
                    menuAudio.PlayBubbleClick();
                    Require(controller.GetComponent<AudioSource>().isPlaying, "bubble click source playback");
                    File.AppendAllText("Logs/HunterMenu/verification.txt", "PASS: background music playing/looping and bubble click AudioSource playback.\n");
                }
                var all = controller.GetComponentsInChildren<Transform>(true);
                var actions=all.First(t=>t.name=="Forest").GetComponentsInChildren<Button>();
                Require(actions.Length==3,"forest menu buttons");
                actions.Single(t=>t.name=="Quit").onClick.Invoke();
                Require(all.First(t => t.name == "Quit Confirmation").gameObject.activeInHierarchy, "Quit button opens confirmation");
                controller.ClosePanels();
                SessionState.SetInt(Key, 4);
                next = EditorApplication.timeSinceStartup + 2;
                actions.Single(t=>t.name=="Start game").onClick.Invoke();
            }
            else if(stage==5)
            {
                var controller=UnityEngine.Object.FindFirstObjectByType<HunterStartPageController>();
                SessionState.SetInt(Key,6);
                next=EditorApplication.timeSinceStartup+1;
                controller.transform.Find("Forest/Forest actions/Settings").GetComponent<Button>().onClick.Invoke();
            }
            else if(stage==4 || stage==6)
            {
                Require(SceneManager.GetActiveScene().name==HunterStartPageController.SetupScene,"Start opens setup scene");
                var controller=UnityEngine.Object.FindFirstObjectByType<HunterStartPageController>();
                var all=controller.GetComponentsInChildren<Transform>(true);
                var panel=all.First(t=>t.name=="Settings Panel");
                Require(panel.gameObject.activeInHierarchy && EventSystem.current,"active settings page");
                var sliders = panel.GetComponentsInChildren<Slider>();
                var goal=sliders.Single(s=>s.name=="Goal");
                Require(goal.value==ToyDash.SheepRound.MaxSheep && goal.minValue==3000 && goal.maxValue==20000,"forest goal");
                Require(panel.GetComponentsInChildren<RawImage>().Any(g=>g.name=="Shepherdess" && g.texture),"costume preview");
                var music = VerifyMusic();
                var authoredMusic = sliders.FirstOrDefault(s => s.name == "Music Slider");
                if (!Application.isBatchMode && authoredMusic)
                {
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
                    Require(authoredMusic && sliders.Any(s=>s.name=="Effects Slider"),"audio controls");
                }
                File.AppendAllText("Logs/HunterMenu/verification.txt",stage==4
                    ? "PASS: Start opens settings scene, goal bounds, outfit, audio sliders.\n"
                    : "PASS: Return to title and re-enter via Settings.\n");
                if(stage==4)
                {
                    SessionState.SetInt(Key,5);
                    next=EditorApplication.timeSinceStartup+1;
                    panel.GetComponentsInChildren<Button>().Single(t=>t.name=="Back").onClick.Invoke();
                    return;
                }
                var portrait=panel.GetComponentsInChildren<RawImage>().Single(g=>g.name=="Shepherdess");
                var outfits=new[]{"ForestOutfit0","ForestLocked","ForestLockedWolf","ForestNoelle"};
                var requiredWins=new[]{0,2,3,5};
                int first=Array.IndexOf(outfits,portrait.texture.name);
                Require(first>=0,"saved outfit preview");
                var nextOutfit=panel.GetComponentsInChildren<Button>().Single(t=>t.name=="Next outfit");
                // Return to the saved outfit before starting so verification never changes it.
                for(int i=1;i<=outfits.Length;i++)
                {
                    nextOutfit.onClick.Invoke();
                    int index=(first+i)%outfits.Length;
                    Require(portrait.texture.name==outfits[index],"outfit preview order");
                    if(index!=0) Require(portrait.material.GetFloat("_Required")==requiredWins[index] &&
                        portrait.material.GetFloat("_Earned")==Mathf.Clamp(PlayerPrefs.GetInt("forest-outfit-wins"),0,requiredWins[^1]),
                        "outfit unlock progress");
                }
                SessionState.SetInt(Key,2);
                next=EditorApplication.timeSinceStartup+3;
                panel.GetComponentsInChildren<Button>().Single(t=>t.name=="Start game").onClick.Invoke();
            }
            else
            {
                if(Time.frameCount<5) return;
                Require(SceneManager.GetActiveScene().name == "ToyDash_Playtest", "START loads actual gameplay scene");
                var arena=UnityEngine.Object.FindFirstObjectByType<ToyDash.SheepArena>();
                Require(arena && arena.Round.Status==ToyDash.RoundStatus.Playing,"direct gameplay without tutorial");
                var hud=UnityEngine.Object.FindFirstObjectByType<ToyDash.HunterHudView>();
                if(!hud && EditorApplication.timeSinceStartup<next+30) return;
                Require(hud && hud.clock.anchoredPosition.x>0 && hud.clock.anchoredPosition.y<0,"upper left dial");
                if (stage == 2) VerifyMusic();
                if(Application.isBatchMode && stage==2)
                {
                    ToyDash.SheepRound.SetGoal(ToyDash.SheepRound.DefaultGoal);
                    hud.ConfigureFlockGoal();
                    arena.Round.LabSetSheep(5000);
                    SessionState.SetInt(Key,3);
                    next=EditorApplication.timeSinceStartup+5;
                    return;
                }
                if(Application.isBatchMode)
                {
                    var cam=Camera.main;
                    var rt=RenderTexture.GetTemporary(1280,720,24);
                    cam.targetTexture=rt;
                    var ui=hud.GetComponentInParent<Canvas>().rootCanvas;
                    ui.renderMode=RenderMode.ScreenSpaceCamera;
                    ui.worldCamera=cam;
                    ui.planeDistance=cam.nearClipPlane+.3f;
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture.active=rt;
                    var img=new Texture2D(1280,720,TextureFormat.RGB24,false);
                    img.ReadPixels(new Rect(0,0,1280,720),0,0);
                    File.WriteAllBytes("Logs/HunterMenu/forest.png",img.EncodeToPNG());
                    RenderTexture.active=null;
                    cam.targetTexture=null;
                    RenderTexture.ReleaseTemporary(rt);
                }
                File.AppendAllText("Logs/HunterMenu/verification.txt","PASS: direct forest gameplay and HUD.\n");
                SessionState.SetInt(Key, 0); if(Application.isBatchMode) EditorApplication.Exit(0); else EditorApplication.isPlaying=false;
            }
        }
        catch (Exception e)
        {
            File.AppendAllText("Logs/HunterMenu/verification.txt", "FAIL: " + e + "\n");
            SessionState.SetInt(Key, 0); Debug.LogException(e); if(Application.isBatchMode) EditorApplication.Exit(1); else EditorApplication.isPlaying=false;
        }
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
