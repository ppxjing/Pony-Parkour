using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Preserve the wool density of the five-height ball (480 * 6² / 5²).
        public const int ShellLimit = 691;
        const float MaxRadiusInHeights = 3f;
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

        float FlockRadius(int count, float maximum)
        {
            if (count <= 0) return 0;
            // Surplus protects the countdown. Leave up to 10% extra room for it.
            if (count > SheepRound.MaxSheep)
            {
                float extra = count - SheepRound.MaxSheep;
                return maximum * (1f + .1f * extra / (1250f + extra));
            }
            float fraction = Mathf.InverseLerp(1, SheepRound.MaxSheep, count);
            return Mathf.Lerp(unitSize*.5f, maximum, Mathf.Pow(fraction,.42f));
        }
        readonly Vector3[] surface = new Vector3[ShellLimit];
        readonly Quaternion[] inversePose = new Quaternion[ShellLimit];
        readonly RaycastHit[] floorHits = new RaycastHit[64];
        readonly Collider[] flockOverlaps = new Collider[64];
        SphereCollider flockProbe;
        Vector3[] contactVertices;
        float sheepExtent;
        Vector3 flockCenter;
        readonly Transform[] wool = new Transform[ShellLimit];

        Adventure.Player.ShepherdAnimator shepherdPose;
        Mesh shellMesh;
        Material shellMaterial;
        void UpdateFlockStar()
        {
            var p = ball.position;
            shellMaterial.SetVector("_StarBody", new Vector4(p.y - radius,
                .5f / Mathf.Max(.01f, radius), Mathf.Clamp01((actionTime - boostStarted) / .13f), p.x));
        }
        static readonly int ShepherdProperty = Shader.PropertyToID("_Shepherd");
        Transform ball, palmSquash;
        float nextGainPulse, gainStart;
        Transform woolNova;
        float radius, baseRadius, unitSize;
        int visibleWool, lastCount, shellExtra;
        float sizePulse;
        bool flockJumping;
        bool bananaRolling;
        float bananaRollPhase;
        Vector3 bananaRollAxis;

        void ResetRollingFlock()
        {
            slotWaves.Clear();
            slotLoss = 0;
            foreach(var b in airborne) if (b.Part) b.Part.gameObject.SetActive(false);
            for (int i=0;i<burst.Length;i++)
            {
                if (burst[i].Part) burst[i].Part.gameObject.SetActive(false);
            }
            if (ball) ball.gameObject.SetActive(false);
            if (orbit) orbit.VisibleFlock = Vector4.zero;
            trainBallAge = float.PositiveInfinity; trainBallPhase = 1f;
            radius = baseRadius = 0;
            flockCatchTime = float.NegativeInfinity;
            catchImpulsePending = false;
            trainLoss = false;
            bombLaunchFrame = -1;
            suppressWolfBurst = false;
            nextGainPulse = sizePulse = 0;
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
            for (int i=0;i<verts.Length;i++) verts[i] /= width;
            contactVertices = verts;
            foreach (var vertex in verts) sheepExtent = Mathf.Max(sheepExtent,vertex.magnitude*unitSize);
            shellMesh.vertices = verts;
            shellMesh.RecalculateBounds();
            shellMesh.RecalculateNormals();
            source.SetActive(false);
            DisposeCourierObject(source);
            ball = new GameObject("Rolling flock").transform;
            palmSquash = new GameObject("Flock squash").transform;
            palmSquash.SetParent(transform,false);
            ball.SetParent(palmSquash,false);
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

        Transform ShellPart(Transform parent)
        {
            var go = new GameObject("Wool",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = shellMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = parent == ball && shellMaterial ? shellMaterial : wildModelMaterial;
            go.transform.localScale = Vector3.one * unitSize;
            return go.transform;
        }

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
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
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
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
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
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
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
                lowest=Mathf.Max(lowest,center+extent*unitSize);
            }
            var position=flockCenter;
            position.y=origin.y-nearest+(lowest-tread-.002f)/normal.y;
            ball.position=position;
        }

        float LayoutFlockShell(int count,float maxRadius,float oldRadius,float initial)
        {
            int density = Mathf.Clamp(Mathf.CeilToInt(SheepRound.MaxSheep*baseRadius*baseRadius/(maxRadius*maxRadius)),1,ShellLimit);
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
            float distance = wanted == 1 ? 0 : radius-initial;
            if (layoutChanged)
            {
                for (int i=0;i<wanted;i++)
                    wool[i].localPosition = surface[i] * distance;
            }
            return distance;
        }

        void EmitFlockPuffs(Vector3 contact, bool landing)
        {
            if (!feedbackBurst) return;
            int count = landing ? 18 : 10;
            float size = Mathf.Clamp(radius * .24f, .09f, .42f);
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

        sealed class SlotWave
        {
            internal int Delta, Lane;
            internal float Age;
        }

        readonly List<SlotWave> slotWaves = new();
        readonly Matrix4x4[] slotBatch = new Matrix4x4[500];
        int slotLoss;

        internal void FlySlotSheep(int delta, int lane)
        {
            if (delta == 0) return;
            SignalFlockGift(delta < 0);
            slotWaves.Add(new SlotWave { Delta = delta, Lane = lane });
            if (delta < 0) slotLoss -= delta;
        }

        // A continuous stream per cabinet. Only evaluate sheep currently in flight.
        void DrawSlotWaves(float dt)
        {
            if (slotWaves.Count == 0 || !view || !ball) return;
            var cameraTransform = view.transform;
            var center = ball.position;
            float depth = Mathf.Max(unitSize, Vector3.Dot(center-cameraTransform.position, cameraTransform.forward));
            Vector3 sky = view.ViewportToWorldPoint(new Vector3(.5f,1.12f,depth));
            var right = cameraTransform.right;
            var up = cameraTransform.up;
            var forward = cameraTransform.forward;
            float halfWidth = Vector3.Distance(sky,view.ViewportToWorldPoint(new Vector3(1,1.12f,depth)));
            var draw = new RenderParams(wildModelMaterial) { camera = view,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off };
            bool instanced = SystemInfo.supportsInstancing;
            if (instanced) wildModelMaterial.enableInstancing = true;
            int used = 0;
            const float flight = .68f;
            for (int w = slotWaves.Count-1; w >= 0; w--)
            {
                var wave = slotWaves[w];
                int total = Mathf.Abs(wave.Delta);
                float interval = (.85f + total * .00065f) / total;
                // Keep individual silhouettes readable even on a triple jackpot.
                float density = Mathf.Min(total, flight / interval) * slotWaves.Count;
                float scale = Mathf.Min(unitSize, halfWidth * Mathf.Clamp(.96f / Mathf.Sqrt(density), .023f, .085f));
                float age = wave.Age;
                wave.Age += dt;
                int first = Mathf.Max(0, Mathf.CeilToInt((age-flight)/interval));
                if (first >= total) { slotWaves.RemoveAt(w); continue; }
                int end = Mathf.Min(total, Mathf.FloorToInt(age/interval)+1);
                for (int j = first; j < end; j++)
                {
                    float t = Mathf.Clamp01((age-j*interval)/flight);
                    float p = wave.Delta > 0 ? 1-t : t;
                    float seed = j + wave.Lane*371.3f;
                    float x = Mathf.Repeat(seed*.618034f+.5f,1)*2-1;
                    float z = Mathf.Sin(seed*1.71f);
                    Vector3 rim = center + (right*x + up*.64f - forward*.54f).normalized*radius*.91f;
                    Vector3 top = sky + right*(x*halfWidth*.96f) + forward*(z*depth*.09f);
                    Vector3 pos = Vector3.Lerp(rim,top,p) + right*(z*halfWidth*.12f*4*p*(1-p));
                    float size = scale * (.86f+.14f*z) * Mathf.Clamp01(p*9);
                    var rot = cameraTransform.rotation * Quaternion.Euler(18*z,180+65*x,360*p*z);
                    var matrix = Matrix4x4.TRS(pos,rot,Vector3.one*size);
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
            if (Round.Status == RoundStatus.Paused) { DrawSlotWaves(0); return; }
            if (!shepherdPose) shepherdPose = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (shepherdPose) shepherdPose.PushingFlock = Round.Status == RoundStatus.Playing && Round.FlockCount > 0 && !MiniGame;
            if (Round.Status != RoundStatus.Playing)
            {
                if (slotWaves.Count > 0 || (ball && (ball.gameObject.activeSelf || lastCount!=0))) ResetRollingFlock();
                return;
            }
            var feet = player.FootPosition;
            int count = Round.FlockCount;
            // The score is fixed at launch. Grow the ball during the return flights, even on an empty path.
            if (vacuumRoot)
            {
                float remaining = 1-Mathf.SmoothStep(0,1,duelAge/(chargeDuration+WoolFlight));
                count = Mathf.Max(0,count-Mathf.RoundToInt(duelPayout*remaining));
            }
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            float maxRadius = MaxRadiusInHeights * height * (BallScale / IslandScale);
            if (!ball && sheepModel && wildModelMaterial) BuildShell();
            if (!ball) return;
            float target = FlockRadius(count,maxRadius);
            float initial = unitSize*.5f;
            float dt = Time.deltaTime;
            trainBallAge += dt;
            float oldRadius = radius;
            int loss = Mathf.Max(0,lastCount - count) - slotLoss;
            slotLoss = 0;
            if (!vacuumRoot && !suppressWolfBurst && !trainLoss && loss > 0)
                SpawnFlockDrops(Mathf.Min(12, loss));
            trainLoss = false;
            suppressWolfBurst = false;
            if (count <= 0) baseRadius = 0;
            else baseRadius = lastCount <= 0 ? target : Mathf.MoveTowards(baseRadius,target,dt*height*2);
            radius = count <= 0 ? 0 : initial + (baseRadius-initial)*flockSizeMultiplier;
            // Keep following surplus growth without tracking the short squash animation.
            float cameraRadius = count <= 0 ? 0 : initial + (height * CameraMaxRadiusInHeights-initial)
                * ((baseRadius-initial) / Mathf.Max(.001f,maxRadius-initial)) * flockSizeMultiplier;
            float largeBall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(height, 2.6f*height, radius));
            if (orbit) orbit.FlockLift = MiniGame || RocketViewActive ? 0f : largeBall;
            if (orbit && !MiniGame && !RocketViewActive)
            {
                float distance = cameraBaseDistance + cameraRadius * flockZoom * (1f + .32f * largeBall);
                float wolfSize = 1;
                foreach (var wolf in namedSheep)
                {
                    wolfSize = Mathf.Max(wolfSize,wolf.WolfSize);
                    // Leave room for the near half of the fire wolf's orbit and its trailing cape.
                    if (wolf.WolfTier == 1) distance = Mathf.Max(distance,9.3f + cameraRadius);
                }
                bool wolfAttack = namedSheep.Count > 0;
                if (wolfAttack) distance = Mathf.Max(distance, 3.55f * wolfSize + .50f * cameraRadius);
                float zoom = wolfAttack ? Mathf.Max(flockZoomSpeed, 6f) : flockZoomSpeed;
                orbit.DistanceOverride = Mathf.Lerp(orbit.DistanceOverride, distance, 1-Mathf.Exp(-zoom*dt));
            }
            ball.gameObject.SetActive(count>0);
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
            bool caught = catchImpulsePending && ball.gameObject.activeSelf;
            catchImpulsePending = false;
            if (caught && !takeoff) woolVelocity = 7.5f;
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
            Vector3 framing = MiniGame || RocketViewActive ? Vector3.zero : Vector3.up * cameraHeightOffset;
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
                if (!MiniGame && !RocketViewActive)
                {
                    player.FlockPivotDistance = offset;
                    float cameraOffset = Mathf.Min(offset, cameraRadius + playerCapsule.bounds.extents.x);
                    framing += forward * (cameraOffset*(flockForwardFocus + .25f*largeBall))
                        + Vector3.up*(cameraRadius*flockVerticalFocus);
                }
                Vector3 previous = flockCenter;
                flockCenter = center + forward*offset;
                if (!MiniGame && !RocketViewActive && playerCapsule.enabled)
                {
                    float clearance=radius-initial+sheepExtent;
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
                    ball.Rotate(Vector3.Cross(Vector3.up,step),.16f*step.magnitude/radius*Mathf.Rad2Deg,Space.World);
                if (slipping || slipLanding)
                {
                    // The motor clears BananaFlip on contact. Finish the last increment on landing.
                    float phase = slipLanding ? 1f : player.BananaFlip;
                    ball.Rotate(bananaRollAxis, (phase - bananaRollPhase) * 360f, Space.World);
                    bananaRollPhase = phase;
                }
                float distance = LayoutFlockShell(count,maxRadius,oldRadius,initial);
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
                if (takeoff || landing || caught) EmitFlockPuffs(palmSquash.position, landing || caught);
                ball.position = grounded;
                palmSquash.localScale = PalmScale(actionTime - lastPalmHit);
                float sinceHit = actionTime - lambImpact;
                if (sinceHit < .42f)
                {
                    float bounce = lambStrength * Mathf.Exp(-6 * sinceHit) * Mathf.Cos(21 * sinceHit);
                    palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                        new Vector3(1 + .55f * bounce, 1 - bounce, 1 + .55f * bounce));
                }
                palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                    new Vector3(1+woolBounce*.65f,1-woolBounce,1+woolBounce*.65f));
                // Scale about the ground contact without moving the camera or collision probe.
                sizePulse = Mathf.MoveTowards(sizePulse, 0f, dt * .25f);
                if (count != lastCount)
                    sizePulse = lastCount == 0 ? 0f : count > lastCount ? .045f : -.045f;
                palmSquash.localScale *= 1f + sizePulse;
                if (ball.gameObject.activeSelf && count > lastCount && Time.time >= nextGainPulse)
                {
                    nextGainPulse = Time.time + .34f;
                    gainStart = Time.time;
                    if (!woolNova) woolNova = MirrorBurst.CreateAura(palmSquash, true);
                    if (woolNova) woolNova.gameObject.SetActive(true);
                    if (!catchBounce && !takeoff && !landing)
                        woolVelocity = -Mathf.Min(6f, 4f + .45f*(count-lastCount));
                    if (view && feedbackBurst)
                    {
                        var cameraTransform = view.transform;
                        for (int j = 0; j < 20; j++)
                        {
                            float angle = j * Mathf.PI / 10;
                            var ray = cameraTransform.right*Mathf.Cos(angle) + cameraTransform.up*Mathf.Sin(angle);
                            EmitActionBurst(ball.position + (ray*.94f-cameraTransform.forward*.38f)*radius,
                                j%2 == 0 ? Color.white : new Color(1,.77f,.14f), 1,
                                ray*2f + Vector3.up, Mathf.Clamp(radius*.14f,.1f,.36f), .36f);
                        }
                    }
                }
                if (woolNova && woolNova.gameObject.activeSelf)
                {
                    float phase = (Time.time - gainStart) / .52f;
                    if (phase >= 1 || !view) woolNova.gameObject.SetActive(false);
                    else
                    {
                        woolNova.position = ball.position + (view.transform.position-ball.position).normalized * radius;
                        woolNova.localScale = Vector3.one * radius * 3.6f;
                        woolNova.GetComponent<EchoAuraOwner>().paint.SetFloat("_Phase", phase);
                    }
                }
                ApplyDryerImpact();
                ApplyCourierSlam();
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
                if (orbit && !MiniGame && !RocketViewActive)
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

                if (orbit && !MiniGame && !RocketViewActive)
                    orbit.ProtectFlockView(ball.position, shellMaterial ? 0f : distance + sheepExtent);
            }
            else if (orbit) orbit.ProtectFlockView(Vector3.zero, 0f);
            TickBombDrops(dt, count);
            TickBurst(dt);
            DrawSlotWaves(dt);
            TickAirborneSheep(dt);
            // Leave room above a leaping wolf for its crown and sponsor.
            if (namedSheep.Count > 0 && !MiniGame && !RocketViewActive)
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
            internal Vector3 Origin, Travel;
            internal float Age, Flight, Lift;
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
            // Let the first squash read even when several sheep join together.
            if (actionTime - flockCatchTime >= .14f)
            {
                flockCatchTime = actionTime;
                catchImpulsePending = true;
            }
            var origin = position + Vector3.up * .85f;
            var right = view ? view.transform.right : Vector3.right;
            var up = view ? view.transform.up : Vector3.up;
            // Spread in the camera plane so the glints stay visible from above.
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6;
                var ray = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                bool gold = i % 2 == 0;
                feedbackBurst.Emit(new ParticleSystem.EmitParams {
                    position = origin + ray * .16f,
                    velocity = ray * (gold ? 3.6f : 2.4f) + Vector3.up * 1.3f,
                    startColor = gold ? new Color(1f, .76f, .12f) : Color.white,
                    startSize = gold ? .29f : .19f,
                    startLifetime = .36f
                }, 1);
            }
        }

        int bombLaunchFrame = -1;
        float bombDropTimer;

        void TickBombDrops(float dt, int count)
        {
            // The controller still reports ground contact on the impact frame.
            if (bombLaunchFrame < 0 || Time.frameCount == bombLaunchFrame || dt <= 0f) return;
            if (player.IsGrounded || count <= 0 || !ball.gameObject.activeSelf)
            {
                bombLaunchFrame = -1;
                return;
            }

            // Visual only. The whole wave's loss was applied at impact.
            bombDropTimer -= dt;
            if (bombDropTimer > 0f) return;
            int drops = Mathf.Min(4, 1 + Mathf.FloorToInt(-bombDropTimer / .045f));
            bombDropTimer = Mathf.Max(0f, bombDropTimer + drops * .045f);
            SpawnFlockDrops(drops, falling: true);
        }

        void SpawnFlockDrops(int amount, Vector3 impulse = default, bool falling = false)
        {
            if (lastCount<=0 && Round.FlockCount<=0) return;
            for (int i=0;i<amount;i++)
            {
                ref var bit = ref burst[nextPart++ % burst.Length];
                if (!bit.Part) bit.Part=ShellPart(transform);
                bit.Part.gameObject.SetActive(true);
                bit.Age=bit.Flight=0;
                bit.Part.rotation=Quaternion.identity;
                var dir=Quaternion.Euler(0,137.5f*nextPart,0)*Vector3.forward;
                bit.Origin=ball.position+dir*radius*.7f;
                bit.Travel=dir*.68f+Vector3.up*.18f;
                if (falling)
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

        void TickBurst(float dt)
        {
            for (int i=0;i<burst.Length;i++)
            {
                ref var bit=ref burst[i];
                if (!bit.Part || !bit.Part.gameObject.activeSelf) continue;
                bit.Age+=dt;
                float t=Mathf.Clamp01(bit.Age/(bit.Flight > 0 ? bit.Flight : .36f));
                if (t>=1) { bit.Part.gameObject.SetActive(false); continue; }
                if (bit.Flight > 0)
                {
                    bit.Part.position = bit.Origin + bit.Travel * t + Vector3.up * (4f*t*(1f-t)*bit.Lift);
                    bit.Part.rotation = Quaternion.Euler(540f*t, i*137.5f, 360f*t);
                    bit.Part.localScale = Vector3.one * unitSize * 1.35f * (1f - Mathf.SmoothStep(0,1,(t-.65f)/.35f));
                    continue;
                }
                bit.Part.position = Vector3.Lerp(bit.Origin,bit.Origin + bit.Travel,t)
                    + Vector3.up*(.52f*Mathf.Sin(t*Mathf.PI));
                bit.Part.localScale=Vector3.one*unitSize*(1-t*t);
            }
        }

        bool TouchesBall(Vector3 position,bool collect,float targetRadius = .12f)
        {
            if (!ball || !ball.gameObject.activeSelf || Round.FlockCount<=0) return false;
            float reach = collect ? radius : playerCapsule.bounds.extents.x;
            var delta = position - flockCenter;
            return delta.y >= -radius-.08f && delta.y <= radius &&
                Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude <= (reach+targetRadius)*(reach+targetRadius)
                && !Physics.Linecast(flockCenter,position+Vector3.up*.16f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

    }
}
