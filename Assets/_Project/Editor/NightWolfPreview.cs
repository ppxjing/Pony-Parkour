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
        var poses = new [] { Vector4.zero, new Vector4(1,0,0,0), new Vector4(0,1,-1,0), new Vector4(0,0,0,1) };
        for (int i=0;i<poses.Length;i++)
        {
            var go = new GameObject("Pose",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.position = new Vector3(.81f-.54f*i,i==2?.13f:0,0);
            go.transform.rotation = Quaternion.Euler(0,i==0?24:67,0);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            var props = new MaterialPropertyBlock();
            props.SetVector("_WolfPose",poses[i]);
            r.SetPropertyBlock(props);
        }
        camera.Render();
        RenderTexture.active = camera.targetTexture;
        var frame = new Texture2D(1440,480,TextureFormat.RGB24,false);
        frame.ReadPixels(new Rect(0,0,1440,480),0,0);
        frame.Apply();
        System.IO.File.WriteAllBytes("Logs/WolfPoses.png",frame.EncodeToPNG());
        if (UnityEditor.ShaderUtil.ShaderHasError(mat.shader)) throw new Exception("Wolf shader failed");
    }
}
