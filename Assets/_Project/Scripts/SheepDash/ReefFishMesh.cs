using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    // Local +Z is the nose. UV.x selects the material region, UV.y is the species.
    internal static class ReefFishMesh
    {
        internal static Mesh Build(int species)
        {
            var vertices = new List<Vector3>();
            var regions = new List<Vector2>();
            var triangles = new List<int>();
            float height = species switch { 1 or 4 => .31f, 3 => .132f, _ => .205f };
            float width = species == 3 ? .105f : .142f;
            int Point(Vector3 p, int region)
            {
                vertices.Add(p);
                regions.Add(new Vector2(region, species));
                return vertices.Count - 1;
            }
            void Face(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            void Oval(Vector3 center, Vector3 size, int region, int rings, int sides)
            {
                int first = vertices.Count;
                for (int j = 0; j <= rings; j++)
                {
                    float a = Mathf.PI * j / rings;
                    float z = -Mathf.Cos(a);
                    float r = Mathf.Sin(a);
                    if (region == 0) r *= .93f + .28f * z;
                    for (int k = 0; k < sides; k++)
                    {
                        float angle = 2 * Mathf.PI * k / sides;
                        Point(center + Vector3.Scale(size, new Vector3(r * Mathf.Cos(angle),
                            r * Mathf.Sin(angle), z)), region);
                        if (j == 0) continue;
                        int i = first + j * sides + k;
                        int next = first + j * sides + (k + 1) % sides;
                        Face(i - sides, next - sides, i);
                        Face(next - sides, next, i);
                    }
                }
            }
            // A narrow ridge gives each fin two sloping faces even when seen head-on.
            void Fin(Vector3 a, Vector3 b, Vector3 tip, Vector3 ridge)
            {
                int x = Point(a, 1), y = Point(b, 1), z = Point(tip, 1);
                int p = Point((a + b + tip) / 3 + ridge, 1);
                int q = Point((a + b + tip) / 3 - ridge, 1);
                Face(x,y,p); Face(y,z,p); Face(z,x,p);
                Face(y,x,q); Face(z,y,q); Face(x,z,q);
            }
            Oval(new Vector3(0,0,.065f), new Vector3(width,height,.415f), 0, 12, 12);
            foreach (int side in new[] {-1, 1})
            {
                float h = side * height;
                float x = side * width;
                float tail = species == 3 ? .205f : .235f;
                Fin(new Vector3(0,side*.048f,-.26f), new Vector3(0,-side*.044f,-.41f),
                    new Vector3(0,side*tail,-.58f), Vector3.right*.024f);
                Fin(new Vector3(0,h*.52f,.21f), new Vector3(0,h*.55f,-.24f),
                    new Vector3(0,h*1.32f,-.17f), Vector3.right*.035f);
                Fin(new Vector3(x*.81f,.023f,.17f), new Vector3(x*.8f,-.074f,.12f),
                    new Vector3(x*1.91f,-.1f,-.08f), Vector3.up*.023f);
                var eye = new Vector3(x*.83f,height*.16f,.329f);
                Oval(eye, new Vector3(.028f,.047f,.047f), 2, 5, 8);
                Oval(eye + new Vector3(.021f*side,0,.006f), new Vector3(.017f,.034f,.034f), 3, 5, 8);
                Oval(eye + new Vector3(.036f*side,.012f,.016f), Vector3.one*.011f, 2, 4, 6);
            }
            var mesh = new Mesh { name = "Reef swimmer " + species };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, regions);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(.8f,1,1.3f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
