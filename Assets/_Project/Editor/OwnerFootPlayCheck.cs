using System;
using System.Reflection;
using Adventure.Player;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run in GPU batch mode without -quit. The play-mode callback exits the editor.
[InitializeOnLoad]
public static class OwnerFootPlayCheck
{
    const string Active = "OwnerFootPlayCheck.Running";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly PropertyInfo Move = typeof(ThirdPersonMotor).GetProperty("TutorialMove",Private);
    static bool airborne, ballAirborne;
    static float ended, peak;
    static double nextReport;
    static long introFrame=-1;
    static int videoFrame;
    static readonly bool Record = Array.IndexOf(Environment.GetCommandLineArgs(),"-recordMarch")>=0;
    static Quaternion heading;
    static readonly float[] FootFrames = { 2f, 6f, 9f, 12f, 20f, 27f, 40f };
    static int frame = -1, stage, shot;
    static Vector3 start;
    static double began;

    static OwnerFootPlayCheck()
    {
        if (SessionState.GetBool(Active,false)) { Debug.Log("March QA domain ready"); EditorApplication.update += Tick; }
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Requires batch mode");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Active,true);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Finish(int code)
    {
        SessionState.SetBool(Active,false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(code);
    }

    static void Tick()
    {
        if (EditorApplication.isPaused) EditorApplication.isPaused=false;
        if (!Application.isPlaying || Time.frameCount<5 || frame==Time.frameCount) return;
        frame = Time.frameCount;
        if (began==0) began = EditorApplication.timeSinceStartup;
        try
        {
            if (EditorApplication.timeSinceStartup-began>240) throw new Exception("Timed out at stage "+stage);
            var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var hud = UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            var motor = UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>();
            if (EditorApplication.timeSinceStartup>=nextReport)
            {
                nextReport=EditorApplication.timeSinceStartup+5;
                Debug.Log($"March QA stage={stage} round={arena?.Round?.Status} motor={motor!=null} hud={hud!=null} time={Time.time} intro={introFrame}");
            }
            if (!arena || !motor || !hud) return;
            if (arena.Round.Status==RoundStatus.Paused) hud.Resume();
            if (stage==0)
            {
                hud.StartRound();
                SheepRound.SetGoal(8000);
                arena.Round.LabSetSheep(4500);
                stage++;
                return;
            }
            if (stage==1)
            {
                start = motor.FootPosition;
                if (Record) Time.captureFramerate=24;
                Move.SetValue(motor,new Vector2(.65f,.15f));
                if (!hud.ReceiveLiveGift("GiantStomp",1,"Forest",null)) throw new Exception("Earthshaker rejected");
                stage++;
                return;
            }
            if (stage==3)
            {
                if (Time.time-ended<4.5f) return;
                if (GameObject.Find("Hoofprints") || GameObject.Find("Earthshaker")) throw new Exception("March cleanup failed");
                ToyDashSmoke.Capture("march-recovered");
                Debug.Log("Earthshaker recovery passed");
                Finish(0);
                return;
            }
            var player = (UnityEngine.Video.VideoPlayer)typeof(SheepHud).GetField("giftVideo",Private).GetValue(hud);
            if (player && player.url.EndsWith("Earthshaker.mp4")) introFrame=Math.Max(introFrame,player.frame);
            float clock=(float)typeof(SheepArena).GetProperty("FootClock",Private).GetValue(arena);
            if (Record && clock>0 && clock<=60)
                ToyDashSmoke.Capture("earth-"+(videoFrame++).ToString("D4"));
            if (shot<FootFrames.Length && clock>=FootFrames[shot])
            {
                var wave=GameObject.Find("Earthshaker").transform;
                if (wave.childCount!=108) throw new Exception("Incorrect giant count");
                if (shot==0)
                {
                    foreach (Transform giant in wave)
                        if (!giant.TryGetComponent<CapsuleCollider>(out var capsule) || !capsule.isTrigger)
                            throw new Exception("Missing giant contact trigger");
                    heading=wave.rotation;
                    Debug.Log($"Earthshaker intro last frame {introFrame}");
                    if (introFrame<220) throw new Exception("Intro did not play through");
                }
                if (Quaternion.Angle(heading,wave.rotation)>.01f) throw new Exception("Wave turned");
                float overview=(float)typeof(SheepArena).GetProperty("MarchOverview",Private).GetValue(arena);
                if ((shot<3)!=(overview>0)) throw new Exception($"March camera at {clock}: {overview}");
                if (shot==1) Move.SetValue(motor,null);
                Debug.Log($"March sample {clock} sheep={arena.Round.SheepCount} delta={arena.LabFootScoreDelta} white={arena.LabNightWhites} wolves={arena.LabTotal-arena.LabNightWhites} bounds={typeof(SheepArena).GetField("roomBounds",Private).GetValue(arena)}");
                ToyDashSmoke.Capture("march-"+shot++);
            }
            peak=Mathf.Max(peak,motor.FootPosition.y-start.y);
            if (!ballAirborne && arena.LabMarchBallOnlyHits>0 && !motor.IsGrounded && motor.FootPosition.y-start.y>2)
            {
                ToyDashSmoke.Capture("march-ball-launch");
                ballAirborne=true;
            }
            if (!airborne && arena.LabFootContacts>0 && !motor.IsGrounded && motor.FootPosition.y-start.y>2)
            {
                ToyDashSmoke.Capture("march-launch");
                airborne=true;
            }
            if (hud.LabDone(19)==0) return;
            var travel=Vector3.Distance(start,motor.FootPosition);
            Debug.Log($"March peak {peak}m");
            if (peak<8) throw new Exception("Insufficient launch height");
            if (!ballAirborne) throw new Exception("No airborne flock after a ball-only collision");
            if (!airborne || shot!=FootFrames.Length || arena.LabFootContacts!=12 || arena.LabFootScoreDelta > -2500 || arena.LabFootScoreDelta < -3200 || travel<1)
                throw new Exception($"shots={shot} ticks={arena.LabFootContacts} loss={arena.LabFootScoreDelta} movement={travel}");
            Debug.Log($"Earthshaker passed 12 hits, {-arena.LabFootScoreDelta} sheep, travel {travel}");
            ToyDashSmoke.Capture("march-ruins");
            Time.captureFramerate=0;
            ended=Time.time;
            stage=3;
        }
        catch(Exception ex)
        {
            Debug.LogException(ex);
            Finish(1);
        }
    }
}
