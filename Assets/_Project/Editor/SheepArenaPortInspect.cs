using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Temporary: dumps scene/model structure for the SheepArena map swap. Safe to delete.
public static class SheepArenaPortInspect
{
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (string path in new[] { "Assets/_Project/Scenes/SheepArena.unity", "Assets/_Project/Scenes/ToyDash_Playtest.unity" })
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            sb.AppendLine("=== " + path);
            foreach (GameObject root in scene.GetRootGameObjects())
                Dump(root.transform, 0, path.Contains("SheepArena") ? 2 : 1, sb);
        }
        foreach (string fbx in new[] { "Assets/ToyDashSheep/kindSheep.fbx", "Assets/ToyDashSheep/evilSheep.fbx" })
        {
            sb.AppendLine("=== " + fbx);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var inst = Object.Instantiate(go);
            Dump(inst.transform, 0, 6, sb);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
                sb.AppendLine($"  renderer {r.name} {r.GetType().Name} bounds c={r.bounds.center} s={r.bounds.size} mats={string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null"))}");
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>())
                sb.AppendLine($"  clip {c.name} len={c.length} loop={c.isLooping}");
            Object.DestroyImmediate(inst);
        }
        System.IO.File.WriteAllText(System.Environment.GetEnvironmentVariable("SHEEP_DUMP") ?? "sheep_dump.txt", sb.ToString());
    }

    static void Dump(Transform t, int depth, int max, StringBuilder sb)
    {
        var comps = t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name);
        string prefab = PrefabUtility.IsPartOfPrefabInstance(t.gameObject) && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)
            ? " <prefab " + AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)) + ">" : "";
        sb.AppendLine($"{new string(' ', depth * 2)}{t.name} pos={t.position} rot={t.eulerAngles} scale={t.lossyScale} active={t.gameObject.activeSelf} [{string.Join(",", comps)}] ({t.childCount} ch){prefab}");
        if (depth < max)
            foreach (Transform c in t) Dump(c, depth + 1, max, sb);
    }
}
