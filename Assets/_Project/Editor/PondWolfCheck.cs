using Adventure.Player;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

[InitializeOnLoad]
public static class PondWolfCheck
{
    const string Key = "PondWolfCheck.Active";
    static float start = -1;
    static int before;
    static double deadline;
    static int dawnFrame;
    static NavMeshAgent returning;

    static PondWolfCheck()
    {
        if (SessionState.GetBool(Key, false)) EditorApplication.update += Step;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.Exception("Batch only");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.update -= Step;
        EditorApplication.update += Step;
        EditorApplication.EnterPlaymode();
    }

    static void Step()
    {
        if (!EditorApplication.isPlaying) return;
        if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 90;
        if (EditorApplication.timeSinceStartup > deadline) { Finish(false); return; }
        var arena = Object.FindFirstObjectByType<SheepArena>();
        if (!arena || Time.frameCount < 5) return;
        if (arena.Round.Status == RoundStatus.Setup)
        {
            Object.FindFirstObjectByType<SheepHud>().StartRound();
            return;
        }
        if (arena.Round.Status != RoundStatus.Playing) return;
        var motor = Object.FindFirstObjectByType<ThirdPersonMotor>();
        var pond = GameObject.Find("Pond edge").GetComponent<CapsuleCollider>().bounds;
        var top = pond.center + Vector3.up * pond.extents.y;
        if (dawnFrame != 0)
        {
            if (Time.frameCount <= dawnFrame + 2) return;
            bool clear = returning && returning.isOnNavMesh && returning.agentTypeID != SheepArena.IslandWolfType &&
                Vector3.ProjectOnPlane(returning.nextPosition - pond.center, Vector3.up).magnitude >= pond.extents.x;
            Debug.Log($"Dawn returned to sheep mesh outside pond: {clear}");
            Finish(clear);
            return;
        }
        if (start < 0)
        {
            if (!CheckRoutes(arena, pond.center)) { Finish(false); return; }
            arena.Round.LabSetSheep(500);
            arena.Round.Force(Polarity.Chase);
            motor.TeleportAndReset(top + motor.transform.position - motor.FootPosition, Quaternion.identity);
            start = Time.time;
            before = arena.Round.SheepCount;
            Debug.Log($"Pond top {top}, feet {motor.FootPosition}");
        }
        if (arena.Round.SheepCount < before || Time.time - start > 15)
        {
            Debug.Log($"Pond result {arena.Round.Side} feet {motor.FootPosition} sheep {arena.Round.SheepCount} attackers {arena.LabAttackers} elapsed {Time.time-start}");
            if (arena.Round.Side != Polarity.Chase || arena.Round.SheepCount >= before ||
                (motor.FootPosition-top).magnitude >= 1) { Finish(false); return; }
            foreach (var agent in arena.GetComponentsInChildren<NavMeshAgent>())
                if (agent.agentTypeID == SheepArena.IslandWolfType && agent.isOnNavMesh && agent.updatePosition)
                {
                    returning = agent;
                    break;
                }
            if (!returning || !returning.Warp(pond.center)) { Finish(false); return; }
            dawnFrame = Time.frameCount;
            arena.Round.Force(Polarity.Catch);
        }
    }

    static bool CheckRoutes(SheepArena arena, Vector3 center)
    {
        var settings = new SerializedObject(arena);
        var prefab = (NavMeshAgent)settings.FindProperty("sheepPrefab").objectReferenceValue;
        var grove = (Transform)settings.FindProperty("forestGrove").objectReferenceValue;
        var shore = (Transform)settings.FindProperty("islandShore").objectReferenceValue;
        var wolf = new NavMeshQueryFilter { agentTypeID = SheepArena.IslandWolfType, areaMask = NavMesh.AllAreas };
        var sheep = new NavMeshQueryFilter { agentTypeID = prefab.agentTypeID, areaMask = prefab.areaMask };
        bool Traversable(Vector3 p, float width)
        {
            p.y = center.y;
            bool onWolf = NavMesh.SamplePosition(p, out var ground, .2f, wolf);
            bool onSheep = NavMesh.SamplePosition(p, out var day, .2f, sheep);
            var a = ground.position - Vector3.right * width;
            var b = ground.position + Vector3.right * width;
            bool blocked = NavMesh.Raycast(a, b, out _, wolf);
            bool dayBlocked = NavMesh.Raycast(a, b, out _, sheep);
            if (width > 1) Debug.Log($"Pond nav {p} wolf={onWolf} {ground.position} blocked={blocked}, sheep={onSheep} {day.position} blocked={dayBlocked}");
            return onWolf && !blocked && (!onSheep || dayBlocked);
        }
        bool pond = Traversable(center, 2f);
        int trees = 0, walls = 0;
        var trunks = grove.GetComponentsInChildren<CapsuleCollider>();
        foreach (var trunk in trunks)
            if (Traversable(trunk.bounds.center, .8f)) trees++;
        var edges = shore.GetComponentsInChildren<BoxCollider>();
        foreach (var edge in edges)
        {
            Vector3 point = edge.bounds.center;
            point.y = center.y;
            Vector3 direction = (point - center).normalized;
            if (NavMesh.Raycast(center, point + direction * 2, out var hit, wolf) &&
                Vector3.Distance(point, hit.position) < 2) walls++;
        }
        Debug.Log($"Wolf routes pond={pond}, tree crossings={trees}, shore stops={walls}/{edges.Length}");
        return pond && trees == trunks.Length && trees > 0 && walls == edges.Length && walls > 0;
    }

    static void Finish(bool ok)
    {
        SessionState.EraseBool(Key);
        EditorApplication.update -= Step;
        Debug.Log("Pond wolf check " + (ok ? "PASS" : "FAIL"));
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
