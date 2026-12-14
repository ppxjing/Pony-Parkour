using System.Linq;
using Adventure.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Builds the playable shepherdess: "Shepherd" by Arsart (https://sketchfab.com/arsart), CC BY 4.0.
// Output: Resources/PlayerCharacterPrefabs/shepherd.prefab, loaded by SelectedPlayerCharacter.
public static class BuildShepherdCharacter
{
    const string Dir = "Assets/ToyDashShepherd";
    const string Fbx = Dir + "/Shepherd.fbx";
    const string ControllerPath = Dir + "/Shepherd.controller";
    const string PrefabPath = "Assets/_Project/Resources/PlayerCharacterPrefabs/shepherd.prefab";

    [MenuItem("Tools/Toy Dash/Build Shepherd Character")]
    public static GameObject Run()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);

        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        void Add(string state, string clip, bool isDefault = false)
        {
            var s = sm.AddState(state);
            s.motion = clips[clip];
            if (isDefault) sm.defaultState = s;
        }
        Add("Idle", "Idle", true);
        Add("Walk", "Walk");
        Add("Run", "Running");
        Add("TurnLeft", "TurnLeft");
        Add("TurnRight", "TurnRight");
        foreach (var clip in new[] { "Call", "PointLoop", "PointSend", "PointComplete" }) Add(clip, clip);
        // No jump clip in the source model: hold the running pose, slowed, while airborne.
        var jump = sm.AddState("Jump");
        jump.motion = clips["Running"];
        jump.speed = .25f;

        Material eye = FaceMaterial("ShepherdEye");
        Material mouth = FaceMaterial("ShepherdMouth");

        var root = new GameObject("shepherd");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // the FBX faces -Z
        var animator = model.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var body = model.GetComponentInChildren<SkinnedMeshRenderer>();
        var mats = body.sharedMaterials;
        if (mats.Length >= 5) { mats[2] = mouth; mats[3] = eye; mats[4] = eye; }
        body.sharedMaterials = mats;
        body.updateWhenOffscreen = true;

        root.AddComponent<ShepherdAnimator>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[BuildShepherdCharacter] built " + PrefabPath);
        return prefab;
    }

    static Material FaceMaterial(string name)
    {
        string texPath = Dir + "/" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
        if (!importer.alphaIsTransparency || importer.filterMode != FilterMode.Point)
        {
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point; // tiny pixel-art face textures
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        string matPath = Dir + "/Materials/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        // Cutout so the transparent part of the eye/mouth quads disappears.
        mat.SetFloat("_Mode", 1f);
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        mat.SetInt("_ZWrite", 1);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        mat.SetFloat("_Cutoff", .5f);
        mat.SetFloat("_Glossiness", .1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
