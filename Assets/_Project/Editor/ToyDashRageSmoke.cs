using System;
using System.Linq;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

[InitializeOnLoad]
public static class ToyDashRageSmoke
{
    const string Key="ToyDash.RageSmoke";
    static int step, frame;
    static double deadline;
    static float start;
    static bool warned, charged;
    static Vector3 launch;
    static float travel;
    static ToyDashRageSmoke()
    {
        EditorApplication.playModeStateChanged += state => {
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false)) return;
            SessionState.SetBool(Key,false);
            deadline=EditorApplication.timeSinceStartup+90;
            EditorApplication.update+=Check;
        };
    }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Check()
    {
        try
        {
            Assert(EditorApplication.timeSinceStartup<deadline,"Timeout stage "+step);
            if(Time.frameCount==frame)return;
            frame=Time.frameCount;
            var a=UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var h=UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            var r=a.Round;
            var agents=a.GetComponentsInChildren<NavMeshAgent>();
            switch(step)
            {
                case 0: h.StartRound();step++;break;
                case 1:
                    if(agents.Length<50)return;
                    var player=UnityEngine.Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
                    player.TeleportAndReset(agents[0].transform.position,player.transform.rotation);
                    step++;break;
                case 2:
                    if(r.Score<1)return;
                    Assert(h.ReceiveLiveGift("Owner Foot",1,"Test viewer",null),"Foot rejected");
                    step++;break;
                case 3:
                    if(!r.King || a.KingAction=="")return;
                    Assert(r.Darkness==4000 && r.Enraged,"King threshold");
                    ToyDashSmoke.Capture("king");
                    var crown=GameObject.Find("Ram crown").transform;
                    var camera=Camera.main.transform;
                    var pos=camera.position;
                    var rot=camera.rotation;
                    var target=crown.position+Vector3.up*.8f;
                    camera.position=target+crown.forward*3+Vector3.up*.6f+crown.right;
                    camera.LookAt(target);
                    ToyDashSmoke.Capture("king-detail");
                    camera.SetPositionAndRotation(pos,rot);
                    start=Time.time;step++;break;
                case 4:
                    if(a.KingAction=="DODGE!" && !warned){warned=true;ToyDashSmoke.Capture("windup");}
                    var body=GameObject.Find("Ram crown").transform.parent.parent;
                    if(a.KingAction=="DODGE!") launch=body.position;
                    if(a.KingAction=="CHARGE!" && warned)
                    {
                        charged=true;
                        travel=Mathf.Max(travel,Vector3.Distance(launch,body.position));
                    }
                    if(Time.time-start<12)return;
                    Debug.Log("RAGE motion warning="+warned+" charge="+charged+" travel="+travel);
                    Assert(h.ReceiveGift("Owner Hand",1),"Hand rejected");
                    step++;break;
                case 5:
                    if(r.RunLead==0 && r.Side==Polarity.Chase) r.Push(0,2000);
                    if(r.Side!=Polarity.Catch || a.KingAction!="")return;
                    Assert(!r.King && r.Darkness==0 && a.WildCount==agents.Length,"Release followers");
                    ToyDashSmoke.Capture("purified");
                    Assert(h.ReceiveGift("Blacken Flock S",2),"Double wing rejected");
                    start=Time.time;step++;break;
                case 6:
                    if(Time.time-start<10.5f)return;
                    Assert(r.Darkness==80 && r.Side==Polarity.Catch,"Two wings expected 80, got "+r.Darkness);
                    r.Push(4000,0);
                    step++;break;
                case 7:
                    if(!r.King || a.KingAction=="")return;
                    Assert(r.Darkness==4000,"Clamped at endpoint");
                    ToyDashSmoke.Capture("breakthrough");
                    Debug.Log("RAGE PASS hand=1 foot=1 wings=2 wingDelta=80 endpoint=4000 release=true");
                    EditorApplication.update-=Check;
                    EditorApplication.Exit(0);break;
            }
        }
        catch(Exception ex){Debug.LogException(ex);EditorApplication.update-=Check;EditorApplication.Exit(1);}
    }
}
