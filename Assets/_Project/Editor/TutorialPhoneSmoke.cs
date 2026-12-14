using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ToyDash;

[InitializeOnLoad]
public static class TutorialPhoneSmoke
{
    const string Key = "ToyDash.PhoneIntro.v1";
    const string Test = "TutorialPhoneSmoke";
    static TutorialPhoneSmoke()
    {
        if (!Application.isBatchMode) return;
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state => Debug.Log("Phone QA " + state);
    }

    [MenuItem("Tools/Toy Dash/Replay Intro On Next Start")]
    public static void Replay()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        Debug.Log("The phone intro will play the next time ToyDash_Playtest loads.");
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch mode only.");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetInt(Test+"original",PlayerPrefs.GetInt(Key,-1));
        PlayerPrefs.DeleteKey(Key);
        SessionState.SetInt(Test,-1);
        SessionState.SetFloat(Test+"start",(float)EditorApplication.timeSinceStartup);
    }

    static float since;
    static void Check(bool passed, string message)
    {
        if (!passed) throw new System.Exception(message);
        Debug.Log("Phone PASS " + message);
    }
    static void Finish(int code)
    {
        SessionState.SetInt(Test,0);
        int original = SessionState.GetInt(Test+"original",-1);
        if(original<0) PlayerPrefs.DeleteKey(Key); else PlayerPrefs.SetInt(Key,original);
        PlayerPrefs.Save();
        EditorApplication.Exit(code);
    }
    static void Tick()
    {
        int step=SessionState.GetInt(Test,0);
        if (step==0) return;
        try
        {
            float elapsed = (float)EditorApplication.timeSinceStartup - SessionState.GetFloat(Test+"start",0);
            if (elapsed > 95) throw new System.TimeoutException($"Phone step {step}, play={EditorApplication.isPlaying}, paused={EditorApplication.isPaused}, time={Time.time}");
            if (step == -1)
            {
                if (elapsed < 3 || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                Debug.Log("Phone QA loading");
                SessionState.SetInt(Test,1);
                EditorApplication.EnterPlaymode();
                return;
            }
            if (!EditorApplication.isPlaying || !Application.isPlaying || Time.frameCount < 3) return;
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            var hud=Object.FindFirstObjectByType<SheepHud>();
            var arena=Object.FindFirstObjectByType<SheepArena>();
            var round=arena.Round;
            if(step==1)
            {
                Check(!GameObject.Find("Gift guide") && !GameObject.Find("Round Setup"),"No gift carousel or setup");
                var phone=GameObject.Find("Incoming call");
                Check(phone && phone.GetComponent<AudioSource>().clip && round.Status==RoundStatus.Setup,"Ring");
                phone.transform.Find("Phone/phone").GetComponent<Button>().onClick.Invoke();
                Check(GameObject.Find("Call dialogue") && !GameObject.Find("answer"),"Answer");
                foreach(var art in phone.GetComponentsInChildren<RawImage>(true)) Check(art.texture,art.name);
                for(int i=0;i<7;i++) phone.GetComponent<Button>().onClick.Invoke();
                Check(round.Side==Polarity.Chase && round.Status==RoundStatus.Playing && !phone.activeSelf,"PREY");
                since=Time.time;
                SessionState.SetInt(Test,2);
            }
            else if(step==2 && Time.time>since+1)
            {
                Check(GameObject.Find("First round controls"),"Controls visible");
                Check(!GameObject.Find("Gift guide"),"No left gift guide in game");
                arena.SetPaused(true);
                SessionState.SetInt(Test,3);
            }
            else if(step==3 && Time.time>since+1.3f)
            {
                Check(!GameObject.Find("First round controls"),"Pause");
                hud.Resume();
                SessionState.SetInt(Test,4);
            }
            else if(step==4 && Time.time>since+21)
            {
                Check(round.Side==Polarity.Catch,"Catch after warning");
                arena.SetPaused(true);
                hud.ConfirmEnd();
                hud.NextRound();
                Check(round.Side==Polarity.Chase && round.Status==RoundStatus.Playing && !GameObject.Find("First round controls"),"Next round PREY");
                Finish(0);
            }
        }
        catch(System.Exception e){Debug.LogException(e);Finish(1);}
    }
}
