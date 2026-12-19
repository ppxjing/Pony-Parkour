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
            public float GaitSpeed, WolfTime, WolfImpact, WolfBlend, LastWolfFrame;
            public int WolfClip;
        }

        Mesh wolfMesh;
        Material wolfMaterial;
        Texture2D wolfFrames;
        MaterialPropertyBlock wolfPose;
        static readonly int WolfPoseId = Shader.PropertyToID("_WolfPose");
        const int Idle = 0, AlertIdle = 1, Sniff = 2, Running = 3, Falling = 4;
        [SerializeField, Range(.39f, 1f)] float wolfAvoidanceRadius = .68f;
        readonly (int first, int count, float duration)[] wolfClips = new (int, int, float)[5];

        // Tools/BakeWolf.cs samples the FBX skeleton once for the whole flock.
        void LoadWolf()
        {
            wolfPose = new MaterialPropertyBlock();
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("ToyDash/NightWolf").bytes));
            int width = reader.ReadInt32();
            var triangles = new int[reader.ReadInt32()];
            var fur = new Vector2[width];
            var lookup = new Vector2[width];
            for (int i = 0; i < width; i++)
            {
                fur[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                lookup[i].x = (i + .5f) / width;
            }
            for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();
            int rows = 0;
            for (int i = 0; i < wolfClips.Length; i++)
            {
                wolfClips[i] = (rows, reader.ReadInt32(), reader.ReadSingle());
                rows += wolfClips[i].count + 1;
            }
            wolfFrames = new Texture2D(width, rows*2, TextureFormat.RGBAHalf, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            wolfFrames.LoadRawTextureData(reader.ReadBytes(width * rows * 16));
            wolfFrames.Apply(false, true);
            wolfMesh = new Mesh { name = "Night Wolf", vertices = new Vector3[width], uv2 = fur, uv = lookup, triangles = triangles };
            wolfMesh.bounds = new Bounds(Vector3.up * .19f, new Vector3(.56f, .64f, .96f));
            wolfMesh.UploadMeshData(true);
            wolfMaterial = new Material(Resources.Load<Shader>("ToyDash/NightWolfCoat")) { enableInstancing = true, mainTexture = Resources.Load<Texture2D>("ToyDash/NightWolfFur") };
            wolfMaterial.SetTexture("_Frames", wolfFrames);
        }

        float WolfFrame(int clip, float time)
        {
            var c = wolfClips[clip];
            return c.first + Mathf.Repeat(time / c.duration, 1f) * c.count;
        }

        Vector4 AnimateWolf(Sheep s, float speed, bool airborne, float dt)
        {
            int next = s.WolfClip;
            if (airborne) next = Falling;
            else if (speed > player.ArenaSpeedScale * (next == Running ? .32f : .65f)) next = Running;
            else if (next >= Running) next = Idle;
            else if (next == Idle && !s.Pursuing) next = Idle;
            else if (s.WolfTime >= wolfClips[next].duration) next = next == Idle ? AlertIdle : next == AlertIdle ? Sniff : Idle;

            if (next != s.WolfClip)
            {
                s.LastWolfFrame = WolfFrame(s.WolfClip, s.WolfTime);
                s.WolfClip = next;
                s.WolfTime = 0f;
                s.WolfBlend = 0f;
            }
            // Join the pack clock even when a runner enters mid-stride.
            if (next == Running && s.Pursuing) s.WolfTime = actionTime * .8f * player.ArenaSpeedScale;
            else s.WolfTime += dt * (next == Running ? .34f * player.ArenaSpeedScale : 1f);
            s.WolfBlend = Mathf.Min(1, s.WolfBlend + dt * (next >= Running ? 10 : 6));
            float hit = Mathf.Sin(Mathf.PI * s.WolfImpact / .36f);
            s.WolfImpact = Mathf.Max(0, s.WolfImpact - dt);
            return new Vector4(WolfFrame(next, s.WolfTime), s.LastWolfFrame, s.WolfBlend, hit);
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
                    // Idle paws sit 0.017 units above the baked origin, before the 2x visual scale.
                    go.transform.localPosition = Vector3.down * .034f;
                    go.GetComponent<MeshFilter>().sharedMesh = wolfMesh;
                    s.Wolf = go.GetComponent<MeshRenderer>();
                    s.Wolf.sharedMaterial = wolfMaterial;
                    s.WolfPosition = s.Visual.position;
                    s.WolfTime = Mathf.Abs(go.GetInstanceID() % 500) * .01f;
                    s.WolfBlend = 1;
                }
                // Keep the original skinned bounds available to targeting, names and gift effects.
                s.Model.forceRenderingOff = night;
                if (s.Horns) s.Horns.forceRenderingOff = night;
                s.Wolf.enabled = night && s.Model.enabled && s.Model.gameObject.activeInHierarchy;
                if (!night) { s.WolfImpact = 0; s.WolfPosition = s.Visual.position; continue; }
                if (!s.Wolf.enabled || Round.Status == RoundStatus.Paused || Time.deltaTime <= 0) continue;
                var pos = s.Visual.position;
                float step = Vector3.ProjectOnPlane(pos - s.WolfPosition, Vector3.up).magnitude;
                s.WolfPosition = pos;
                bool airborne = s.JumpDuration > 0 || (s.Traversal && s.Traversal.IsJumping);
                float pace = Mathf.Min(step / Time.deltaTime, s.Agent.speed);
                s.GaitSpeed = Mathf.Lerp(s.GaitSpeed, pace, 1f - Mathf.Exp(-12f * Time.deltaTime));
                wolfPose.SetVector(WolfPoseId, AnimateWolf(s, s.GaitSpeed, airborne, Time.deltaTime));
                s.Wolf.SetPropertyBlock(wolfPose);
            }
        }
    }
}
