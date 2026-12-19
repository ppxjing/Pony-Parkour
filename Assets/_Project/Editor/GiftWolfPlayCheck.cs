using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ToyDash;
[InitializeOnLoad]
public static class GiftWolfPlayCheck
{
    const string Key = "ToyDash.WolfCheck";
    static int stage, frame, shots, hits;
    static float start, next;
    static int last;
    static bool seen, separated;
    static Vector3 contact, playerAtHit;
    static float sampleAt;
    static int pushSamples;
    static GiftWolfPlayCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch only");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if (!Application.isPlaying || !SessionState.GetBool(Key,false) || frame == Time.frameCount) return;
        frame = Time.frameCount;
        if (Time.timeSinceLevelLoad < 1) return;
        try
        {
            if (Time.timeSinceLevelLoad > 35) throw new System.Exception("Wolf check timeout");
            var h = Object.FindFirstObjectByType<SheepHud>();
            var a = Object.FindFirstObjectByType<SheepArena>();
            if (!h || !a) return;
            if (stage == 0)
            {
                Time.captureFramerate = 30;
                h.StartRound();
                stage = 1;
                return;
            }
            if (stage == 1 || stage == 3)
            {
                if (a.Round.Status != RoundStatus.Playing) return;
                last = stage == 1 ? 0 : 60;
                a.Round.LabSetSheep(last);
                h.ReceiveLiveGift("NameaSheep",1,"Mia星星",null,"wolf-check");
                start = Time.time;
                stage++;
                hits = shots = pushSamples = 0;
                sampleAt = float.PositiveInfinity;
                seen = separated = false;
                next = 0;
                return;
            }
            var w = GameObject.Find("Named Wolf");
            if (w)
            {
                if (!seen) { start = Time.time; seen = true; }
                float age = Time.time-start;
                var motor = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
                if (stage == 2 && age > .28f && age < 1.38f)
                {
                    motor.GetComponent<CharacterController>().Move(-Camera.main.transform.right * .072f);
                }
                bool hit = a.Round.SheepCount < last;
                if (hit)
                {
                    if (a.Round.SheepCount != last - 1 || hits > 0 && !separated)
                        throw new System.Exception("Missing retreat or incorrect bite damage");
                    if (stage == 4 && a.ActiveWolfDrops == 0)
                        throw new System.Exception("Missing sheep drop");
                    hits++;
                    contact = w.transform.position;
                    playerAtHit = motor.FootPosition;
                    sampleAt = age + .21f;
                    separated = false;
                }
                else if (hits > 0 && Vector3.Distance(contact,w.transform.position) > 1.6f)
                    separated = true;
                if (age >= sampleAt)
                {
                    float moved = Vector3.ProjectOnPlane(motor.FootPosition - playerAtHit, Vector3.up).magnitude;
                    Debug.Log($"WOLF push stage={stage} hit={hits} distance={moved:F3}");
                    // The first empty-flock bite overlaps simulated player input.
                    if ((stage != 2 || hits != 1) && (moved < .25f || moved > .5f))
                        throw new System.Exception("Unexpected wolf push distance");
                    pushSamples++;
                    sampleAt = float.PositiveInfinity;
                }
                if (age >= next || hit)
                {
                    Debug.Log($"WOLF stage={stage} t={age:F2} n={shots} score={a.Round.SheepCount} hits={hits} pos={w.transform.position} drops={a.ActiveWolfDrops}");
                    var plate = GameObject.Find("Wolf sponsor")?.GetComponent<RectTransform>();
                    if (!plate || !plate.GetComponentInChildren<UnityEngine.UI.Text>().text.Contains("Mia星星"))
                        throw new System.Exception("Missing sponsor name");
                    ToyDashSmoke.Capture($"wolf-{stage}-{shots++:00}");
                    next = age + .15f;
                }
                last = a.Round.SheepCount;
            }
            else if (seen)
            {
                if (hits != 3 || pushSamples != 3 || !separated || last != (stage == 2 ? -3 : 57)) throw new System.Exception($"Wolf result {stage} {hits} {last}");
                if (++stage == 5)
                {
                    Debug.Log("WOLF PASS");
                    SessionState.SetBool(Key,false);
                    EditorApplication.Exit(0);
                }
            }
        }
        catch (System.Exception e) { Debug.LogException(e); SessionState.SetBool(Key,false); EditorApplication.Exit(1); }
    }
}
