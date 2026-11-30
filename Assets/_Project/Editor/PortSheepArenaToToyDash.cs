using System.Collections.Generic;
using System.IO;
using System.Linq;
using Adventure.Player;
using ToyDash;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Replaces the bedroom race map in ToyDash_Playtest with the SheepArena level, keeps the Toy Dash
// gameplay (SheepArena + HUD + player), hooks up the animated ToyDashSheep models and rebakes navigation.
public static class PortSheepArenaToToyDash
{
    const string PlaytestPath = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
    const string ArenaPath = "Assets/_Project/Scenes/SheepArena.unity";
    const string SheepDir = "Assets/ToyDashSheep";
    const string ControllerPath = SheepDir + "/Sheep.controller";
    const string NavDir = "Assets/_Project/Scenes/ToyDash_Playtest";

    static readonly HashSet<string> KeepPlaytestRoots = new() { "Toy Dash Playtest", "Toy Dash Event System", "Level Background Music" };
    static readonly HashSet<string> SkipArenaRoots = new() { "Level Background Music", "Camera" };

    [MenuItem("Tools/Toy Dash/Port SheepArena Map Into Playtest")]
    public static void Run()
    {
        var controller = BuildController();

        Scene playtest = EditorSceneManager.OpenScene(PlaytestPath, OpenSceneMode.Single);
        var arena = Object.FindFirstObjectByType<SheepArena>();
        var motor = Object.FindFirstObjectByType<ThirdPersonMotor>(FindObjectsInactive.Include);
        if (arena == null || motor == null)
            throw new System.InvalidOperationException("ToyDash_Playtest is missing SheepArena or the player.");
        if (GameObject.Find("SheepArena_Layout") != null)
            throw new System.InvalidOperationException("The SheepArena map is already ported into ToyDash_Playtest.");

        // Keep the player rig at the scene root, drop the old bedroom race map.
        GameObject rigRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(motor.gameObject);
        Transform playerRoot = rigRoot != null ? rigRoot.transform : motor.transform.root;
        playerRoot.SetParent(null, true);
        foreach (GameObject root in playtest.GetRootGameObjects())
            if (root.transform != playerRoot && !KeepPlaytestRoots.Contains(root.name))
                Object.DestroyImmediate(root);

        // Bring in the SheepArena level.
        Scene source = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
        Vector3 playerPos = playerRoot.position; Quaternion playerRot = playerRoot.rotation;
        NavMeshSurface surface = null;
        foreach (GameObject root in source.GetRootGameObjects())
        {
            if (SkipArenaRoots.Contains(root.name)) continue;
            if (root.name == "Gameplay")
            {
                var arenaPlayer = root.GetComponentInChildren<ThirdPersonMotor>(true);
                if (arenaPlayer != null)
                {
                    var arenaPlayerRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(arenaPlayer.gameObject).transform;
                    playerPos = arenaPlayerRoot.position; playerRot = arenaPlayerRoot.rotation;
                    Object.DestroyImmediate(arenaPlayerRoot.gameObject);
                }
                foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                    if (child.name.StartsWith("Sheep_Template_REF")) Object.DestroyImmediate(child.gameObject);
                surface = root.GetComponentInChildren<NavMeshSurface>(true);
            }
            SceneManager.MoveGameObjectToScene(root, playtest);
        }
        EditorSceneManager.CloseScene(source, true); // never saves SheepArena.unity

        playerRoot.SetPositionAndRotation(playerPos, playerRot);
        var spawn = arena.transform.Find("Sheep Spawn");
        if (spawn != null) spawn.position = playerPos;

        // Wire the arena to the new map and the animated sheep.
        var floor = playtest.GetRootGameObjects().Select(r => r.transform.Find("Floor_Bedroom_Grp")).FirstOrDefault(t => t != null);
        var so = new SerializedObject(arena);
        so.FindProperty("arenaFloor").objectReferenceValue = floor;
        so.FindProperty("player").objectReferenceValue = motor;
        so.FindProperty("animatedSheepModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(SheepDir + "/kindSheep.fbx");
        so.FindProperty("sheepAnimator").objectReferenceValue = controller;
        so.FindProperty("normalSheepMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SheepDir + "/Sheep_Normal.mat");
        so.FindProperty("evilSheepMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SheepDir + "/Sheep_Evil.mat");
        so.ApplyModifiedPropertiesWithoutUndo();

        // Rebake navigation for the new layout.
        if (surface == null) throw new System.InvalidOperationException("SheepArena has no NavMeshSurface.");
        var sheepPrefab = new SerializedObject(arena).FindProperty("sheepPrefab").objectReferenceValue as NavMeshAgent;
        Debug.Log($"[Port] surface agentType={surface.agentTypeID} sheep agentType={(sheepPrefab ? sheepPrefab.agentTypeID : -1)} floor={(floor ? floor.name : "null")}");
        surface.BuildNavMesh();
        Directory.CreateDirectory(NavDir);
        string navPath = NavDir + "/NavMesh-SheepArena.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);
        var surfaceSo = new SerializedObject(surface);
        surfaceSo.FindProperty("m_NavMeshData").objectReferenceValue = AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath);
        surfaceSo.ApplyModifiedPropertiesWithoutUndo();
        var tri = NavMesh.CalculateTriangulation();
        Debug.Log($"[Port] navmesh verts={tri.vertices.Length} tris={tri.indices.Length / 3}");

        EditorSceneManager.MarkSceneDirty(playtest);
        EditorSceneManager.SaveScene(playtest);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Port] done. player at {playerPos}");
        RenderPreviews();
    }

    static AnimatorController BuildController()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(SheepDir + "/kindSheep.fbx").OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        foreach (string name in new[] { "Walk", "Run", "Shake" })
        {
            var state = sm.AddState(name);
            state.motion = clips[name];
            if (name == "Walk") sm.defaultState = state;
        }
        AssetDatabase.SaveAssets();
        return controller;
    }

    // Writes PNG previews (map overview + sheep model from the front/side) next to the log for review.
    static void RenderPreviews()
    {
        string outDir = System.Environment.GetEnvironmentVariable("PORT_PREVIEW_DIR");
        if (string.IsNullOrEmpty(outDir)) return;
        Directory.CreateDirectory(outDir);
        var camGo = new GameObject("PreviewCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 55;
        Shot(cam, new Vector3(-2, 30, -30), new Vector3(-2, 0, 2), Path.Combine(outDir, "map_overview.png"));
        Shot(cam, new Vector3(-24, 14, 20), new Vector3(0, 0, 0), Path.Combine(outDir, "map_corner.png"));

        var sheep = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SheepDir + "/kindSheep.fbx"));
        sheep.transform.position = new Vector3(0, 200, 0);
        var evil = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SheepDir + "/evilSheep.fbx"));
        evil.transform.position = new Vector3(3, 200, 0);
        cam.fieldOfView = 30;
        Shot(cam, new Vector3(1.5f, 200.5f, 9), new Vector3(1.5f, 200, 0), Path.Combine(outDir, "sheep_from_+z.png"));
        Shot(cam, new Vector3(10, 200.5f, 0), new Vector3(1.5f, 200, 0), Path.Combine(outDir, "sheep_from_+x.png"));
        Object.DestroyImmediate(sheep); Object.DestroyImmediate(evil); Object.DestroyImmediate(camGo);
    }

    static void Shot(Camera cam, Vector3 pos, Vector3 look, string file)
    {
        cam.transform.position = pos; cam.transform.LookAt(look);
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
    }
}
