using System;
using System.Collections;
using System.Reflection;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Batch Play Mode check. Run without -quit so the scene can advance.
[InitializeOnLoad]
static class CommentDropCheck
{
    const string Key = "ToyDash.CommentDropCheck";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static SheepArena arena;
    static SheepHud hud;
    static IEnumerator steps;
    static double deadline;
    static int frame;
    static readonly bool Record = Environment.GetEnvironmentVariable("RECORD_COMMENT_DROPS") == "1";
    static int recorded;
    static bool recording;
    static CommentDropCheck()
    {
        if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || !SessionState.GetBool(Key, false)) return;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + (Record ? 300 : 150);
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Comment check");
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (frame == Time.frameCount || Time.frameCount < 4) return;
            frame = Time.frameCount;
            if (Record && recording) ToyDashSmoke.Capture($"comment-frame-{recorded++:D4}");
            steps ??= Check();
            if (steps.MoveNext()) return;
            Debug.Log("COMMENT DROP PASS");
            SessionState.SetBool(Key, false);
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            SessionState.SetBool(Key, false);
            EditorApplication.Exit(1);
        }
    }

    static T Field<T>(string name) => (T)typeof(SheepArena).GetField(name, Private).GetValue(arena);
    static long Pending => Field<long>("queuedAnimals") + Field<IList>("commentDrops").Count;
    static void Require(bool ok, string label)
    {
        if (!ok) throw new Exception($"Comment check failed at {label}, pending={Pending}, frame={frame}");
    }

    static bool Batch(int count, string text = " add ", string instruction = "web_comment") =>
        (bool)typeof(SheepHud).GetMethod("ReceiveLiveComment", Private)
            .Invoke(hud, new object[] { instruction, text, count });

    // Put a stationary foreground row between the lens and the hat, without extra agents.
    static GameObject Foreground(out Mesh mesh)
    {
        var first = Field<IList>("flock")[0];
        var model = (SkinnedMeshRenderer)first.GetType().GetField("Model").GetValue(first);
        mesh = new Mesh();
        model.BakeMesh(mesh, true);
        var vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = model.transform.rotation * vertices[i];
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        var camera = Field<Camera>("view").transform;
        var player = Field<Adventure.Player.ThirdPersonMotor>("player");
        var feet = player.FootPosition;
        float height = player.GetComponent<CharacterController>().bounds.size.y;
        var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
        var row = new GameObject("Occlusion check");
        for (int i = -3; i <= 3; i++)
        {
            var part = new GameObject("Foreground",typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(row.transform);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Field<Material>("wildModelMaterial");
            part.transform.localScale = Vector3.one * (height * 1.22f / mesh.bounds.size.y);
            var b = renderer.bounds;
            part.transform.position = feet - forward * height * (1.05f + .12f * (i%2)) +
                camera.right * (i * b.size.x * .95f) - b.center + Vector3.up * b.extents.y;
        }
        return row;
    }

    static IEnumerator Check()
    {
        Time.captureFramerate = 30;
        arena = Object.FindFirstObjectByType<SheepArena>();
        hud = Object.FindFirstObjectByType<SheepHud>();
        hud.StartRound();
        var round = arena.Round;
        while (round.Status != RoundStatus.Playing || arena.WildCount < arena.DayPopulation) yield return null;
        var wool = Field<Material>("wildModelMaterial");
        var initialShader = wool.shader;
        var foreground = Foreground(out var mesh);
        recording = true;
        for (int f = 0; f < 24; f++) yield return null;
        ToyDashSmoke.Capture("comment-obstructed");
        Require(!hud.ReceiveLiveComment("address") && !hud.ReceiveLiveComment("AddSheepX") && !Batch(0), "reject");
        decimal before = round.Darkness;
        int day = arena.WildCount;
        var rig = Field<Adventure.Player.ShepherdAnimator>("shepherdPose").transform;
        var body = Field<Adventure.Player.ThirdPersonMotor>("player").GetComponent<CharacterController>();
        var rest = rig.localScale;
        var restPos = rig.localPosition;
        float bodyHeight = body.bounds.size.y;
        var pivot = Field<Transform>("palmSquash");
        float originalRadius = Field<float>("radius");
        int originalCount = round.FlockCount;
        void CheckBall(bool stretch)
        {
            Vector3 size = pivot.localScale;
            Debug.Log($"BONK ball w={size.x:F2} h={size.y:F2} radius={Field<float>("radius"):F3} count={round.FlockCount}");
            Require(Field<bool>("ballBonked") && (stretch ? size.y > 1.3f && size.x < .9f :
                size.y < .23f && size.x > 1.5f), "ball squash and spring");
        }
        // Check the same squash on the first hit and after repeated or batched ADDs.
        float firstSquash = 0;
        for (int hit = 1; hit <= 3; hit++)
        {
            float previous = Field<float>("starsStarted");
            Require(hit == 1 ? hud.ReceiveLiveComment(" rUn ") :
                hit == 2 ? Batch(2, "RUN!", "RUN") : Batch(2, " aDdShEeP "), "receive");
            float start = Time.time;
            while (Field<float>("starsStarted") == previous || !GameObject.Find("Comment stars"))
            {
                Require(Time.time - start < 1.3f, $"day hit {hit}");
                yield return null;
            }
            Debug.Log($"COMMENT day hit={hit} delay={Time.time-start:F2} pending={Pending}");
            for (int f = 0; f < 24; f++)
            {
                if (f == 3)
                {
                    Require(!GameObject.Find("Comment streak"), "unexpected streak UI");
                    Require(Field<bool>("focusingBonk") && wool.GetVector("_BonkFocus").w > 0, "focus");
                    var drops = Field<IList>("commentDrops");
                    var drop = drops[0];
                    var animal = drop.GetType().GetField("Animal").GetValue(drop);
                    var visual = (Transform)animal.GetType().GetField("Visual").GetValue(animal);
                    float squash = visual.localScale.y / visual.localScale.x;
                    if (hit == 1) firstSquash = squash;
                    Require(squash < 1f && Mathf.Abs(squash - firstSquash) < .01f, "fixed squash");
                    Debug.Log($"COMMENT day hit={hit} squash={squash:F3}");
                }
                if (f == 3 || f == 10 || f == 16)
                {
                    float y = rig.localScale.y / rest.y;
                    float x = rig.localScale.x / rest.x;
                    Debug.Log($"BONK rig frame={f} w={x:F2} h={y:F2} body={body.bounds.size.y:F3}");
                    Require(f == 16 ? y > 1.35f : y < .21f && x > 2f, "player squash and spring");
                    Require(Mathf.Abs(body.bounds.size.y - bodyHeight) < .001f, "controller height");
                    CheckBall(f == 16);
                    Require(round.FlockCount == originalCount && Mathf.Abs(originalRadius - Field<float>("radius")) < .001f,
                        "day flock count and radius");
                    ToyDashSmoke.Capture($"comment-day-{hit}-{f}");
                }
                yield return null;
            }
            Require(rig.localScale == rest && rig.localPosition == restPos, "player restored");
            Require(!Field<bool>("ballBonked") && Mathf.Abs(pivot.localScale.y - 1) < .05f, "ball restored");
        }
        for (int f = 0; f < 90; f++)
        {
            if (f == 18) recording = false;
            yield return null;
        }
        Require(Pending == 0 && arena.WildCount == day + 5 && round.Darkness == before,
            $"day population {day} -> {arena.WildCount}");
        Require(!GameObject.Find("Comment stars"), "stars expired");
        Require(!Field<bool>("focusingBonk") && wool.shader == initialShader, "restore wool");
        Object.Destroy(foreground);
        Object.Destroy(mesh);
        // Leave room for nearby wild sheep so the victory countdown cannot cover the drop.
        round.LabSetSheep(SheepRound.MaxSheep - 200);
        for (int f = 0; f < 100; f++) yield return null;
        var ball = Field<Transform>("ball");
        int population = arena.WildCount;
        Require(hud.ReceiveLiveComment("ADD"), "large ball ADD");
        bool above = false, touched = false, bounced = false;
        for (int f = 0; f < 150 && Pending > 0; f++)
        {
            yield return null;
            var drops = Field<IList>("commentDrops");
            if (drops.Count == 0) continue;
            var drop = drops[0];
            var animal = drop.GetType().GetField("Animal").GetValue(drop);
            var agent = (UnityEngine.AI.NavMeshAgent)animal.GetType().GetField("Agent").GetValue(animal);
            float radius = Field<float>("radius");
            var top = ball.position + Vector3.up * (radius * pivot.localScale.y);
            var delta = agent.transform.position - top;
            if (!above && delta.y > radius * .25f && new Vector2(delta.x,delta.z).magnitude < .01f)
            {
                above = true;
                ToyDashSmoke.Capture("comment-ball-fall");
            }
            if (above && !touched && delta.magnitude < .01f)
            {
                touched = true;
                ToyDashSmoke.Capture("comment-ball-hit");
            }
            if (touched && !bounced && delta.y > radius * .15f)
            {
                bounced = true;
                ToyDashSmoke.Capture("comment-ball-bounce");
            }
            if (bounced && delta.y < -radius && f % 4 == 0)
                ToyDashSmoke.Capture("comment-ball-descent");
        }
        Require(bounced && Pending == 0 && arena.WildCount == population + 1, "ball top to ground");
        Debug.Log("COMMENT BALL PASS: above, contact, rebound, one wild sheep");
        round.LabSetSheep(500);
        round.Force(Polarity.Chase);
        for (int f = 0; f < 48; f++) yield return null;
        int capacity = round.ChaseCapacity;
        recording = true;
        Require(hud.ReceiveLiveComment("AddSheep"), "night");
        for (int f = 0; f < 35 && !GameObject.Find("Comment stars"); f++) yield return null;
        Require(GameObject.Find("Comment stars"), "night hit");
        for (int f = 0; f < 3; f++) yield return null;
        ToyDashSmoke.Capture("comment-night");
        Require(rig.localScale.y < rest.y * .21f, "night squash");
        CheckBall(false);
        recording = false;
        arena.SetPaused(true);
        long paused = Pending;
        Require(!Batch(1) && paused == 1, "paused");
        for (int f = 0; f < 20; f++) yield return null;
        Require(Pending == paused && round.ChaseCapacity == capacity && rig.localScale.y < rest.y * .21f, "pause freeze");
        CheckBall(false);
        arena.SetPaused(false);
        recording = true;
        for (int f = 0; f < 7; f++) yield return null;
        ToyDashSmoke.Capture("comment-night-flat");
        CheckBall(false);
        object CheckSheep(object drop)
        {
            var sheep = drop.GetType().GetField("Animal").GetValue(drop);
            var type = sheep.GetType();
            var model = (Renderer)type.GetField("Model").GetValue(sheep);
            var wolf = (Renderer)type.GetField("Wolf").GetValue(sheep);
            Require((bool)type.GetField("NightWhite").GetValue(sheep) && !model.forceRenderingOff &&
                (!wolf || !wolf.enabled), "catchable white sheep");
            return sheep;
        }
        var airborne = Field<IList>("commentDrops")[0];
        var originalSheep = CheckSheep(airborne);
        for (int f = 0; f < 45 && Pending > 0; f++) yield return null;
        Require(Pending == 0 && round.ChaseCapacity == capacity &&
            Field<IList>("flock").Contains(originalSheep), "night sheep landed");
        CheckSheep(airborne);
        Debug.Log("COMMENT white sheep landed without adding wolves");
        float nightHit = Field<float>("starsStarted");
        Require(Batch(10, null, "AddSheep"), "burst");
        bool nightBonk = false;
        for (int f = 0; f < 210 && Pending > 0; f++)
        {
            Require(Field<IList>("commentDrops").Count <= 8, "airborne budget");
            foreach (var drop in Field<IList>("commentDrops")) CheckSheep(drop);
            if (!nightBonk && Field<float>("starsStarted") > nightHit && GameObject.Find("Comment stars"))
            {
                nightBonk = true;
                ToyDashSmoke.Capture("comment-night-burst");
            }
            yield return null;
        }
        Require(nightBonk && Pending == 0 && round.ChaseCapacity == capacity, "unchanged wolf count");
        recording = false;
        Debug.Log($"COMMENT day={day}+5, night ADD=11, wolf capacity={capacity}, pending={Pending}");
        decimal nightDarkness = round.Darkness;
        Require(Batch(2, " run ") && Pending == 2, "RUN batch");
        for (int f = 0; f < 120 && Pending > 0; f++) yield return null;
        Require(Pending == 0 && round.ChaseCapacity == capacity && round.Darkness == nightDarkness, "night RUN");
        Require(hud.ReceiveLiveComment("CATCH"), "CATCH");
        yield return null;
        Require(round.Darkness == nightDarkness - 1 && Pending == 0, "directional comments");
        Require(Batch(100), "reset batch");
        for (int i = 0; i < 40 && rig.localScale.y > rest.y * .21f; i++) yield return null;
        Require(rig.localScale.y < rest.y * .21f, "end while flat");
        arena.SetPaused(true);
        arena.EndRound();
        Require(rig.localScale == rest && rig.localPosition == restPos, "restore on end");
        Require(!Field<bool>("ballBonked"), "ball reset on end");
        Require(Pending == 0 && !GameObject.Find("Comment stars") && !Batch(1), "clear on end");
    }
}
