using System;
using System.IO;
using ToyDash;
using Adventure.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class PalmPlayCheck
{
    const string Key = "ToyDash.PalmPlayCheck";
    const string Folder = "Logs/PalmQA/";
    static int stage, frames;
    static float start, peak, distance, landing, lastHit;
    static Vector3 origin;
    static long hits;
    static float response;
    static bool swingShot, burstShot;
    const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
    static readonly System.Reflection.PropertyInfo Stick = typeof(ThirdPersonMotor).GetProperty("TutorialMove", Private);
    static readonly System.Reflection.FieldInfo Motion = typeof(ThirdPersonMotor).GetField("horizontalVelocity", Private);

    static PalmPlayCheck()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (!Application.isBatchMode || state != PlayModeStateChange.EnteredPlayMode ||
                !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Time.captureFramerate = 60;
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException();
        EditorSceneManager.OpenScene(SheepLabWindow.ScenePath);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    static void Log(string s) => File.AppendAllText(Folder+"result.txt",s+"\n");
    static void Shot(string name)
    {
        ToyDashSmoke.Capture("Palm-"+name);
        File.Copy("Logs/ToyDash-Chase/Palm-"+name+".png",Folder+name+".png",true);
    }
    static void Tick()
    {
        try
        {
            if (++frames>1800) throw new Exception("timeout "+stage);
            if (Time.timeSinceLevelLoad < .6f && stage==0) return;
            var h=UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            var m=UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>();
            if (!h || !m) return;
            float t=Time.time-start;
            if(stage==0)
            {
                File.WriteAllText(Folder+"result.txt","");
                h.StartRound();
                foreach(int slot in new[]{1,4,20,26})
                {
                    Log($"slot {slot} price {SheepHud.LabGiftPrice(slot)}");
                    if(SheepHud.LabGiftPrice(slot)!=1) throw new Exception("price");
                }
                start=Time.time;
                stage++;
            }
            else if(stage==1 && t>.6f)
            {
                if(!h.ReceiveLiveGift("Red Lightning",1,"Test",null)) throw new Exception("route");
                start=Time.time;
                stage++;
            }
            else if(stage==2 && t>.23f) { Shot("windup"); stage++; }
            else if(stage==3 && !swingShot && t>.38f) { Shot("swing"); swingShot=true; }
            else if(stage==3 && h.LabDone(26)>0)
            {
                origin=m.FootPosition;
                Log($"impact {t:F3} position {origin}");
                Shot("hit");
                start=Time.time;
                stage++;
            }
            else if(stage>=4 && stage<=5)
            {
                var d=m.FootPosition-origin;
                peak=Mathf.Max(peak,d.y);
                distance=Mathf.Max(distance,new Vector2(d.x,d.z).magnitude);
                if(t>.08f && m.IsGrounded && landing==0) landing=t;
                if(!burstShot && t>.075f) {Shot("burst"); burstShot=true;}
                if(stage==4 && t>.2f) {Shot("flight"); stage++;}
                if(t<1.25f) return;
                Log($"peak {peak:F3} landing {landing:F3}s horizontal {distance:F3} speed {m.PlanarVelocity.magnitude:F2}");
                if(!h.ReceiveLiveGift("Palm",3,"Combo",null)) throw new Exception("combo");
                stage=6;
                hits=1;
                start=Time.time;
            }
            else if(stage==6)
            {
                if(h.LabDone(26)>hits)
                {
                    hits=h.LabDone(26);
                    Log($"hit {hits} at {t:F3}s");
                    lastHit=t;
                    if(hits==2) Stick.SetValue(m,Vector2.up);
                }
                if(hits==2 && response==0 && ((Vector3)Motion.GetValue(m)).magnitude>.05f)
                {
                    response=t-lastHit;
                    Log($"movement resumed after {response:F3}s");
                    Stick.SetValue(m,null);
                }
                if(hits!=4 || t-lastHit<1.3f) return;
                Log($"waiting {h.LabWaiting} grounded {m.IsGrounded} speed {m.PlanarVelocity.magnitude:F2}");
                if(response<=0 || response>.3f || h.LabWaiting!=0 || !m.IsGrounded || GameObject.Find("Palm") || GameObject.Find("Palm brush and glints") || peak<.2f || landing<=0 || distance>3f)
                    throw new Exception("recovery or 1 coin displacement");
                Log("PASS");
                EditorApplication.Exit(0);
            }
        }
        catch(Exception e) {Log("FAIL "+e); EditorApplication.Exit(1);}
    }
}
