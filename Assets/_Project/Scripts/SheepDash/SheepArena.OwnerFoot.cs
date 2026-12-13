using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Mesh sneakerMesh;

        private Transform CreateSneaker(Transform parent)
        {
            if (!sneakerMesh)
            {
                shoeLeather = GiftPaint(new Color(.045f, .27f, .87f));
                shoeWhite = GiftPaint(new Color(.97f, .98f, 1f));
                waveBlue = new Material(lightImpact) { color = new Color(.18f, .79f, 1f) };
                sneakerMesh = MakeSneakerMesh();
            }
            var shoe = new GameObject("Owner 67 Sneaker").transform;
            shoe.SetParent(parent, false);
            shoe.gameObject.AddComponent<MeshFilter>().sharedMesh = sneakerMesh;
            shoe.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                new[] { shoeLeather, shoeWhite, giftInk, giftGold };
            return shoe;
        }

        // All shoes share one mesh. Each horizontal section describes height, width radius,
        // rear and front edges. Rounded rectangles keep the sides flat for the stitched digits.
        private static Mesh MakeSneakerMesh(bool spring = false)
        {
            const int blue = 0, white = 1, navy = 2, gold = 3;
            const int sides = 40;
            var vertices = new List<Vector3>();
            var faces = new List<int>[] { new(), new(), new(), new() };
            void Join(int material, int first, int count)
            {
                var triangles = faces[material];
                for (int i = 0; i < count; i++)
                {
                    int a = first + i, b = first + (i + 1) % count;
                    triangles.Add(a); triangles.Add(a + count); triangles.Add(b);
                    triangles.Add(b); triangles.Add(a + count); triangles.Add(b + count);
                }
            }
            void Section(int material, float exponent, params (float y, float radius, float back, float front)[] rings)
            {
                float Rounded(float value) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), exponent);
                for (int row = 0; row < rings.Length; row++)
                {
                    var ring = rings[row];
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = i * 2f * Mathf.PI / sides;
                        float z = Mathf.Lerp(ring.back, ring.front, .5f + .5f * Rounded(Mathf.Sin(angle)));
                        vertices.Add(new Vector3(ring.radius * Rounded(Mathf.Cos(angle)), ring.y, z));
                    }
                    if (row > 0) Join(material, vertices.Count - 2 * sides, sides);
                }
            }
            void Cord(int material, Vector3 from, Vector3 to, float radius)
            {
                var orientation = Quaternion.FromToRotation(Vector3.up, (to - from).normalized);
                const int steps = 10;
                for (int end = 0; end < 2; end++)
                for (int i = 0; i < steps; i++)
                {
                    float angle = i * 2f * Mathf.PI / steps;
                    Vector3 normal = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    vertices.Add((end == 0 ? from : to) + orientation * normal * radius);
                }
                Join(material, vertices.Count - steps * 2, steps);
            }

            Section(navy, .62f, (0,0,0,0), (.01f,.82f,-1.51f,1.52f), (.09f,.92f,-1.59f,1.61f), (.17f,.92f,-1.59f,1.61f));
            Section(white, .62f, (.13f,.915f,-1.58f,1.6f), (.17f,.95f,-1.62f,1.64f),
                (.36f,.95f,-1.62f,1.64f), (.42f,.92f,-1.59f,1.61f), (.43f,.82f,-1.52f,1.54f));
            Section(blue, .55f, (.41f,.88f,-1.55f,1.57f), (.56f,.9f,-1.56f,1.56f),
                (.76f,.89f,-1.54f,1.49f), (.85f,.88f,-1.53f,1.32f), (.94f,.87f,-1.52f,.81f),
                (1.18f,.83f,-1.48f,.47f), (1.43f,.76f,-1.43f,.25f), (1.5f,.69f,-1.38f,.16f), (1.5f,0,-.7f,-.7f));
            Section(white, .75f, (.52f,.85f,.49f,1.59f), (.71f,.84f,.48f,1.56f),
                (.85f,.76f,.44f,1.42f), (.93f,.58f,.42f,1.16f), (.96f,0,.74f,.74f));
            Section(navy, .7f, (1.36f,.77f,-1.46f,.21f), (1.47f,.79f,-1.45f,.2f), (1.55f,.69f,-1.4f,.15f), (1.55f,.55f,-1.3f,.05f));
            if (!spring)
            {
                Section(white, 1, (1.45f,.6f,-1.31f,-.02f), (1.94f,.63f,-1.32f,0), (2.34f,.69f,-1.37f,.05f),
                    (2.46f,.69f,-1.37f,.05f), (2.5f,.59f,-1.27f,-.05f));
                foreach (float y in new[] { 2.03f, 2.23f })
                    Section(blue, 1, (y,.699f,-1.39f,.07f), (y+.095f,.699f,-1.39f,.07f));
                Section(blue, 1, (2.41f,.62f,-1.3f,-.02f), (4.4f,.76f,-1.41f,.08f), (18,.84f,-1.5f,.18f));
            }

            for (int i = 0; i < 4; i++)
            {
                float y = 1.48f - .135f * i, z = .24f + .17f * i;
                Cord(white, new Vector3(-.54f,y,z), new Vector3(.54f,y-.07f,z+.08f), .061f);
                Cord(white, new Vector3(.54f,y,z), new Vector3(-.54f,y-.07f,z+.08f), .061f);
                foreach (int sign in new[] { -1, 1 })
                    Cord(gold, new Vector3(sign*.53f,y,z-.05f), new Vector3(sign*.53f,y,z+.055f), .085f);
            }
            foreach (int sign in new[] { -1, 1 })
            {
                if (spring)
                {
                    for (int point = 0; point < 5; point++)
                    {
                        Vector3 StarPoint(int index)
                        {
                            float angle = index * Mathf.PI * .8f;
                            return new Vector3(sign * .9f, .88f + .32f * Mathf.Cos(angle), -.65f + .32f * Mathf.Sin(angle));
                        }
                        Cord(white, StarPoint(point), StarPoint(point + 1), .047f);
                    }
                    continue;
                }
                void Stitch(params (float z, float y)[] points)
                {
                    Vector3 Side((float z, float y) p) => new Vector3(sign * (.905f - .095f * (p.y - .6f)),
                        p.y, -.52f + sign * p.z + .14f * (p.y - .6f));
                    for (int i = 1; i < points.Length; i++)
                    {
                        Vector3 a = Side(points[i-1]), b = Side(points[i]);
                        Vector3 overlap = (b-a).normalized * .028f;
                        Cord(white, a-overlap, b+overlap, .055f);
                    }
                }
                Stitch((-.1f,1.21f),(-.39f,1.21f),(-.49f,1.1f),(-.49f,.71f),(-.41f,.63f),
                    (-.16f,.63f),(-.08f,.71f),(-.08f,.9f),(-.49f,.9f));
                Stitch((.07f,1.11f),(.07f,1.21f),(.48f,1.21f),(.21f,.63f));
            }
            var mesh = new Mesh { name = spring ? "Star sneaker" : "67 varsity high top" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Transform BuildStompWave(Transform parent, Material outer = null, Material inner = null)
        {
            var wave = new GameObject("Stomp wave").transform;
            wave.SetParent(parent, false);
            wave.localScale = Vector3.zero;
            for (int layer = 0; layer < 2; layer++)
            {
                var ring = new GameObject("Pressure ring").AddComponent<LineRenderer>();
                ring.transform.SetParent(wave, false);
                ring.useWorldSpace = false;
                ring.loop = true;
                ring.sharedMaterial = layer == 0 ? outer ?? waveBlue : inner ?? shoeWhite;
                ring.positionCount = 72;
                for (int i = 0; i < ring.positionCount; i++)
                {
                    float angle = i * 2f * Mathf.PI / ring.positionCount;
                    float radius = 1f - layer * .08f + .035f * Mathf.Sin(9 * angle);
                    ring.SetPosition(i, new Vector3(Mathf.Cos(angle)*radius, .1f + .06f * Mathf.Sin(7*angle), Mathf.Sin(angle)*radius));
                }
            }
            for (int i = 0; i < 12; i++)
            {
                var spark = Mark(wave, PrimitiveType.Cube, Vector3.zero, new Vector3(.075f,.38f,.075f), giftGold);
                Mark(spark, PrimitiveType.Cube, Vector3.zero, new Vector3(4f,.2f,1), giftGold);
            }
            for (int i = 0; i < 6; i++)
                Mark(wave, PrimitiveType.Cube, Vector3.zero, Vector3.one * .23f,
                    i % 3 == 0 ? giftPink : i % 3 == 1 ? trainBlue : giftGold);
            for (int i = 0; i < 22; i++)
                Mark(wave, PrimitiveType.Sphere, Vector3.zero, Vector3.one, inner ?? shoeWhite);
            return wave;
        }

        private static void AnimateStomp(GiftEffect gift, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / .55f);
            AnimateImpactWave(gift.Actors[2], t, 1.18f);
            float squash = t > 0 ? .1f * Mathf.Max(0, 1 - t * 4) : 0;
            gift.Actors[1].localScale = new Vector3(FootHalfWidth / .95f * (1 + squash),
                1.18f * (1 - squash), FootHalfLength / 1.6f * (1 + squash));
        }

        private static void AnimateImpactWave(Transform wave, float t, float scale)
        {
            wave.gameObject.SetActive(t > 0 && t < 1);
            if (t <= 0 || t >= 1) return;
            float radius = 1.5f + 3.3f * (1 - (1-t)*(1-t));
            wave.localScale = Vector3.one * scale;
            for (int i = 0; i < 2; i++)
            {
                var ring = wave.GetChild(i);
                ring.localScale = new Vector3(radius, 1f, radius);
                ring.GetComponent<LineRenderer>().widthMultiplier = (i == 0 ? .18f : .09f) * (1-t);
            }
            float arc = 4 * t * (1-t);
            for (int i = 2; i < wave.childCount; i++)
            {
                var bit = wave.GetChild(i);
                float angle = i * 2.4f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                if (i >= 20)
                {
                    float size = (.29f + .09f * (i%4)) * (1-t);
                    bit.localPosition = direction * (1.32f + t * (1.6f + .28f * (i%3))) + Vector3.up * (.08f + arc * .22f);
                    bit.localScale = new Vector3(size * 1.4f, size, size);
                    continue;
                }
                float height = .85f + .39f * (i%5);
                bit.localPosition = direction * (1.35f + t * (3f + i%3)) + Vector3.up * (.1f + height * arc);
                bit.localRotation = Quaternion.Euler(i >= 14 ? t*360 : 0, -108f, angle*57f + t*220);
                bit.localScale = (i >= 14 ? Vector3.one * .29f : new Vector3(.075f,.38f,.075f)) * Mathf.Clamp01((1-t)*4);
            }
        }

        private void StompBurst(Vector3 origin)
        {
            foreach (var sheep in flock)
            {
                Vector3 delta = sheep.Agent.transform.position - origin;
                if (Mathf.Abs(delta.y) > 1.2f || delta.sqrMagnitude > 16f) continue;
                LaunchTrainSheep(sheep, Vector3.ProjectOnPlane(delta, Vector3.up).normalized);
            }
        }
    }
}
