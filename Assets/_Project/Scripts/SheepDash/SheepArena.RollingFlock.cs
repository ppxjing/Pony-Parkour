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
        [SerializeField, Range(.5f, 15f)] float cameraBaseDistance = 1.55f;
        [SerializeField, Range(-2f, 4f)] float cameraHeightOffset;
        [SerializeField, Range(0f, 4f)] float flockZoom = 2.15f;
        [SerializeField, Range(0f, 1f)] float flockForwardFocus = .75f;
        [SerializeField, Range(0f, 1.5f)] float flockVerticalFocus = .98f;
        [SerializeField, Range(.1f, 20f)] float flockZoomSpeed = 2f;

        float FlockRadius(int count, float maximum)
        {
            if (count <= 0) return 0;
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
        readonly List<(Sheep animal,float left)> departures = new();
        Adventure.Player.ShepherdAnimator shepherdPose;
        Mesh shellMesh;
        Material shellMaterial;
        static readonly int ShepherdProperty = Shader.PropertyToID("_Shepherd");
        Transform ball;
        float radius, baseRadius, unitSize;
        [SerializeField, Range(1f, 1.8f)] float catchPeakScale = 1.45f;
        [SerializeField, Range(0f, 1.5f)] float catchHoldSeconds = .32f;
        [SerializeField, Range(.1f, 2f)] float catchReturnSeconds = .3f;
        float pulseWeight, pulseHold, pulseReturn = .2f;
        bool pulseRising, catchPulse;

        void PulseFlock(bool caught)
        {
            if (Round.SheepCount <= 0 && lastCount <= 0) return;
            pulseRising = true;
            catchPulse = caught;
            pulseHold = caught ? catchHoldSeconds : 0f;
            pulseReturn = caught ? catchReturnSeconds : .2f;
        }
        int visibleWool, lastCount;
        ParticleSystem fleece;
        Material fleeceMaterial;

        void ScatterFleece(Vector3 point)
        {
            if (!fleece)
            {
                var go = new GameObject("Catch fleece");
                go.transform.SetParent(transform, false);
                fleece = go.AddComponent<ParticleSystem>();
                fleece.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = fleece.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 96;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.85f, 1.25f);
                main.startSize = new ParticleSystem.MinMaxCurve(.12f, .28f);
                main.gravityModifier = .26f;
                main.startRotation = new ParticleSystem.MinMaxCurve(-.7f, .7f);
                var emission = fleece.emission;
                emission.enabled = false;
                var shape = fleece.shape;
                shape.enabled = false;
                var spin = fleece.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
                var size = fleece.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0,.35f), new Keyframe(.18f,1), new Keyframe(.64f,.85f), new Keyframe(1,0)));
                fleeceMaterial = new Material(feedbackGlint);
                fleeceMaterial.SetFloat("_Shape",4);
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = fleeceMaterial;
            }
            // World-space tufts stay behind as the shepherdess rolls away.
            for (int i=0;i<9;i++)
            {
                float angle = i*2.4f;
                var dir = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                fleece.Emit(new ParticleSystem.EmitParams {
                    position = point + Vector3.up*.34f + dir*.14f,
                    velocity = dir*(.75f+.16f*(i%4)) + Vector3.up*(1.05f+.22f*(i%3))
                },1);
            }
        }

        void ResetRollingFlock()
        {
            foreach (var d in departures)
                if (d.animal.Agent) Destroy(d.animal.Agent.gameObject);
            departures.Clear();
            foreach(var b in burst) if (b.Part) b.Part.gameObject.SetActive(false);
            if (ball) ball.gameObject.SetActive(false);
            if (orbit) orbit.VisibleFlock = Vector4.zero;
            radius = baseRadius = 0;
            pulseWeight = pulseHold = 0;
            pulseRising = false;
            pendingWolfDrops = 0;
            if (fleece) fleece.Clear();
            lastCount = 0;
            player.FlockPivotDistance = 0;
            if (orbit) { orbit.DistanceOverride = cameraBaseDistance; orbit.FlockFocus = Vector3.zero; }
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
            unitSize = width * NormalSheepDepth / Mathf.Max(.001f,size.z);
            for (int i=0;i<verts.Length;i++) verts[i] /= width;
            contactVertices = verts;
            foreach (var vertex in verts) sheepExtent = Mathf.Max(sheepExtent,vertex.magnitude*unitSize);
            shellMesh.vertices = verts;
            shellMesh.RecalculateBounds();
            shellMesh.RecalculateNormals();
            source.SetActive(false);
            Destroy(source);
            ball = new GameObject("Rolling flock").transform;
            ball.SetParent(transform,false);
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
            // Sweeps cannot detect an initial overlap after growth, a pickup pulse or a respawn.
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

        void GroundFlock(Vector3 feet, float pop, float spacing)
        {
            // Probe below the ball, not the character. Leave the entire arc of a jump alone.
            if (!player.IsGrounded) return;
            // A round footprint climbs the edge progressively instead of snapping to its top.
            float tread=radius*pop;
            Vector3 origin = new Vector3(flockCenter.x,feet.y+.45f+tread,flockCenter.z);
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
            position.y=origin.y-nearest+(lowest*pop-tread-.002f)/normal.y;
            ball.position=position;
        }

        void UpdateRollingFlock()
        {
            if (Round.Status == RoundStatus.Paused) return;
            if (!shepherdPose) shepherdPose = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (shepherdPose) shepherdPose.PushingFlock = Round.Status == RoundStatus.Playing && Round.SheepCount > 0 && !MiniGame;
            if (Round.Status != RoundStatus.Playing)
            {
                if (ball && (ball.gameObject.activeSelf || lastCount!=0 || departures.Count>0)) ResetRollingFlock();
                return;
            }
            var feet = player.FootPosition;
            int count = Round.SheepCount;
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            float maxRadius = MaxRadiusInHeights * height;
            if (!ball && sheepModel && wildModelMaterial) BuildShell();
            if (!ball) return;
            float target = FlockRadius(count,maxRadius);
            float initial = unitSize*.5f;
            float dt = Time.deltaTime;
            float oldRadius = radius;
            if (pendingWolfDrops > 0 && lastCount > 0)
                FlockBurst(false, Mathf.Min(lastCount, pendingWolfDrops), feet, true);
            else if (lastCount != count && !(lastCount <= 0 && count == 1))
                FlockBurst(count > lastCount, Mathf.Min(12,Mathf.Abs(count-lastCount)),feet);
            pendingWolfDrops = 0;
            if (count <= 0) baseRadius = 0;
            else baseRadius = lastCount <= 0 ? target : Mathf.MoveTowards(baseRadius,target,dt*height*2);
            radius = count <= 0 ? 0 : initial + (baseRadius-initial)*flockSizeMultiplier;
            // Animate just the visible shell. Repeated contacts resume from the current scale.
            if (pulseRising)
            {
                pulseWeight = Mathf.MoveTowards(pulseWeight, 1f, dt/.09f);
                if (pulseWeight >= 1f) pulseRising = false;
            }
            else if (pulseHold > 0f) pulseHold -= dt;
            else pulseWeight = Mathf.MoveTowards(pulseWeight, 0f, dt/pulseReturn);
            float pop = Mathf.SmoothStep(1f, catchPulse ? catchPeakScale : 1.18f, pulseWeight);
            ball.localScale = Vector3.one * pop;
            // Map the actual growth back to the old five-height camera curve.
            float cameraRadius = count <= 0 ? 0 : initial + (height * CameraMaxRadiusInHeights-initial)
                * Mathf.InverseLerp(initial,maxRadius,baseRadius) * flockSizeMultiplier;
            if (orbit && !MiniGame && !RocketViewActive)
                orbit.DistanceOverride = Mathf.Lerp(orbit.DistanceOverride,cameraBaseDistance + cameraRadius*flockZoom,1-Mathf.Exp(-flockZoomSpeed*dt));
            ball.gameObject.SetActive(count>0);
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
                    framing += forward * (cameraOffset*flockForwardFocus) + Vector3.up*(cameraRadius*flockVerticalFocus);
                }
                Vector3 previous = flockCenter;
                flockCenter = center + forward*offset;
                if (!MiniGame && !RocketViewActive && playerCapsule.enabled)
                {
                    float clearance=(radius-initial+sheepExtent)*pop;
                    var desired=flockCenter;
                    var start=lastCount<=0 || (previous-desired).sqrMagnitude>64 ? center : previous;
                    var resolved=StopAtWalls(start,desired,clearance,feet.y);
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
                ball.position = flockCenter;
                Vector3 step = Vector3.ProjectOnPlane(flockCenter-previous,Vector3.up);
                // Roll by arc length. Allow long sprint frames, but ignore teleport jumps.
                float continuousStep = Mathf.Max(2f,player.SprintSpeed*dt*1.5f);
                if (lastCount>0 && step.sqrMagnitude<continuousStep*continuousStep)
                    ball.Rotate(Vector3.Cross(Vector3.up,step),step.magnitude/radius*Mathf.Rad2Deg,Space.World);
                int density = Mathf.Clamp(Mathf.CeilToInt(SheepRound.MaxSheep*baseRadius*baseRadius/(maxRadius*maxRadius)),1,ShellLimit);
                int wanted = Mathf.Min(count, density);
                bool layoutChanged = oldRadius != radius || visibleWool != wanted;
                while (visibleWool>wanted) wool[--visibleWool].gameObject.SetActive(false);
                while (visibleWool<wanted)
                {
                    int index=visibleWool++;
                    if (!wool[index])
                    {
                        var part=wool[index]=ShellPart(ball);
                        part.localRotation=Quaternion.FromToRotation(Vector3.up,surface[index])
                            * Quaternion.Euler(0,index*137.5f,0) * Quaternion.Euler(index%3==0 ? 55 : -52,0,0);
                        inversePose[index]=Quaternion.Inverse(part.localRotation);
                    }
                    else wool[index].gameObject.SetActive(true);
                }
                float distance = wanted == 1 ? 0 : radius-initial;
                if (layoutChanged)
                {
                    for (int i=0;i<wanted;i++)
                        wool[i].localPosition = surface[i] * distance;
                }
                GroundFlock(feet,pop,distance);
                if (orbit && !MiniGame && !RocketViewActive)
                {
                    var p = ball.position;
                    orbit.VisibleFlock = new Vector4(p.x, p.y, p.z, radius * pop);
                }
                if (shellMaterial)
                {
                    var bounds = playerCapsule.bounds;
                    var centerPoint = bounds.center;
                    shellMaterial.SetVector(ShepherdProperty, new Vector4(centerPoint.x, centerPoint.y, centerPoint.z, bounds.size.y));
                }
                // Keep wall clearance. Only push away from wool when the cutaway shader is unavailable.
                if (orbit && !MiniGame && !RocketViewActive)
                    orbit.ProtectFlockView(ball.position, shellMaterial ? 0f : (distance + sheepExtent) * pop);
            }
            else if (orbit) orbit.ProtectFlockView(Vector3.zero, 0f);
            TickBurst(dt, count <= 0 ? pop : 1f);
            if (orbit) orbit.FlockFocus = Vector3.Lerp(orbit.FlockFocus,framing,1-Mathf.Exp(-7*dt));
            lastCount = count;
        }

        struct LooseWool
        {
            internal Transform Part;
            internal Vector3 Origin, Travel;
            internal float Age;
            internal bool Joining, Dropping;
            internal float Size, Arc;
        }
        readonly LooseWool[] burst = new LooseWool[24];
        int nextPart, pendingWolfDrops;
#if UNITY_EDITOR
        public void LabBlockRepeatHits() => starGuardUntil = actionTime + 1.5f;
        public int ActiveWolfDrops => System.Array.FindAll(burst, b =>
            b.Dropping && b.Part && b.Part.gameObject.activeSelf).Length;
#endif

        void FlockBurst(bool joining,int amount,Vector3 feet,bool dropping=false)
        {
            if (lastCount<=0 && Round.SheepCount<=0) return;
            for (int i=0;i<amount;i++)
            {
                ref var bit = ref burst[nextPart++ % burst.Length];
                if (!bit.Part) bit.Part=ShellPart(transform);
                bit.Part.gameObject.SetActive(true);
                bit.Age=0;
                bit.Joining=joining;
                bit.Dropping=dropping;
                bit.Part.rotation=Quaternion.identity;
                if (dropping)
                {
                    // Launch from the upper flanks of the visible shell.
                    var facing = player.RocketVisuals.forward;
                    float angle = (nextPart%2==0 ? 1 : -1)*(52f + 13f*(i%3));
                    var outward = Quaternion.Euler(0,angle,0)*Vector3.ProjectOnPlane(-facing,Vector3.up).normalized;
                    bit.Size = unitSize;
                    float shell = radius * ball.localScale.x;
                    bit.Origin = ball.position + (outward*.8f + Vector3.up*.6f)*shell;
                    var landing = ball.position + outward*(radius*1.22f + .85f + .22f*i);
                    landing.y = feet.y;
                    if (Physics.Raycast(landing+Vector3.up*.9f,Vector3.down,out var floor,5f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) landing.y=floor.point.y;
                    bit.Travel = landing + Vector3.up*(bit.Size*.32f) - bit.Origin;
                    // Solve the parabola for a peak above both the flock and the landing.
                    // A fixed arc can start downward when a large flock towers over the floor.
                    float rise = Mathf.Max(.4f*shell, bit.Travel.y) + 1.25f + .18f*(i%3);
                    float span = Mathf.Sqrt(rise) + Mathf.Sqrt(rise - bit.Travel.y);
                    bit.Arc = span * span;
                    continue;
                }
                var dir=Quaternion.Euler(0,137.5f*nextPart,0)*Vector3.forward;
                bit.Origin=joining ? feet+dir*(radius+.5f) : ball.position+dir*radius*.7f;
                bit.Travel=dir*.68f+Vector3.up*.18f;
            }
        }

        void TickBurst(float dt, float departureScale)
        {
            for (int i=0;i<burst.Length;i++)
            {
                ref var bit=ref burst[i];
                if (!bit.Part || !bit.Part.gameObject.activeSelf) continue;
                bit.Age+=dt;
                if (bit.Dropping)
                {
                    if (bit.Age>=1.05f) { bit.Part.gameObject.SetActive(false); continue; }
                    float fall=Mathf.Clamp01(bit.Age/.65f);
                    float hop=Mathf.Clamp01((bit.Age-.65f)/.2f);
                    float lift=bit.Arc*fall*(1-fall)+.4f*hop*(1-hop);
                    bit.Part.position=bit.Origin+bit.Travel*fall+Vector3.up*lift;
                    bit.Part.rotation=Quaternion.AngleAxis(360f*fall,Vector3.Cross(Vector3.up,bit.Travel));
                    bit.Part.localScale=Vector3.one*bit.Size*departureScale*(1-Mathf.InverseLerp(.85f,1.05f,bit.Age));
                    continue;
                }
                float t=Mathf.Clamp01(bit.Age/.36f);
                if (t>=1) { bit.Part.gameObject.SetActive(false); continue; }
                bit.Part.position = Vector3.Lerp(bit.Origin,bit.Joining?ball.position:bit.Origin+bit.Travel,t)
                    + Vector3.up*(.52f*Mathf.Sin(t*Mathf.PI));
                bit.Part.localScale=Vector3.one*unitSize*departureScale*(1-t*t);
            }
        }

        bool TouchesBall(Vector3 position,bool collect)
        {
            if (!ball || !ball.gameObject.activeSelf || Round.SheepCount<=0) return false;
            float reach = collect ? radius : playerCapsule.bounds.extents.x;
            var delta = position - flockCenter;
            return delta.y >= -radius-.08f && delta.y <= radius &&
                Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude <= (reach+.12f)*(reach+.12f)
                && !Physics.Linecast(flockCenter,position+Vector3.up*.16f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        void SendWolfAway(Sheep s,Vector3 feet)
        {
            s.NameTag = null;
            if (s.Model) s.Model.forceRenderingOff=true;
            if (s.Wolf) s.Wolf.enabled=true;
            var agent=s.Agent;
            Vector3 away=Vector3.ProjectOnPlane(agent.transform.position-feet,Vector3.up).normalized;
            if (away.sqrMagnitude<.1f) away=-player.RocketVisuals.forward;
            s.Visual.rotation=Quaternion.LookRotation(away);
            if (agent.isOnNavMesh)
            {
                agent.isStopped=false;
                agent.speed=SheepRunSpeed;
                if (NavMesh.SamplePosition(agent.transform.position+away*5,out var spot,3,agent.areaMask))
                    agent.SetDestination(spot.position);
            }
            departures.Add((s,1.5f));
        }

        void TickDepartures()
        {
            for (int i=departures.Count-1;i>=0;i--)
            {
                var d=departures[i];
                d.left-=Time.deltaTime;
                if (d.left>0 && Round.Side==Polarity.Chase) { departures[i]=d; continue; }
                if (d.animal.Agent) Destroy(d.animal.Agent.gameObject);
                departures.RemoveAt(i);
            }
        }
    }
}
