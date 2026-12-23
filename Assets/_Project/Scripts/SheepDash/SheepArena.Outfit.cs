using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        const float FollowerScale = .70f;
        const float WildRadius = .39f;
        Mesh followerMesh, mintHalo;
        Vector3 bonnetTopInBody;
        Material followerFabric, haloMaterial;

        private sealed partial class Sheep
        {
            public Mesh Undressed;
            public Transform Halo;
            public Transform ChristmasRoot;
            public MeshRenderer ChristmasWear;
            public bool Dressed;
        }

        void LoadFollowerOutfit()
        {
            followerMesh = Resources.Load<Mesh>("ToyDash/FollowerBonnet");
            followerFabric = Resources.Load<Material>("ToyDash/FollowerPrint");
            if (!followerMesh || !followerFabric)
            {
                Debug.LogError("Missing follower resources. Run Tools/Toy Dash/Bake follower outfit.");
                return;
            }
            // FollowerBake uses Z up and binds the bonnet crown to bone 0 (body/root).
            Vector3 crown = Vector3.negativeInfinity;
            foreach (Vector3 vertex in followerMesh.vertices)
                if (vertex.z > crown.z) crown = vertex;
            bonnetTopInBody = followerMesh.bindposes[0].MultiplyPoint3x4(crown);
            haloMaterial = new Material(Shader.Find("Sprites/Default")) { enableInstancing = true };
            // Soft rim on a single horizontal strip, shared by all followers.
            const int n = 40;
            var vertices = new Vector3[n * 4];
            var colors = new Color[n * 4];
            var triangles = new int[n * 18];
            float[] radii = { .246f, .273f, .285f, .314f };
            for (int i = 0; i < n; ++i)
            {
                float a = i * Mathf.PI * 2 / n;
                for (int j = 0; j < 4; ++j)
                {
                    int p = i * 4 + j;
                    vertices[p] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radii[j];
                    colors[p] = j == 0 || j == 3 ? new Color(0,1,.7f,0) : new Color(.48f,1,.85f,.94f);
                    if (j == 3) continue;
                    int q = (p + 4) % vertices.Length, t = i * 18 + j * 6;
                    triangles[t] = p; triangles[t+1] = q; triangles[t+2] = p+1;
                    triangles[t+3] = q; triangles[t+4] = q+1; triangles[t+5] = p+1;
                }
            }
            mintHalo = new Mesh { name = "Follower mint halo", vertices = vertices, colors = colors, triangles = triangles };
        }

        void SetFollowerOutfit(Sheep s, bool on)
        {
            // A clone carries a separate model until it hands the sheep back.
            if (on && !s.Visual.gameObject.activeSelf) on = false;
            if (on == s.Dressed || !mintHalo || !(s.Model is SkinnedMeshRenderer skin)) return;
            if (!s.Halo)
            {
                s.Undressed = skin.sharedMesh;
                var halo = new GameObject("Follower halo", typeof(MeshFilter), typeof(MeshRenderer));
                s.Halo = halo.transform;
                s.Halo.SetParent(s.Agent.transform, false);
                s.Halo.localPosition = Vector3.up * .023f;
                halo.GetComponent<MeshFilter>().sharedMesh = mintHalo;
                var renderer = halo.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = haloMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            s.Dressed = on;
            s.Agent.radius = WildRadius * (on ? FollowerScale : 1f);
            skin.sharedMesh = on ? followerMesh : s.Undressed;
            var wool = ViewerAppearance(s, on ? teamModelMaterial :
                Round.Side == Polarity.Chase ? chaseModelMaterial : wildModelMaterial);
            skin.sharedMaterials = on ? new[] { wool, followerFabric } : new[] { wool };
            s.Halo.gameObject.SetActive(on);
            s.Halo.localScale = Vector3.one * s.VisualSize;
        }

        // The grove and lambs are seasonal. Only Noelle gets the ball ribbon.
        Mesh[] christmasLambs;
        Mesh christmasRibbon, christmasSpruce, christmasSpruceFar;
        Material christmasFabric, christmasRibbonFabric;
        MeshRenderer ribbonRenderer;
        int nextChristmasLamb;
        const int ChristmasLambLimit = 100;
        readonly Vector3[] christmasSites = new Vector3[ChristmasLambLimit];
        bool showChristmasRibbon;
        const float ChristmasTreeFraction = .30f;

        // Tools/BakeChristmas.py exports only the ornaments, in local game units.
        static Mesh ReadOrnament(BinaryReader reader, string name)
        {
            int count = reader.ReadInt32();
            var triangles = new int[reader.ReadInt32()];
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var colors = new Color32[count];
            Vector3 Vector() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++)
            {
                points[i] = Vector();
                normals[i] = Vector();
            }
            for (int i = 0; i < count; i++)
                colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();
            var mesh = new Mesh { name = name, vertices = points, normals = normals, colors32 = colors, triangles = triangles };
            mesh.UploadMeshData(true);
            return mesh;
        }

        MeshRenderer AttachOrnament(Transform parent, Mesh mesh, Material material)
        {
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.layer = parent.gameObject.layer;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        void LoadChristmas()
        {
            showChristmasRibbon = HunterOrPrey.HunterSettings.SelectedOutfit == HunterOrPrey.HunterSettings.ChristmasOutfit;
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("ToyDash/Christmas").bytes));
            christmasLambs = new[] { ReadOrnament(reader,"Santa"), ReadOrnament(reader,"Rudolph"), ReadOrnament(reader,"Elf") };
            christmasRibbon = ReadOrnament(reader, "Flock ribbon");
            christmasSpruce = ReadOrnament(reader, "North Star");
            christmasSpruceFar = ReadOrnament(reader, "North Star distant");
            christmasFabric = new Material(Resources.Load<Shader>("ToyDash/ChristmasFabric")) { enableInstancing = true };
            if (showChristmasRibbon) christmasRibbonFabric = new Material(christmasFabric);
            if (!forestGrove) return;

            var trees = Array.FindAll(forestGrove.GetComponentsInChildren<LODGroup>(),
                group => IsForestSpruce(group.name));
            int count = Mathf.RoundToInt(trees.Length * ChristmasTreeFraction);
            // Space the decorated trees across the grove without consuming gameplay RNG.
            // The same scene hierarchy always starts with the same tree.
            var nearest = new float[trees.Length];
            Array.Fill(nearest, float.PositiveInfinity);
            int next = 0;
            for (int i = 0; i < count; i++)
            {
                var tree = trees[next];
                DecorateSpruce(tree);
                nearest[next] = -1;
                var origin = tree.transform.position;
                for (int j = 0; j < trees.Length; j++)
                {
                    if (nearest[j] < 0) continue;
                    var delta = trees[j].transform.position - origin;
                    nearest[j] = Mathf.Min(nearest[j], delta.x*delta.x + delta.z*delta.z);
                    if (nearest[j] > nearest[next]) next = j;
                }
            }
        }

        void DecorateSpruce(LODGroup group)
        {
            // Keep the original branch cutouts, colliders, camera cutaways and tree movement.
            var levels = group.GetLODs();
            for (int i = 0; i < Mathf.Min(2, levels.Length); i++)
            {
                var decor = AttachOrnament(group.transform, i == 0 ? christmasSpruce : christmasSpruceFar, christmasFabric);
                decor.transform.localScale = Vector3.one * (group.size / 5.56586f);
                var renderers = levels[i].renderers;
                Array.Resize(ref renderers, renderers.Length+1);
                renderers[^1] = decor;
                levels[i].renderers = renderers;
            }
            group.SetLODs(levels);
        }

        void SyncChristmasLambs()
        {
            if (christmasLambs == null) return;
            bool hunting = Round.Side == Polarity.Chase;
            bool Eligible(Sheep s) => !s.Follows && !s.Dressed && (!hunting || s.NightWhite)
                && s.ChristmasRoot;

            int wild = 0, wearing = 0;
            foreach (var s in flock)
            {
                if (!Eligible(s)) continue;
                wild++;
                if (s.ChristmasWear) wearing++;
            }
            int target = Math.Min(ChristmasLambLimit, wild / 5);
            // Preserve existing outfits as the herd moves. Only fill vacant slots.
            int used = 0;
            foreach (var s in flock)
            {
                if (!s.ChristmasWear) continue;
                if (!Eligible(s) || used >= target)
                {
                    s.ChristmasWear.enabled = false;
                    Destroy(s.ChristmasWear.gameObject);
                    s.ChristmasWear = null;
                    continue;
                }
                if (wearing < target) christmasSites[used] = s.Visual.position;
                used++;
            }
            while (used < target)
            {
                Sheep best = null;
                float farthest = -1f;
                foreach (var s in flock)
                {
                    if (s.ChristmasWear || !Eligible(s)) continue;
                    var point = s.Visual.position;
                    float nearest = float.PositiveInfinity;
                    for (int i = 0; i < used && nearest > farthest; i++)
                        nearest = Mathf.Min(nearest, DistanceOnGround(point, christmasSites[i]));
                    if (nearest <= farthest) continue;
                    farthest = nearest;
                    best = s;
                }
                if (best == null) break;
                var root = best.ChristmasRoot;
                best.ChristmasWear = AttachOrnament(root, christmasLambs[nextChristmasLamb], christmasFabric);
                nextChristmasLamb = (nextChristmasLamb + 1) % christmasLambs.Length;
                christmasSites[used++] = best.Visual.position;
            }
        }

        void SyncChristmasRibbon()
        {
            if (!showChristmasRibbon || !christmasRibbon || !ball || !ball.gameObject.activeSelf) return;
            if (!ribbonRenderer) ribbonRenderer = AttachOrnament(ball, christmasRibbon, christmasRibbonFabric);
            ribbonRenderer.enabled = displaced == 0 && Round.FlockCount > 1;
            ribbonRenderer.transform.localScale = Vector3.one * (radius / .407f);
            if (shellMaterial) christmasRibbonFabric.SetVector(ShepherdProperty, shellMaterial.GetVector(ShepherdProperty));
        }

        void ReleaseChristmas()
        {
            if (christmasLambs == null) return;
            foreach (var mesh in christmasLambs) Destroy(mesh);
            Destroy(christmasRibbon);
            Destroy(christmasSpruce);
            Destroy(christmasSpruceFar);
            Destroy(christmasFabric);
            Destroy(christmasRibbonFabric);
        }
    }
}
