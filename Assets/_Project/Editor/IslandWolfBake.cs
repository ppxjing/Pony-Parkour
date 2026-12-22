using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class IslandWolfBake
{
    // Rebuild when the island floor or shoreline changes. Leave the sheep surface intact.
    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.Exception("Batch only");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        var arena = new SerializedObject(Object.FindFirstObjectByType<ToyDash.SheepArena>());
        var floor = (Transform)arena.FindProperty("arenaFloor").objectReferenceValue;
        var shore = (Transform)arena.FindProperty("islandShore").objectReferenceValue;
        var sources = new List<NavMeshBuildSource>();
        var marks = new List<NavMeshBuildMarkup>();
        NavMeshBuilder.CollectSources(floor, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, marks, sources);
        var walls = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(shore, ~0, NavMeshCollectGeometry.PhysicsColliders, 1, marks, walls);
        if (sources.Count != 1 || walls.Count == 0) throw new System.Exception("Invalid island geometry");
        sources.AddRange(walls);
        var bounds = floor.GetComponent<MeshCollider>().bounds;
        bounds.Expand(6);
        var settings = NavMesh.GetSettingsByID(ToyDash.SheepArena.IslandWolfType);
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        if (!data) throw new System.Exception("Wolf bake failed");
        const string path = "Assets/_Project/Resources/IslandWolfNavigation.asset";
        var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
        if (existing) EditorUtility.CopySerialized(data, existing);
        else AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();
        Debug.Log($"Wolf navigation baked with {walls.Count} shore walls, bounds {bounds}");
    }
}
