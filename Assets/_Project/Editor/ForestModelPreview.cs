using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using System.IO;

public static class ForestModelPreview
{
    // Render the actual outfits once. No second camera or animator runs in the live menu.
    public static void Run()
    {
        if(!Application.isBatchMode) return;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.46f,.49f,.53f);
        var sun=new GameObject("Sun").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.Euler(32,-32,0);
        sun.intensity=.81f;
        var cam=new GameObject("Preview").AddComponent<Camera>();
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=Color.clear;
        cam.orthographic=true;
        var rt=new RenderTexture(512,512,24,RenderTextureFormat.ARGB32){antiAliasing=4};
        cam.targetTexture=rt;
        var pixels=new Texture2D(512,512,TextureFormat.RGBA32,false);
        void Render(string path,Bounds box)
        {
            cam.orthographicSize=Mathf.Max(box.extents.y,box.extents.x)*1.08f;
            cam.transform.position=box.center-Vector3.forward*(box.size.z+10);
            cam.Render();
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,512,512),0,0);
            pixels.Apply();
            RenderTexture.active=null;
            File.WriteAllBytes(path,pixels.EncodeToPNG());
        }
        var model=Object.Instantiate(Resources.Load<GameObject>("PlayerCharacterPrefabs/shepherd"));
        model.transform.rotation=Quaternion.Euler(0,157,0);
        var animator=model.GetComponentInChildren<Animator>();
        animator.Rebind();
        animator.Update(0);
        var body=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var mesh=new Mesh();
        body.BakeMesh(mesh);
        var box=new Bounds(body.transform.TransformPoint(mesh.vertices[0]),Vector3.zero);
        foreach(var point in mesh.vertices) box.Encapsulate(body.transform.TransformPoint(point));
        var slots=body.sharedMaterials;
        slots[1]=new Material(slots[1]);
        body.sharedMaterials=slots;
        for(int i=0;i<3;i++)
        {
            slots[1].color=HunterOrPrey.HunterStartPageController.DressTint(i);
            Render("Assets/_Project/Resources/ForestOutfit"+i+".png",box);
        }
        Object.DestroyImmediate(model);
        Object.DestroyImmediate(mesh);
        Object.DestroyImmediate(slots[1]);
        var stone=new GameObject("Stone");
        var type=typeof(ToyDash.SheepArena).Assembly.GetType("ToyDash.RamMonument");
        var ram=stone.AddComponent(type);
        type.GetMethod("Build",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(ram,null);
        stone.transform.rotation=Quaternion.Euler(0,17,0);
        Render("Logs/ForestRam.png",new Bounds(Vector3.up*6,new Vector3(11,12,10)));
        cam.targetTexture=null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(pixels);
        AssetDatabase.Refresh();
    }
}
