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
    static double began;
    static int last;
    static int Gifts => stage <= 4 ? 1 : stage <= 6 ? 10 : 20;
    static int Bites => Gifts == 20 ? 6 : Gifts == 10 ? 5 : 3;
    static bool seen, separated, recovering;
    static Vector3 contact, playerAtHit;
    static Transform attacker;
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
        if (!Application.isBatchMode || !EditorApplication.isPlaying || !SessionState.GetBool(Key,false)) return;
        if (EditorApplication.isPaused) EditorApplication.isPaused = false;
        if (began == 0) began = EditorApplication.timeSinceStartup;
        try
        {
            if (Time.timeSinceLevelLoad > 48 || EditorApplication.timeSinceStartup - began > 120)
                throw new System.Exception($"Wolf check timeout at stage {stage}, frame {frame}");
            if (frame == Time.frameCount || Time.frameCount < 4) return;
            frame = Time.frameCount;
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
            if ((stage & 1) == 1)
            {
                if (a.Round.Status != RoundStatus.Playing) return;
                last = stage == 1 ? 0 : 500;
                a.Round.LabSetSheep(last);
                h.ReceiveLiveGift("NameaSheep",Gifts,"Test Shepherd",null,"wolf-check");
                start = Time.time;
                stage++;
                hits = shots = pushSamples = 0;
                sampleAt = float.PositiveInfinity;
                recovering = seen = separated = false;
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
                bool hit = a.LabWolfRecovering && !recovering;
                recovering = a.LabWolfRecovering;
                if (hit)
                {
                    if (hits >= Bites || a.Round.SheepCount != (stage == 2 ? 0 : last - ((last-(500-20*Gifts)+Bites-hits-1)/(Bites-hits))) || hits > 0 && !separated)
                        throw new System.Exception("Missing retreat or incorrect bite damage");
                    if (stage >= 4 && a.ActiveWolfDrops < 1)
                        throw new System.Exception("Missing sheep drop");
                    hits++;
                    attacker = w.transform;
                    if (Gifts == 20)
                    {
                        var echoes = System.Array.FindAll(w.GetComponentsInChildren<MeshRenderer>(),
                            r => r.name == "Thunder phantom");
                        if (echoes.Length != 2) throw new System.Exception("Incomplete storm pack");
                        int slot = (hits-1)%3;
                        if (slot < 2) attacker = echoes[slot].transform;
                        var focus = a.LabWolfTarget;
                        float range = Vector3.Distance(attacker.position,focus);
                        foreach (var member in new[] { echoes[0].transform, echoes[1].transform, w.transform })
                            if (member != attacker && Vector3.Distance(member.position,focus) <= range+.35f)
                                throw new System.Exception("Unexpected thunder attacker");
                        Debug.Log($"WOLF contact hit={hits} slot={slot} distance={range:F2}");
                    }
                    contact = attacker.position;
                    playerAtHit = motor.FootPosition;
                    sampleAt = age + .17f;
                    separated = false;
                }
                else if (hits > 0 && Vector3.Distance(contact,attacker.position) > 1.6f)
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
                    if (!plate || !plate.GetComponentInChildren<UnityEngine.UI.Text>().text.Contains("Test Shepherd"))
                        throw new System.Exception("Missing sponsor name");
                    if (age > .75f)
                    {
                        if (Mathf.Abs(w.transform.localScale.x - 3.22f * SheepArena.WolfModelScale * (Gifts==20 ? 2 : Gifts==10 ? 1.5f : 1)) > .02f && last > 500-20*Gifts)
                            throw new System.Exception("Wolf tier size");
                        if (Gifts==20 && (w.GetComponentsInChildren<LineRenderer>().Length < 15 || !w.transform.Find("Thunder dusk")))
                            throw new System.Exception("Missing storm pack");
                        if (Gifts==10 && !w.GetComponentInChildren<ParticleSystem>())
                            throw new System.Exception("Missing fire");
                    }
                    ToyDashSmoke.Capture($"wolf-{stage}-{shots++:00}");
                    next = age + .15f;
                }
                last = a.Round.SheepCount;
            }
            else if (seen)
            {
                Debug.Log($"WOLF elapsed stage={stage} seconds={Time.time-start:F3}");
                if (Time.time-start > 5 || hits != Bites || pushSamples != hits || !separated || last != (stage == 2 ? 0 : 500-20*Gifts)) throw new System.Exception($"Wolf result {stage} {hits} {last}");
                if (++stage == 9)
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
