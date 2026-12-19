using UnityEditor;
using UnityEngine;
using System.Linq;
using System.IO;

// Run in an isolated Unity project with Low Poly Wolf .fbx copied to Assets/Wolf.fbx.
// Copy Logs/NightWolf.bytes into Resources/ToyDash alongside NightWolfFur.png.
public static class BakeWolf
{
    public static void Run()
    {
        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Wolf.fbx"));
        var renderer = go.GetComponentInChildren<SkinnedMeshRenderer>();
        renderer.quality = SkinQuality.Bone4;
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Wolf.fbx").OfType<AnimationClip>().ToArray();
        var mesh = new Mesh();
        var source = renderer.sharedMesh;
        int width = source.vertexCount;
        var frames = new System.Collections.Generic.List<Color>();
        using var writer = new BinaryWriter(File.Create("Logs/NightWolf.bytes"));
        writer.Write(width);
        writer.Write(source.triangles.Length);
        foreach (var uv in source.uv) { writer.Write(uv.x); writer.Write(uv.y); }
        foreach (int index in source.triangles) writer.Write((ushort)index);
        foreach (var name in new[]{"idle","idle2","sniffing","running","falling"})
        {
            var clip = clips.Single(c => !c.name.StartsWith("__") && c.name.EndsWith("|"+name));
            int count = Mathf.Max(1, Mathf.RoundToInt(clip.length * (name=="running" ? 24 : 12)));
            writer.Write(count);
            writer.Write(clip.length);
            for (int i=0; i<=count; i++)
            {
                clip.SampleAnimation(go, clip.length * (i%count) / count);
                renderer.BakeMesh(mesh);
                foreach (var v in mesh.vertices)
                    frames.Add(new Color(v.x, v.z + (name=="falling" ? .23f : .055f), .06f-v.y, 1)*.36f);
                foreach (var n in mesh.normals)
                    frames.Add(new Color(n.x,n.z,-n.y,0));
            }
        }
        var texture = new Texture2D(width, frames.Count/width, TextureFormat.RGBAHalf, false, true);
        texture.SetPixels(frames.ToArray());
        texture.Apply();
        writer.Write(texture.GetRawTextureData());
    }
}

