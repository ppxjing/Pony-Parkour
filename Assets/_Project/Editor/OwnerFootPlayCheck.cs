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
    static float waveAt=-1;
    static Vector3 waveOrigin;
    static bool checkedTravel, landed;
    static bool waveAirborne;
    static readonly bool CheckGap = Array.IndexOf(Environment.GetCommandLineArgs(),"-marchGap")>=0;
    static readonly bool CheckWolves = Array.IndexOf(Environment.GetCommandLineArgs(),"-marchWolves")>=0;
    static bool resumedWolf;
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
                if (CheckWolves)
                {
                    arena.Round.EnterPhase(Polarity.Chase);
                    if (!hud.ReceiveLiveGift("NameaSheep",1,"Before",null,"before"))
                        throw new Exception("Initial wolf rejected");
                }
                stage++;
                return;
            }
            if (stage==1)
            {
                if (CheckWolves && (!arena.LabHasNaming("Before",1) || arena.LabTotal==arena.LabNightWhites)) return;
                start = motor.FootPosition;
                if (Record) Time.captureFramerate=24;
                Move.SetValue(motor,new Vector2(.65f,.15f));
                if (!hud.ReceiveLiveGift("GiantStomp",1,"Forest",null)) throw new Exception("Earthshaker rejected");
                stage++;
                return;
            }
            if (stage==3)
            {
                if (CheckWolves && arena.LabHasNaming("Before",1) && arena.LabHasNaming("During",1) && arena.LabVisibleWolf)
                    resumedWolf=true;
                if (Time.time-ended<4.5f) return;
                if (CheckWolves && (!resumedWolf || hud.LabDone(2)!=2 || arena.LabTotal<=arena.LabNightWhites))
                    throw new Exception("Wild or sponsored wolves failed to resume");
                if (GameObject.Find("Hoofprints") || GameObject.Find("Earthshaker")) throw new Exception("March cleanup failed");
                ToyDashSmoke.Capture("march-recovered");
                Debug.Log("Earthshaker recovery passed");
                Finish(0);
                return;
            }
            var player = (UnityEngine.Video.VideoPlayer)typeof(SheepHud).GetField("giftVideo",Private).GetValue(hud);
            if (player && player.url.EndsWith("Earthshaker.mp4")) introFrame=Math.Max(introFrame,player.frame);
            float clock=(float)typeof(SheepArena).GetProperty("FootClock",Private).GetValue(arena);
            if (arena.LabMarchActive)
            {
                if (arena.LabVisibleWolf || (arena.Round.Side==Polarity.Chase && arena.LabTotal!=arena.LabNightWhites))
                    throw new Exception($"Wolf present during march at {clock}");
                if (CheckWolves && (hud.LabDone(2)!=1 || !arena.LabHasNaming("Before",1)))
                    throw new Exception("Wolf gift advanced or expired during march");
            }
            // Keep the test subject on the bisector despite wolf pushes. Never correct a launch.
            if (CheckGap && shot>=2 && waveAt<0 && arena.LabMarchWaveHits==0 &&
                Vector3.ProjectOnPlane(motor.FootPosition-start,Vector3.up).sqrMagnitude>.25f)
                motor.TeleportAndReset(start+motor.transform.position-motor.FootPosition,motor.transform.rotation);
            if (waveAt<0 && arena.LabMarchWaveHits>0)
            {
                waveAt=clock;
                waveOrigin=motor.FootPosition;
                if (CheckGap)
                {
                    var row=GameObject.Find("Earthshaker").transform;
                    float left=Vector3.Dot(motor.FootPosition-row.GetChild(8).position,row.right);
                    float right=Vector3.Dot(row.GetChild(9).position-motor.FootPosition,row.right);
                    Debug.Log($"March gap wave at {clock}, lane distances {left}m and {right}m");
                    if (Mathf.Min(left,right)<10) throw new Exception("First wave missed the centre gap");
                }
                var shader=Resources.Load<Shader>("ToyDash/MarchWave");
                if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                    throw new Exception("March pressure shader missing or unsupported");
                ToyDashSmoke.Capture("march-wave");
            }
            if (waveAt>=0 && !waveAirborne && clock-waveAt>.28f && !motor.IsGrounded)
            {
                if (arena.ActiveWolfDrops==0) throw new Exception("Missing airborne shell sheep");
                ToyDashSmoke.Capture("march-wave-flock");
                waveAirborne=true;
            }
            if (waveAirborne && !landed)
            {
                float distance=Vector3.ProjectOnPlane(motor.FootPosition-waveOrigin,Vector3.up).magnitude;
                // Sample before the shared recoil cooldown allows a second impact.
                if (!checkedTravel && clock-waveAt>=.55f)
                {
                    checkedTravel=true;
                    Debug.Log($"March wave travel {distance:F2}m after {clock-waveAt:F2}s");
                    if (CheckGap && clock-waveAt<.65f && distance>4)
                        throw new Exception("Excessive horizontal launch in the centre gap");
                }
                if (motor.IsGrounded)
                {
                    landed=true;
                    Debug.Log($"March first landing {distance:F2}m from impact after {clock-waveAt:F2}s");
                }
            }
            if (Record && clock>0 && clock<=60)
                ToyDashSmoke.Capture("earth-"+(videoFrame++).ToString("D4"));
            if (shot<FootFrames.Length && clock>=FootFrames[shot])
            {
                var wave=GameObject.Find("Earthshaker").transform;
                if (wave.childCount!=108) throw new Exception("Incorrect giant count");
                if (shot==0)
                {
                    if (CheckWolves && !hud.ReceiveLiveGift("NameaSheep",1,"During",null,"during"))
                        throw new Exception("Queued wolf rejected");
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
                if (shot==1)
                {
                    Move.SetValue(motor,CheckGap ? Vector2.zero : (Vector2?)null);
                    if (CheckGap)
                    {
                        // Stand between the two central giants of the leading row.
                        var p=(wave.GetChild(8).position+wave.GetChild(9).position)*.5f;
                        p+=wave.forward*(-18-Vector3.Dot(p-wave.position,wave.forward));
                        var ground=Terrain.activeTerrain;
                        p.y=ground.SampleHeight(p)+ground.transform.position.y+.05f;
                        Debug.Log($"Testing gap at {p}, original feet {motor.FootPosition}");
                        motor.TeleportAndReset(p+motor.transform.position-motor.FootPosition,Quaternion.LookRotation(-wave.forward));
                        start=p;
                    }
                }
                int whites=arena.Round.Side==Polarity.Chase ? arena.LabNightWhites : arena.LabTotal;
                Debug.Log($"March sample {clock} side={arena.Round.Side} sheep={arena.Round.SheepCount} delta={arena.LabFootScoreDelta} white={whites} wolves={arena.LabTotal-whites} bounds={typeof(SheepArena).GetField("roomBounds",Private).GetValue(arena)}");
                if (CheckWolves && shot==4) arena.Round.EnterPhase(Polarity.Catch);
                if (CheckWolves && shot==5) arena.Round.EnterPhase(Polarity.Chase);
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
            if (!waveAirborne) throw new Exception("No airborne flock from a pressure wave");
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
