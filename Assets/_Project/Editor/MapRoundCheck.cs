using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using HunterOrPrey;
using ToyDash;
using System.Linq;

[InitializeOnLoad]
public static class MapRoundCheck
{
    const string Key="MapRoundCheck.Run";
    static readonly string[] choices=HunterStartPageController.MapSelectionEnabled
        ? new[]{"Antarctica","Egypt","Japan","Korea","USA","Forest","Random map"}
        : new[]{"Forest","Forest"};
    static int index,phase,frame=-1,after;
    static double start, setupReadyAt;
    static string label;
    static MapRoundCheck() { if(SessionState.GetBool(Key,false)) EditorApplication.update+=Tick; }
    public static void Run()
    {
        if(!Application.isBatchMode || Application.productName!="MapSandbox23")
            throw new System.Exception("Use an isolated MapSandbox23 project");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/HunterRoundSettings.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static void End(int code)
    {
        SessionState.SetBool(Key,false);
        EditorApplication.update-=Tick;
        EditorApplication.Exit(code);
    }
    static void Tick()
    {
        if(!Application.isPlaying || frame==Time.frameCount || Time.frameCount<6) return;
        frame=Time.frameCount;
        if(start==0) start=EditorApplication.timeSinceStartup;
        try
        {
            if(EditorApplication.timeSinceStartup-start>100)
                throw new System.Exception("Timeout "+index+" stage "+phase);
            if(frame<after) return;
            if(phase==0)
            {
                var page=Object.FindFirstObjectByType<HunterStartPageController>();
                if(!page || page.gameObject.scene.name!=HunterStartPageController.SetupScene) return;
                var play=page.GetComponentsInChildren<Button>().Single(b=>b.name=="Start game");
                if(!play.IsInteractable()) throw new System.Exception("Start game disabled");
                // Wait past the scene transition delay to catch automatic restarts.
                if(setupReadyAt==0) setupReadyAt=EditorApplication.timeSinceStartup+0.5;
                if(EditorApplication.timeSinceStartup<setupReadyAt) return;
                setupReadyAt=0;
                play.onClick.Invoke();
                var maps=page.transform.Find("Maps");
                if(!HunterStartPageController.MapSelectionEnabled)
                {
                    if(maps && maps.gameObject.activeInHierarchy) throw new System.Exception("Unexpected map page");
                    phase=1;
                    return;
                }
                if(!maps || !maps.gameObject.activeInHierarchy) throw new System.Exception("Map page missing");
                Debug.Log("MAP CHECK select "+choices[index]);
                maps.GetComponentsInChildren<Button>().Single(b=>b.name==choices[index]).onClick.Invoke();
                phase=1;
                return;
            }
            var arena=Object.FindFirstObjectByType<SheepArena>();
            if(!arena || arena.Round==null) return;
            var round=arena.Round;
            if(phase==1)
            {
                if(round.Status!=RoundStatus.Playing) return;
                var theme=Object.FindFirstObjectByType<MapTheme>();
                label=theme ? theme.name.Replace("(Clone)","") : "Forest";
                if(choices[index]=="Random map" ? label=="Forest" : label!=choices[index])
                    throw new System.Exception("Wrong map "+label);
                if(theme && (!GameObject.Find(theme.tree.name) || Terrain.activeTerrain.materialTemplate!=theme.ground))
                    throw new System.Exception("Missing tree or ground "+label);
                after=frame+92;
                phase=2;
                return;
            }
            if(phase==2)
            {
                ToyDashSmoke.Capture("map-"+index+"-"+label);
                if(label=="Antarctica")
                {
                    if(!GameObject.Find("Penguin")) throw new System.Exception("Missing penguin");
                    round.EnterPhase(Polarity.Chase);
                    after=frame+35;
                }
                phase=3;
                return;
            }
            if(phase==3)
            {
                if(label=="Antarctica")
                {
                    if(!GameObject.Find("Bear")) throw new System.Exception("Missing bear");
                    ToyDashSmoke.Capture("map-bear");
                }
                Debug.Log("MAP CHECK played "+label);
                if(++index==choices.Length) { Debug.Log("MAP CHECK passed"); End(0); return; }
                arena.SetPaused(true);
                arena.EndRound();
                if(!round.IsComplete) throw new System.Exception("End failed");
                phase=4;
                return;
            }
            var next=Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b=>b.name=="Next round");
            if(!next) return;
            next.onClick.Invoke();
            start=EditorApplication.timeSinceStartup;
            phase=0;
            after=frame+4;
        }
        catch(System.Exception e){ Debug.LogException(e); End(1); }
    }
}
