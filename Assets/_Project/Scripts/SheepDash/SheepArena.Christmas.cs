using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Snapshot the outfit once. Earning Noelle during settlement should not
        // change the active round or leave a mixed flock in the victory shot.
        Mesh[] christmasLambs;
        Mesh christmasRibbon, christmasSpruce, christmasSpruceFar;
        Material christmasFabric, christmasRibbonFabric;
        MeshRenderer ribbonRenderer;
        int nextChristmasLamb;
        const float ChristmasTreeFraction = .30f;

        sealed partial class Sheep
        {
            public MeshRenderer ChristmasWear;
        }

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
            if (HunterOrPrey.HunterSettings.SelectedOutfit != HunterOrPrey.HunterSettings.ChristmasOutfit) return;
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("ToyDash/Christmas").bytes));
            christmasLambs = new[] { ReadOrnament(reader,"Santa"), ReadOrnament(reader,"Rudolph"), ReadOrnament(reader,"Elf") };
            christmasRibbon = ReadOrnament(reader, "Flock ribbon");
            christmasSpruce = ReadOrnament(reader, "North Star");
            christmasSpruceFar = ReadOrnament(reader, "North Star distant");
            christmasFabric = new Material(Resources.Load<Shader>("ToyDash/ChristmasFabric")) { enableInstancing = true };
            christmasRibbonFabric = new Material(christmasFabric);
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

        void DressChristmasLamb(Sheep s)
        {
            if (christmasLambs == null || !(s.Model is SkinnedMeshRenderer skin) || !skin.rootBone) return;
            s.ChristmasWear = AttachOrnament(skin.rootBone, christmasLambs[nextChristmasLamb], christmasFabric);
            nextChristmasLamb = (nextChristmasLamb+1) % christmasLambs.Length;
        }

        void SyncChristmasRibbon()
        {
            if (!christmasRibbon || !ball || !ball.gameObject.activeSelf) return;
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

        // The GLB animates the antlers and scarf on different tracks. Interleave
        // their baked samples with the original wolf, preserving GPU instancing.
        static byte[] AddReindeerFrames(byte[] original, int rows, ref Vector2[] fur,
            ref int[] triangles, out Color32[] colors)
        {
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("ToyDash/ChristmasWolf").bytes));
            int body = fur.Length, width = body + reader.ReadInt32();
            int start = triangles.Length, count = reader.ReadInt32();
            if (reader.ReadInt32() != rows) throw new InvalidDataException("Rebake ChristmasWolf for the current animation clips.");
            Array.Resize(ref fur, width);
            Array.Resize(ref triangles, start + count);
            colors = new Color32[width];
            for (int i = body; i < width; i++)
            {
                fur[i].x = -1;
                colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            }
            for (int i = start; i < triangles.Length; i++) triangles[i] = body + reader.ReadUInt16();
            const int stride = 8; // RGBAHalf
            var frames = new byte[rows * 2 * width * stride];
            for (int i = 0; i < rows * 2; i++)
            {
                Buffer.BlockCopy(original, i*body*stride, frames, i*width*stride, body*stride);
                int bytes = (width-body)*stride;
                if (reader.Read(frames, (i*width+body)*stride, bytes) != bytes) throw new EndOfStreamException();
            }
            return frames;
        }
    }
}
