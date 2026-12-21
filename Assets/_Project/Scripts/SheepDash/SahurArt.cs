using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ToyDash
{
    // Original skin, authored poses and side swing vertex ranges from SourcePublish.
    internal sealed class SahurArt
    {
        internal const string Folder = "ToyDash/Sahur/";
        internal readonly Mesh Mesh;
        internal readonly Material Wood;
        internal Vector3 Tip { get; private set; }
        internal int TipIndex { get; private set; }
        private Mesh crownMesh;
        private readonly Material ink = new Material(Shader.Find("Sprites/Default"));
        private static BinaryReader Read(string key) =>
            new BinaryReader(new MemoryStream(Resources.Load<TextAsset>(Folder+key).bytes));

        internal SahurArt()
        {
            using var reader = Read("Sahur.mesh");
            int count = reader.ReadInt32();
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var indices = new int[count];
            for (int i=0; i<count; i++)
            {
                vertices[i] = new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                normals[i] = new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                uv[i] = new Vector2(reader.ReadSingle(),reader.ReadSingle());
                reader.ReadUInt32(); // All vertices in this mesh use white tint.
                indices[i] = i;
            }
            Mesh = new Mesh { name="Sahur", vertices=vertices, normals=normals, uv=uv, triangles=indices };
            PreparePoses(Mesh);
            AddSideSwings(Mesh,Tip);
            Wood = new Material(Resources.Load<Shader>(Folder+"Wood"))
                { mainTexture=Resources.Load<Texture2D>(Folder+"Sahur") };
        }

        internal void Dispose()
        {
            foreach (Object asset in new Object[] { Mesh, Wood, crownMesh, ink })
                if (asset)
                {
                    if (Application.isPlaying) Object.Destroy(asset);
                    else Object.DestroyImmediate(asset);
                }
        }

        static void AddSideSwings(Mesh mesh,Vector3 tip)
        {
            if (mesh.blendShapeCount != 2 || mesh.vertexCount != 18486) return;
            var rest = mesh.vertices;
            var aim = new Vector3[rest.Length];
            var strike = new Vector3[rest.Length];
            mesh.GetBlendShapeFrameVertices(0,0,aim,null,null);
            mesh.GetBlendShapeFrameVertices(1,0,strike,null,null);
            var shoulder = new Vector3(-.22f,1.25f,-.28f);
            Vector3 reach = tip-shoulder;
            var bounds = mesh.bounds;
            for (int side = -1; side <= 1; side += 2)
            {
                var turn = Quaternion.AngleAxis(73f*side,reach);
                var sideAim = new Vector3[rest.Length];
                var sideStrike = new Vector3[rest.Length];
                System.Array.Copy(aim,sideAim,aim.Length);
                System.Array.Copy(strike,sideStrike,strike.Length);
                for (int i = 5694; i < 8580; i++) RotatePart(i);
                for (int i = 17406; i < rest.Length; i++) RotatePart(i);
                mesh.AddBlendShapeFrame(side < 0 ? "Left windup" : "Right windup",100,sideAim,null,null);
                mesh.AddBlendShapeFrame(side < 0 ? "Left strike" : "Right strike",100,sideStrike,null,null);

                void RotatePart(int i)
                {
                    float blend = i >= 17406 ? 1f : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.28f,Vector3.Distance(rest[i],shoulder)));
                    var aimed = rest[i]+aim[i];
                    var swung = rest[i]+strike[i];
                    aimed = Vector3.Lerp(aimed,shoulder+turn*(aimed-shoulder),blend);
                    swung = Vector3.Lerp(swung,shoulder+turn*(swung-shoulder),blend);
                    sideAim[i] = aimed-rest[i];
                    sideStrike[i] = swung-rest[i];
                    bounds.Encapsulate(aimed);
                    bounds.Encapsulate(swung);
                }
            }
            mesh.bounds = bounds;
        }

        internal void AddCrown(Transform art)
        {
            if (!crownMesh)
            {
                const int segments = 24;
                var vertices = new Vector3[segments * 3];
                var colors = new Color[vertices.Length];
                var indices = new List<int>(segments * 24);
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * 2f * Mathf.PI / segments;
                    var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    bool point = i % 4 == 0;
                    int start = i * 3;
                    vertices[start] = radial * .195f;
                    vertices[start+1] = radial * .202f + Vector3.up * .062f;
                    vertices[start+2] = radial * (point ? .237f : .202f) + Vector3.up * (point ? .255f : .101f);
                    colors[start] = new Color(.58f,.23f,.025f);
                    colors[start+1] = new Color(1f,.66f,.075f);
                    colors[start+2] = point ? new Color(1f,.95f,.53f) : new Color(.91f,.42f,.042f);
                    for (int row = 0; row < 2; row++)
                    {
                        int a = start + row, b = (start + 3 + row) % vertices.Length;
                        indices.AddRange(new[] {a,b,b+1,a,b+1,a+1,b+1,b,a,a+1,b+1,a});
                    }
                }
                crownMesh = new Mesh {name="Sahur king crown",vertices=vertices,colors=colors,triangles=indices.ToArray()};
                crownMesh.RecalculateBounds();
            }
            var crown = new GameObject("Golden crown");
            crown.layer = art.gameObject.layer;
            crown.transform.SetParent(art,false);
            crown.transform.localPosition = new Vector3(.0125f,1.78f,-.24f);
            crown.transform.localRotation = Quaternion.Euler(0,16f,-8f);
            crown.transform.localScale = new Vector3(1.10f,1.30f,1.10f);
            crown.AddComponent<MeshFilter>().sharedMesh = crownMesh;
            crown.AddComponent<MeshRenderer>().sharedMaterial = ink;
        }
        void PreparePoses(Mesh mesh)
        {
            if (mesh.blendShapeCount>=2) return;
            var rest=mesh.vertices;
            var aim=Pose("Sahur-aim",rest.Length);
            var strike=Pose("Sahur-strike",rest.Length);
            var bounds=mesh.bounds;
            int tip=0;
            float maxTravel=-1;
            for(int i=0;i<rest.Length;i++){
                float travel=(strike[i]-aim[i]).sqrMagnitude;
                if(travel>maxTravel){tip=i;maxTravel=travel;}
                bounds.Encapsulate(aim[i]);
                bounds.Encapsulate(strike[i]);
                aim[i]-=rest[i];
                strike[i]-=rest[i];
            }
            mesh.AddBlendShapeFrame("Aim",100,aim,null,null);
            mesh.AddBlendShapeFrame("Strike",100,strike,null,null);
            mesh.bounds=bounds;
            Tip = rest[tip]+strike[tip];
            TipIndex = tip;
        }
        static Vector3[] Pose(string key,int count){
            using var input=Read(key+".pose");
            var result=new Vector3[count];for(int i=0;i<count;i++)result[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            return result;
        }
    }
}
