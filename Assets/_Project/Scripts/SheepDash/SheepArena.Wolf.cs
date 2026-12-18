using System.IO;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            public MeshRenderer Wolf;
            public Vector3 WolfPosition;
            public float Stride, WolfImpact;
        }

        Mesh wolfMesh;
        Material wolfMaterial;
        MaterialPropertyBlock wolfPose;
        static readonly int StrideId = Shader.PropertyToID("_WolfPose");

        // Tools/BakeNightWolf.py exports Unity-space vertices, diagonal leg pairs and sRGB colours.
        void LoadWolf()
        {
            wolfPose = new MaterialPropertyBlock();
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("ToyDash/NightWolf").bytes));
            var vertices = new Vector3[reader.ReadInt32()];
            var triangles = new int[reader.ReadInt32()];
            var colors = new Color32[vertices.Length];
            var legs = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                legs[i].x = reader.ReadSingle();
                colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            }
            for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();
            wolfMesh = new Mesh { name = "Night Wolf", vertices = vertices, colors32 = colors, uv = legs, triangles = triangles };
            wolfMesh.RecalculateNormals();
            wolfMesh.bounds = new Bounds(Vector3.up * .19f, new Vector3(.42f, .56f, .68f));
            wolfMesh.UploadMeshData(true);
            wolfMaterial = new Material(Resources.Load<Shader>("ToyDash/NightWolfCoat")) { enableInstancing = true };
        }

        void SyncWolves()
        {
            bool night = IntroRound != null ? angry : Round.Side == Polarity.Chase;
            foreach (var s in flock)
            {
                if (!s.Model || !s.Visual) continue;
                if (!s.Wolf)
                {
                    if (!night) continue;
                    if (!wolfMesh) LoadWolf();
                    var go = new GameObject("Night Wolf", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(s.Visual, false);
                    go.transform.localScale = Vector3.one * 2f;
                    go.GetComponent<MeshFilter>().sharedMesh = wolfMesh;
                    s.Wolf = go.GetComponent<MeshRenderer>();
                    s.Wolf.sharedMaterial = wolfMaterial;
                    s.WolfPosition = s.Visual.position;
                }
                // Keep the original skinned bounds available to targeting, names and gift effects.
                s.Model.forceRenderingOff = night;
                if (s.Horns) s.Horns.forceRenderingOff = night;
                s.Wolf.enabled = night && s.Model.enabled && s.Model.gameObject.activeInHierarchy;
                if (!night) { s.WolfImpact = 0; continue; }
                if (!s.Wolf.enabled || Round.Status == RoundStatus.Paused || Time.deltaTime <= 0) continue;
                var pos = s.Visual.position;
                float step = Vector3.ProjectOnPlane(pos - s.WolfPosition, Vector3.up).magnitude;
                s.WolfPosition = pos;
                float run = Mathf.Clamp01(step / (Time.deltaTime * 1.6f));
                s.Stride = Mathf.Repeat(s.Stride + Mathf.Min(step * 7, Time.deltaTime * 23), Mathf.PI * 2);
                float flight = s.JumpDuration > 0 ? s.JumpElapsed / s.JumpDuration :
                    s.Traversal && s.Traversal.IsJumping ? s.Traversal.JumpProgress : -1;
                float lift = flight < 0 ? 0 : Mathf.Sin(Mathf.PI * Mathf.Clamp01(flight));
                float tuck = flight < 0 ? 0 : lift * Mathf.Cos(Mathf.PI * 2 * flight);
                float t = 1 - s.WolfImpact / .36f;
                float hit = t < .32f ? Mathf.Sin(t * Mathf.PI / .32f) :
                    -.48f * Mathf.Sin((t - .32f) * Mathf.PI / .68f);
                s.WolfImpact = Mathf.Max(0, s.WolfImpact - Time.deltaTime);
                wolfPose.SetVector(StrideId, new Vector4(Mathf.Sin(s.Stride) * run * (1-lift), lift, tuck, hit));
                s.Wolf.SetPropertyBlock(wolfPose);
            }
        }
    }
}
