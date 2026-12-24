using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ToyDash;

public static class CrownDieBaker
{
    const string Folder = "Assets/_Project/Resources/ToyDash/GiftDice/";
    [MenuItem("Tools/Toy Dash/Bake crown dice")]
    public static void Bake()
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var layers = new List<Vector2>();
        var triangles = new List<int>();
        for (int face=0; face<12; face++)
        {
            var basis = CrownDie.Faces[face];
            int value = CrownDie.Values[face];
            Vector2 Corner(int i)
            {
                float a = i * Mathf.PI * .4f;
                return new Vector2(Mathf.Sin(a),Mathf.Cos(a))*.607062f;
            }
            void Vertex(Vector2 xy,float depth,int layer)
            {
                triangles.Add(vertices.Count);
                vertices.Add(basis*new Vector3(xy.x,xy.y,-(.7946545f+depth)));
                uv.Add(xy);
                layers.Add(new Vector2(value,layer));
            }
            // Cross section of the rolled gold edge, recessed enamel, pinstripe and face.
            var profile = new (float radius,float depth,int layer)[] {
                (.9723146f,-.022f,1),(.956f,-.006f,1),(.94f,.003f,1),(.91f,.005f,1),
                (.884f,.002f,1),(.86f,-.009f,2),(.84f,-.01f,0),(.788f,-.006f,0),
                (.775f,-.003f,1),(.758f,-.003f,1),(.745f,-.006f,0),(.68f,0,0)
            };
            for(int k=0;k<5;k++)
            {
                var a=Corner(k);
                var b=Corner(k+1);
                for(int r=1;r<profile.Length;r++)
                {
                    var outer=profile[r-1];
                    var inner=profile[r];
                    int layer=outer.layer;
                    Vertex(a*outer.radius,outer.depth,layer);
                    Vertex(b*outer.radius,outer.depth,layer);
                    Vertex(a*inner.radius,inner.depth,layer);
                    Vertex(b*outer.radius,outer.depth,layer);
                    Vertex(b*inner.radius,inner.depth,layer);
                    Vertex(a*inner.radius,inner.depth,layer);
                }
                Vertex(a*.68f,0,0); Vertex(b*.68f,0,0); Vertex(Vector2.zero,0,0);
                // Five faceted jewel settings inset at the points of each pentagon.
                var center=a*.627f;
                var across=new Vector2(a.y,-a.x);
                var points=new[]{a*.095f,across*.067f,-a*.095f,-across*.067f};
                for(int j=0;j<4;j++)
                {
                    var u=points[j]; var v=points[(j+1)%4];
                    Vertex(center+u,.001f,1); Vertex(center+v,.001f,1); Vertex(center,.046f,1);
                    Vertex(center+u*.64f,.019f,3); Vertex(center+v*.64f,.019f,3); Vertex(center,.052f,3);
                }
            }
        }
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"CrownBody.asset");
        if(!mesh) { mesh=new Mesh(); AssetDatabase.CreateAsset(mesh,Folder+"CrownBody.asset"); }
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0);
        mesh.SetUVs(0,uv); mesh.SetUVs(1,layers); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var shader=Resources.Load<Shader>("ToyDash/GiftDice/CrownD12");
        if(!shader || ShaderUtil.ShaderHasError(shader)) throw new System.Exception("Crown D12 shader");
        foreach(var name in new[]{"IvoryD12","ObsidianD12"})
        {
            string path=Folder+name;
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!mat) { mat=new Material(shader); AssetDatabase.CreateAsset(mat,path+".mat"); }
            mat.mainTexture=Resources.Load<Texture2D>("ToyDash/SlotMachine/JackpotType");
            mat.SetFloat("_Dark",name=="IvoryD12"?0:1);
            EditorUtility.SetDirty(mat);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            PrefabUtility.SaveAsPrefabAsset(go,path+".prefab");
            Object.DestroyImmediate(go);
        }
        AssetDatabase.SaveAssets();
    }
}


