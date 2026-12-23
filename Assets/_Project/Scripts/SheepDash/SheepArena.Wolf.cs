using System.IO;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            public bool LargeWolf, LargeWolfShown;
            public MeshRenderer Wolf;
            public Transform StolenSheep;
            public bool StoleSheep;
            public Vector3 WolfPosition;
            public float WolfTime, WolfImpact, WolfIdleTime, WolfRunWeight;
        }

        // Promote ordinary pack members, never spawn extra agents or change sponsored wolves.
        // Keep the same individuals through attack, retreat and recovery.
        private void UpdateLargeWolves(Vector3 feet)
        {
            int remaining = Round.LargeWolfTarget;
            foreach (var s in flock)
            {
                if (!s.LargeWolf) continue;
                if (remaining > 0 && !s.NightWhite && s != king && !s.Boosted && !s.FromCreator)
                {
                    remaining--;
                    continue;
                }
                s.LargeWolf = false;
                s.NextPathUpdate = nextAttackSelection = 0;
            }
            while (remaining-- > 0)
            {
                Sheep nearest = null;
                float best = float.PositiveInfinity;
                foreach (var s in flock)
                {
                    if (s.LargeWolf || s.NightWhite || s == king || s.Boosted || s.FromCreator ||
                        s.Trap != null || s.MagnetPull || s.BubbleBouncing || !s.Agent.isOnNavMesh) continue;
                    float distance = (s.Agent.transform.position - feet).sqrMagnitude;
                    if (distance >= best) continue;
                    nearest = s;
                    best = distance;
                }
                if (nearest == null) break;
                nearest.LargeWolf = true;
                nearest.NextPathUpdate = nextAttackSelection = 0;
            }
        }

        void SyncIslandNavigation(Sheep sheep, bool wolf)
        {
            var agent = sheep.Agent;
            int type = wolf ? IslandWolfType : sheepPrefab.agentTypeID;
            if (agent.agentTypeID == type || !agent.isOnNavMesh || agent.isOnOffMeshLink ||
                sheep.JumpDuration > 0 || sheep.Trap != null || sheep.MagnetPull) return;

            // A wolf can be inside a tree or the fountain at dawn. Rebind on the nearest
            // legal sheep polygon before enabling the agent so it cannot be left stranded.
            var filter = new NavMeshQueryFilter { agentTypeID = type, areaMask = agent.areaMask };
            var point = agent.nextPosition;
            if (!wolf)
            {
                // The old bake includes isolated polygons inside capsule footprints.
                // Move the query outside those footprints before sampling it.
                int count = Physics.OverlapSphereNonAlloc(point, WildRadius, flockOverlaps,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    if (!(flockOverlaps[i] is CapsuleCollider obstacle) || !IsIslandProp(obstacle.transform)) continue;
                    var bounds = obstacle.bounds;
                    var away = Vector3.ProjectOnPlane(point - bounds.center, Vector3.up);
                    float clearance = bounds.extents.x + WildRadius;
                    if (away.sqrMagnitude >= clearance * clearance) continue;
                    var direction = away.sqrMagnitude > .001f ? away.normalized : Quaternion.Euler(0, sheep.PathPhase * 360, 0) * Vector3.forward;
                    point += direction * clearance - away;
                }
            }
            if (!NavMesh.SamplePosition(point, out var hit, 3f, filter)) return;
            bool stopped = agent.isStopped;
            agent.enabled = false;
            agent.agentTypeID = type;
            agent.transform.position = sheep.PreviousPosition = hit.position;
            agent.enabled = true;
            agent.isStopped = stopped;
            sheep.NextPathUpdate = 0;
        }

        bool IsIslandProp(Transform t) => t == forestPond || (forestGrove && t.IsChildOf(forestGrove));

        bool StandingOnScenery(Vector3 feet)
        {
            if (!player.IsGrounded) return false;
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * .2f, Vector3.down, floorHits,
                .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var t = floorHits[i].collider.transform;
                if (IsIslandProp(t)) return true;
            }
            return false;
        }

        bool WolfContactClear(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta.normalized, floorHits, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var t = floorHits[i].collider.transform;
                if (t.IsChildOf(arenaFloor) || t.IsChildOf(islandShore)) return false;
            }
            return count < floorHits.Length;
        }

        Mesh wolfMesh;
        Material wolfMaterial;
        Texture2D wolfFrames;
        MaterialPropertyBlock wolfPose;
        static readonly int WolfPoseId = Shader.PropertyToID("_WolfPose");
        const int WolfIdle = 0, Running = 3; // Baked frame table indices
        const float IdlePawHeight = .017f; // In baked mesh space.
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
            for (int i = 0; i < width; i++)
            {
                fur[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();
            int rows = 0;
            for (int i = 0; i < wolfClips.Length; i++)
            {
                wolfClips[i] = (rows, reader.ReadInt32(), reader.ReadSingle());
                rows += wolfClips[i].count + 1;
            }
            var samples = reader.ReadBytes(width * rows * 16);
            Color32[] colors = null;
            if (christmasLambs != null)
                samples = AddReindeerFrames(samples, rows, ref fur, ref triangles, out colors);
            width = fur.Length;
            var lookup = new Vector2[width];
            for (int i = 0; i < width; i++) lookup[i].x = (i + .5f) / width;
            wolfFrames = new Texture2D(width, rows*2, TextureFormat.RGBAHalf, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            wolfFrames.LoadRawTextureData(samples);
            wolfFrames.Apply(false, true);
            wolfMesh = new Mesh { name = "Night Wolf", vertices = new Vector3[width], uv2 = fur, uv = lookup, triangles = triangles };
            if (colors != null) wolfMesh.colors32 = colors;
            wolfMesh.bounds = new Bounds(Vector3.up * .19f, new Vector3(.56f, .84f, 1.3f));
            wolfMesh.UploadMeshData(true);
            wolfMaterial = new Material(Resources.Load<Shader>("ToyDash/NightWolfCoat")) { enableInstancing = true, mainTexture = Resources.Load<Texture2D>("ToyDash/NightWolfFur") };
            wolfMaterial.SetTexture("_Frames", wolfFrames);
            wolfMaterial.SetVector("_LargeShadow", GameBalance.FurShadow);
            wolfMaterial.SetVector("_LargeLight", GameBalance.FurLight);
            wolfMaterial.SetVector("_LargeTips", GameBalance.FurTips);
            wolfMaterial.SetVector("_LargeRim", GameBalance.FurRim);
            wolfMaterial.SetVector("_LargeEyes", GameBalance.WolfEyes);
        }

        float WolfFrame(int clip, float time)
        {
            var c = wolfClips[clip];
            return c.first + Mathf.Repeat(time / c.duration, 1f) * c.count;
        }

        Vector4 AnimateWolf(Sheep s, float speed, float dt)
        {
            float scale = player ? player.ArenaSpeedScale : 1f;
            float pace = speed / Mathf.Max(.01f, scale);
            float bite = Mathf.Clamp01(s.WolfImpact / .36f);
            s.WolfImpact = Mathf.Max(0f, s.WolfImpact - dt);

            // The first run frame is airborne. Keep both loops alive through braking
            // and blend into a standing pose even when contact stops the agent instantly.
            float target = bite > 0 ? 0 : Mathf.InverseLerp(.15f, 1.55f, pace);
            float transition = bite > 0 ? .1f : target > s.WolfRunWeight ? .14f : .19f;
            s.WolfRunWeight = Mathf.MoveTowards(s.WolfRunWeight, target, dt / transition);
            s.WolfIdleTime += dt;
            if (s.WolfRunWeight > 0)
                s.WolfTime += dt * scale * Mathf.Clamp(.55f + pace * .2f, .75f, 2.1f);
            float idle = WolfFrame(WolfIdle, s.WolfIdleTime);
            if (s.WolfRunWeight == 0) return new Vector4(idle, idle, 1, bite);
            return new Vector4(WolfFrame(Running, s.WolfTime), idle,
                Mathf.SmoothStep(0, 1, s.WolfRunWeight), bite);
        }

        Vector4 AnimateGiftWolf(Sheep s, float speed, float dt)
        {
            float scale = player ? player.ArenaSpeedScale : 1f;
            // Hold the stride during the strike, including the gift wolf recoil.
            float bite = Mathf.Clamp01(s.WolfImpact / .36f);
            if (bite <= 0f)
            {
                float pace = speed / Mathf.Max(.01f, scale);
                s.WolfTime = pace > .05f
                    ? s.WolfTime + dt * scale * Mathf.Clamp(.95f + pace * .12f, 1.1f, 2.1f)
                    : 0f;
            }
            float frame = WolfFrame(Running, s.WolfTime);
            s.WolfImpact = Mathf.Max(0, s.WolfImpact - dt);
            return new Vector4(frame, frame, 1f, bite);
        }

        bool IsRetreating(Sheep s) => s.RecoverUntil - actionTime > WolfReturnSeconds - CarrySeconds;

        void RetreatWithSheep(Sheep s, Vector3 feet)
        {
            var agent=s.Agent;
            if (!agent.isOnNavMesh || agent.isOnOffMeshLink) return;
            var from=agent.transform.position;
            var away=Vector3.ProjectOnPlane(from-feet,Vector3.up).normalized;
            if (away.sqrMagnitude<.01f) away=Quaternion.Euler(0,360*s.PathPhase,0)*Vector3.forward;
            var filter=new UnityEngine.AI.NavMeshQueryFilter { agentTypeID=agent.agentTypeID, areaMask=agent.areaMask };
            // Choose a clear outward lane, sliding along the bank if the island edge is near.
            float best=0;
            var goal=from;
            for (int i=0; i<7; i++)
            {
                int step=(i+1)/2*(i%2==0 ? 1 : -1);
                var dir=Quaternion.Euler(0,step*41,0)*away;
                float length=10f;
                if (UnityEngine.AI.NavMesh.Raycast(from,from+dir*length,out var hit,filter))
                    length=hit.distance-.3f;
                if (length<=best) continue;
                best=length;
                goal=from+dir*length;
                if (best>7) break;
            }
            s.Roaming=false;
            agent.speed=player.ArenaRunSpeed;
            agent.autoBraking=true;
            agent.stoppingDistance=.15f;
            if (best>.2f) agent.SetDestination(goal);
            else agent.ResetPath();
        }

        void SyncWolves()
        {
            bool wolfPhase = Round.Side == Polarity.Chase;
            foreach (var s in flock) SyncWolf(s);

            void SyncWolf(Sheep s)
            {
                if (!s.Model || !s.Visual) return;
                bool night = wolfPhase && !s.NightWhite;
                if (s.ChristmasWear)
                    s.ChristmasWear.enabled = !night && !s.Dressed && s.Model.enabled && s.Model.gameObject.activeInHierarchy;
                if (!s.Wolf)
                {
                    if (!night) return;
                    if (!wolfMesh) LoadWolf();
                    var go = new GameObject("Night Wolf", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(s.Visual, false);
                    go.transform.localScale = Vector3.one * NightWolfScale;
                    go.transform.localPosition = Vector3.down * (IdlePawHeight * NightWolfScale);
                    go.GetComponent<MeshFilter>().sharedMesh = wolfMesh;
                    s.Wolf = go.GetComponent<MeshRenderer>();
                    s.Wolf.sharedMaterial = wolfMaterial;
                    s.WolfIdleTime = s.PathPhase * wolfClips[WolfIdle].duration;
                    s.WolfTime = s.PathPhase * wolfClips[Running].duration;
                    s.WolfPosition = s.Visual.position;
                }
                if (s.LargeWolfShown != s.LargeWolf)
                {
                    s.LargeWolfShown = s.LargeWolf;
                    float scale = NightWolfScale * (s.LargeWolf ? GameBalance.LargeWolfScale : 1f);
                    s.Wolf.transform.localScale = Vector3.one * scale;
                    s.Wolf.transform.localPosition = Vector3.down * (IdlePawHeight * scale);
                    s.Wolf.name = s.LargeWolf ? "Frost Wolf" : "Night Wolf";
                }
                // Keep the original skinned bounds available to targeting, names and gift effects.
                s.Model.forceRenderingOff = night;
                if (s.Horns) s.Horns.forceRenderingOff = night;
                s.Wolf.enabled = night && s.Model.enabled && s.Model.gameObject.activeInHierarchy;
                bool carry = s.Wolf.enabled && s.StoleSheep && IsRetreating(s) && shellMesh && !creatorActive;
                if (carry && !s.StolenSheep)
                {
                    // Reuse the baked wool mesh. No second agent, physics or score event.
                    var lamb=s.StolenSheep=ShellPart(s.Wolf.transform);
                    lamb.name="Carried sheep";
                    lamb.localPosition=new Vector3(0,.16f,.34f);
                    lamb.localRotation=Quaternion.Euler(0,90,0);
                    lamb.localScale=Vector3.one*(.18f / Mathf.Max(.001f,shellMesh.bounds.size.z));
                }
                if (s.StolenSheep && s.StolenSheep.gameObject.activeSelf!=carry)
                    s.StolenSheep.gameObject.SetActive(carry);
                if (!night) { s.WolfRunWeight = s.WolfImpact = 0; s.WolfPosition = s.Visual.position; return; }
                if (!s.Wolf.enabled || Round.Status == RoundStatus.Paused || Time.deltaTime <= 0) return;
                var pos = s.Visual.position;
                float step = Vector3.ProjectOnPlane(pos - s.WolfPosition, Vector3.up).magnitude;
                s.WolfPosition = pos;
                wolfPose.SetVector(WolfPoseId, AnimateWolf(s, step / Time.deltaTime, Time.deltaTime));
                wolfPose.SetFloat(WolfElement, s.LargeWolf ? 5f : 0f);
                s.Wolf.SetPropertyBlock(wolfPose);
            }
            if (wolfMaterial)
            {
                float flash = wolfPhase && Round.RenewalSide == Polarity.Chase
                    ? 1f - Mathf.SmoothStep(0f,1f,Round.FlockGiftAge / SkyChargeSeconds) : 0f;
                wolfMaterial.SetFloat("_SkyEyeFlash", flash);
            }
        }
    }
}
