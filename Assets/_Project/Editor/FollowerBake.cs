using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Run Design/Follower/export.py with Blender first. Only baked resources ship.
internal static class FollowerBake
{
    const string Dest = "Assets/_Project/Resources/ToyDash/";
    [MenuItem("Tools/Toy Dash/Bake follower outfit")]
    public static void Run()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ToyDashSheep/Sheep_Fixed.prefab")
            .GetComponentInChildren<SkinnedMeshRenderer>();
        var bones = string.Join(",",System.Array.ConvertAll(source.bones, b=>b.name));
        if (bones!="body,Front_R,Back_R,Back_L,Front_L") throw new InvalidDataException(bones);
        using var r = new BinaryReader(File.OpenRead("Design/Follower/Bonnet.bin"));
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color32>();
        var uv = new List<Vector2>();
        var weights = new List<BoneWeight>();
        var triangles = new int[2][];
        Vector3 V() => new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        if (r.ReadInt32()!=3) throw new InvalidDataException("Re-export Bonnet.blend first.");
        // The game prefab repairs holes and inverted faces in kindSheep.fbx.
        // Preserve those triangles, UV seams, normals and skinning exactly.
        var original=source.sharedMesh;
        original.GetVertices(vertices);
        original.GetNormals(normals);
        original.GetUVs(0,uv);
        weights.AddRange(original.boneWeights);
        triangles[0]=original.triangles;
        if (vertices.Count==0 || vertices.Count!=weights.Count) throw new InvalidDataException("Missing sheep skin");
        for(int i=0;i<vertices.Count;i++)
        {
            vertices[i]=FitWool(vertices[i]);
            colors.Add(Color.white);
        }
        {
            int start=vertices.Count, count=r.ReadInt32(), indices=r.ReadInt32();
            for (int i=0;i<count;i++)
            {
                vertices.Add(V());
                normals.Add(V());
                uv.Add(new Vector2(r.ReadSingle(),r.ReadSingle()));
                var c = new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                colors.Add(PlayerSettings.colorSpace==ColorSpace.Gamma ? c.gamma : c);
                weights.Add(new BoneWeight { boneIndex0=r.ReadInt32(), weight0=1 });
            }
            triangles[1]=new int[indices];
            for (int i=0;i<indices;i++) triangles[1][i]=start+r.ReadInt32();
        }
        const string path = Dest+"FollowerBonnet.asset";
        // Rebuild the vertex streams in place. CopySerialized can retain stale vertex
        // buffers when the newly exported mesh has a different vertex count.
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) mesh = new Mesh { name="FollowerBonnet" };
        else mesh.Clear(false);
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,uv);
        mesh.SetColors(colors);
        mesh.bindposes=source.sharedMesh.bindposes;
        mesh.boneWeights=weights.ToArray();
        mesh.subMeshCount=2;
        for(int i=0;i<2;i++) mesh.SetTriangles(triangles[i],i);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        var fabric = new Material(Shader.Find("ToyDash/FollowerFabric")) {
            name="FollowerPrint",mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ToyDashShepherd/ShepherdTexture.png")
        };
        if(!fabric.mainTexture || !fabric.shader.isSupported) throw new InvalidDataException("Missing fabric");
        if (!AssetDatabase.Contains(mesh)) AssetDatabase.CreateAsset(mesh,path);
        else EditorUtility.SetDirty(mesh);
        Save(fabric, "FollowerPrint.mat");
        AssetDatabase.SaveAssets();
        if (mesh.vertexCount != vertices.Count || mesh.triangles.Length != triangles[0].Length + triangles[1].Length)
            throw new InvalidDataException("Follower vertex or index count mismatch");
        Debug.Log($"FOLLOWER BAKED {vertices.Count} vertices, {mesh.bounds}");
    }

    // Match the wool compression in Design/Follower/bonnet.py (Z up, centimetre mesh).
    static Vector3 FitWool(Vector3 p)
    {
        p*=100;
        if (p.z<=-.15f || p.y>=0)
        {
            float w=Mathf.Clamp01(Mathf.Min((p.z+.866f)/.13f,(.18f-p.z)/.19f,(p.y+.37f)/.21f));
            p.x*=1-.215f*w;
            p.y-=.18f*w*(p.y-.28f);
        }
        float hat=Mathf.Clamp01((p.z-.32f)/.28f);
        p.x*=1-.105f*hat;
        p.z-=(.16f-.025f*Mathf.Max(0,-p.y))*hat;
        p.y-=(.115f+.19f*Mathf.Clamp01((p.y+.05f)/.25f))*hat*(p.y+.18f);
        return p*.01f;
    }

    static void Save(Object asset,string name)
    {
        var existing=AssetDatabase.LoadAssetAtPath<Object>(Dest+name);
        if(existing) EditorUtility.CopySerialized(asset,existing);
        else AssetDatabase.CreateAsset(asset,Dest+name);
    }
}
