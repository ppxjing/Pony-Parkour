using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Preserve the wool density of the five-height ball (480 * 6² / 5²).
        public const int ShellLimit = 691;
        public static float MaxFlockDiameter => Mathf.Lerp(10f, 15f,
            Mathf.InverseLerp(SheepRound.MinGoal, SheepRound.MaxGoal, SheepRound.MaxSheep));
        static float MaxFlockRadius => MaxFlockDiameter * .5f;
        const float CameraMaxRadiusInHeights = 2.5f;
        [SerializeField, Range(.5f, 2f)] float flockSizeMultiplier = 1f;
        [SerializeField, Range(-.3f, 2f)] float flockGap;
        const float BaseArenaScale = .67f;
        float ArenaScale => BaseArenaScale * ForestScale;
        float PlayerBodyScale => .65f * ArenaScale;
        [SerializeField, Range(.5f, 15f)] float cameraBaseDistance = 1.55f;
        [SerializeField, Range(-2f, 4f)] float cameraHeightOffset;
        [SerializeField, Range(0f, 4f)] float flockZoom = 2.15f;
        [SerializeField, Range(0f, 1f)] float flockForwardFocus = .75f;
        [SerializeField, Range(0f, 1.5f)] float flockVerticalFocus = .98f;
        [SerializeField, Range(.1f, 20f)] float flockZoomSpeed = 2f;

        // 保留原来的开局尺寸。开局后对数尺度越小，前期增长越快。
        const float OpeningScale = 500f;
        const float FlockGrowthScale = 160f;
        const int DoubleSizeCount = 50;
        const float BlendSpan = 60f;

        float FlockRadius(int count)
        {
            if (count <= 0) return 0;
            float initial = unitSize * .5f;
            float max = MaxFlockRadius;
            int goal = SheepRound.MaxSheep;
            if (count >= goal) return max;
            const int start = SheepRound.StartingSheep;
            float opening = Mathf.Lerp(initial, max,
                Mathf.Log(1f + (Mathf.Min(count, start) - 1) / OpeningScale) /
                Mathf.Log(1f + (goal - 1) / OpeningScale));
            if (count <= start) return opening;

            // 用同一条曲线穿过 50 只，不在翻倍点切换增速。修正量在开局和满球时均为零。
            float x = count - start;
            const float mark = DoubleSizeCount - start;
            float end = Mathf.Log(1f + (goal - start) / FlockGrowthScale);
            float t = Mathf.Log(1f + x / FlockGrowthScale) / end;
            float atMark = Mathf.Log(1f + mark / FlockGrowthScale) / end;
            float correction = 2f * opening - Mathf.Lerp(opening, max, atMark);
            float weight = (x / (x + BlendSpan)) / (mark / (mark + BlendSpan));
            return Mathf.Lerp(opening, max, t) + correction * weight * ((1f - t) / (1f - atMark));
        }
        readonly Vector3[] surface = new Vector3[ShellLimit];
        readonly Quaternion[] inversePose = new Quaternion[ShellLimit];
        readonly RaycastHit[] floorHits = new RaycastHit[64];
        readonly Collider[] flockOverlaps = new Collider[64];
        SphereCollider flockProbe;
        Vector3[] contactVertices;
        float normalizedSheepExtent;
        // Increase wool size once the fixed mesh budget would leave holes in the shell.
        float ShellSize => Mathf.Max(unitSize, radius * .2f);
        float sheepExtent => normalizedSheepExtent * ShellSize;
        Vector3 flockCenter;
        Vector3 flockTravel;
        readonly Transform[] wool = new Transform[ShellLimit];

        Adventure.Player.ShepherdAnimator shepherdPose;
        Mesh shellMesh;
        Material shellMaterial;
        MeshRenderer woolCore;
        float woolCoreMeshRadius;
        void UpdateFlockStar()
        {
            var p = ball.position;
            shellMaterial.SetVector("_StarBody", new Vector4(p.y - radius,
                .5f / Mathf.Max(.01f, radius), Mathf.Clamp01((actionTime - boostStarted) / .13f), p.x));
        }
        static readonly int ShepherdProperty = Shader.PropertyToID("_Shepherd");
        Transform ball, palmSquash;
        float nextGainPulse, gainStart, gainDuration = .52f;
        float CatchStrength => Mathf.Lerp(1f, .28f, Mathf.SmoothStep(0, 1,
            Mathf.InverseLerp(1.5f, MaxFlockRadius, radius)));
        bool naturalCatch;
        float nextCatchGlint;
        Transform woolNova;
        float radius, baseRadius, unitSize, portalSheepSize;
        int visibleWool, lastCount, shellExtra;
        float sizePulse;
        bool flockJumping;
        bool bananaRolling;
        float bananaRollPhase;
        Vector3 bananaRollAxis;

        void ResetRollingFlock()
        {
            RestoreDryerPoses();
            lavaSpin=1f;
            lavaDrops=0;
            scorch?.Clear(this);
            slotWaves.Clear();
            animatedLoss = 0;
            lastSettledCount = 0;
            for (int i=0;i<burst.Length;i++)
            {
                if (burst[i].Part) burst[i].Part.gameObject.SetActive(false);
            }
            if (ball) ball.gameObject.SetActive(false);
            if (orbit) orbit.VisibleFlock = Vector4.zero;
            footSquashAge = float.PositiveInfinity;
            trainBallAge = float.PositiveInfinity; trainBallPhase = 1f;
            radius = baseRadius = 0;
            flockCatchTime = float.NegativeInfinity;
            catchImpulsePending = false;
            trainLoss = false;
            suppressWolfBurst = false;
            naturalCatch = false;
            nextCatchGlint = nextGainPulse = sizePulse = 0;
            if (woolNova) woolNova.gameObject.SetActive(false);
            woolBounce = woolVelocity = 0;
            flockJumping = false;
            bananaRolling = false;
            lastCount = 0;
            player.FlockPivotDistance = 0;
            if (orbit) { orbit.DistanceOverride = cameraBaseDistance; orbit.FlockFocus = Vector3.zero; orbit.FlockLift = 0; }
        }

        // Bake once. Every visible sheep shares this pose and material, with no agent or animator.
        void BuildShell()
        {
            var sightline = Resources.Load<Shader>("ToyDash/FlockSightline");
            if (sightline && sightline.isSupported && wildModelMaterial && wildModelMaterial.HasProperty("_MainTex"))
                shellMaterial = new Material(wildModelMaterial) { shader = sightline };
            var source = Instantiate(sheepModel, transform);
            var renderer = source.GetComponentInChildren<Renderer>();
            shellMesh = new Mesh { name = "Wool shell pose" };
            if (renderer is SkinnedMeshRenderer skin) skin.BakeMesh(shellMesh);
            else
            {
                Destroy(shellMesh);
                shellMesh = Instantiate(renderer.GetComponent<MeshFilter>().sharedMesh);
            }
            var verts = shellMesh.vertices;
            var bounds = shellMesh.bounds;
            // Measure the baked pose in world axes before applying the normal sheep depth.
            for (int i=0;i<verts.Length;i++)
                verts[i] = renderer.transform.rotation * (verts[i]-bounds.center);
            shellMesh.vertices = verts;
            shellMesh.RecalculateBounds();
            var size = shellMesh.bounds.size;
            float width = Mathf.Max(.001f, Mathf.Max(size.x,size.y,size.z));
            unitSize = width * BaseSheepDepth * BallScale / Mathf.Max(.001f,size.z);
            portalSheepSize = width * NormalSheepDepth / Mathf.Max(.001f,size.z);
            for (int i=0;i<verts.Length;i++) verts[i] /= width;
            contactVertices = verts;
            foreach (var vertex in verts) normalizedSheepExtent = Mathf.Max(normalizedSheepExtent,vertex.magnitude);
            shellMesh.vertices = verts;
            shellMesh.RecalculateBounds();
            shellMesh.RecalculateNormals();
            // Keep contact and slot dimensions from the original pose. Only swap the displayed mesh.
            if (theme && theme.prey)
            {
                Destroy(shellMesh);
                shellMesh=Instantiate(theme.prey);
                var b=shellMesh.bounds;
                var pointsOnSkin=shellMesh.vertices;
                for(int i=0;i<pointsOnSkin.Length;i++)
                    pointsOnSkin[i]=(pointsOnSkin[i]-b.center)/b.size.y;
                shellMesh.vertices=pointsOnSkin;
                shellMesh.RecalculateBounds();
                if(shellMaterial) shellMaterial.SetFloat("_UsePaint",1);
            }
            source.SetActive(false);
            DisposeCourierObject(source);
            ball = new GameObject("Rolling flock").transform;
            palmSquash = new GameObject("Flock squash").transform;
            palmSquash.SetParent(transform,false);
            ball.SetParent(palmSquash,false);
            // Back gaps between sheep without changing contact geometry or shell slots.
            var core = new GameObject("Inner wool", typeof(MeshFilter), typeof(MeshRenderer));
            core.transform.SetParent(ball,false);
            var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            core.GetComponent<MeshFilter>().sharedMesh = sphere;
            woolCoreMeshRadius = sphere.bounds.extents.x;
            woolCore = core.GetComponent<MeshRenderer>();
            woolCore.enabled = false;
            woolCore.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Share the shepherd cutaway and star effect, without the sheep face texture.
            woolCore.sharedMaterial = shellMaterial ? shellMaterial : wildModelMaterial;
            var tint = new MaterialPropertyBlock();
            tint.SetTexture("_MainTex", Texture2D.whiteTexture);
            tint.SetFloat("_UsePaint", 0);
            tint.SetColor("_Color", new Color(.72f,.67f,.60f));
            woolCore.SetPropertyBlock(tint);
            // Query shape only. Keep it off the scaled, animated shell and out of simulation.
            flockProbe = new GameObject("Flock clearance").AddComponent<SphereCollider>();
            flockProbe.enabled = false;
            flockProbe.isTrigger = true;
            flockProbe.transform.SetParent(transform,true);
            // Greedy farthest-first ordering keeps earlier occupants in their original slots.
            var points = new Vector3[ShellLimit];
            var distances = new float[ShellLimit];
            for (int i=0;i<ShellLimit;i++)
            {
                float y = 1-(2f*i+1)/ShellLimit, r = Mathf.Sqrt(1-y*y);
                points[i] = new Vector3(r*Mathf.Cos(i*2.399963f),y,r*Mathf.Sin(i*2.399963f));
            }
            for (int i=0;i<ShellLimit;i++)
            {
                int best=i;
                float separation=-1;
                for (int j=i;j<ShellLimit;j++)
                {
                    float gap = i==0 ? 4f : Mathf.Min(distances[j],(points[i-1]-points[j]).sqrMagnitude);
                    distances[j]=gap;
                    if (gap>separation) { best=j; separation=gap; }
                }
                (points[i],points[best])=(points[best],points[i]);
                (distances[i],distances[best])=(distances[best],distances[i]);
                surface[i] = points[i];

            }
        }

        Material ShellSurface => theme && theme.prey ? theme.palette : wildModelMaterial;

        Transform ShellPart(Transform parent)
        {
            var go = new GameObject("Wool",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = shellMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = parent == ball && shellMaterial ? shellMaterial : ShellSurface;
            go.transform.localScale = Vector3.one * unitSize;
            return go.transform;
        }

        int flockCollisionMask = Physics.DefaultRaycastLayers;

        bool SolidForFlock(Collider shape)
        {
            return !shape.transform.IsChildOf(player.transform) && !shape.GetComponentInParent<NavMeshAgent>();
        }

        float RollOverHeight => Mathf.Min(.32f,radius*.68f);

        // Follow contiguous walkable ground from the feet to the ball. A low ramp
        // can end against a tall platform whose bounds start well below the seam.
        float RampSupport(Vector3 feet, Vector3 target, float clearance, out float lift)
        {
            lift = 0f;
            if (!player.IsGrounded) return feet.y;
            Vector3 travel = Vector3.ProjectOnPlane(target - feet, Vector3.up);
            int steps = Mathf.Clamp(Mathf.CeilToInt(travel.magnitude / .3f), 1, 16);
            float floor = feet.y;
            float rise = Mathf.Max(playerCapsule.stepOffset, travel.magnitude / steps * .95f) + .025f;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 probe = feet + travel * ((float)i / steps);
                probe.y = floor + rise;
                // An animal or the shepherd may be closer to the ray than the slope.
                int count = Physics.RaycastNonAlloc(probe, Vector3.down, floorHits, rise + .16f,
                    flockCollisionMask, QueryTriggerInteraction.Ignore);
                int best = -1;
                for (int j = 0; j < count; j++)
                {
                    var hit = floorHits[j];
                    if (best >= 0 && hit.distance >= floorHits[best].distance) continue;
                    if (SolidForFlock(hit.collider)) best = j;
                }
                if (best < 0 || floorHits[best].normal.y < .69f) break;
                floor = floorHits[best].point.y;
                // Keep the sphere tangent to an uphill plane. Only lift the sweep,
                // never increase the step height used to reject real walls.
                if (i == steps && floor > feet.y)
                    lift = clearance * (1f / floorHits[best].normal.y - 1f);
            }
            return Mathf.Max(feet.y, floor);
        }

        Vector3 StopAtWalls(Vector3 from, Vector3 to, float clearance, float floorY)
        {
            // Sweep the whole motion, including lateral turns. Project the remainder along the wall.
            from.y=to.y;
            float stepTop=floorY+RollOverHeight;
            for (int pass=0;pass<3;pass++)
            {
                Vector3 travel=to-from;
                float length=travel.magnitude;
                if (length<.0001f) break;
                Vector3 direction=travel/length;
                int n=Physics.SphereCastNonAlloc(from,clearance,direction,floorHits,length+.005f,
                    flockCollisionMask,QueryTriggerInteraction.Ignore);
                float stop=length;
                Vector3 wall=Vector3.zero;
                for(int i=0;i<n;i++)
                {
                    var hit=floorHits[i];
                    if(hit.distance<=0 || hit.distance>stop+.005f || hit.normal.y>.65f ||
                        hit.collider.bounds.max.y<=stepTop || !SolidForFlock(hit.collider)) continue;
                    var side=Vector3.ProjectOnPlane(hit.normal,Vector3.up).normalized;
                    if(Vector3.Dot(direction,side)>=-.0001f) continue;
                    wall=side;
                    stop=Mathf.Max(0,hit.distance-.005f);
                }
                if(wall==Vector3.zero) break;
                from+=direction*stop;
                to=from+Vector3.ProjectOnPlane(to-from,wall);
            }
            // Sweeps cannot detect an initial overlap after growth or a respawn.
            flockProbe.radius=clearance;
            for(int pass=0;pass<4;pass++)
            {
                int n=Physics.OverlapSphereNonAlloc(to,clearance,flockOverlaps,
                    flockCollisionMask,QueryTriggerInteraction.Ignore);
                bool moved=false;
                for(int i=0;i<n;i++)
                {
                    var shape=flockOverlaps[i];
                    if(shape.bounds.max.y<=stepTop || !SolidForFlock(shape)) continue;
                    Vector3 normal=Vector3.zero;
                    float depth=0;
                    if(shape is BoxCollider || shape is SphereCollider || shape is CapsuleCollider)
                    {
                        var separation=to-shape.ClosestPoint(to);
                        float length=separation.magnitude;
                        if(length>=clearance) continue;
                        if(length>.0001f)
                        {
                            normal=separation/length;
                            depth=clearance-length;
                        }
                    }
                    if(depth==0)
                    {
                        // PhysX needs an active shape when the center is already inside a solid.
                        flockProbe.enabled=true;
                        bool penetrates=Physics.ComputePenetration(flockProbe,to,Quaternion.identity,shape,
                            shape.transform.position,shape.transform.rotation,out normal,out depth);
                        flockProbe.enabled=false;
                        if(!penetrates) continue;
                    }
                    if(normal.y>.65f) continue;
                    Vector3 side=Vector3.ProjectOnPlane(normal,Vector3.up);
                    if(side.sqrMagnitude<.01f) continue;
                    to+=side*((depth+.003f)/side.sqrMagnitude);
                    moved=true;
                }
                if(!moved) break;
            }
            return to;
        }

        void GroundFlock(Vector3 feet, float spacing)
        {
            // Probe below the ball, not the character. Leave the entire arc of a jump alone.
            if (!player.IsGrounded) return;
            // A round footprint climbs the edge progressively instead of snapping to its top.
            float tread=radius;
            Vector3 origin = new Vector3(flockCenter.x,Mathf.Max(feet.y,flockCenter.y-radius)+.45f+tread,flockCenter.z);
            int hits = Physics.SphereCastNonAlloc(origin,tread,Vector3.down,floorHits,1.25f,
                flockCollisionMask,QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Vector3 normal = Vector3.up;
            for (int i=0;i<hits;i++)
            {
                var hit = floorHits[i];
                if (hit.distance<=0 || hit.distance>=nearest || hit.normal.y<.3f || !SolidForFlock(hit.collider)) continue;
                if (hit.normal.y<.65f && hit.collider.bounds.max.y>feet.y+RollOverHeight) continue;
                nearest = hit.distance;
                normal = hit.collider.bounds.max.y<=feet.y+RollOverHeight ? Vector3.up : hit.normal;
            }
            if (float.IsInfinity(nearest)) return;

            // Only test meshes whose enclosing sphere can reach below the current lowest point.
            Vector3 down = Quaternion.Inverse(ball.rotation) * -normal;
            float lowest = float.NegativeInfinity;
            for (int i=0;i<visibleWool;i++)
                lowest=Mathf.Max(lowest,Vector3.Dot(surface[i],down)*spacing);
            for (int i=0;i<visibleWool;i++)
            {
                float center = Vector3.Dot(surface[i],down)*spacing;
                if (center+sheepExtent<=lowest) continue;
                Vector3 axis = inversePose[i]*down;
                float extent=0;
                foreach (var v in contactVertices) extent=Mathf.Max(extent,Vector3.Dot(axis,v));
                lowest=Mathf.Max(lowest,center+extent*ShellSize);
            }
            var position=flockCenter;
            position.y=origin.y-nearest+(lowest-tread-.002f)/normal.y;
            ball.position=position;
        }

        float LayoutFlockShell(int count,float oldRadius)
        {
            float size = ShellSize;
            float coverage = radius / size;
            int density = Mathf.Clamp(Mathf.CeilToInt(ShellLimit * .04f * coverage * coverage),1,ShellLimit);
            int wanted = Mathf.Min(count, density);
            bool layoutChanged = oldRadius != radius || visibleWool != wanted;
            while (visibleWool>wanted) wool[--visibleWool].gameObject.SetActive(false);
            int previous = visibleWool;
            while (visibleWool<wanted)
            {
                int index=visibleWool++;
                if (!wool[index]) wool[index]=ShellPart(ball);
                else wool[index].gameObject.SetActive(true);
            }
            // Beyond the model budget, turn one distributed group per sheep.
            // Derive poses from the count so losses and pooled parts restore them exactly.
            int extra = Mathf.Max(0, count - ShellLimit);
            const int groups = 12;
            for (int i = extra == shellExtra ? previous : 0; i < wanted; i++)
            {
                int offset = i % groups;
                int turns = (extra + offset) / groups;
                if (i < previous && turns == (shellExtra + offset) / groups) continue;
                wool[i].localRotation = Quaternion.FromToRotation(Vector3.up, surface[i])
                    * Quaternion.Euler(0, i*137.5f + (turns % 8)*45f, 0)
                    * Quaternion.Euler(i%3==0 ? 55 : -52, 0, 0);
                inversePose[i] = Quaternion.Inverse(wool[i].localRotation);
            }
            shellExtra = extra;
            float distance = wanted == 1 ? 0 : radius-size*.5f;
            if (layoutChanged)
            {
                float innerRadius = distance - size * .18f;
                woolCore.enabled = innerRadius > 0 && wanted >= 12;
                woolCore.transform.localScale = Vector3.one * (Mathf.Max(0, innerRadius) / woolCoreMeshRadius);
                for (int i=0;i<wanted;i++)
                {
                    wool[i].localScale = Vector3.one * size;
                    wool[i].localPosition = surface[i] * distance;
                }
            }
            return distance;
        }

        void EmitFlockPuffs(Vector3 contact, bool landing, float strength)
        {
            if (!feedbackBurst) return;
            int count = Mathf.RoundToInt((landing ? 18 : 10) * strength);
            float size = Mathf.Clamp(radius * .24f, .09f, .42f) * Mathf.Sqrt(strength);
            for (int i = 0; i < count; i++)
            {
                float angle = i * (2f * Mathf.PI / count);
                var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float speed = (landing ? 2.4f : 1.6f) * Mathf.Max(.55f, radius);
                feedbackBurst.Emit(new ParticleSystem.EmitParams
                {
                    position = contact + outward * (.72f * radius) + Vector3.up * (.5f * size),
                    velocity = outward * speed + Vector3.up * (landing ? .65f : 1.25f),
                    startColor = new Color(1f, .96f, .83f),
                    startSize = i % 2 == 0 ? size : size * .65f,
                    startLifetime = landing ? .34f : .24f
                }, 1);
            }
        }

        internal Transform SpeakerSheep(Transform stage)
        {
            var sheep = ShellPart(stage);
            sheep.name = "Speaker sheep";
            sheep.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return sheep;
        }

        const float SpinFlightSeconds = .55f;
        internal const float PortalOpen = .26f, PortalClose = .32f;
        Material slotPortal;
        Mesh portalQuad;
        MaterialPropertyBlock portalProps;
        float portalSplit, portalClock;
        sealed class SlotWave
        {
            internal const int VisibleLimit = 36;
            // The in-flight samples wrap as sheep leave. Reserve one extra slot for the last sheep.
            private (int id, float size)[] departures;
            internal float DepartureSize(int index, int stride, float size)
            {
                departures ??= new (int, float)[VisibleLimit + 2];
                int slot = index == -Delta - 1 ? VisibleLimit + 1 : index / stride % (VisibleLimit + 1);
                ref var sample = ref departures[slot];
                if (sample.id != index + 1) sample = (index + 1, size);
                return sample.size;
            }

            internal int Delta, Lane;
            internal float Age;
            // Keep the original last arrival. Overlap more flights within that window.
            int Count => Mathf.Abs(Delta);
            internal float End => .32f + (Count-1)*(.85f / Count + .00065f);
            internal float Flight => Mathf.Min(SpinFlightSeconds, End);
            internal float Interval => Count == 1 ? End : (End - Flight) / (Count - 1);

            // Gains touch the shell at arrival, losses at takeoff.
            internal int Pending
            {
                get
                {
                    float elapsed = Age - (Delta > 0 ? Flight : 0f);
                    int crossed = Mathf.Max(0, Mathf.FloorToInt(elapsed / Interval) + 1);
                    int left = Mathf.Max(0, Mathf.Abs(Delta) - crossed);
                    return Delta > 0 ? left : -left;
                }
            }
        }

        readonly List<SlotWave> slotWaves = new();
        readonly Matrix4x4[] slotBatch = new Matrix4x4[500];
        int animatedLoss, lastSettledCount;

        internal void FlySlotSheep(int delta, int lane)
        {
            if (delta == 0) return;
            SignalFlockGift(delta < 0);
            if (!slotPortal)
            {
                slotPortal = new Material(Resources.Load<Shader>("ToyDash/SlotPortal"));
                portalQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                portalProps = new MaterialPropertyBlock();
            }
            if (slotWaves.Count == 0) portalSplit = 0;
            slotWaves.Add(new SlotWave { Delta = delta, Lane = lane, Age = -PortalOpen });
            if (delta < 0) animatedLoss -= delta;
        }

        internal const float SpinHeight = .809f, SpinSpacing = .32f;
        // Only evaluate sheep currently in flight.
        void DrawSlotWaves(float dt)
        {
            if ((slotWaves.Count == 0 && !disco) || !view || !ball) return;
            var cameraTransform = view.transform;
            var center = ball.position;
            if (!ball.gameObject.activeSelf)
            {
                // An empty flock has no live pivot until the first model arrives.
                var forwardOnGround = Vector3.ProjectOnPlane(player.RocketVisuals.forward, Vector3.up).normalized;
                center = player.FootPosition + Vector3.up * (.5f * unitSize)
                    + forwardOnGround * (playerCapsule.bounds.extents.x + .5f * unitSize + flockGap);
            }
            if (disco) disco.DrawSpeakerSheep(center, radius);
            portalClock += dt;
            if (slotWaves.Count == 0) return;
            float depth = Mathf.Max(unitSize, Vector3.Dot(center-cameraTransform.position, cameraTransform.forward));
            var right = cameraTransform.right;
            var up = cameraTransform.up;
            var forward = cameraTransform.forward;
            float portalDepth = Mathf.Max(view.nearClipPlane*2,depth);
            float gain = 0, loss = 0;
            foreach (var wave in slotWaves)
            {
                float open = Mathf.Clamp01(1+wave.Age/PortalOpen);
                float close = Mathf.Clamp01(1+(wave.End-wave.Age)/PortalClose);
                float strength = (1-(1-open)*(1-open))*Mathf.SmoothStep(0,1,close);
                if (wave.Delta > 0) gain = Mathf.Max(gain,strength);
                else loss = Mathf.Max(loss,strength);
            }
            float height = SpinHeight;
            Vector3 sky = view.ViewportToWorldPoint(new Vector3(.5f,height,portalDepth));
            float span = Vector3.Distance(sky,view.ViewportToWorldPoint(new Vector3(.5f,height-.5f,portalDepth)))
                * Mathf.Min(1f,view.aspect);
            portalSplit = Mathf.MoveTowards(portalSplit,Mathf.Min(gain,loss),dt*6);
            Vector3 offset = right*(span*.15f*portalSplit);
            float extent = span*(.39f-.15f*portalSplit);
            Vector3 Mouth(int lane,float direction) =>
                sky + right*(span*SpinSpacing*lane) - offset*direction;
            void DrawPortal(float strength, float direction, int lane)
            {
                if (strength <= 0) return;
                portalProps.SetVector("_Flow",new Vector4(portalClock,direction,strength,1));
                var settings = new RenderParams(slotPortal) { camera=view, matProps=portalProps,
                    shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off,
                    lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off };
                Vector3 origin = Mouth(lane,direction);
                var matrix = Matrix4x4.TRS(origin,cameraTransform.rotation,
                    Vector3.one*(2*extent*strength));
                Graphics.RenderMesh(settings,portalQuad,0,matrix);
                // A single camera-facing strip per stream, behind the flying sheep.
                Vector3 target = center + up*radius*.55f;
                Vector3 axis = Vector3.ProjectOnPlane(origin-target,forward);
                if (axis.sqrMagnitude < .001f) return;
                portalProps.SetVector("_Flow",new Vector4(portalClock,direction,strength,2));
                var strip = Matrix4x4.TRS(origin-axis*.5f+forward*.03f,
                    Quaternion.LookRotation(forward,axis),new Vector3(extent*2.35f,axis.magnitude,1));
                Graphics.RenderMesh(settings,portalQuad,0,strip);
            }
            for (int lane = -1; lane <= 1; lane++)
            {
                DrawPortal(gain,1,lane);
                DrawPortal(loss,-1,lane);
            }
            var draw = new RenderParams(ShellSurface) { camera = view,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off };
            bool instanced = SystemInfo.supportsInstancing;
            if (instanced) ShellSurface.enableInstancing = true;
            int used = 0;
            for (int w = slotWaves.Count-1; w >= 0; w--)
            {
                var wave = slotWaves[w];
                float flight = wave.Flight;
                int total = Mathf.Abs(wave.Delta);
                float interval = wave.Interval;
                // Sample dense streams at fixed indices so models never pop between frames.
                // The full wave still drives the count, including the last arrival.
                int stride = Mathf.Max(1, Mathf.CeilToInt(flight / (interval * SlotWave.VisibleLimit)));
                float age = wave.Age;
                wave.Age += dt;
                if (age >= wave.End+PortalClose) { slotWaves.RemoveAt(w); continue; }
                if (age < 0) continue;
                int first = Mathf.Max(0, Mathf.CeilToInt((age-flight)/interval));
                if (first >= total) continue;
                int end = Mathf.Min(total, Mathf.FloorToInt(age/interval)+1);
                float direction = wave.Delta > 0 ? 1 : -1;
                // Let full-size models cross behind the dark core at its lower edge.
                for (int j = first; j < end; j++)
                {
                    if (j % stride != 0 && j != total-1) continue;
                    float sheepSize = wave.Delta < 0 ? wave.DepartureSize(j, stride, ShellSize) : portalSheepSize;
                    // Distribute visible models, even when the sampling stride is divisible by three.
                    int lane = (j / stride + wave.Lane) % 3 - 1;
                    Vector3 mouth = Mouth(lane,direction) - up * (sheepSize * .56f);
                    Vector3 intoPortal = view.orthographic ? forward : (mouth-cameraTransform.position).normalized;
                    mouth += intoPortal * sheepSize;
                    float t = Mathf.Clamp01((age-j*interval)/flight);
                    float p = wave.Delta > 0 ? 1-t : t;
                    float seed = j/(float)stride + wave.Lane*371.3f;
                    float x = Mathf.Repeat(seed*.618034f+.5f,1)*2-1;
                    float z = Mathf.Sin(seed*1.71f);
                    Vector3 rim = center + (right*x + up*.64f - forward*.54f).normalized*radius*.91f;
                    float angle = p*7.8f + seed*2.4f + portalClock*direction*4.2f;
                    float width = extent*(.75f+.32f*z)*Mathf.Sin(p*Mathf.PI);
                    Vector3 coil = right*Mathf.Cos(angle) + (up*.36f-forward*.72f)*Mathf.Sin(angle);
                    Vector3 pos = Vector3.Lerp(rim,mouth,p) + coil*width;
                    var rot = cameraTransform.rotation * Quaternion.Euler(18*z,180+65*x,75f*p*z);
                    var matrix = Matrix4x4.TRS(pos,rot,Vector3.one*sheepSize);
                    if (!instanced) { Graphics.RenderMesh(draw,shellMesh,0,matrix); continue; }
                    slotBatch[used++] = matrix;
                    if (used < slotBatch.Length) continue;
                    Graphics.RenderMeshInstanced(draw,shellMesh,0,slotBatch,used);
                    used = 0;
                }
            }
            if (used > 0) Graphics.RenderMeshInstanced(draw,shellMesh,0,slotBatch,used);
        }

        void UpdateRollingFlock()
        {
            flockTravel = Vector3.zero;
            if (Round.Status == RoundStatus.Paused) { DrawSlotWaves(0); return; }
            RestoreDryerPoses();
            if (!shepherdPose) shepherdPose = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (shepherdPose) shepherdPose.PushingFlock = Round.Status == RoundStatus.Playing && Round.FlockCount > 0 && !MiniGame;
            if (Round.Status != RoundStatus.Playing)
            {
                if (slotWaves.Count > 0 || (ball && (ball.gameObject.activeSelf || lastCount!=0))) ResetRollingFlock();
                return;
            }
            var feet = player.FootPosition;
            int count = Round.FlockCount;
            // Only settled losses can spawn ordinary drops. Slot models are drawn separately.
            int loss = Mathf.Max(0,lastSettledCount - count) - animatedLoss;
            lastSettledCount = count;
            bool spinContact = false;
            foreach (var wave in slotWaves)
            {
                count -= wave.Pending;
                float contact = wave.Age - (wave.Delta > 0 ? wave.Flight : 0);
                if (contact >= 0 && contact <= wave.End-wave.Flight+Time.deltaTime)
                    spinContact = true;
            }
            count = Mathf.Max(0, count);
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            if (!ball && sheepModel && wildModelMaterial) BuildShell();
            if (!ball) return;
            float target = FlockRadius(count);
            float initial = unitSize*.5f;
            float dt = Time.deltaTime;
            trainBallAge += dt;
            float oldRadius = radius;
            animatedLoss = 0;
            if (!vacuumRoot && !suppressWolfBurst && !trainLoss && loss > 0)
                SpawnFlockDrops(Mathf.Min(12, loss));
            trainLoss = false;
            suppressWolfBurst = false;
            if (count <= 0) baseRadius = 0;
            else baseRadius = lastCount <= 0 ? target : Mathf.MoveTowards(baseRadius,target,dt*Mathf.Max(height*2, MaxFlockRadius / 1.5f));
            radius = count <= 0 ? 0 : Mathf.Min(MaxFlockRadius, initial + (baseRadius-initial)*flockSizeMultiplier);
            // Keep the close framing for small flocks and pull back with the growing shell.
            float zoomFraction=Mathf.Pow(Mathf.InverseLerp(1,SheepRound.MaxSheep,count),.42f);
            float cameraRadius=count<=0 ? 0 : initial+(height*CameraMaxRadiusInHeights-initial)*zoomFraction*flockSizeMultiplier;
            cameraRadius=Mathf.Max(cameraRadius,radius);
            float largeBall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(height,2.6f*height,cameraRadius));
            // Ocean World runs on the field. Keep the regular flock camera through its queue and run.
            bool followFlock = !usingClaw && !autoEnterClaw && !RocketViewActive;
            if (orbit) orbit.FlockLift = followFlock ? largeBall : 0f;
            if (orbit && followFlock)
            {
                float distance = cameraBaseDistance + cameraRadius * flockZoom * (1f + .32f * largeBall);
                bool wolfAttack = !marchFrame && namedSheep.Count > 0;
                if (wolfAttack)
                {
                    float wolfSize = 1;
                    foreach (var wolf in namedSheep)
                    {
                        wolfSize = Mathf.Max(wolfSize,wolf.WolfSize);
                        // Leave room for the near half of the fire wolf's orbit and its trailing cape.
                        if (wolf.WolfTier == 1) distance = Mathf.Max(distance,9.3f + cameraRadius);
                    }
                    distance = Mathf.Max(distance, 3.55f * wolfSize + .50f * cameraRadius);
                }
                float zoom = wolfAttack ? Mathf.Max(flockZoomSpeed, 6f) : flockZoomSpeed;
                orbit.DistanceOverride = Mathf.Lerp(orbit.DistanceOverride, distance, 1-Mathf.Exp(-zoom*dt));
            }
            // Keep the score and shell layout current without covering the claw camera.
            ball.gameObject.SetActive(count > 0 && !usingClaw);
            bool canJump = ball.gameObject.activeSelf && !MiniGame && !RocketViewActive;
            bool slipping = canJump && player.BananaAirborne;
            bool slipStart = slipping && !bananaRolling;
            bool slipLanding = canJump && bananaRolling && !slipping && player.BananaSlowRemaining > 0f;
            if (slipStart)
            {
                bananaRollAxis = player.RocketVisuals.right;
                bananaRollPhase = 0f;
            }
            bananaRolling = slipping;
            bool takeoff = slipStart || (canJump && !slipping && player.JumpedThisFrame);
            bool landing = slipLanding || (canJump && !slipping && flockJumping && player.IsGrounded && !takeoff);
            flockJumping = canJump && !slipping && (takeoff || (flockJumping && !landing));
            if (takeoff) woolVelocity = -5f;
            if (landing) woolVelocity = 6.5f;
            bool clawHit = clawGainFrame == Time.frameCount;
            if (clawHit)
            {
                flockCatchTime = actionTime;
                catchImpulsePending = true;
            }
            float strength = !clawHit && naturalCatch && !spinContact && slotWaves.Count == 0 ? CatchStrength : 1f;
            naturalCatch = false;
            bool caught = catchImpulsePending && ball.gameObject.activeSelf;
            catchImpulsePending = false;
            if (caught && !takeoff && !landing) woolVelocity = 7.5f * strength;
            // A softer spring decay gives the catch a second, smaller rebound.
            bool catchBounce = actionTime - flockCatchTime < .46f;
            float damping = catchBounce ? 10f : 16f;
            float stepTime = Mathf.Min(dt,.05f);
            for (int n=0;n<4;n++)
            {
                woolVelocity -= (540*woolBounce+damping*woolVelocity)*stepTime*.25f;
                woolBounce = Mathf.Clamp(woolBounce+woolVelocity*stepTime*.25f,
                    catchBounce ? -.18f : -.14f, catchBounce ? .24f : .18f);
            }
            if (!ball.gameObject.activeSelf && woolNova) woolNova.gameObject.SetActive(false);
            if (orbit) orbit.VisibleFlock = Vector4.zero;
            player.FlockPivotDistance = 0;
            Vector3 framing = followFlock ? Vector3.up * cameraHeightOffset : Vector3.zero;
            if (count>0)
            {
                var forward = Vector3.ProjectOnPlane(player.RocketVisuals.forward,Vector3.up).normalized;
                var center = feet + Vector3.up * radius;
                float offset = radius + playerCapsule.bounds.extents.x;
                // Small flocks sit below the palms. Bring them in as the contact point
                // moves up their surface, then follow the lower hemisphere of large flocks.
                float bodyHeight = playerCapsule.bounds.size.y;
                float below = radius - .62f*bodyHeight;
                offset -= Mathf.Min(.23f*unitSize,.16f*bodyHeight)*Mathf.InverseLerp(0,.18f*bodyHeight,-below);
                if (below > 0)
                {
                    float lateral = .14f*bodyHeight;
                    float reach = Mathf.Sqrt(Mathf.Max(0,radius*radius-below*below-lateral*lateral));
                    // The irregular wool surface sits inside the nominal sphere.
                    float inset = Mathf.Min(unitSize*.16f, below*.15f);
                    offset = Mathf.Min(offset,reach + .28f*bodyHeight - inset);
                }
                offset = Mathf.Max(playerCapsule.bounds.extents.x,offset+flockGap);
                if (followFlock)
                {
                    if (!MiniGame) player.FlockPivotDistance = offset;
                    float cameraOffset = Mathf.Min(offset, cameraRadius + playerCapsule.bounds.extents.x);
                    framing += forward * (cameraOffset*(flockForwardFocus + .25f*largeBall))
                        + Vector3.up*(cameraRadius*flockVerticalFocus);
                }
                Vector3 previous = flockCenter;
                flockCenter = center + forward*offset;
                if (!MiniGame && !RocketViewActive && playerCapsule.enabled)
                {
                    float clearance=radius-ShellSize*.5f+sheepExtent;
                    var desired=flockCenter;
                    var start=lastCount<=0 || (previous-desired).sqrMagnitude>64 ? center : previous;
                    float support = RampSupport(feet,desired,clearance,out float lift);
                    desired.y += support - feet.y + lift;
                    var resolved=StopAtWalls(start,desired,clearance,support);
                    var correction=resolved-desired;
                    if(correction.sqrMagnitude>.000001f)
                    {
                        // Keep the shepherd behind the ball instead of retracting it into her body.
                        if(player.IsGrounded) correction.y=-.002f;
                        playerCapsule.Move(correction);
                        feet=player.FootPosition;
                    }
                    flockCenter=resolved;
                }
                palmSquash.localRotation = Quaternion.identity;
                palmSquash.localScale = Vector3.one;
                ball.position = flockCenter;
                Vector3 step = Vector3.ProjectOnPlane(flockCenter-previous,Vector3.up);
                // Roll by arc length. Allow long sprint frames, but ignore teleport jumps.
                float continuousStep = Mathf.Max(2f,player.SprintSpeed*dt*1.5f);
                if (lastCount>0 && step.sqrMagnitude<continuousStep*continuousStep)
                {
                    if (step.sqrMagnitude > dt*dt*.25f) flockTravel = step.normalized;
                    ball.Rotate(Vector3.Cross(Vector3.up,step),.16f*step.magnitude/radius*Mathf.Rad2Deg,Space.World);
                }
                if (slipping || slipLanding)
                {
                    // The motor clears BananaFlip on contact. Finish the last increment on landing.
                    float phase = slipLanding ? 1f : player.BananaFlip;
                    ball.Rotate(bananaRollAxis, (phase - bananaRollPhase) * 360f, Space.World);
                    bananaRollPhase = phase;
                }
                if(lavaSpin<1f)
                {
                    float next=Mathf.Max(lavaSpin,player.LavaPhase);
                    // Front-load the tumble and slow it approaching the ground.
                    ball.Rotate(lavaSpinAxis,430f*(next-lavaSpin)*(2f-next-lavaSpin),Space.World);
                    lavaSpin=next;
                }
                float distance = LayoutFlockShell(count,oldRadius);
                float flight = Mathf.Clamp01((trainBallAge - .07f) / trainBallDuration);
                if (flight > trainBallPhase)
                {
                    ball.Rotate(trainBallAxis, (flight - trainBallPhase) * trainBallDegrees, Space.World);
                    trainBallPhase = flight;
                }
                GroundFlock(feet,distance);
                // Keep the squash axis vertical as the inner shell rolls.
                var grounded = ball.position;
                palmSquash.position = grounded - Vector3.up * radius;
                if (takeoff || landing || caught) EmitFlockPuffs(palmSquash.position, landing || caught, landing || takeoff ? 1f : strength);
                ball.position = grounded;
                palmSquash.localScale = PalmScale(actionTime - lastPalmHit);
                float sinceHit = actionTime - lambImpact;
                if (sinceHit < .42f)
                {
                    float bounce = lambStrength * Mathf.Exp(-6 * sinceHit) * Mathf.Cos(21 * sinceHit);
                    palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                        new Vector3(1 + .55f * bounce, 1 - bounce, 1 + .55f * bounce));
                }
                float bounceScale = spinContact ? 2f : 1f;
                float squashAmount = woolBounce * bounceScale;
                palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                    new Vector3(1+squashAmount*.65f,1-squashAmount,1+squashAmount*.65f));
                // Scale about the ground contact without moving the camera or collision probe.
                sizePulse = Mathf.MoveTowards(sizePulse, 0f, dt * .25f);
                bool gain = count > lastCount && !(usingClaw && cycle > 0 && !closed);
                if (clawHit) sizePulse = .09f;
                else if (gain || count < lastCount)
                    sizePulse = lastCount == 0 ? 0f : count > lastCount ? .045f * strength : -.045f;
                palmSquash.localScale *= 1f + sizePulse*bounceScale;
                bool slotOut = slotWaves.Count > 0 && count < lastCount;
                if (ball.gameObject.activeSelf && (clawHit || ((gain || slotOut || spinContact) && Time.time >= nextGainPulse)))
                {
                    bool streaming = slotWaves.Count > 0 || (disco && disco.Streaming);
                    nextGainPulse = Time.time + (streaming ? .14f : .34f + .55f * (1f - strength));
                    gainDuration = streaming ? .19f : .52f;
                    gainStart = Time.time;
                    if (!woolNova) woolNova = MirrorBurst.CreateAura(palmSquash, true);
                    if (woolNova)
                    {
                        woolNova.GetComponent<EchoAuraOwner>().paint.SetFloat("_Intensity", strength);
                        woolNova.gameObject.SetActive(true);
                    }
                    if (!catchBounce && !takeoff && !landing)
                        woolVelocity = slotOut ? 5f : -strength * Mathf.Min(6f, 4f + .45f*(count-lastCount));
                    if (view && feedbackBurst)
                    {
                        var cameraTransform = view.transform;
                        int sparks = spinContact ? 18 : streaming ? 10 : Mathf.RoundToInt(20 * strength);
                        for (int j = 0; j < sparks; j++)
                        {
                            float angle = j * 2f * Mathf.PI / sparks + (streaming ? portalClock * 6f : 0f);
                            var ray = cameraTransform.right*Mathf.Cos(angle) + cameraTransform.up*Mathf.Sin(angle);
                            EmitActionBurst(ball.position + (ray*.94f-cameraTransform.forward*.38f)*radius,
                                j%2 == 0 ? Color.white : slotOut ? new Color(.93f,.18f,1) : new Color(1,.77f,.14f), 1,
                                ray*(spinContact ? 3.8f : 2f) + Vector3.up, Mathf.Clamp(radius*.14f,.1f,.36f) * Mathf.Sqrt(strength), .36f);
                        }
                    }
                }
                if (woolNova && woolNova.gameObject.activeSelf)
                {
                    float phase = (Time.time - gainStart) / gainDuration;
                    if (phase >= 1 || !view) woolNova.gameObject.SetActive(false);
                    else
                    {
                        woolNova.position = ball.position + (view.transform.position-ball.position).normalized * radius;
                        woolNova.localScale = Vector3.one * radius * 3.6f;
                        woolNova.GetComponent<EchoAuraOwner>().paint.SetFloat("_Phase", phase);
                    }
                }
                ApplyCourierSlam();
                if (footSquashAge < .42f)
                {
                    // Compress on impact, overshoot once, then settle before the next kick.
                    float rebound = Mathf.Max(0f, footSquashAge - .045f);
                    float press = .52f * Mathf.Exp(-7.5f * rebound) * Mathf.Cos(20f * rebound);
                    float spread = 1f / Mathf.Sqrt(1f - press);
                    var shape = Vector3.one * spread + footSquashAxis * (1f - press - spread);
                    palmSquash.localScale = Vector3.Scale(palmSquash.localScale, shape);
                }
                if (trainBallAge < trainBallDuration + .38f)
                {
                    float landingAge = Mathf.Max(0, trainBallAge - .07f - trainBallDuration);
                    float squash = .51f * Mathf.Exp(-10f * trainBallAge) * Mathf.Cos(22f * trainBallAge);
                    if (flight >= 1f)
                        squash += .29f * Mathf.Exp(-12f * landingAge) * Mathf.Cos(27f * landingAge);
                    float width = 1f / Mathf.Sqrt(1f - squash);
                    palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                        new Vector3(width, 1f - squash, width));
                    palmSquash.position += Vector3.up * (4f * flight * (1f - flight) *
                        Mathf.Clamp(radius * .85f, .42f, 1.6f));
                }
                if (orbit && followFlock)
                {
                    var p = ball.position;
                    orbit.VisibleFlock = new Vector4(p.x, p.y, p.z, radius);
                }
                if (shellMaterial)
                {
                    var bounds = playerCapsule.bounds;
                    var centerPoint = bounds.center;
                    if (player.StarBoostActive) UpdateFlockStar();
                    shellMaterial.SetVector(ShepherdProperty, new Vector4(centerPoint.x, centerPoint.y, centerPoint.z, bounds.size.y));
                }
                // Keep wall clearance. Only push away from wool when the cutaway shader is unavailable.

                if (orbit && followFlock)
                    orbit.ProtectFlockView(ball.position, shellMaterial ? 0f : distance + sheepExtent);
            }
            else if (orbit) orbit.ProtectFlockView(Vector3.zero, 0f);
            footSquashAge += dt;
            if(lavaDrops>0)
            {
                lavaDropDelay-=dt;
                while(lavaDrops>0 && lavaDropDelay<=0)
                {
                    if(!HasContactBall) { lavaDrops=0; break; }
                    ShedLavaSheep(lavaDrops--,false);
                    lavaDropDelay+=.032f;
                }
            }
            TickBurst(dt);
            DrawSlotWaves(dt);
            DrawDryerFlock();
            // Leave room above a leaping wolf for its crown and sponsor.
            if (!marchFrame && namedSheep.Count > 0 && followFlock)
                {
                float extra = 0;
                foreach (var wolf in namedSheep) extra = Mathf.Max(extra,wolf.WolfSize-1);
                framing += Vector3.up * (Mathf.Lerp(.54f, .22f, Mathf.Clamp01(cameraRadius)) + extra*.86f);
            }
            if (orbit) orbit.FlockFocus = Vector3.Lerp(orbit.FlockFocus,framing,1-Mathf.Exp(-7*dt));
            lastCount = count;
        }

        float trainBallAge = float.PositiveInfinity, trainBallPhase = 1f, trainBallDuration = .65f, trainBallDegrees;
        bool trainLoss;
        Vector3 trainBallAxis;

        // Keep small flocks at the usual speed and scale horizontal travel with the visible ball.
        float TrainPushSpeed => ball && ball.gameObject.activeInHierarchy
            ? Mathf.Lerp(6f, 15f, Mathf.InverseLerp(2f, MaxFlockRadius, radius))
            : 6f;

        void StrikeTrainBall(Express train, Vector3 direction)
        {
            if (!ball || !ball.gameObject.activeSelf || radius <= 0) return;
            train.HitBall = true;
            trainBallAge = trainBallPhase = 0;
            trainBallDuration = train.Finale ? .98f : .65f;
            trainBallDegrees = train.Finale ? 720f : 360f;
            trainBallAxis = Vector3.Cross(Vector3.up, direction).normalized;
            EmitActionBurst(ball.position - direction * radius, Color.yellow, train.Finale ? 42 : 24, -direction * 3f);
            SpawnFlockDrops(train.Finale ? 40 : 15, direction);
        }

        struct LooseWool
        {
            internal Transform Part;
            internal LineRenderer PalmTrail;
            internal Vector3 Origin, Travel;
            internal float Age, Flight, Lift, PalmSide, Size;
        }
        readonly LooseWool[] burst = new LooseWool[140];
        int nextPart;
        bool suppressWolfBurst;
#if UNITY_EDITOR
        public void LabBlockRepeatHits() => starGuardUntil = actionTime + 1.5f;
        public int ActiveWolfDrops => System.Array.FindAll(burst, b =>
            b.Part && b.Part.gameObject.activeSelf).Length;
#endif

        float flockCatchTime = float.NegativeInfinity;
        bool catchImpulsePending;

        void ShowFlockCatch(Vector3 position)
        {
            naturalCatch = true;
            float strength = CatchStrength;
            if (actionTime < nextCatchGlint) return;
            nextCatchGlint = actionTime + .22f * (1f - strength);
            ShowFlockCatchAt(position + Vector3.up * .85f, strength);
        }

        void ShowFlockCatchAt(Vector3 origin, float strength = 1f)
        {
            // Let the first squash read even when several sheep join together.
            if (actionTime - flockCatchTime >= .14f + .4f * (1f - strength))
            {
                flockCatchTime = actionTime;
                catchImpulsePending = true;
            }
            var right = view ? view.transform.right : Vector3.right;
            var up = view ? view.transform.up : Vector3.up;
            // Spread in the camera plane so the glints stay visible from above.
            int glints = 2 * Mathf.RoundToInt(6 * strength);
            for (int i = 0; i < glints; i++)
            {
                float angle = i * 2f * Mathf.PI / glints;
                var ray = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                bool gold = i % 2 == 0;
                feedbackBurst.Emit(new ParticleSystem.EmitParams {
                    position = origin + ray * .16f,
                    velocity = ray * (gold ? 3.6f : 2.4f) + Vector3.up * 1.3f,
                    startColor = gold ? new Color(1f, .76f, .12f) : Color.white,
                    startSize = (gold ? .29f : .19f) * Mathf.Sqrt(strength),
                    startLifetime = .36f
                }, 1);
            }
        }

        float footSquashAge = float.PositiveInfinity;
        Vector3 footSquashAxis;

        void ScatterKickedWool(int hit, Vector3 feet)
        {
            bool kick = IsOwnerKick(hit);
            bool finale = hit == FootHits.Length;
            var velocity = KickVelocity(hit);
            var axis = kick && hit != SkyKick ? Vector3.ProjectOnPlane(velocity, Vector3.up).normalized : Vector3.up;
            footSquashAxis = Vector3.Scale(axis, axis);
            footSquashAge = 0f;
            if (!ball || !shellMesh) return;

            // A dedicated burst per beat also works when there are no loose sheep nearby.
            var center = HasContactBall ? ball.position : feet + Vector3.up * .6f;
            float size = WorldGiftScale;
            float shell = HasContactBall ? radius : .5f;
            int amount = finale ? 40 : kick ? 28 : 14;
            var heading = kick ? Vector3.ProjectOnPlane(velocity, Vector3.up).normalized : ViewForward();
            for (int i = 0; i < amount; i++)
            {
                ref var bit = ref burst[nextPart++ % burst.Length];
                if (!bit.Part) bit.Part = ShellPart(transform);
                bit.Part.gameObject.SetActive(true);
                if (bit.PalmTrail) bit.PalmTrail.enabled = false;
                bit.PalmSide = bit.Age = 0f;
                float spread = (i * 11 % amount) / (amount - 1f);
                float power = Mathf.Repeat(i * .618034f + hit * .37f, 1f);
                float arc = kick && hit != SkyKick ? 150f : 350f;
                var dir = Quaternion.AngleAxis((spread - .5f) * arc, Vector3.up) * heading;
                bit.Origin = center + (dir * .86f + Vector3.up * .47f) * shell;
                bit.Size = ShellSize;
                bit.Flight = .95f + .42f * power;
                bit.Lift = (hit == SkyKick ? 8f : 3f) + size * (1.1f + 1.8f * power);
                float distance = (8f + 6f * size) * (.8f + .65f * power);
                bit.Travel = dir * distance + velocity * (.6f * bit.Flight) - Vector3.up * (1.45f * shell);
            }
        }

        float lavaSpin=1f, lavaDropDelay;
        Vector3 lavaSpinAxis;
        int lavaDrops;

        void StartLavaLoss(int lost)
        {
            animatedLoss+=lost;
            int shown=Mathf.Min(lost,20);
            lavaDrops=Round.FlockCount>0 ? Mathf.Min(13,shown/2+2) : 0;
            if(shown<=3) lavaDrops=0;
            lavaDropDelay=.055f;
            for(int i=0;i<shown-lavaDrops;i++) ShedLavaSheep(i,true);
        }

        void ShedLavaSheep(int index,bool blast)
        {
            // Find an actual visible wool model on the near hemisphere, then let go
            // in world space so the tumbling shell pulls away from the falling sheep.
            float seed=Mathf.Repeat((index+1)*.618034f,1f);
            float side=(index&1)==0 ? -1f : 1f;
            Vector3 outward=Quaternion.AngleAxis(side*(35+47*seed),Vector3.up)*-ViewForward();
            Vector3 desired=ball.InverseTransformDirection(outward+Vector3.up*(blast ? .25f : -.48f));
            int best=0;
            float score=-2;
            for(int j=0;j<visibleWool;j++)
            {
                float dot=Vector3.Dot(surface[j],desired);
                if(dot>score) { best=j; score=dot; }
            }
            ref var bit=ref burst[nextPart++%burst.Length];
            if(!bit.Part) bit.Part=ShellPart(transform);
            if(bit.PalmTrail) bit.PalmTrail.enabled=false;
            bit.Part.gameObject.SetActive(true);
            bit.PalmSide=bit.Age=0f;
            bit.Size=ShellSize*1.22f;
            bit.Origin=visibleWool>0 ? wool[best].position : ball.position;
            float drop=Mathf.Max(0,bit.Origin.y-lavaFloor-bit.Size*.38f);
            float speed=blast ? 7f+6f*seed : 1.2f+3f*seed;
            const float gravity=27f;
            bit.Flight=(speed+Mathf.Sqrt(speed*speed+2*gravity*drop))/gravity;
            bit.Lift=gravity*bit.Flight*bit.Flight/8f;
            bit.Travel=outward*(1.6f+seed*1.8f+radius*.6f)-Vector3.up*drop;
        }

        void SpawnFlockDrops(int amount, Vector3 impulse = default, bool falling = false, float palmSide = 0f,
            bool banana = false, bool march = false)
        {
            if (!banana && palmSide == 0 && lastCount<=0 && Round.FlockCount<=0) return;
            for (int i=0;i<amount;i++)
            {
                ref var bit = ref burst[nextPart++ % burst.Length];
                if (!bit.Part) bit.Part=ShellPart(transform);
                bit.Part.gameObject.SetActive(true);
                bit.Age=bit.Flight=0;
                bit.Size = ShellSize;
                bit.Part.rotation=Quaternion.identity;
                bit.PalmSide = i == 0 ? palmSide : -palmSide;
                if (bit.PalmTrail) bit.PalmTrail.enabled = palmSide != 0;
                if (banana)
                {
                    // Clear the top of the flock, then fall past its silhouette on screen.
                    float side = view.WorldToViewportPoint(ball.position).x > .5f ? -1f : 1f;
                    bit.Origin = ball.position + Vector3.up * (radius + .35f * bit.Size);
                    bit.Flight = 1.4f;
                    // The shepherd jumps too. Keep the sheep above the rising flock at mid-flight.
                    bit.Lift = player.BananaJumpHeight + radius + 1.35f;
                    bit.Travel = view.transform.right * (side * (1.55f * radius + 1.4f))
                        - Vector3.up * (2f * radius + .35f * bit.Size);
                    continue;
                }
                if (palmSide != 0)
                {
                    if (!bit.PalmTrail)
                    {
                        var trail = bit.PalmTrail = PeelLine(bit.Part, 8, .1f, 0);
                        trail.useWorldSpace = true;
                        trail.startColor = new Color(1f, .96f, .72f, 1f);
                        trail.endColor = new Color(1f, .62f, .13f, 0f);
                    }
                    bit.PalmTrail.startWidth = bit.Size * .72f;
                    // Keep the exit relative to the screen even during camera shake.
                    var start = ball.position + (view.transform.right * (.5f * bit.PalmSide)
                        - view.transform.forward - Vector3.up * .55f) * radius;
                    bit.Origin = view.WorldToViewportPoint(start);
                    bit.Origin.z = Mathf.Max(view.nearClipPlane * 3f, bit.Origin.z);
                    bit.Flight = .68f;
                    continue;
                }
                var dir=Quaternion.Euler(0,137.5f*nextPart,0)*Vector3.forward;
                bit.Origin=ball.position+dir*radius*.7f;
                bit.Travel=dir*.68f+Vector3.up*.18f;
                if (march)
                {
                    float spread = (i*7%13)/12f;
                    bit.Size *= 1.35f;
                    bit.Origin = ball.position + (dir*.9f+Vector3.up*.25f)*radius;
                    bit.Flight = 1+spread*.8f;
                    bit.Lift = 5+spread*6;
                    bit.Travel = dir*(7+spread*8)-Vector3.up*radius*.7f;
                    if (impulse.sqrMagnitude>0)
                    {
                        // Carry some launch momentum, then peel away from the rising ball.
                        float height = .12f+.76f*Mathf.Repeat(i*.382f,1);
                        bit.Origin = ball.position + radius*(dir*Mathf.Sqrt(1-height*height)+Vector3.up*height);
                        bit.Size *= 1.2f;
                        bit.Flight = 1.32f+.54f*spread;
                        bit.Lift = 8+spread*6+impulse.y*.18f;
                        bit.Travel = (dir*(9+spread*5)+Vector3.ProjectOnPlane(impulse,Vector3.up)*.58f)*bit.Flight
                            -Vector3.up*(1+height)*radius;
                    }
                }
                else if (falling)
                {
                    bit.Origin = ball.position + (dir * .9f - Vector3.up * .44f) * radius;
                    bit.Flight = .65f;
                    bit.Lift = .85f;
                    bit.Travel = dir * 1.45f + Vector3.down * 3.6f;
                }
                else if (impulse != Vector3.zero)
                {
                    float spread = (i * 7 % 13) / 12f;
                    bit.Flight = .72f + spread * .43f;
                    bit.Lift = radius * .55f + 1.1f + spread * 1.7f;
                    bit.Origin += Vector3.up * radius * .32f;
                    bit.Travel = dir * (radius * .8f + 1.4f + spread * 2f)
                        + impulse * 1.45f - Vector3.up * radius;
                }
            }
        }

        Vector3 PalmFlightPoint(Vector3 origin, float side, float t)
        {
            float x = Mathf.Lerp(origin.x, side > 0 ? 1.18f : -.18f, t);
            float exit = Mathf.InverseLerp(.55f, 1f, t);
            x += side * .36f * exit * exit;
            float y = origin.y + .17f*t + .96f*t*(1f-t);
            return view.ViewportToWorldPoint(new Vector3(x, y, origin.z));
        }

        void TickBurst(float dt)
        {
            for (int i=0;i<burst.Length;i++)
            {
                ref var bit=ref burst[i];
                if (!bit.Part || !bit.Part.gameObject.activeSelf) continue;
                bit.Age+=dt;
                float t=Mathf.Clamp01(bit.Age/(bit.Flight > 0 ? bit.Flight : .36f));
                if (t>=1) { bit.Part.gameObject.SetActive(false); continue; }
                // Use the uncompressed shell size at release, even if later hits shrink the ball.
                bit.Part.localScale = Vector3.one * bit.Size * (1f - Mathf.SmoothStep(0, 1, (t - .75f) / .25f));
                if (bit.PalmSide != 0)
                {
                    if (!view) { bit.Part.gameObject.SetActive(false); continue; }
                    float side = bit.PalmSide;
                    bit.Part.position = PalmFlightPoint(bit.Origin, side, t);
                    bit.Part.rotation = view.transform.rotation * Quaternion.Euler(0, -90f*side, 0)
                        * Quaternion.Euler(540f*t, 0, 0);
                    // Sample the same arc in the current camera so shake cannot bend the trail.
                    var trail = bit.PalmTrail;
                    trail.SetPosition(0, bit.Part.position);
                    float tail = Mathf.Max(0, t - .23f);
                    for (int j = 1; j < trail.positionCount; j++)
                    {
                        float u = Mathf.Lerp(t, tail, (float)j / (trail.positionCount - 1));
                        trail.SetPosition(j, PalmFlightPoint(bit.Origin, side, u));
                    }
                    continue;
                }
                if (bit.Flight > 0)
                {
                    bit.Part.position = bit.Origin + bit.Travel * t + Vector3.up * (4f*t*(1f-t)*bit.Lift);
                    bit.Part.rotation = Quaternion.Euler(540f*t, i*137.5f, 360f*t);
                    continue;
                }
                bit.Part.position = Vector3.Lerp(bit.Origin,bit.Origin + bit.Travel,t)
                    + Vector3.up*(.52f*Mathf.Sin(t*Mathf.PI));
            }
        }

        const float SheepContactRadius = .12f;
        bool HasContactBall => ball && ball.gameObject.activeSelf && Round.FlockCount > 0;
        bool InBallHeight(float dy) => dy >= -radius-.08f && dy <= radius;

        // Measure alert distance from the same cylindrical boundary used for collection.
        bool TryBallThreat(Vector3 position, Vector3 feet, out Vector3 threat)
        {
            threat = feet;
            var delta = position - flockCenter;
            if (!InBallHeight(delta.y)) return false;
            delta.y = 0f;
            float reach = radius + SheepContactRadius;
            float gap = Mathf.Sqrt(delta.sqrMagnitude) - reach;
            if (gap > 0f && gap*gap >= Vector3.ProjectOnPlane(position-feet, Vector3.up).sqrMagnitude)
                return false;
            threat = position - delta.normalized * Mathf.Max(.01f, gap);
            return true;
        }

        bool TouchesBall(Vector3 position,bool collect,float targetRadius = SheepContactRadius, bool wolfBite = false)
        {
            if (!HasContactBall) return false;
            float reach = collect ? radius : playerCapsule.bounds.extents.x;
            // Wolves can bite the outer flock, retaining body reach for tiny balls.
            if (wolfBite) reach = Mathf.Max(reach, radius);
            var delta = position - flockCenter;
            return InBallHeight(delta.y) &&
                Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude <= (reach+targetRadius)*(reach+targetRadius)
                && (wolfBite && wolfNavigation.valid
                    ? WolfContactClear(flockCenter, position + Vector3.up * .16f)
                    : !Physics.Linecast(flockCenter,position+Vector3.up*.16f,flockCollisionMask,QueryTriggerInteraction.Ignore));
        }

    }
}
