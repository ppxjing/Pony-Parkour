using System;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using ToyDash;

public static class NightWolfPreview
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Batch only");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var host = new GameObject();
        host.SetActive(false);
        var arena = host.AddComponent<SheepArena>();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var type = typeof(SheepArena);
        type.GetMethod("LoadWolf", flags).Invoke(arena, null);
        var mesh = (Mesh)type.GetField("wolfMesh", flags).GetValue(arena);
        var mat = (Material)type.GetField("wolfMaterial", flags).GetValue(arena);
        var camera = new GameObject().AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = .37f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(46,38,76,255);
        camera.transform.position = new Vector3(0,.84f,2);
        camera.transform.LookAt(Vector3.up*.21f);
        camera.targetTexture = new RenderTexture(1440,480,24);
        var animate = type.GetMethod("AnimateWolf",flags);
        var sheep = type.GetNestedType("Sheep", BindingFlags.NonPublic);
        var actors = new object[4];
        var renderers = new MeshRenderer[4];
        for (int i=0;i<actors.Length;i++)
        {
            actors[i] = Activator.CreateInstance(sheep,true);
            sheep.GetField("WolfClip").SetValue(actors[i], new[]{0,3,3,2}[i]);
            sheep.GetField("WolfBlend").SetValue(actors[i],1f);
            var go = new GameObject("Pose",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.rotation = Quaternion.Euler(0,i==0?24:67,0);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderers[i] = go.GetComponent<MeshRenderer>();
            renderers[i].sharedMaterial = mat;
        }
        camera.orthographicSize = .48f;
        var frame = new Texture2D(1440,480,TextureFormat.RGB24,false);
        var props = new MaterialPropertyBlock();
        for (int step=0;step<40;step++)
        {
            for (int i=0;i<actors.Length;i++)
            {
                bool air = i==2 && step>=8 && step<24;
                float height = air ? .13f*Mathf.Sin(Mathf.PI*(step-8)/16) : 0;
                renderers[i].transform.position = new Vector3(1.08f-.72f*i,height,0);
                float speed = i==1 || (i==2 && step<30) ? 2.6f : 0;
                var pose = (Vector4)animate.Invoke(arena,new object[]{actors[i],speed,air,1/24f});
                props.SetVector("_WolfPose", pose);
                renderers[i].SetPropertyBlock(props);
            }
            camera.Render();
            RenderTexture.active = camera.targetTexture;
            frame.ReadPixels(new Rect(0,0,1440,480),0,0);
            frame.Apply();
            System.IO.File.WriteAllBytes($"Logs/Wolf{step:00}.png",frame.EncodeToPNG());
        }
        System.IO.File.Copy("Logs/Wolf15.png","Logs/WolfPoses.png",true);
        if (UnityEditor.ShaderUtil.ShaderHasError(mat.shader)) throw new Exception("Wolf shader failed");
    }
}
