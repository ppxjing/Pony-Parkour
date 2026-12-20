using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class SyncIslandPillowsOnce
{
    const string Path = "Assets/_Project/Scenes/ToyDash_Playtest.unity";
    const string Log = "Logs/IslandPillowsSync.txt";
    static SyncIslandPillowsOnce()
    {
        EditorApplication.delayCall += Check;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.delayCall += Check;
        };
    }

    static void Check()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != Path || !scene.isLoaded || EditorApplication.isCompiling) return;
        File.AppendAllText(Log, $"{System.DateTime.Now} play={Application.isPlaying} dirty={scene.isDirty}\n");
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (!t || !t.name.StartsWith("Pillow_0") || !t.parent) continue;
            File.AppendAllText(Log, $"{t.parent.name}/{t.name} {t.position} active={t.gameObject.activeInHierarchy}\n");
            if (t.parent.name != "Islands" || !t.name.StartsWith("Pillow_01")) continue;
            var p = t.localPosition;
            if (p.x < 0 || p.x > 3.3f || p.z < 20.9f || p.z > 23.6f) continue;
            if (Application.isPlaying) t.gameObject.SetActive(false);
            else if (!scene.isDirty && SceneManager.sceneCount == 1 && !File.ReadAllText(Path).Contains("value: Pillow_01 (4)"))
            {
                EditorSceneManager.OpenScene(Path);
                EditorApplication.delayCall += Check;
                return;
            }
            else Undo.DestroyObjectImmediate(t.gameObject);
        }
        int remaining = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.parent && t.parent.name == "Islands" && t.name.StartsWith("Pillow_01")) remaining++;
        File.AppendAllText(Log, $"Active island pillows remaining={remaining}\n");
    }
}
