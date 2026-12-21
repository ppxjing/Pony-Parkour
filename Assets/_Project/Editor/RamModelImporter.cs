using UnityEditor;
using UnityEngine;

// The player build strips vertex attributes unused by the imported renderer.
// RamGold reads both the FBX palette (RGB) and the surface type (alpha).
sealed class RamModelImporter : AssetPostprocessor
{
    const string Root = "Assets/_Project/Resources/";

    void OnPostprocessModel(GameObject model)
    {
        if (assetPath != Root + "Regent.fbx" && assetPath != Root + "RegentPlinth.fbx")
            return;

        const string path = Root + "RamMonumentGold.mat";
        context.DependsOnSourceAsset(path);
        var gold = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!gold)
        {
            context.LogImportError("Missing ram monument material at " + path);
            return;
        }
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            renderer.sharedMaterial = gold;
    }
}
