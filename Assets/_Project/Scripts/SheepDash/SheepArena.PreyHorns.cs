using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            public MeshRenderer Horns;
            public bool RoyalHorns;
            public float HornGrowth;
        }

        private Mesh hornMesh;
        private Mesh PreyHornMesh => hornMesh ? hornMesh : (hornMesh = BuildPreyHorns());
        private Material hornInk, royalHornInk;
        private static readonly Vector3 HornPivot = new Vector3(0, .343f, .105f);

        private void UpdatePreyHorns(Sheep sheep)
        {
            bool royal = sheep == king;
            float growth = sheep.NightWhite ? 0f : preyScaleWeight;
            if (sheep.HornGrowth == growth && sheep.RoyalHorns == royal) return;
            if (!sheep.Horns)
            {
                if (growth <= 0) return;
                if (!hornInk)
                {
                    hornInk = new Material(Resources.Load<Shader>("ToyDash/PreyHorns")) { enableInstancing = true };
                    royalHornInk = new Material(hornInk);
                    royalHornInk.SetColor("_Root", new Color(.53f,.19f,.035f));
                    royalHornInk.SetColor("_Body", new Color(1f,.74f,.16f));
                    royalHornInk.SetColor("_Tip", new Color(1f,1f,.76f));
                }
                var go = new GameObject("Prey horns", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(sheep.Visual, false);
                go.transform.localPosition = HornPivot;
                go.GetComponent<MeshFilter>().sharedMesh = PreyHornMesh;
                sheep.Horns = go.GetComponent<MeshRenderer>();
                sheep.Horns.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sheep.Horns.sharedMaterial = hornInk;
            }
            if (royal != sheep.RoyalHorns)
            {
                sheep.RoyalHorns = royal;
                sheep.Horns.name = royal ? "Ram crown" : "Prey horns";
                sheep.Horns.sharedMaterial = royal ? royalHornInk : hornInk;
            }
            sheep.HornGrowth = growth;
            sheep.Horns.enabled = growth > 0;
            sheep.Horns.transform.localScale = Vector3.one * growth;
        }

        // Control points in the sheep visual's local frame. The upper curl sweeps
        // back then forward, leaving a window of sky above the ears.
        private static Mesh BuildPreyHorns()
        {
            Vector3[] curl = {
                new(.084f,.352f,.114f), new(.142f,.493f,.056f), new(.245f,.576f,-.012f),
                new(.361f,.570f,-.041f), new(.426f,.478f,.006f), new(.408f,.394f,.089f),
                new(.334f,.371f,.148f), new(.278f,.415f,.201f), new(.293f,.477f,.237f)
            };
            Vector3[] hook = {
                new(.130f,.322f,.071f), new(.219f,.297f,.006f), new(.301f,.251f,-.005f),
                new(.342f,.186f,.043f), new(.326f,.124f,.145f), new(.269f,.105f,.214f),
                new(.224f,.149f,.246f)
            };
            const int sides = 8, steps = 3;
            int segments = 2 * (curl.Length + hook.Length - 2) * steps;
            var vertices = new Vector3[(segments + 4) * sides];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * sides * 6];
            int vertex = 0, index = 0;

            void Sweep(Vector3[] path, float radius, float sign)
            {
                int count = (path.Length - 1) * steps;
                for (int i = 0; i <= count; i++)
                {
                    int k = Mathf.Min(i / steps, path.Length - 2);
                    float u = i / (float)steps - k;
                    Vector3 a = path[Mathf.Max(0, k-1)], b = path[k], c = path[k+1], d = path[Mathf.Min(path.Length-1,k+2)];
                    Vector3 p = (c-a)*.5f, q = a-2.5f*b+2*c-.5f*d, r = .5f*(d-a)+1.5f*(b-c);
                    Vector3 center = b + u*(p + u*(q + u*r));
                    Vector3 tangent = (p + u*(2*q + 3*u*r)).normalized;
                    Vector3 x = Vector3.Cross(Vector3.forward,tangent).normalized;
                    Vector3 y = Vector3.Cross(tangent,x);
                    float t = i / (float)count;
                    float width = radius * Mathf.Pow(1-t,.65f) * (i % 3 == 0 ? .94f : 1f);
                    int row = vertex;
                    for (int j = 0; j < sides; j++)
                    {
                        float angle = sign * j * (2*Mathf.PI/sides);
                        Vector3 v = center + width * (x*Mathf.Cos(angle) + y*Mathf.Sin(angle));
                        v.x *= sign;
                        vertices[vertex] = v - HornPivot;
                        uv[vertex] = new Vector2(t, i/(float)steps);
                        int current = vertex++, next = row + (j+1)%sides;
                        if (i == count) continue;
                        triangles[index++] = current; triangles[index++] = next; triangles[index++] = current+sides;
                        triangles[index++] = next; triangles[index++] = next+sides; triangles[index++] = current+sides;
                    }
                }
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Sweep(curl,.092f,sign);
                Sweep(hook,.064f,sign);
            }
            var mesh = new Mesh { name="Four curled prey horns", vertices=vertices, uv=uv, triangles=triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
