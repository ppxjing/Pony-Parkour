using System.Linq;
using UnityEditor;
using UnityEngine;

// The ToyDashSheep FBX meshes come in inside-out (winding and normals point inward, from a mirrored
// C4D export), so Unity's back-face culling shows the inside of the sheep. This builds a corrected
// copy of the skinned mesh and a prefab that uses it; the original FBX files stay untouched.
public static class FixToyDashSheepMesh
{
    const string SourceFbx = "Assets/ToyDashSheep/kindSheep.fbx";
    const string MeshPath = "Assets/ToyDashSheep/Sheep_FixedMesh.asset";
    const string PrefabPath = "Assets/ToyDashSheep/Sheep_Fixed.prefab";

    [MenuItem("Tools/Toy Dash/Build Fixed Sheep Prefab")]
    public static GameObject Run()
    {
        Mesh source = AssetDatabase.LoadAllAssetsAtPath(SourceFbx).OfType<Mesh>().First();
        Mesh fixedMesh = Object.Instantiate(source);
        fixedMesh.name = "Sheep_FixedMesh";
        for (int s = 0; s < fixedMesh.subMeshCount; s++)
        {
            int[] tris = fixedMesh.GetTriangles(s);
            for (int i = 0; i < tris.Length; i += 3)
                (tris[i], tris[i + 1]) = (tris[i + 1], tris[i]);
            fixedMesh.SetTriangles(tris, s);
        }
        fixedMesh.normals = fixedMesh.normals.Select(n => -n).ToArray();
        fixedMesh.RecalculateTangents();
        fixedMesh.RecalculateBounds();

        AssetDatabase.DeleteAsset(MeshPath);
        AssetDatabase.CreateAsset(fixedMesh, MeshPath);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbx));
        instance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh = fixedMesh;
        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        instance.name = "Sheep_Fixed";
        var animator = instance.GetComponent<Animator>();
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(SourceFbx).OfType<Avatar>().FirstOrDefault();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/ToyDashSheep/Sheep.controller");
        animator.applyRootMotion = false;
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        Object.DestroyImmediate(instance);
        AssetDatabase.SaveAssets();
        Debug.Log("[FixToyDashSheepMesh] built " + PrefabPath);
        return prefab;
    }
}
