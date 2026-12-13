using System;
using System.IO;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Adventure.Player;

[InitializeOnLoad]
internal static class OwnerFootPlayCheck
{
    const string Request = "Temp/owner-foot-check";
    const string Active = "ToyDash.OwnerFootCheck";
    const string Output = "outputs/owner-67/drift";
    static int step;
    static float started;
    static bool sceneRequested, moved, carried, warningCaptured;
    static int impacts;
    static float firstWarning, ground, peak;
    static Vector3 originalScale;
    static Vector3 previous, target;
    static int relocations;
    static bool previewed, tossed;
    static Transform body;
    static readonly System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    static void Capture(string name)
    {
        ToyDashSmoke.Capture("owner-foot-" + name);
        File.Copy("Logs/ToyDash-Chase/owner-foot-"+name+".png",Output+"/"+name+".png",true);
    }
    static OwnerFootPlayCheck() => EditorApplication.update += Tick;
    static void Check(bool ok, string note)
    {
        File.AppendAllText(Output + "/result.txt", (ok ? "PASS " : "FAIL ") + note + "\n");
        if (!ok) throw new Exception(note);
    }
    static void Tick()
    {
        try
        {
            if (File.Exists(Request) && !EditorApplication.isPlayingOrWillChangePlaymode &&
                !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                File.Delete(Request);
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/result.txt", "");
                SessionState.SetBool(Active,true);
                EditorApplication.EnterPlaymode();
                return;
            }
            if (!SessionState.GetBool(Active,false) || !Application.isPlaying || Time.timeSinceLevelLoad < .6f) return;
            var hud = UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            if (!hud)
            {
                if (sceneRequested) throw new Exception("Playtest HUD missing");
                sceneRequested = true;
                EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/ToyDash_Playtest.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
                return;
            }
            var arena = UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var motor = UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>();
            if (step == 0)
            {
                if (new FileInfo(Output + "/result.txt").Length > 0)
                    throw new Exception("Editor reloaded during check");
                hud.StartRound();
                Check(hud.ReceiveLiveGift("Owner Foot",1,"Check",null),"single accepted");
                started = Time.realtimeSinceStartup;
                step++;
            }
            if (Time.realtimeSinceStartup - started > 90) throw new Exception("timeout step " + step);
            var shoe = GameObject.Find("Owner 67 Sneaker");
            if (shoe && !moved)
            {
                moved = true;
                firstWarning = Time.time;
                body = (Transform)typeof(ThirdPersonMotor).GetProperty("GiftVisuals",Private).GetValue(motor);
                originalScale = body.localScale;
            }
            if (shoe)
            {
                float t = Time.time - firstWarning;
                var root = shoe.transform.parent;
                Transform warning = root.Find("Foot warning");
                if (impacts == 0 && warning.gameObject.activeSelf)
                {
                    if (t > .1f && !warningCaptured)
                    {
                        warningCaptured = true;
                        motor.TeleportAndReset(motor.transform.position + Vector3.right * 2.5f, motor.transform.rotation);
                    }
                    return;
                }
                int n = arena.LabFootContacts;
                if (n != impacts)
                {
                    Check(n == impacts + 1 && arena.LabFootScoreDelta == -1, $"contact {n} at {t:F3}s delta {arena.LabFootScoreDelta}");
                    if (impacts == 0)
                    {
                        ground = motor.FootPosition.y;
                        Check(warningCaptured && Mathf.Abs(t-.5f)<.07f && Vector3.Distance(root.position,motor.FootPosition)<.25f,"first hit follows reposition");
                        Check(body.localScale.y < originalScale.y*.3f,"flattened");
                        Capture("impact");
                    }
                    else
                    {
                        float travel = Vector3.ProjectOnPlane(motor.FootPosition - previous, Vector3.up).magnitude;
                        if (travel > .45f) relocations++;
                        if (previewed) Check(Vector3.Distance(target, motor.FootPosition) < .35f, "landed on preview");
                        Check(peak > .18f && Mathf.Abs(motor.FootPosition.y-root.position.y)<.18f,
                            $"lift {peak:F2}m, drift {travel:F2}m then grounded");
                    }
                    previewed = false;
                    previous = motor.FootPosition;
                    ground = previous.y;
                    peak = 0;
                    impacts = n;
                }
                if (body.localScale.y > originalScale.y*.3f || body.localScale.x < originalScale.x*1.8f)
                    throw new Exception("Player lost flattened pose during carry");
                peak = Mathf.Max(peak,motor.FootPosition.y-ground);
                if (warning.gameObject.activeSelf)
                {
                    previewed = true;
                    target = warning.position - Vector3.up * 1.6f;
                    if (!tossed && shoe.transform.position.y - motor.FootPosition.y > .8f)
                    {
                        tossed = true;
                        Capture("float");
                    }
                }
                if (peak > 2.1f && !carried)
                {
                    carried = true;
                    float gap = shoe.transform.position.y - motor.FootPosition.y;
                    Check(gap > 0 && gap < 2f,
                        $"sole above feet {gap:F2}m, height {body.localScale.y/originalScale.y:P0}, width {body.localScale.x/originalScale.x:P0}");
                    Capture("lift");
                }
            }
            if (step == 2)
            {
                if (arena.Round.King)
                {
                    Check(true, "frenzy active after mode transition");
                    Stop();
                }
                else if (Time.time - firstWarning > 20f) throw new Exception("Frenzy did not start");
                return;
            }
            if (hud.LabDone(19) == 1)
            {
                float duration = Time.time - firstWarning;
                Check(tossed && relocations >= 4,$"{relocations} changes of landing point");
                Check(carried && impacts == 20 && Mathf.Abs(duration-10f)<.35f, $"20 hits in {duration:F2}s");
                Check(body.localScale == originalScale && !((bool)typeof(ThirdPersonMotor).GetField("heldByFoot",Private).GetValue(motor)) && motor.enabled,"released and scale restored");
                Check(hud.LabAccepted(19)==1 && arena.Round.Darkness==4000 && !shoe,"single gift settled, meter full, shoe removed");
                step = 2;
            }
        }
        catch(Exception ex) { File.AppendAllText(Output+"/result.txt",ex+"\n"); Stop(); }
    }
    static void Stop()
    {

        SessionState.SetBool(Active,false);
        EditorApplication.ExitPlaymode();
    }
}
