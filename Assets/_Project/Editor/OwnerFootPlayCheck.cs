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
    const string Output = "outputs/owner-67/volley";
    static int step;
    static float started;
    static bool sceneRequested, moved, recovered;
    static ThirdPersonMotor driver;
    static readonly System.Reflection.PropertyInfo Stick = typeof(ThirdPersonMotor).GetProperty("TutorialMove",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    static Vector3 axis;
    static float right, left, duringPress, maxRise, maxFlight, forwardTravel, backwardTravel, drop;
    static Vector3 forward;
    static int kicks, volleys, pressFrames;
    static bool IsKick(int n) => n >= 1 && n <= 9;
    static int impacts, penalty, capture, maxFeet;
    static long lastStormScore;
    static int stormAdvances;
    static readonly float[] shots = { 1.52f,3.8f,6.81f,8.4f,10.1f,11.76f,12.19f,12.31f,13.73f,14.19f,14.36f,14.58f };
    static int Combo(SheepArena a) => (int)typeof(SheepArena).GetProperty("FootCombo",Private).GetValue(a);
    static float firstWarning, peak;
    const float LeadIn = .75f;
    static int introShot;
    static readonly float[] introTimes = { .45f, .75f, 1f, 1.17f };
    static bool high;
    static Vector3 originalScale;
    static Vector3 previous;
    static int relocations;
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
                arena.Round.LabSetSheep(3500);
                lastStormScore = -1;
                stormAdvances = 0;
                Check(SheepHud.LabGiftPrice(19)==3000,"3000 coins");
                Check(hud.ReceiveLiveGift("Owner Foot",1,"Starfall",null),"single accepted");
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
                driver = motor;
                axis = Vector3.ProjectOnPlane(Camera.main.transform.right, Vector3.up).normalized;
                forward=Vector3.Cross(axis,Vector3.up);
            }
            if (shoe)
            {
                float elapsed = Time.time - firstWarning;
                if (introShot < introTimes.Length && elapsed >= introTimes[introShot])
                {
                    Check(arena.LabFootContacts == 0, $"before first hit at {elapsed:F3}s");
                    Capture("intro" + introShot++);
                }
                float t = elapsed - LeadIn;
                // After the 10.06s main impact has settled, only outer shoes land until 12.61s.
                if (t >= 11.1f && t < 12.61f)
                {
                    // A one-sided score can already be at the end of the PK bar.
                    if (lastStormScore >= 0 && arena.Round.RunGiftScore > lastStormScore) stormAdvances++;
                    lastStormScore = arena.Round.RunGiftScore;
                }
                if (capture<shots.Length && t>=shots[capture])
                {
                    int visible=0;
                    foreach(var mesh in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                        if(mesh.name=="67 formation") visible++;
                    maxFeet=Mathf.Max(maxFeet,visible);
                    File.AppendAllText(Output+"/result.txt",$"t={t:F3} additional shoes={visible} combo={Combo(arena)}\n");
                    Capture("stage"+capture++);
                }
                var root = shoe.transform.parent;
                // Drive the motor through its movement input, never by teleporting the player.
                float x = t < .5f ? 0 : t < 1.1f ? 1 : t < 2.25f ? -1 :
                    Mathf.FloorToInt((t-2.25f)/1.1f)%2==0 ? 1 : -1;
                // Hold each direction for a whole release window between stomps.
                if (impacts==10) x=1;
                if (impacts==11) x=-1;
                Stick.SetValue(motor, new Vector2(x,0));
                if (impacts==10 || impacts==11)
                {
                    float along = Vector3.Dot(motor.FootPosition-previous,axis);
                    right=Mathf.Max(right,along);
                    left=Mathf.Max(left,-along);
                    if (body.localScale==originalScale) recovered=true;
                }
                int n = arena.LabFootContacts;
                if (n==20 && t<14.60f && body.localScale.y>originalScale.y*.3f)
                    throw new Exception("Released while the final shoe was still planted");
                if (n==impacts && n>0 && !IsKick(n) && body.localScale.y < originalScale.y*.95f)
                {
                    pressFrames++;
                    duringPress=Mathf.Max(duringPress,Vector3.Distance(motor.FootPosition,previous));
                }
                if (IsKick(impacts))
                {
                    maxRise=Mathf.Max(maxRise,motor.FootPosition.y-previous.y);
                    maxFlight=Mathf.Max(maxFlight,Vector3.ProjectOnPlane(motor.FootPosition-previous,Vector3.up).magnitude);
                    float z=Vector3.Dot(motor.FootPosition-previous,forward);
                    if (impacts==3) forwardTravel=Mathf.Max(forwardTravel,z);
                    if (impacts==4) backwardTravel=Mathf.Max(backwardTravel,-z);
                    if (impacts==9)
                    {
                        peak=Mathf.Max(peak,motor.FootPosition.y-previous.y);
                        drop=Mathf.Max(drop,previous.y+peak-motor.FootPosition.y);
                        if (n==9 && t<6.34f && peak>7) high=true;
                    }
                }
                if (n!=impacts)
                {
                    var striker = n%2==0 && n<20 ? root.Find("67 opposite foot") : shoe.transform;
                    float error = Vector3.Distance(root.position,motor.FootPosition);
                    bool kick=IsKick(n);
                    if (kick)
                    {
                        kicks++;
                        if (IsKick(impacts) && motor.FootPosition.y-previous.y>.3f) volleys++;
                        float vy=(float)typeof(ThirdPersonMotor).GetField("verticalVelocity",Private).GetValue(motor);
                        Vector3 launch=motor.PlanarVelocity+Vector3.up*vy;
                        Check(Vector3.Dot(striker.forward,launch.normalized)>.98f && launch.magnitude>19f,
                            $"kick {n} launch {launch}, speed {launch.magnitude:F1} m/s");
                        if (kicks<=2) Capture("kick"+kicks);
                    }
                    Check(n==impacts+1 && arena.LabFootScoreDelta==(n==20 ? -445 : -85) && error<.1f &&
                        striker.gameObject.activeSelf && striker.localScale.x>.8f &&
                        (kick ? Vector3.Distance(striker.position+striker.forward*1.55f,motor.FootPosition)<.35f :
                            Mathf.Abs(striker.position.y-motor.FootPosition.y)<.15f) &&
                        (kick ? body.localScale == originalScale : body.localScale.y < originalScale.y*.3f),
                        $"hit {n} at {t:F3}s delta {arena.LabFootScoreDelta} target error {error:F3}m");
                    if (n==1)
                    {

                        Check(Mathf.Abs(elapsed-1.25f)<.07f,$"first contact at {elapsed:F3}s");
                        Capture("impact");
                    }
                    else
                    {
                        float distance = Vector3.ProjectOnPlane(motor.FootPosition-previous,Vector3.up).magnitude;
                        if (distance>.35f) relocations++;
                    }
                    impacts=n;
                    penalty+=arena.LabFootScoreDelta;
                    previous=motor.FootPosition;
                }
            }
            if (step == 2)
            {
                if (arena.Round.RunGiftScore >= 3000)
                {
                    Check(arena.Round.RunGiftScore == 3000,"exactly 3000 RUN gift points delivered");
                    Stop();
                }
                else if (Time.time-firstWarning>24f) throw new Exception("Missing RUN gift points");
                return;
            }
            if (hud.LabDone(19) == 1)
            {
                float duration = Time.time - firstWarning;
                Stick.SetValue(motor,null);
                File.AppendAllText(Output+"/result.txt",$"air volleys {volleys}, peak {peak:F2}, drop {drop:F2}, forward {forwardTravel:F2}, back {backwardTravel:F2}\n");
                Check(relocations >= 4,$"{relocations} changes of landing point");
                Check(recovered && pressFrames>40 && duringPress<.03f && right>.7f && left>.7f,
                    $"during {pressFrames} press frames moved {duringPress:F3}m, right {right:F2}m, reversed {left:F2}m");
                Check(kicks==9 && volleys>=4 && high && peak>7f && maxFlight>8f,
                    $"{kicks} kicks, {volleys} air volleys, max rise {maxRise:F2}m, max travel {maxFlight:F2}m");
                Check(forwardTravel>1 && backwardTravel>1 && drop>7,$"forward {forwardTravel:F2}m, backward {backwardTravel:F2}m, lob {peak:F2}m, slam {drop:F2}m");
                Check(impacts == 20 && Mathf.Abs(duration-15f-LeadIn)<.35f, $"20 hits in {duration:F2}s");
                Check(stormAdvances >= 2, $"RUN gift score advanced {stormAdvances} times during outer stomps alone");
                Check(body.localScale == originalScale && !((bool)typeof(ThirdPersonMotor).GetField("footSquashed",Private).GetValue(motor)) && motor.enabled,"released and scale restored");
                Check(hud.LabAccepted(19)==1 && !shoe,"single gift settled, shoe removed");
                Check(arena.LabStormHits==47 && arena.LabStormLoss==940, $"{arena.LabStormHits} outer hits, {arena.LabStormLoss} sheep lost");
                penalty -= arena.LabStormLoss;
                Check(Combo(arena)==67 && penalty==-3000 && maxFeet>=22,$"{Combo(arena)} combo, {penalty} score, {maxFeet} outer shoes");
                step = 2;
            }
        }
        catch(Exception ex) { File.AppendAllText(Output+"/result.txt",ex+"\n"); Stop(); }
    }
    static void Stop()
    {

        if (driver) Stick.SetValue(driver,null);
        SessionState.SetBool(Active,false);
        EditorApplication.ExitPlaymode();
    }
}
