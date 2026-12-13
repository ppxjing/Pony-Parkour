using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Mesh rocketArmor;
        private Material[] rocketPaint;

        // Local units are shepherd heights. The shoulder is at z = 0.
        private const float RocketTip = 1.92f;
        private sealed class ArmorMesh
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<int>[] faces = { new(), new(), new(), new(), new() };
            internal const int Black = 0, Plate = 1, Edge = 2, Amber = 3, Heat = 4;

            private void Quad(int paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                faces[paint].AddRange(new[] { i, i+1, i+2, i, i+2, i+3 });
            }

            // Revolve a stepped profile, including the recessed inner lip.
            internal void Shell(int paint, float z, float radius, float end, float outer)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 a = Quaternion.AngleAxis(45*i - 22.5f, Vector3.forward) * Vector3.right;
                    Vector3 b = Quaternion.AngleAxis(45*i + 22.5f, Vector3.forward) * Vector3.right;
                    Quad(paint, a*radius + Vector3.forward*z, b*radius + Vector3.forward*z,
                        b*outer + Vector3.forward*end, a*outer + Vector3.forward*end);
                }
            }

            internal void Collar(float z, float length, float radius, int paint)
            {
                Shell(Edge, z, radius-.025f, z+.018f, radius);
                Shell(paint, z+.018f, radius, z+length-.018f, radius);
                Shell(Edge, z+length-.018f, radius, z+length, radius-.025f);
            }

            // Extrude a convex side silhouette on both flanks. Coordinates are (z, y).
            internal void Panel(int paint, float inset, float depth, params Vector2[] points)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 At(int index, float x)
                    {
                        var p = points[side > 0 ? points.Length-1-index : index];
                        return new Vector3(side*x, p.y, p.x);
                    }
                    for (int i = 0; i < points.Length; i++)
                    {
                        int j = (i+1) % points.Length;
                        Quad(paint, At(i,inset), At(j,inset), At(j,depth), At(i,depth));
                    }
                    for (int i = 1; i < points.Length-1; i++)
                    {
                        Quad(paint, At(0,depth), At(i,depth), At(i+1,depth), At(0,depth));
                        Quad(paint, At(0,inset), At(i+1,inset), At(i,inset), At(0,inset));
                    }
                }
            }

            internal Mesh Build()
            {
                var mesh = new Mesh { name = "Ram • layered armor" };
                mesh.SetVertices(vertices);
                mesh.subMeshCount = faces.Length;
                for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            internal void RamBadge()
            {
                // A bright ram mask inside the rear ring, facing the gameplay camera.
                const float z = -.925f;
                Quad(Edge,new(-.056f,.032f,z),new(.056f,.032f,z),new(.022f,-.078f,z),new(-.022f,-.078f,z));
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? -1 : 1;
                    Vector3 Horn(float angle, float radius) =>
                        new(x*(.064f + radius*Mathf.Cos(angle)),.03f + radius*Mathf.Sin(angle),z);
                    for (int j = 0; j < 9; j++)
                    {
                        float a = Mathf.PI - j*.52f;
                        float b = a-.52f;
                        if (x < 0) (a,b) = (b,a);
                        Quad(Amber,Horn(a,.051f),Horn(b,.051f),Horn(b,.024f),Horn(a,.024f));
                    }
                }
            }
        }

        private void CreateRocketArmor()
        {
            if (rocketArmor) return;
            rocketPaint = new[] {
                GiftPaint(new Color(.055f,.052f,.075f)), GiftPaint(new Color(.18f,.19f,.24f)),
                GiftPaint(new Color(.43f,.44f,.49f)), GiftPaint(new Color(1f,.55f,.035f)),
                GiftPaint(new Color(1f,.22f,.015f))
            };
            rocketPaint[ArmorMesh.Heat].SetColor("_EmissionColor", new Color(3.8f,.38f,.015f));
            rocketPaint[ArmorMesh.Amber].SetColor("_EmissionColor", new Color(.72f,.29f,.01f));
            var m = new ArmorMesh();
            m.RamBadge();
            m.Shell(ArmorMesh.Black,-.91f,0,-.91f,.245f);
            m.Shell(ArmorMesh.Heat,-.92f,.12f,-.92f,.17f);
            m.Shell(ArmorMesh.Black,-.91f,.25f,1.45f,.28f);
            m.Collar(-.91f,.14f,.29f,ArmorMesh.Plate);
            m.Shell(ArmorMesh.Heat,-.77f,.272f,-.5f,.272f);
            m.Collar(-.69f,.115f,.306f,ArmorMesh.Black);
            m.Collar(-.5f,.17f,.318f,ArmorMesh.Plate);
            m.Collar(-.33f,.72f,.29f,ArmorMesh.Plate);
            m.Collar(.39f,.1f,.302f,ArmorMesh.Black);
            m.Collar(.49f,.82f,.29f,ArmorMesh.Plate);
            m.Collar(1.31f,.13f,.32f,ArmorMesh.Black);
            m.Shell(ArmorMesh.Plate,1.44f,.316f,1.62f,.42f);
            m.Collar(1.62f,.30f,.444f,ArmorMesh.Plate);
            m.Shell(ArmorMesh.Edge,RocketTip,.419f,RocketTip,.345f);
            m.Shell(ArmorMesh.Heat,RocketTip+.002f,.386f,RocketTip+.002f,.355f);
            m.Shell(ArmorMesh.Black,RocketTip,.345f,1.84f,.338f);
            m.Shell(ArmorMesh.Heat,1.84f,.338f,1.84f,.265f);
            m.Shell(ArmorMesh.Black,1.84f,.265f,1.46f,.20f);
            m.Shell(ArmorMesh.Heat,1.46f,.20f,1.46f,0);
            m.Panel(ArmorMesh.Plate,.06f,.14f,new(-.6f,.46f),new(-.33f,.235f),new(.29f,.235f),new(.08f,.38f));
            m.Panel(ArmorMesh.Edge,.14f,.145f,new(-.6f,.46f),new(.08f,.35f),new(.08f,.38f));
            m.Panel(ArmorMesh.Black,.24f,.293f,new(-.29f,-.13f),new(1.22f,-.13f),new(1.32f,.105f),new(-.18f,.105f));
            m.Panel(ArmorMesh.Plate,.24f,.31f,new(1.12f,.09f),new(1.55f,.09f),new(1.73f,.31f),new(1.4f,.31f));
            for (int i = 0; i < 3; i++)
            {
                float z = -.22f + i*.14f;
                m.Panel(ArmorMesh.Heat,.293f,.301f,new(z,-.072f),new(z+.07f,-.072f),new(z+.16f,.065f),new(z+.09f,.065f));
                z = 1.19f + i*.11f;
                m.Panel(ArmorMesh.Amber,.31f,.316f,new(z,.115f),new(z+.061f,.115f),new(z+.19f,.284f),new(z+.129f,.284f));
            }
            m.Panel(ArmorMesh.Black,.015f,.065f,new(.02f,-.46f),new(.14f,-.46f),new(.24f,-.21f),new(.06f,-.21f));
            rocketArmor = m.Build();
        }

        private Transform AssembleRocket(GiftEffect gift)
        {
            CreateRocketArmor();
            var body = new GameObject("Ram Armor", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            body.SetParent(gift.Root,false);
            body.GetComponent<MeshFilter>().sharedMesh = rocketArmor;
            body.GetComponent<MeshRenderer>().sharedMaterials = rocketPaint;
            Mark(body, PrimitiveType.Cube, new Vector3(-.155f,-.305f,.29f),
                new Vector3(.35f,.086f,.095f),rocketPaint[ArmorMesh.Black]);
            gift.Charges = new Renderer[6];
            for (int i = 0; i < 6; i++)
            {
                var lamp = Mark(body, PrimitiveType.Cube, new Vector3(0,0,.55f+i*.105f),
                    new Vector3(.61f,.128f,.068f), rocketPaint[ArmorMesh.Amber]);
                gift.Charges[i] = lamp.GetComponent<Renderer>();
            }
            gift.Fins = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var fin = Mark(body, PrimitiveType.Cube, Vector3.zero, new Vector3(.078f,.105f,.65f),rocketPaint[ArmorMesh.Plate]);
                Mark(fin, PrimitiveType.Cube, Vector3.up*.5f,new Vector3(.6f,.14f,.84f),rocketPaint[ArmorMesh.Heat]);
                gift.Fins[i] = fin;
            }
            gift.Flash = new GameObject("Amber pulse").AddComponent<Light>();
            gift.Flash.transform.SetParent(gift.Root,false);
            gift.Flash.color = new Color(1,.35f,.06f);
            gift.Flash.range = 4;
            gift.Flash.intensity = 0;
            return body;
        }
    }
}
