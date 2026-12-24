using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed class GiftEffect
        {
            internal object MetricTag;
            internal int Slot, StompIndex, PaidStomps, PaidStormHits, MarchBudget, MarchPulses;
            internal bool SuperActive;
            internal MirrorBurst Mirror;
            internal float FiredAt = -1f;
            internal Vector3 Muzzle, Landing;
            internal bool RocketLanded;
            internal QuakeField Quake;
            internal int SheepBudget;
            internal int RocketMinimum, RocketMaximum;
            internal bool RocketAuto;
            internal List<Sheep> RocketExtras;
            internal Renderer[] Charges;
            internal Transform[] Fins;
            internal Light Flash;
            internal Renderer AimRing;
            internal LineRenderer RocketTrail;
            internal Renderer[] BurstLayers;
            internal float Age, NextTick;
            internal string Name, Avatar;
            internal Vector3 Origin;
            internal bool Applied;
            internal Transform Root;
            internal LineRenderer Shockwave;
            internal Transform[] Actors;
            internal Express[] Trains;
            internal int NextPass, TrainHits;
            internal Transform[] TrainStars;
            internal Transform[] FallingTies;
            internal float StarStart;
            internal float RailHeight;
            internal int Launched, DeliveredSheep;
            internal bool DarkClones;
            internal Quaternion PreviousFacing;
            internal float[] RecallTimes, DropVelocity;
            internal bool[] Dropping;
            internal Transform CloneLabel;
            internal Adventure.Player.ShepherdAnimator[] CloneAnimations;
            internal Vector3[] VisualOffsets;
            internal Sheep[] Targets;
            internal CloneDelivery[] Deliveries;
            internal readonly HashSet<Sheep>[] Contacts = { new() };
            internal Vector3 TrainHeading;
            internal CloneRoute[] Routes;
        }

        private sealed class CloneDelivery
        {
            internal readonly Sheep[] Animals = new Sheep[SheepPerClone];
            internal int Count;
            internal Vector3 Start;
            internal float Started, Duration;
        }

        private sealed class CloneRoute
        {
            internal readonly NavMeshPath Path = new();
            internal Vector3[] Corners = Array.Empty<Vector3>();
            internal int Next;
            internal float RefreshAt;
            internal Vector3 WallDirection;
            internal float FollowWallUntil;
        }

        private readonly List<GiftEffect> spectacle = new();
        private readonly Queue<GiftEffect> cloneGifts = new(), blasterGifts = new(), trainGifts = new(), giantGifts = new();
        private readonly long[] spectacleDone = new long[ToyGiftQueue.Commands.Length];
        private Material trainBlue, trainSignal;
        private Material giftGold, giftViolet, giftCyan, giftPink, giftInk, lightImpact, darkImpact;
        private bool trainHasHit;
        private const float RocketRadius = 2.6f;

        public event Action<int, string, string> GiantGiftLanded;
        public event Action<int, string> SpectacleStarted;

        internal bool IsSpectacleGift(int slot) => slot is 9 or 13 or 17 or 18 or 19;
        internal long SpectacleDone(int slot) => spectacleDone[slot];

        private const float RocketDuration = 12f;
        private const int RocketWaveSize = 14;
        private const float RocketSuperStart = RocketDuration - 1f;

        internal bool TryGetBlasterState(out float seconds, out bool super)
        {
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 13 || gift.Age >= QuakeDuration) continue;
                seconds = QuakeDuration - gift.Age;
                super = gift.SuperActive;
                return true;
            }
            super = false;
            seconds = 0f;
            return false;
        }

        internal bool QueueSpectacleGift(int slot, string name, string avatar)
        {
            if (!IsSpectacleGift(slot)) return false;
            GiftEffect gift = new() { Slot = slot, Name = name, Avatar = avatar };
            (slot switch { 9 => cloneGifts, 13 => blasterGifts, 17 => trainGifts, _ => giantGifts }).Enqueue(gift);
            return true;
        }

        internal void ResetSpectacleGifts(bool clearQueue = true)
        {
            ReleaseOwnerFoot();
            if (marchRuins) RestoreTrail();
            EndRocketView();
            var carry = clearQueue ? null : new Queue<GiftEffect>();
            foreach (var gift in spectacle)
            {
                if (gift.Slot < 18 || gift.Applied || clearQueue) LiveMetrics.Current?.Done(gift.Slot, interrupted: true,tag:gift.MetricTag);
                if (gift.Root) ReleaseGiftRoot(gift);
                if (carry != null && gift.Slot >= 18 && !gift.Applied)
                    carry.Enqueue(new GiftEffect { Slot = gift.Slot, Name = gift.Name, Avatar = gift.Avatar, PaidStomps = gift.PaidStomps, MarchBudget = gift.MarchBudget, MarchPulses = gift.MarchPulses, PaidStormHits = gift.PaidStormHits, MetricTag=gift.MetricTag });
            }
            if (carry != null && carry.Count > 0)
            {
                foreach (var waiting in giantGifts) carry.Enqueue(waiting);
                giantGifts.Clear();
                foreach (var waiting in carry) giantGifts.Enqueue(waiting);
            }
            spectacle.Clear();
            if (steam) steam.Clear();
            if (trainWool) trainWool.Clear();
            if (orbit) orbit.TrainPullback = 0;
            if (trainGrade) trainGrade.SetMidnight(0);
            trainHasHit = false;
            if (!clearQueue) return;
            cloneGifts.Clear();
            blasterGifts.Clear();
            trainGifts.Clear();
            giantGifts.Clear();
            Array.Clear(spectacleDone, 0, spectacleDone.Length);
        }

        private void EnsureGiftMaterials()
        {
            if (giftGold) return;
            giftGold = GiftPaint(new Color(1f, .66f, .12f));
            giftViolet = GiftPaint(new Color(.27f, .13f, .57f));
            giftCyan = GiftPaint(new Color(.10f, .82f, .76f));
            giftPink = GiftPaint(new Color(.85f, .20f, .49f));
            giftInk = GiftPaint(new Color(.15f, .10f, .24f));
            var unlit = Shader.Find("Sprites/Default") ?? redEye.shader;
            trainBlue = GiftPaint(new Color(.07f, .25f, .65f));
            trainSignal = new Material(unlit) { color = new Color(1f, .025f, .025f) };
            lightImpact = new Material(unlit) { color = new Color(.20f, 1f, .92f) };
            darkImpact = new Material(unlit) { color = new Color(1f, .21f, .67f) };
        }

        private Material GiftPaint(Color color)
        {
            var paint = new Material(redEye.shader) { color = color };
            paint.SetFloat("_Metallic", .12f);
            paint.SetFloat("_Glossiness", .63f);
            paint.EnableKeyword("_EMISSION");
            paint.SetColor("_EmissionColor", color * .115f);
            return paint;
        }

        private void DestroySpectacleMaterials()
        {
            EndMarchWaves();
            foreach (var gift in spectacle)
                if (gift.Quake != null) EndQuake(gift.Quake);
            Destroy(rocketArmor);
            Destroy(guideMaterial);
            Destroy(rocketBurstInk);
            Destroy(rocketThump);
            Destroy(rocketBoom);
            if (rocketPaint != null)
                foreach (var paint in rocketPaint) Destroy(paint);
            Destroy(footStormPaint);
            Destroy(impactInk);
            Destroy(impactMesh);
            Destroy(blastPaint);
            Destroy(blastMesh);
            Destroy(footWarning);
            Destroy(ownerLaugh);
            Destroy(shoeLeather);
            Destroy(shoeWhite);
            Destroy(waveBlue);
            Destroy(sneakerMesh);
            Destroy(stormSneaker);
            Destroy(steamPaint);
            Destroy(steamNoise);
            if (steam) Destroy(steam.gameObject);
            if (trainWool) Destroy(trainWool.gameObject);
            foreach (var paint in trainCoatings.Values) Destroy(paint);
            trainCoatings.Clear();
            Destroy(trackPaint);
            Destroy(beamPaint);
            Destroy(trainWoolPaint);
            Destroy(windowPaint);
            Destroy(trainRuby);
            Destroy(trainTeal);
            Destroy(trainBlue);
            Destroy(trainSignal);
            Destroy(glovePaint);
            Destroy(palmInk);
            Destroy(giftGold);
            Destroy(giftViolet);
            Destroy(giftCyan);
            Destroy(giftPink);
            Destroy(giftInk);
            Destroy(lightImpact);
            Destroy(darkImpact);
        }

        private Transform GiftRoot(string label)
        {
            var root = new GameObject(label).transform;
            root.SetParent(transform, false);
            return root;
        }

        private void TickSpectacleGifts(Vector3 feet)
        {
            float dt = Time.deltaTime;
            if (!HoldFieldStarts && !PremiumActive)
            {
                // Keep successive mirror pulses distinct even on consecutive dispatch frames.
                if (cloneGifts.Count > 0 && !spectacle.Exists(g => g.Slot == 9 && g.Age < .32f))
                    StartQueuedSpectacle(cloneGifts, 30, feet);
            }
            StartQueuedSpectacle(trainGifts, 1, feet);
            StartQueuedSpectacle(giantGifts, 4, feet);
            float midnight = 0;
            float expressAge = 0;
            for (int i = 0; i < spectacle.Count; i++)
            {
                GiftEffect gift = spectacle[i];
                gift.Age += dt;
                float duration;
                switch (gift.Slot)
                {
                    case 9:
                        if (TickClones(gift, feet, dt)) continue;
                        duration = gift.Age;
                        break;
                    case 13:
                        if (toySeated) LeaveToyStation();
                        TickQuake(gift, feet);
                        duration = QuakeDuration;
                        break;
                    case 17:
                        // Pause the route while another interaction owns the character controller.
                        if (!player.isActiveAndEnabled || !playerCapsule.enabled)
                        {
                            gift.Age -= dt;
                            continue;
                        }
                        TickTrain(gift, feet);
                        expressAge = gift.Age;
                        duration = gift.TrainHits == TrainPassCount ? gift.StarStart + TrainFinaleSeconds : float.PositiveInfinity;
                        midnight = Mathf.Max(midnight, Mathf.Clamp01(Mathf.Min(gift.Age, duration - gift.Age) * 2));
                        break;
                    case 19: TickMarch(gift, feet); duration = marchDuration; break;
                    default: TickGiant(gift); duration = 1.05f; break;
                }
                if (gift.Age < duration) continue;
                ReleaseGiftRoot(gift);
                LiveMetrics.Current?.Done(gift.Slot,tag:gift.MetricTag);
                spectacle.RemoveAt(i--);
            }
            if (orbit) orbit.TrainPullback = Mathf.SmoothStep(0f, 1f, midnight);
            if (trainGrade) trainGrade.SetMidnight(midnight, expressAge);
        }

        private void StartQueuedSpectacle(Queue<GiftEffect> waiting, int capacity, Vector3 feet)
        {
            if (waiting.Count == 0) return;
            int active = 0;
            int slot = waiting.Peek().Slot;
            foreach (var candidate in spectacle)
                if (slot >= 18 && candidate.Slot >= 18 && (slot == 19 || candidate.Slot == 19)) return;
                else if (candidate.Slot == slot || (slot >= 18 && candidate.Slot >= 18)) active++;
            if (active >= capacity) return;

            EnsureGiftMaterials();
            var gift = waiting.Dequeue();
            gift.Origin = feet;
            if (slot != 19) gift.Root = GiftRoot(ToyGiftQueue.Effects[gift.Slot]);
            if (slot == 9)
            {
                BuildClones(gift);
                gift.Mirror = gift.Root.gameObject.AddComponent<MirrorBurst>();
                gift.Mirror.Setup(view, gift.Actors, feet);
                if (view && view.TryGetComponent<ToyDashColorGrade>(out var grade))
                    grade.PlayMirrorPulse(gift.Mirror);
            }
            else if (slot == 13) gift.Quake = new QuakeField(gift.Root);
            else if (slot == 17) BuildTrain(gift);
            else if (slot == 19) BeginMarch(gift);
            else BuildGiant(gift);
            spectacle.Add(gift);
            if (slot is 9 or 13 or 17 or 19 && gift.MetricTag==null && LiveMetrics.Current!=null)
            {
                gift.MetricTag=new object();
                LiveMetrics.Current.Started(slot,tag:gift.MetricTag);
            }
            if (slot is 9 or 13) GiftStarted?.Invoke(slot, 1);
            if (slot != 18) GiftCue(slot);
            if (slot < 18) spectacleDone[slot]++;
            SpectacleStarted?.Invoke(slot, gift.Name);
        }

        private const int CloneCount = 3, SheepPerClone = 10; // Cargo capacity is independent of the gift price.
        private const float CloneInterval = 1f, ClonePursuit = 9f, CloneRange = 25f;

        private static int ClonesDue(float age) =>
            Mathf.Min(CloneCount, 1 + Mathf.FloorToInt(age / CloneInterval));

        private static void ScoreCloneDelivery(SheepRound round, GiftEffect gift, int count)
        {
            if (gift.Applied) return;
            gift.DeliveredSheep += count;
            gift.Applied = gift.DeliveredSheep == CloneCount * SheepPerClone;
            if (!gift.DarkClones) round.ApplyGiftDelta(gift.Slot, count, gift.MetricTag);
            else if (gift.Applied) round.ApplyGiftDelta(gift.Slot, gift.DeliveredSheep, gift.MetricTag);
        }

        // Reserve a real sheep on the navigation mesh when nearby animals are exhausted.
        private Sheep SpawnGiftSheep(Vector3 center, float radius)
        {
            var offset = UnityEngine.Random.insideUnitCircle.normalized * radius;
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            if (!NavMesh.SamplePosition(center + new Vector3(offset.x, 0, offset.y), out var floor, radius + 3f, filter)
                && !NavMesh.SamplePosition(player.FootPosition, out floor, 20f, filter)) return null;
            var sheep = CreateSheep(floor.position);
            ApplySheepAppearance(sheep, false, Round.Side == Polarity.Chase);
            return sheep;
        }

        private void BuildClones(GiftEffect gift)
        {
            gift.Actors = new Transform[CloneCount];
            gift.PreviousFacing = CloneFacing();
            gift.DarkClones = Round.Side == Polarity.Chase;
            gift.DropVelocity = new float[CloneCount];
            gift.Dropping = new bool[CloneCount];
            gift.RecallTimes = new float[CloneCount];
            gift.CloneAnimations = new Adventure.Player.ShepherdAnimator[CloneCount];
            gift.VisualOffsets = new Vector3[CloneCount];
            gift.Targets = new Sheep[CloneCount];
            gift.Deliveries = new CloneDelivery[CloneCount];
            gift.Routes = new CloneRoute[CloneCount];
        }

        private void LaunchClone(GiftEffect gift, Vector3 feet)
        {
            int i = gift.Launched++;
            gift.RecallTimes[i] = i * CloneInterval + ClonePursuit;
            gift.Routes[i] = new CloneRoute();
            var visual = player.transform.Find("Visuals/Selected Player Visual");
            if (!visual) visual = player.transform.Find("Selected Player Visual");
            var actor = new GameObject("Shepherd Echo").transform;
            actor.SetParent(gift.Root, false);
            actor.position = feet;
            actor.rotation = CloneFacing() * Quaternion.LookRotation(CloneOffset(i));
            EmitActionBurst(feet + Vector3.up*.7f, gift.DarkClones ? Color.magenta : Color.cyan,
                16, actor.forward*2 + Vector3.up, .13f, .4f);
            if (visual)
            {
                var copy = Instantiate(visual, actor, false);
                copy.localScale = visual.lossyScale;
                copy.localPosition = Vector3.Scale(visual.localPosition, visual.parent.lossyScale);
                gift.CloneAnimations[i] = copy.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
                if (gift.CloneAnimations[i]) gift.VisualOffsets[i] = gift.CloneAnimations[i].transform.localPosition;
            }
            else
            {
                Mark(actor, PrimitiveType.Capsule, Vector3.up * .63f, new Vector3(.46f, .57f, .43f), giftCyan);
                Mark(actor, PrimitiveType.Sphere, Vector3.up * 1.29f, Vector3.one * .38f, giftGold);
                Mark(actor, PrimitiveType.Cylinder, Vector3.up * 1.43f, new Vector3(.57f, .075f, .53f), giftViolet);
                Mark(actor, PrimitiveType.Sphere, Vector3.up * 1.49f, new Vector3(.39f, .16f, .39f), giftPink);
            }
            if (!gift.CloneLabel && !string.IsNullOrWhiteSpace(gift.Name))
            {
                var tag = new GameObject("Clone Owner").AddComponent<TextMesh>();
                tag.transform.SetParent(actor, false);
                tag.transform.localPosition = Vector3.up * .68f;
                tag.anchor = TextAnchor.MiddleCenter;
                tag.fontSize = 38;
                tag.characterSize = .061f;
                tag.richText = false;
                gift.CloneLabel = tag.transform;
                tag.text = SheepHud.AudienceName(gift.Name);
            }
            gift.Actors[i] = actor;
            gift.Mirror.Register(i, actor);
            if (!gift.Mirror.enabled) EmitActionBurst(feet, Color.cyan, 4, actor.forward);
        }

        private Quaternion CloneFacing()
        {
            var forward = view ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up) : Vector3.zero;
            return forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward) : player.GiftFacing;
        }

        private static Vector3 CloneOffset(int i) =>
            new Vector3((i % 2 == 0 ? 1 : -1) * (.85f + i % 3 * .32f), 0, 3.2f + i % 5 * .65f);

        private bool InCloneView(Vector3 point, Vector3 feet, Vector3 forward)
        {
            if (Vector3.Dot(point - feet, forward) < .65f) return false;
            if (!view) return true;
            var screen = view.WorldToViewportPoint(point + Vector3.up * .55f);
            return screen.z > 0 && screen.x > .07f && screen.x < .93f &&
                screen.y > .08f && screen.y < .90f;
        }

        private static Vector3 CloneCarryPoint(int index)
        {
            // Four staggered rows, filled from the arms upward.
            int row = index < 4 ? 0 : index < 7 ? 1 : index < 9 ? 2 : 3;
            int first = row * (9 - row) / 2;
            float column = index - first - (3 - row) * .5f;
            return new Vector3(column * .26f, .26f + row * .2f, .2f + row * .035f);
        }

        private static Quaternion CloneSheepFacing(float x) =>
            Quaternion.Euler(0, x < 0 ? -110f : 110f, 0);

        readonly RaycastHit[] cloneWallHits = new RaycastHit[32];
        int? cloneAirWall;

        // Shore segments share the default layer with props that clones can jump over.
        private Vector3 CloneLane(Vector3 feet, Vector3 offset, Vector3 side)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                float length = offset.magnitude;
                if (length < .001f) break;
                var direction = offset / length;
                int count = Physics.RaycastNonAlloc(feet + Vector3.up * .45f, direction, cloneWallHits,
                    length + .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                Vector3 normal = default;
                for (int j = 0; j < count; j++)
                {
                    var hit = cloneWallHits[j];
                    if (hit.distance >= nearest || (hit.collider.gameObject.layer != (cloneAirWall ??= LayerMask.NameToLayer("AirWall")) &&
                        (!islandShore || !hit.collider.transform.IsChildOf(islandShore)))) continue;
                    nearest = hit.distance;
                    normal = hit.normal;
                }
                if (float.IsInfinity(nearest)) break;
                float travel = Mathf.Max(0, nearest - .4f);
                offset = direction * travel;
                if (pass == 0)
                {
                    var tangent = Vector3.Cross(Vector3.up, normal).normalized;
                    if (Vector3.Dot(tangent, side) < 0) tangent = -tangent;
                    offset += (tangent + normal * .25f).normalized * (length - travel);
                }
            }
            if (!islandShore && roomBounds.size.x > 1 && roomBounds.size.z > 1)
            {
                offset.x = Mathf.Clamp(feet.x + offset.x, roomBounds.min.x + .4f, roomBounds.max.x - .4f) - feet.x;
                offset.z = Mathf.Clamp(feet.z + offset.z, roomBounds.min.z + .4f, roomBounds.max.z - .4f) - feet.z;
            }
            return offset;
        }

        private bool TickClones(GiftEffect gift, Vector3 feet, float dt)
        {
            gift.Mirror.Age = gift.Age;
            var basis = CloneFacing();
            var forward = basis * Vector3.forward;
            var turn = basis * Quaternion.Inverse(gift.PreviousFacing);
            var previousFeet = gift.Mirror.Feet;
            gift.PreviousFacing = basis;
            gift.Mirror.Feet = feet;
            float pathScale = WorldGiftScale;
            float runSpeed = Mathf.Max(player.SprintSpeed, player.ArenaRunSpeed) * 1.6f;
            bool chasing = gift.DarkClones;
            float growth = Mathf.InverseLerp(unitSize * .5f, MaxFlockRadius, radius);
            float cloneScale = 1.68f * (1f + growth);
            gift.Root.rotation = Quaternion.identity;
            while (gift.Launched < ClonesDue(gift.Age))
                LaunchClone(gift, feet);
            bool live = gift.Age < CloneCount * CloneInterval;
            bool refresh = gift.Age >= gift.NextTick;
            if (refresh) gift.NextTick = gift.Age + .2f;
            for (int i = 0; i < gift.Launched; i++)
            {
                Transform actor = gift.Actors[i];
                if (!actor) continue;
                actor.localScale = Vector3.one * cloneScale;
                live = true;
                float age = gift.Age - i * CloneInterval;
                var animation = gift.CloneAnimations[i];
                var lane = CloneOffset(i) * pathScale;
                var side = basis * Vector3.right * Mathf.Sign(lane.x);
                var offset = GiftFlankOffset(feet, basis * lane, side,
                    (.65f + i % 3 * .16f) * pathScale + (pathScale - 1f) * 3f);
                offset = CloneLane(feet, offset, side);
                var lead = feet + offset;
                float launchTime = .32f + .15f * (pathScale - 1f);
                if (age < launchTime)
                {
                    float t = age / launchTime;
                    if (animation) animation.AnimateClone(0f, t > 0f);
                    actor.position = feet + offset * t + Vector3.up * (.46f * Mathf.Sin(t * Mathf.PI));
                    continue;
                }
                var cargo = gift.Deliveries[i];
                if (cargo?.Count == SheepPerClone)
                {
                    // Keep the return arc in the moving camera frame, even during a sprint or U-turn.
                    if (cargo.Duration == 0) actor.position = feet + turn * (actor.position - previousFeet);
                    else cargo.Start = feet + turn * (cargo.Start - previousFeet);
                    TickCloneDelivery(gift, i, feet);
                    continue;
                }
                var route = gift.Routes[i];
                var current = gift.Targets[i];
                bool lost = current != null && (!CloneCanCatch(current) ||
                    !InCloneView(current.Agent.transform.position, feet, forward));
                if (refresh || lost)
                {
                    Sheep best = null;
                    float bestScore = CloneRange * CloneRange;
                    foreach (var candidate in flock)
                    {
                        if (!CloneCanCatch(candidate)) continue;
                        var point = candidate.Agent.transform.position;
                        float score = (point - actor.position).sqrMagnitude + .35f * (point - lead).sqrMagnitude;
                        if (pathScale > 1f && !ClearOfFlock(point, pathScale)) score += 30f * (pathScale - 1f);
                        if (score >= bestScore || !InCloneView(point, feet, forward)) continue;
                        int owner = Array.IndexOf(gift.Targets, candidate);
                        if (owner >= 0 && owner != i) continue;
                        best = candidate;
                        bestScore = score;
                    }
                    if (current != best) route.RefreshAt = 0;
                    gift.Targets[i] = best;
                }
                var target = gift.Targets[i]?.Agent.transform.position ?? lead;
                var facing = Vector3.ProjectOnPlane(target - actor.position, Vector3.up);
                if (target.y < actor.position.y - .65f && facing.sqrMagnitude < 1f) facing = forward;
                var before = actor.position;
                if (!gift.Dropping[i])
                    facing = CloneRouteDirection(route, before, target, facing, gift.Age);
                Vector3 stride = Vector3.ClampMagnitude(facing, runSpeed * dt);
                // Keep pace when a route corner or a moving sheep would leave the echo behind.
                float deficit = Mathf.Clamp(1.6f - Vector3.Dot(before + stride - feet, forward), 0, runSpeed * dt);
                stride = Vector3.ClampMagnitude(stride + forward * deficit, runSpeed * dt);
                if (stride.sqrMagnitude > .000001f && Physics.Raycast(before + Vector3.up * .45f,
                    stride.normalized, out var wall, stride.magnitude + .08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    // A live prop can block the baked route before a carve update reaches the mesh.
                    var tangent = Vector3.Cross(Vector3.up, wall.normal).normalized;
                    var preferred = gift.Age < route.FollowWallUntil ? route.WallDirection : facing;
                    if (Vector3.Dot(tangent, preferred) < 0f) tangent = -tangent;
                    route.WallDirection = tangent;
                    route.FollowWallUntil = gift.Age + .45f;
                    stride = tangent * stride.magnitude;
                    if (Physics.Raycast(before + Vector3.up * .45f, tangent, stride.magnitude + .08f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) stride = Vector3.zero;
                }
                if (stride.sqrMagnitude > .000001f) actor.rotation = Quaternion.LookRotation(stride);
                Vector3 step = before + stride;
                // Probe the actual top surface, including props without a baked navigation mesh.
                bool grounded = Physics.Raycast(step + Vector3.up * .35f, Vector3.down, out var floor, 100f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y > .45f;
                if (grounded)
                {
                    if (!gift.Dropping[i] && before.y - floor.point.y > .45f)
                    {
                        gift.Dropping[i] = true;
                        gift.DropVelocity[i] = 2f;
                    }
                    if (gift.Dropping[i])
                    {
                        gift.DropVelocity[i] -= 16f * dt;
                        step.y += gift.DropVelocity[i] * dt;
                        if (step.y <= floor.point.y && gift.DropVelocity[i] <= 0f)
                            gift.Dropping[i] = false;
                    }
                    if (!gift.Dropping[i]) step.y = floor.point.y;
                    actor.position = step;
                }
                if (animation)
                {
                    float speed = Vector3.ProjectOnPlane(actor.position - before, Vector3.up).magnitude / Mathf.Max(dt, .001f);
                    float phase = Mathf.Repeat(gift.Age + i * .73f, 2.4f);
                    bool hopping = !gift.Dropping[i] && speed > .2f && phase < .5f;
                    float lift = hopping ? .42f * Mathf.Sin(phase * Mathf.PI / .5f) : 0f;
                    animation.transform.localPosition = gift.VisualOffsets[i] + Vector3.up * lift;
                    animation.AnimateClone(speed, hopping || gift.Dropping[i]);
                }
                if (cargo != null && animation) animation.HoldSheep();
                bool recall = gift.Age >= gift.RecallTimes[i];
                bool visible = InCloneView(actor.position, feet, forward);
                if (!grounded || (!visible && Vector3.Dot(lead - feet, forward) >= .65f))
                {
                    // Reappear on visible ground after a camera snap or a blocked path.
                    gift.Targets[i] = null;
                    route.RefreshAt = 0;
                    actor.position = lead;
                    if (NavMesh.SamplePosition(lead, out var reset, 3f, NavMesh.AllAreas) &&
                        InCloneView(reset.position, feet, forward))
                    {
                        var delta = Vector3.ProjectOnPlane(reset.position - feet, Vector3.up);
                        if (CloneLane(feet, delta, side) == delta) actor.position = reset.position;
                    }
                    gift.Dropping[i] = false;
                    visible = InCloneView(actor.position, feet, forward);
                }
                if (!recall && !visible) continue;
                if (gift.Dropping[i] && !recall) continue;
                var hit = NearestGiftSheep(actor.position, recall ? 6f : 1.2f, feet, forward);
                // At a ledge the backing agent may need nearby mesh. Show the pickup at the echo.
                var contact = hit != null ? hit.Agent.transform.position : actor.position;
                if (hit == null && recall) hit = SpawnGiftSheep(actor.position, 0f);
                if (hit == null) continue;

                cargo ??= gift.Deliveries[i] = new CloneDelivery();
                int index = cargo.Count++;
                cargo.Animals[index] = hit;
                gift.Routes[i].RefreshAt = 0;
                gift.NextTick = 0;
                gift.Targets[i] = null;
                PlayContactFeedback(true, contact);
                // Take the agent out of simulation immediately. The clone owns it until handoff or reset.
                flock.Remove(hit);
                hit.Agent.gameObject.SetActive(false);
                hit.Agent.transform.SetParent(actor, true);
                if (chasing) Round.ReserveDarkSheep(1);
                ApplySheepAppearance(hit, false, chasing);
                var model = hit.Visual;
                model.SetParent(actor, true);
                model.localPosition = CloneCarryPoint(index);
                model.localRotation = CloneSheepFacing(model.localPosition.x);
                model.localScale *= (chasing ? .3f : .5f) * (cloneScale / 1.68f);
                if (hit.Animator) hit.Animator.speed = 0;
            }
            if (gift.CloneLabel && view)
            {
                var label = gift.CloneLabel;
                label.rotation = view.transform.rotation;
                var point = view.WorldToViewportPoint(label.position);
                float size = point.z * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
                label.localScale = point.z > 0 && point.y > .09f && point.y < .77f &&
                    point.x > .15f && point.x < .85f && gift.Age > 1.15f
                    ? Vector3.one * (Mathf.Min(.78f, size * .105f) * 1.68f / cloneScale) : Vector3.zero;
            }
            return live;
        }

        private void CreditCloneDelivery(GiftEffect gift, int count, Vector3 position)
        {
            int before = Round.SheepCount;
            ScoreCloneDelivery(Round, gift, count);
            if (view) FlyGiftSheep(view.WorldToScreenPoint(position), false, Round.SheepCount - before);
        }

        private void RetireClone(GiftEffect gift, int i)
        {
            gift.Targets[i] = null;
            Destroy(gift.Actors[i].gameObject);
            gift.Actors[i] = null;
        }

        private void TickCloneDelivery(GiftEffect gift, int i, Vector3 feet)
        {
            var delivery = gift.Deliveries[i];
            var actor = gift.Actors[i];
            var animation = gift.CloneAnimations[i];
            if (delivery.Duration == 0)
            {
                delivery.Start = actor.position;
                delivery.Started = gift.Age;
                delivery.Duration = Mathf.Clamp(Vector3.Distance(actor.position, feet) / 8f, 1.35f, 1.75f);
            }
            float t = Mathf.Clamp01((gift.Age - delivery.Started) / delivery.Duration);
            var heading = Vector3.ProjectOnPlane(feet - delivery.Start, Vector3.up);
            if (heading.sqrMagnitude > .001f) actor.rotation = Quaternion.LookRotation(heading);
            var handoff = feet - actor.forward * .8f;
            actor.position = Vector3.Lerp(delivery.Start, handoff, Mathf.SmoothStep(0f, 1f, t))
                + Vector3.up * (Mathf.Sin(Mathf.PI * t) * (.65f + Mathf.Abs(handoff.y - delivery.Start.y) * .5f));
            if (animation)
            {
                animation.transform.localPosition = gift.VisualOffsets[i];
                animation.AnimateClone(0f, true);
                animation.HoldSheep();
            }
            // Recompute the arc from the moving hands to the camera-facing shell each frame.
            var towardCamera = view ? -view.transform.forward : -actor.forward;
            var right = view ? view.transform.right : actor.right;
            var target = ball && ball.gameObject.activeSelf && radius > 0f
                ? ball.position + (towardCamera + Vector3.up * .45f).normalized * radius
                : feet + player.transform.forward * unitSize + Vector3.up * (unitSize * .5f);
            // Keep all four rows visible on the return, then toss the top sheep first.
            var pileRight = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
            var pileRotation = Quaternion.LookRotation(Vector3.Cross(pileRight, Vector3.up));
            for (int j = 0; j < delivery.Count; j++)
            {
                var point = CloneCarryPoint(j);
                float delay = (delivery.Count - 1 - j) * .018f;
                float u = Mathf.InverseLerp(.54f + delay, .83f + delay, t);
                var start = actor.position + (actor.forward * point.z + pileRight * point.x
                    + Vector3.up * point.y) * actor.localScale.y;
                var arc = Vector3.up * (.65f + radius * .32f + point.y * .4f) + right * (point.x * 2f);
                delivery.Animals[j].Visual.SetPositionAndRotation(
                    Vector3.Lerp(start, target, u) + arc * (4f * u * (1f - u)),
                    pileRotation * CloneSheepFacing(point.x));
            }
            if (t < 1f) return;
            ShowFlockCatchAt(target);
            foreach (var sheep in delivery.Animals)
            {
                EmitActionBurst(sheep.Visual.position, Color.cyan, 6, Vector3.up);
                if (gift.DarkClones || Round.Side != Polarity.Catch) continue;
                var agent = sheep.Agent;
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (!NavMesh.SamplePosition(feet, out var floor, 5f, filter)) continue;
                agent.transform.SetParent(transform, false);
                agent.transform.SetPositionAndRotation(floor.position, Quaternion.identity);
                sheep.Visual.SetParent(agent.transform, false);
                sheep.Visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                sheep.Visual.localScale = Vector3.one * sheep.VisualSize;
                agent.gameObject.SetActive(true);
                if (sheep.Animator) sheep.Animator.speed = 0f;
                sheep.PreviousPosition = floor.position;
                RemoveGiftSheep(sheep);
            }
            CreditCloneDelivery(gift, delivery.Count, target);
            gift.Deliveries[i] = null;
            RetireClone(gift, i);
        }

        private Vector3 CloneRouteDirection(CloneRoute route, Vector3 from, Vector3 goal, Vector3 fallback, float age)
        {
            if (age >= route.RefreshAt)
            {
                route.RefreshAt = age + .35f;
                route.Next = 0;
                route.Corners = Array.Empty<Vector3>();
                var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
                if (NavMesh.SamplePosition(from, out var start, .8f, filter) &&
                    Mathf.Abs(start.position.y - from.y) < .45f &&
                    NavMesh.SamplePosition(goal, out var end, 2f, filter) &&
                    NavMesh.CalculatePath(start.position, end.position, filter, route.Path) &&
                    (route.Path.status == NavMeshPathStatus.PathComplete || goal.y >= from.y - .65f))
                {
                    route.Corners = route.Path.corners;
                    // The first point is the nearest mesh position and may be behind a live prop.
                    route.Next = 1;
                }
            }
            while (route.Next < route.Corners.Length)
            {
                var delta = Vector3.ProjectOnPlane(route.Corners[route.Next] - from, Vector3.up);
                if (delta.sqrMagnitude > .0225f) return delta;
                route.Next++;
            }
            return fallback;
        }

        private readonly List<Vector3> preyClonePositions = new();

        private bool RefreshPreyClones(bool chasing)
        {
            int previous = preyClonePositions.Count;
            preyClonePositions.Clear();
            if (!chasing) return previous != 0;
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 9) continue;
                for (int i = 0; i < gift.Actors.Length; i++)
                {
                    var actor = gift.Actors[i];
                    if (!actor || !gift.DarkClones || gift.Deliveries[i]?.Count == SheepPerClone ||
                        gift.Age >= gift.RecallTimes[i]) continue;
                    preyClonePositions.Add(actor.position);
                }
            }
            return previous != preyClonePositions.Count;
        }

        private Vector3 CloneLure(Vector3 position, Vector3 fallback)
        {
            float closest = float.PositiveInfinity;
            foreach (var clone in preyClonePositions)
            {
                float distance = (clone - position).sqrMagnitude;
                if (distance >= closest) continue;
                fallback = clone;
                closest = distance;
            }
            return fallback;
        }
        private bool CloneCanCatch(Sheep sheep) =>
            sheep != king && !sheep.Boosted && !sheep.Follows && sheep.Trap == null && !sheep.MagnetPull &&
            sheep.Agent && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink && sheep.JumpDuration <= 0 &&
            !sheep.HammerReserved && !sheep.StarReserved && !sheep.BubbleBouncing &&
            sheep.Visual && sheep.Visual.gameObject.activeSelf && !driftingFlock.ContainsKey(sheep) && !clawLocks.Contains(sheep);

        private Sheep NearestGiftSheep(Vector3 center, float range, Vector3 feet, Vector3 forward)
        {
            Sheep nearest = null;
            float distance = range * range;
            foreach (var sheep in flock)
            {
                if (!CloneCanCatch(sheep)) continue;
                float score = (sheep.Agent.transform.position - center).sqrMagnitude;
                if (score >= distance || !InCloneView(sheep.Agent.transform.position, feet, forward)) continue;
                nearest = sheep;
                distance = score;
            }
            return nearest;
        }

        private void BuildRocketImpact(GiftEffect gift)
        {
            gift.Flash = new GameObject("Amber pulse").AddComponent<Light>();
            gift.Flash.transform.SetParent(gift.Root,false);
            gift.Flash.color = new Color(1,.35f,.06f);
            gift.Flash.range = 4;
            gift.Flash.intensity = 0;
            gift.RocketTrail = RocketLine(gift.Root, 12, false);
            BuildRocketBurst(gift);
        }

        private LineRenderer RocketLine(Transform parent, int points, bool loop)
        {
            var line = new GameObject("Rocket effect").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.positionCount = points;
            line.loop = loop;
            line.widthMultiplier = .045f;
            line.enabled = false;
            return line;
        }

        private void TickBlaster(GiftEffect gift, Vector3 feet)
        {
            player.RocketEquipped = true;
            BeginRocketView(feet);
            var cameraPose = view.transform;
            Vector3 aim = RocketAim();
            var armor = gift.Actors[0];
            const float height = .29f;
            armor.localScale = Vector3.one * height;
            Vector3 grip = cameraPose.TransformPoint(.275f,-.235f,.4f);
            gift.Root.SetPositionAndRotation(grip, Quaternion.LookRotation(cameraPose.TransformPoint(0,0,2.3f)-grip));
            bool armed = gift.Age < RocketDuration && gift.Contacts[0].Count < gift.RocketMaximum;
            if (!gift.SuperActive && gift.Age >= RocketSuperStart)
            {
                gift.SuperActive = true;
                foreach (var lamp in gift.Charges) lamp.sharedMaterial = rocketPaint[ArmorMesh.Heat];
            }
            bool pressed = orbit.RocketClickAllowed && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            pressed &= !SheepHud.GiftPanelOpen;
#endif
            bool automatic = !armed && NeedsRocketWave(gift);
            if ((automatic || (armed && pressed)) && gift.Age >= gift.NextTick && (gift.FiredAt < 0 || gift.RocketLanded))
            {
                gift.RocketAuto = automatic;
                gift.FiredAt = gift.Age;
                gift.NextTick = gift.Age + .4f;
                gift.Muzzle = grip + gift.Root.forward * (RocketTip * height);
                gift.Landing = automatic ? PrepareRocketWave(gift, feet) : aim;
                gift.RocketLanded = false;
                if (feedbackAudio != null) feedbackAudio.PlayOneShot(rocketThump,.78f);
            }
            float elapsed = gift.Age - gift.FiredAt;
            bool finale = gift.FiredAt >= RocketSuperStart;
            float kick = Mathf.Pow(Mathf.Clamp01(1f - elapsed / .21f), 2);
            armor.localPosition = Vector3.back * (height * kick * (finale ? .55f : .39f));
            armor.localRotation = Quaternion.Euler(-kick * (finale ? 14 : 9),0,-kick*5);
            player.RocketKick = kick;
            float spread = Mathf.SmoothStep(0, 1, (gift.Age - RocketSuperStart + .2f) / .2f);
            for (int i = 0; i < gift.Fins.Length; i++)
            {
                int side = i == 0 ? -1 : 1;
                gift.Fins[i].localPosition = new Vector3(side*(.15f+.15f*spread),.22f+.08f*spread,.55f);
                gift.Fins[i].localRotation = Quaternion.Euler(9+16*spread,-side*spread*32,0);
            }
            var rocket = gift.Actors[1];
            bool flying = gift.FiredAt >= 0 && elapsed < .18f;
            rocket.gameObject.SetActive(flying);
            gift.RocketTrail.enabled = flying;
            if (flying)
            {
                float t = elapsed / .18f;
                rocket.position = Vector3.Lerp(gift.Muzzle, gift.Landing, t) + Vector3.up * (.28f * Mathf.Sin(t * Mathf.PI));
                rocket.rotation = Quaternion.LookRotation(gift.Landing - gift.Muzzle);
                rocket.localScale = new Vector3(.17f,.17f,.50f) * GiftModelScale * (finale ? 1.65f : 1);
                for (int i = 0; i < gift.RocketTrail.positionCount; i++)
                {
                    float u = Mathf.Lerp(Mathf.Max(0,t-.8f),t,i/(gift.RocketTrail.positionCount-1f));
                    gift.RocketTrail.SetPosition(i,Vector3.Lerp(gift.Muzzle,gift.Landing,u) + Vector3.up*(.28f*Mathf.Sin(u*Mathf.PI)));
                }
            }
            bool catchMode = Round.Side == Polarity.Catch;
            if (!flying && gift.FiredAt >= 0 && !gift.RocketLanded)
            {
                gift.RocketLanded = true;
                gift.Applied = catchMode;
                int hits = ResolveRocket(gift, catchMode);
                ClearRocketExtras(gift);
                PlayRocketImpact(gift, hits, catchMode, finale);
            }
            DrawRocketImpact(gift, elapsed, finale, kick, RocketRadius);
            float ready = gift.FiredAt < 0 ? 1 : Mathf.SmoothStep(0,1,(gift.Age-gift.NextTick)/.1f);
            ShowLandingGuide(gift.AimRing, aim, Vector3.up, catchMode ? lightImpact.color : darkImpact.color,
                armed ? ready : 0);
        }

        private Material guideMaterial;
        private MaterialPropertyBlock guideProperties;
        private static readonly int GuideTint = Shader.PropertyToID("_Guide");

        private Renderer BuildLandingGuide(Transform parent, float radius)
        {
            if (!guideMaterial)
            {
                guideMaterial = new Material(Resources.Load<Shader>("ToyDash/LandingGuide"));
                guideProperties = new MaterialPropertyBlock();
            }
            var quad = Mark(parent, PrimitiveType.Quad, Vector3.zero, Vector3.one, guideMaterial);
            quad.name = "Landing guide";
            SetGuideRadius(quad, radius);
            var guide = quad.GetComponent<Renderer>();
            guide.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            guide.enabled = false;
            return guide;
        }

        private static void SetGuideRadius(Transform quad, float radius)
        {
            // Allow a margin for the glow outside the actual effect radius.
            var scale = quad.parent.lossyScale;
            quad.localScale = new Vector3(1/scale.x,1/scale.y,1/scale.z) * (2.32f*radius);
        }

        private void ShowLandingGuide(Renderer guide, Vector3 center, Vector3 normal, Color tint, float visibility)
        {
            guide.enabled = visibility > 0;
            if (!guide.enabled) return;
            guide.transform.SetPositionAndRotation(center + normal*.045f,
                Quaternion.FromToRotation(Vector3.up,normal) * Quaternion.Euler(90,0,0));
            guideProperties.SetVector(GuideTint,new Vector4(tint.r,tint.g,tint.b,visibility));
            guide.SetPropertyBlock(guideProperties);
        }

        private void PlayRocketImpact(GiftEffect gift, int hits, bool catchMode, bool finale)
        {
            if (hits > 0) { LastContactWasCatch = catchMode; FeedbackTime = Time.time; }
            if (feedbackAudio != null) feedbackAudio.PlayOneShot(rocketBoom,finale ? .46f : hits > 0 ? .4f : .3f, 2);
        }

        private void DrawRocketImpact(GiftEffect gift, float elapsed, bool finale, float kick, float radius)
        {
            DrawRocketBurst(gift,elapsed,finale,radius);
            float pulse = Mathf.Clamp01((elapsed - .18f) / .35f);
            bool impact = gift.RocketLanded && pulse < 1;
            gift.Flash.transform.position = impact ? gift.Landing + Vector3.up*.6f : gift.Muzzle;
            gift.Flash.intensity = (impact ? Mathf.Pow(1-pulse,3) : kick) * (finale ? 13 : 8);
            gift.Flash.enabled = gift.Flash.intensity > .02f;
        }

        private bool NeedsRocketWave(GiftEffect gift) =>
            gift.Age >= RocketDuration && gift.Contacts[0].Count < gift.RocketMinimum;

        // Stage missing sheep before the flight so they are visible and use the same impact test.
        private Vector3 PrepareRocketWave(GiftEffect gift, Vector3 feet)
        {
            var center = feet + Vector3.ProjectOnPlane(view.transform.forward,Vector3.up).normalized * 6f;
            var filter = new NavMeshQueryFilter { agentTypeID=sheepPrefab.agentTypeID, areaMask=sheepPrefab.areaMask };
            if (NavMesh.SamplePosition(center,out var floor,16f,filter)) center=floor.position;
            else if (groundSpawnSites.Count>0) center=groundSpawnSites[0];
            else return feet;

            int needed = Mathf.Min(RocketWaveSize, gift.RocketMinimum-gift.Contacts[0].Count);
            foreach (var sheep in flock)
                if (CloneCanCatch(sheep) && !gift.Contacts[0].Contains(sheep) &&
                    (sheep.Agent.transform.position-center).sqrMagnitude <= RocketRadius*RocketRadius)
                    needed--;
            for (int i=0; i<needed; i++)
            {
                var offset = UnityEngine.Random.insideUnitCircle * (RocketRadius-.4f);
                var point = center + new Vector3(offset.x,0,offset.y);
                var sheep = CreateSheep(NavMesh.SamplePosition(point,out var site,.35f,filter) ? site.position : center);
                ApplySheepAppearance(sheep,false,Round.Side==Polarity.Chase);
                // Keep the waiting animals out of normal navigation and population trimming.
                flock.Remove(sheep);
                gift.RocketExtras.Add(sheep);
            }
            return center;
        }

        private void ClearRocketExtras(GiftEffect gift)
        {
            if (gift.RocketExtras == null) return;
            foreach (var sheep in gift.RocketExtras)
                if (!gift.Contacts[0].Contains(sheep) && sheep.Agent) RemoveGiftSheep(sheep);
            gift.RocketExtras.Clear();
        }

        private int ResolveRocket(GiftEffect gift, bool catchMode)
        {
            int hits = 0;
            int limit = gift.RocketAuto ? gift.RocketMinimum : gift.RocketMaximum;
            if (gift.RocketExtras.Count>0) flock.InsertRange(0,gift.RocketExtras);
            for (int i = flock.Count - 1; i >= 0 && gift.Contacts[0].Count < limit; i--)
            {
                var sheep = flock[i];
                if (sheep.Follows || sheep.Trap != null || sheep == king || (!catchMode && sheep.Boosted) ||
                    sheep.HammerReserved || sheep.StarReserved || clawLocks.Contains(sheep) ||
                    gift.Contacts[0].Contains(sheep)) continue;
                // The sight uses the animated body, which can be above the navigation pivot.
                if ((sheep.Agent.transform.position - gift.Landing).sqrMagnitude > RocketRadius * RocketRadius &&
                    (gift.RocketAuto || !sheep.Visual.gameObject.activeInHierarchy ||
                     (RocketSheepCenter(sheep) - gift.Landing).sqrMagnitude > RocketRadius * RocketRadius)) continue;
                if (!CollectRocketSheep(gift,sheep,catchMode)) break;
                hits++;
            }
            return hits;
        }

        private bool CollectRocketSheep(GiftEffect gift, Sheep sheep, bool catchMode)
        {
            if (!Round.ApplyGiftDelta(gift.Slot, 1, gift.MetricTag)) return false;
            gift.Contacts[0].Add(sheep);
            SpawnCatchPop(sheep);
            RemoveGiftSheep(sheep);
            return true;
        }

        private void LaunchDefeatedSheep(Sheep sheep, Vector3 landing)
        {
            var visual = sheep.Visual;
            visual.SetParent(transform, true);
            StartCoroutine(FlyRocketSheep(visual, (sheep.Agent.transform.position - landing).normalized));
            RemoveGiftSheep(sheep);
        }

        private System.Collections.IEnumerator FlyRocketSheep(Transform visual, Vector3 outward)
        {
            Vector3 start = visual.position;
            Vector3 scale = visual.localScale;
            for (float t = 0f; visual && t < 1f; t += Time.deltaTime / .32f)
            {
                visual.position = start + outward * (2.3f * t) + Vector3.up * (1.6f*Mathf.Sin(t * Mathf.PI));
                visual.Rotate(Vector3.Cross(Vector3.up,outward),Time.deltaTime*690,Space.World);
                visual.localScale = scale * (1f - t*t);
                yield return null;
            }
            if (visual) Destroy(visual.gameObject);
        }

        private const int TrainPassCount = 10;
        private const float TrainDuration = 10f, TrainFinaleSeconds = 1f;
        private const float TrainHitInterval = (TrainDuration - TrainFinaleSeconds) / TrainPassCount;
        private const float TrainScale = 2.4f * GiftModelScale;
        private const float CarLength = 8.14f * GiftModelScale;
        // Even pool size keeps the passenger/freight sequence across each wrap.
        private const int CarriageCount = 10;
        private const float CrossingSpeed = 14f * GiftModelScale;
        private const float EngineRear = CarLength - 1.35f * TrainScale;
        private static float WarningLead(int pass) => pass == 0 ? 1.35f : .95f;

        private sealed class Express
        {
            internal Transform Engine, Lane, SignalPost, Beam, DriveAxle;
            internal readonly Transform[] Gates = new Transform[2], Rods = new Transform[2];
            internal float DriveRadius;
            internal bool Vented;
            internal bool Hit, Finale, HitBall;
            internal float Started, Lead;
            internal float Side, LastX;
            internal bool Touching;
            internal readonly Transform[] Cars = new Transform[CarriageCount];
            internal readonly HashSet<Sheep> Contacts = new();
            internal float Entry, Exit, Speed;
            internal float Scale;
            internal float Nose => 1.35f * TrainScale * Scale;
            internal float Rear => EngineRear * Scale;
            internal float Height => 3.6f * GiftModelScale * Scale;
            internal float Travel;
            internal readonly List<(Transform pivot, float radius)> Wheels = new();
            internal readonly Transform[] Signals = new Transform[4];
            internal Renderer Track;
            internal readonly MaterialPropertyBlock Properties = new();
        }

        private GameObject trainModel, passengerModel, freightModel;

        // Quaternius OBJ files share an origin with their wheel meshes. Recenter
        // each axle without modifying the imported mesh or duplicating its vertices.
        private void AddSteamCar(Express train, GameObject prefab, int car, Material enamel)
        {
            var mount = train.Engine;
            if (car > 0)
            {
                mount = train.Cars[car - 1] = new GameObject("Express wagon").transform;
                mount.SetParent(train.Engine, false);
                mount.localPosition = Vector3.back * (EngineRear + (car - .5f) * CarLength);
            }
            var model = Instantiate(prefab, mount, false).transform;
            model.localRotation = Quaternion.Euler(0, -90, 0);
            model.localScale = Vector3.one * GiftModelScale;
            model.localPosition = Vector3.forward * (car == 0 ? 1.35f * TrainScale - 4.52f * GiftModelScale
                : 0f);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var part = renderer.transform;
                bool wheel = part.name.Contains("Wheel");
                var paints = renderer.sharedMaterials;
                for (int m = 0; m < paints.Length; m++)
                {
                    var paint = paints[m].name switch
                    {
                        "Locomotive_Mat0" => wheel ? giftGold : enamel,
                        "Locomotive_Mat1" or "Passenger_Mat0" or "Wagon_Mat0" => giftInk,
                        "Passenger_Mat1" or "Passenger_Mat3" => windowPaint,
                        "Passenger_Mat4" or "Passenger_Mat5" or "Wagon_Mat2" => giftInk,
                        "Wagon_Mat3" or "Passenger_Mat6" => giftGold,
                        _ => wheel ? giftInk : enamel
                    };
                    paints[m] = CoatTrain(paint);
                }
                renderer.sharedMaterials = paints;
                if (!wheel) continue;
                var axle = new GameObject("Axle").transform;
                axle.SetParent(mount, false);
                axle.position = renderer.bounds.center;
                float radius = renderer.bounds.extents.y;
                part.SetParent(axle, true);
                train.Wheels.Add((axle, Mathf.Max(.01f, radius)));
                if (car == 0 && part.name.Contains("BigWheel"))
                {
                    train.DriveAxle = axle;
                    train.DriveRadius = radius;
                }
            }
        }

        private AudioClip trainWhistle;
        private Material steamPaint;
        private Texture2D steamNoise;
        private ParticleSystem steam, trainWool;
        private Material trainWoolPaint;

        private void PrepareSteam()
        {
            // Share a noise field across engines without consuming gameplay random numbers.
            var noise = new System.Random(781);
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)noise.Next(256), (byte)noise.Next(256), 0, 255);
            steamNoise = new Texture2D(64, 64, TextureFormat.RGBA32, false, true)
                { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            steamNoise.SetPixels32(pixels);
            steamNoise.Apply(false, true);
            steamPaint = new Material(Resources.Load<Shader>("ToyDash/ExpressSteam")) { mainTexture = steamNoise };
            steam = new GameObject("Express steam").AddComponent<ParticleSystem>();
            steam.transform.SetParent(transform, false);
            var main = steam.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 192;
            var drag = steam.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 100f;
            drag.drag = .85f;
            var emission = steam.emission;
            emission.enabled = false;
            var fade = steam.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.78f, 0), new GradientAlphaKey(.68f, .19f),
                    new GradientAlphaKey(.23f, .56f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var growth = steam.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, .32f, 3f, 3f), new Keyframe(.3f, 1.08f, 1.6f, 1.6f),
                new Keyframe(1, 2.15f, .9f, .9f)));
            steam.GetComponent<ParticleSystemRenderer>().sharedMaterial = steamPaint;
            trainWoolPaint = new Material(Resources.Load<Shader>("ToyDash/ParcelPuff"));
            trainWool = new GameObject("Express wool").AddComponent<ParticleSystem>();
            trainWool.transform.SetParent(transform,false);
            var woolMain = trainWool.main;
            woolMain.simulationSpace = ParticleSystemSimulationSpace.World;
            woolMain.gravityModifier = 1.65f;
            woolMain.maxParticles = 96;
            var woolEmission = trainWool.emission;
            woolEmission.enabled = false;
            var size = trainWool.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(.25f,1,1,0));
            trainWool.GetComponent<ParticleSystemRenderer>().sharedMaterial = trainWoolPaint;
        }

        private Material trackPaint, windowPaint, trainRuby, trainTeal, beamPaint;
        private float nextSteam;
        private ToyDashColorGrade trainGrade;

        private readonly Dictionary<Material,Material> trainCoatings = new();
        private Shader sightlineShader;
        private static readonly int RiderCenter = Shader.PropertyToID("_Rider");

        private Material CoatTrain(Material source)
        {
            if (!sightlineShader || !sightlineShader.isSupported) return source;
            if (trainCoatings.TryGetValue(source, out var coat)) return coat;
            coat = new Material(sightlineShader) { color = source.color };
            if (source.HasProperty("_EmissionColor"))
                coat.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
            else if (source == windowPaint) coat.SetColor("_EmissionColor", source.color);
            trainCoatings.Add(source, coat);
            return coat;
        }

        private Express CreateExpress(Transform root, int index)
        {
            if (!trainModel)
            {
                sightlineShader = Resources.Load<Shader>("ToyDash/ExpressSightline");
                PrepareSteam();
                trainWhistle = Resources.Load<AudioClip>("ToyDash/ExpressWhistle");
                trainModel = Resources.Load<GameObject>("ToyDash/Steam/Locomotive");
                passengerModel = Resources.Load<GameObject>("ToyDash/Steam/Passenger");
                freightModel = Resources.Load<GameObject>("ToyDash/Steam/Wagon");
                trackPaint = new Material(Resources.Load<Shader>("ToyDash/MidnightTrack"));
                beamPaint = new Material(Resources.Load<Shader>("ToyDash/ExpressBeam"));
                windowPaint = new Material(trainSignal) { color = new Color(1, .79f, .32f) };
                trainRuby = GiftPaint(new Color(.77f, .05f, .09f));
                trainTeal = GiftPaint(new Color(.035f, .49f, .41f));
                trainGrade = view ? view.GetComponent<ToyDashColorGrade>() : null;
            }
            // Lock each consist's dimensions when its warning appears.
            var train = new Express { Scale = WorldGiftScale };
            var engine = train.Engine = new GameObject("Toy Locomotive").transform;
            engine.SetParent(root, false);
            var enamel = (index % 4) switch { 0 => trainBlue, 1 => trainRuby, 2 => trainTeal, _ => giftGold };
            AddSteamCar(train, trainModel, 0, enamel);
            for (int car = 1; car <= CarriageCount; car++)
                AddSteamCar(train, car % 2 == 1 ? passengerModel : freightModel, car, enamel);
            var lamp = new GameObject("Headlight").AddComponent<Light>();
            lamp.transform.SetParent(engine, false);
            lamp.transform.localPosition = new Vector3(0, 1.85f, 3.22f) * GiftModelScale;
            lamp.transform.localRotation = Quaternion.Euler(19, 0, 0);
            lamp.type = LightType.Spot;
            lamp.color = new Color(1, .68f, .3f);
            lamp.spotAngle = 62;
            lamp.intensity = 9;
            lamp.range = 14f * train.Scale;
            Mark(engine, PrimitiveType.Sphere, lamp.transform.localPosition, new Vector3(.94f,.94f,.38f), windowPaint);
            if (train.DriveAxle)
            {
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity, width = 0;
                foreach (var (pivot, radius) in train.Wheels)
                {
                    if (pivot.parent != engine || radius < train.DriveRadius * .9f) continue;
                    lo = Mathf.Min(lo, pivot.localPosition.z);
                    hi = Mathf.Max(hi, pivot.localPosition.z);
                    width = Mathf.Max(width, pivot.GetComponentInChildren<Renderer>().bounds.extents.x);
                }
                for (int j = 0; j < 2; j++)
                {
                    var crank = train.Rods[j] = new GameObject("Crank").transform;
                    crank.SetParent(engine, false);
                    var rod = Mark(crank, PrimitiveType.Cube, new Vector3((2*j-1)*(width+.04f),
                        train.DriveAxle.localPosition.y, (lo+hi)*.5f), new Vector3(.1f,.13f,hi-lo+.2f), CoatTrain(giftGold));
                    foreach (float z in new[] { lo, hi })
                        Mark(crank, PrimitiveType.Sphere, new Vector3(rod.localPosition.x, rod.localPosition.y, z),
                            Vector3.one*.24f, CoatTrain(trainRuby));
                }
            }
            engine.localScale = Vector3.one * train.Scale;

            train.Lane = new GameObject("Train warning").transform;
            train.Lane.SetParent(root, false);
            train.Beam = Mark(train.Lane, PrimitiveType.Quad, Vector3.zero, new Vector3(6,11,1)*train.Scale, beamPaint);
            train.Beam.localRotation = Quaternion.Euler(90,0,0);
            var surface = Mark(train.Lane, PrimitiveType.Quad, Vector3.zero, new Vector3(4, 34, 1), trackPaint);
            surface.localRotation = Quaternion.Euler(90, 0, 0);
            train.Track = surface.GetComponent<Renderer>();
            train.Track.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            train.SignalPost = new GameObject("Crossing light").transform;
            train.SignalPost.SetParent(train.Lane, false);
            train.SignalPost.localPosition = new Vector3(-2.15f, 0, 2.6f) * train.Scale;
            train.SignalPost.localScale = Vector3.one * train.Scale;
            Mark(train.SignalPost, PrimitiveType.Cylinder, new Vector3(0, 1, 0), new Vector3(.13f, 1, .13f), giftGold);
            Mark(train.SignalPost, PrimitiveType.Cube, new Vector3(0, .1f, 0), new Vector3(.62f, .2f, .62f), giftInk);
            Mark(train.SignalPost, PrimitiveType.Cube, new Vector3(0, 1.6f, 0), new Vector3(1.12f, .53f, .22f), giftInk);
            for (int j = 0; j < 2; j++)
            {
                int side = j * 2 - 1;
                Mark(train.SignalPost, PrimitiveType.Cube, new Vector3(0, 2.15f, 0), new Vector3(1.13f, .17f, .12f), giftGold)
                    .localRotation = Quaternion.Euler(0, 0, side * 35);
                train.Signals[j] = Mark(train.SignalPost, PrimitiveType.Sphere, new Vector3(side * .26f, 1.6f, 0),
                    Vector3.one * .415f, trainSignal);
            }
            var opposite = Instantiate(train.SignalPost, train.Lane);
            opposite.localPosition = -train.SignalPost.localPosition;
            for (int j = 0; j < 2; j++)
            {
                train.Signals[j+2] = opposite.GetChild(train.Signals[j].GetSiblingIndex());
                var post = j == 0 ? train.SignalPost : opposite;
                var gate = train.Gates[j] = new GameObject("Crossing arm").transform;
                gate.SetParent(post, false);
                gate.localPosition = Vector3.up * 1.12f;
                for (int k = 0; k < 6; k++)
                    Mark(gate, PrimitiveType.Cube, Vector3.right * ((k+.5f)*.34f),
                        new Vector3(.34f,.16f,.14f), k%2 == 0 ? trainSignal : windowPaint);
            }
            engine.gameObject.SetActive(false);
            train.Lane.gameObject.SetActive(false);
            return train;
        }

        private void BuildTrain(GiftEffect gift)
        {
            trainHasHit = false;
            // Roll once for the whole gift, then split the exact total across all ten hits.
            gift.SheepBudget = Random.Range(400, 601);
            gift.Trains = new Express[TrainPassCount];
            // Offset successive convoys even when the camera and player stay still.
            float heading = 8f + (spectacleDone[17] % 6) * 10f;
            Vector3 across = view ? Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized : Vector3.right;
            gift.TrainHeading = Quaternion.Euler(0, heading, 0) * across;
        }

        private float TrainBoundary(Vector3 origin, Vector3 direction, float scale = 1f)
        {
            float x = direction.x >= 0 ? roomBounds.max.x : roomBounds.min.x;
            float z = direction.z >= 0 ? roomBounds.max.z : roomBounds.min.z;
            float dx = Mathf.Abs(direction.x) < .0001f ? float.PositiveInfinity : (x - origin.x) / direction.x;
            float dz = Mathf.Abs(direction.z) < .0001f ? float.PositiveInfinity : (z - origin.z) / direction.z;
            // Clear the wall with the full width of the carriage before recycling it.
            return Mathf.Max(0, Mathf.Min(dx, dz)) + 4f * scale;
        }

        private void LockTrainRoute(GiftEffect gift, Vector3 feet)
        {
            // Each crossing keeps its rolling cars until ReleaseGiftRoot ends the entire gift.
            int index = gift.NextPass;
            var train = gift.Trains[index] = CreateExpress(gift.Root, index);
            train.Lane.rotation = Quaternion.LookRotation(Quaternion.Euler(0, index * 137.5f, 0) * gift.TrainHeading);
            train.Finale = gift.NextPass == TrainPassCount - 1;
            // Keep a warning even after a delayed pass.
            float untilHit = (gift.NextPass + 1) * TrainHitInterval - gift.Age;
            train.Lead = Mathf.Clamp(untilHit, .4f, WarningLead(gift.NextPass));
            train.Started = gift.Age;
            gift.NextPass++;
            Vector3 lead = player.PredictTrainOffset(train.Lead, feet.y);
            // Limit extrapolation during a bounce, especially beside furniture.
            Vector3 target = feet + Vector3.ClampMagnitude(lead, player.TrainFlip < 1f ? 2.3f : 5f);
            target.x = Mathf.Clamp(target.x, roomBounds.min.x + .6f, roomBounds.max.x - .6f);
            target.z = Mathf.Clamp(target.z, roomBounds.min.z + .6f, roomBounds.max.z - .6f);
            target.y = gift.RailHeight;
            train.Lane.position = target;
            train.Entry = TrainBoundary(target, -train.Lane.forward, train.Scale);
            train.Exit = TrainBoundary(target, train.Lane.forward, train.Scale);
            train.Touching = false;
            train.LastX = train.Lane.InverseTransformPoint(feet).x;
            // Preserve the time between passing carriages as their length increases.
            train.Speed = CrossingSpeed * train.Scale;
            train.Travel = -train.Entry;
            float length = train.Entry + train.Exit;
            train.Track.transform.localScale = new Vector3(4 * GiftModelScale * train.Scale, length, 1);
            train.Track.transform.localPosition = Vector3.forward * ((train.Exit - train.Entry) * .5f);
            train.Properties.SetFloat("_Length", length / train.Scale);
            train.Properties.SetFloat("_Entry", train.Entry / train.Scale);
            train.Lane.gameObject.SetActive(true);
            // Reuse the same sleepers for all ten passes. At ground level the track shader takes over.
            if (gift.FallingTies == null)
            {
                gift.FallingTies = new Transform[9];
                for (int k = 0; k < gift.FallingTies.Length; k++)
                    gift.FallingTies[k] = Mark(gift.Root, PrimitiveType.Cube, Vector3.zero,
                        Vector3.one, giftGold);
            }
            foreach (var tie in gift.FallingTies)
            {
                tie.SetParent(train.Lane, false);
                tie.localScale = new Vector3(2.96f,.095f,.19f)*train.Scale;
            }
            if (feedbackAudio != null && trainWhistle) feedbackAudio.PlayOneShot(trainWhistle, .38f);
        }

        private void TickTrain(GiftEffect gift, Vector3 feet)
        {
            // Side impacts can keep the rider airborne. Keep the tracks at the last ground height.
            bool grounded = player.IsGrounded;
            if (grounded) gift.RailHeight = feet.y;
            if ((grounded || gift.NextPass > 0) && gift.NextPass == gift.TrainHits && gift.NextPass < TrainPassCount &&
                gift.Age >= gift.StarStart + .19f &&
                gift.Age >= (gift.NextPass + 1) * TrainHitInterval - WarningLead(gift.NextPass))
                LockTrainRoute(gift, feet);
            bool smoke = gift.Age >= gift.NextTick;
            if (smoke) gift.NextTick = gift.Age + .095f;
            bool vent = Time.time >= nextSteam;
            if (vent) nextSteam = Time.time + .04f;
            for (int i = 0; i < gift.NextPass; i++)
            {
                var train = gift.Trains[i];
                var engine = train.Engine;
                // Wait only if the rider has actually cleared the engine vertically.
                if (!train.Hit && (feet.y >= gift.RailHeight + train.Height ||
                    feet.y + playerCapsule.bounds.size.y < gift.RailHeight)) train.Started += Time.deltaTime;
                float phase = gift.Age - train.Started;
                if (!train.Hit)
                {
                    float approach = Mathf.SmoothStep(0f, 1f, phase / train.Lead);
                    var target = Vector3.Lerp(train.Lane.position, feet, approach);
                    target.y = gift.RailHeight;
                    train.Lane.position = target;
                }
                float previous = train.Travel;
                train.Travel = Mathf.Max(-train.Entry, (phase - train.Lead) * train.Speed - train.Nose);
                // Keep the nose at the contact plane for one rendered frame, even on a slow frame.
                if (!train.Hit) train.Travel = Mathf.Min(train.Travel, -train.Nose);
                float approachTime = Mathf.Clamp01(phase / train.Lead);
                float build = Mathf.Clamp01(approachTime * 1.9f);
                train.Properties.SetFloat("_Build", build);
                if (i == gift.NextPass-1 && !train.Hit)
                {
                    float front = Mathf.Lerp(-Mathf.Min(train.Entry/train.Scale,16),
                        Mathf.Min(train.Exit/train.Scale,16)+3,build);
                    for (int k = 0; k < gift.FallingTies.Length; k++)
                    {
                        var tie = gift.FallingTies[k];
                        float z = (Mathf.Floor(front/.62f)+k-.5f)*.62f;
                        float fall = Mathf.Clamp01((front-z+4.3f)/5.4f);
                        tie.gameObject.SetActive(build < 1 && z*train.Scale < train.Exit &&
                            z*train.Scale > -train.Entry && fall > 0 && fall < 1);
                        tie.localPosition = new Vector3(0,1.8f*(1-fall*fall),z)*train.Scale;
                        tie.localRotation = Quaternion.Euler(0,0,23*(1-fall));
                    }
                }
                train.Properties.SetFloat("_Tail", -train.Entry / train.Scale);
                train.Properties.SetFloat("_Phase", phase);
                train.Track.SetPropertyBlock(train.Properties);
                for (int j = 0; j < 2; j++)
                {
                    var gate = train.Gates[j];
                    gate.parent.gameObject.SetActive(!train.Hit);
                    if (train.Hit) continue;
                    gate.localRotation = Quaternion.Euler(0, j*180, Mathf.SmoothStep(83,0,approachTime*2));
                    for (int k = 0; k < 2; k++)
                        train.Signals[2*j+k].gameObject.SetActive(((int)(phase*7)+j+k)%2 == 0);
                }
                float noseZ = train.Travel + train.Nose;
                train.Beam.gameObject.SetActive(noseZ < 12f*train.Scale);
                if (train.Beam.gameObject.activeSelf)
                {
                    train.Beam.localPosition = Vector3.forward*noseZ + new Vector3(0,1.85f,5.5f)*train.Scale;
                    // Rotate the light shaft around the tracks so it stays visible at low camera angles.
                    if (view)
                    {
                        Vector3 eye = train.Lane.InverseTransformDirection(view.transform.position-train.Beam.position);
                        train.Beam.localRotation = Quaternion.AngleAxis(Mathf.Atan2(-eye.x,eye.y)*Mathf.Rad2Deg,
                            Vector3.forward)*Quaternion.Euler(90,0,0);
                    }
                }
                if (!train.Vented)
                {
                    train.Vented = true;
                    for (int k = -2; k <= 2; k++)
                        steam.Emit(new ParticleSystem.EmitParams {
                            position = train.Lane.position + train.Lane.forward*noseZ +
                                (Vector3.up*1.55f + train.Lane.right*k)*train.Scale,
                            velocity = train.Lane.right*k*1.4f + Vector3.up,
                            startColor = new Color(.86f,.87f,1,.76f), startSize = 5f*train.Scale,
                            startLifetime = .52f, rotation = k*77f }, 1);
                }
                if (train.Travel <= -train.Entry) continue;
                Vector3 direction = train.Lane.forward;
                float travel = train.Travel;
                engine.gameObject.SetActive(approachTime >= .14f);
                engine.SetPositionAndRotation(train.Lane.position + direction * travel, train.Lane.rotation);
                // Keep the pool centred on the crossing. Only move cars beyond the shader's fade range.
                float behind = (travel - train.Lane.InverseTransformPoint(feet).z) / train.Scale - EngineRear;
                int first = Mathf.Max(0, Mathf.FloorToInt(behind / CarLength) - CarriageCount / 2);
                for (int k = first; k < first + CarriageCount; k++)
                    train.Cars[k % CarriageCount].localPosition = Vector3.back * (EngineRear + (k + .5f) * CarLength);
                float distance = (travel + train.Entry) / train.Scale;
                foreach (var wheel in train.Wheels)
                    wheel.pivot.localRotation = Quaternion.Euler(distance / wheel.radius * Mathf.Rad2Deg, 0, 0);
                bool near = (engine.position - feet).sqrMagnitude < 28f * 28f;
                if (near && train.DriveAxle)
                    for (int j = 0; j < 2; j++)
                        train.Rods[j].localPosition = train.DriveAxle.localRotation *
                            (j == 0 ? Vector3.up : Vector3.forward) * (.53f * train.DriveRadius);
                if (vent && near && engine.gameObject.activeSelf)
                {
                    // A dense jet at the stack opens into a slower, billowing plume.
                    Vector3 stack = engine.TransformPoint(new Vector3(0, 3.6f, 1.35f) * GiftModelScale);
                    float pulse = Mathf.Sin(distance * 2.2f);
                    float swirl = Mathf.Sin(phase * 6.2f + i) + .35f * Mathf.Sin(phase * 28f);
                    steam.Emit(new ParticleSystem.EmitParams
                    {
                        position = stack,
                        velocity = Vector3.up * (4.6f + .8f * pulse) + direction * 2.2f + engine.right * swirl,
                        startSize = (2.5f + 1.35f * pulse)*Mathf.Sqrt(train.Scale),
                        startColor = new Color(1f, .97f, .87f),
                        rotation = 83f * swirl,
                        angularVelocity = 46f * pulse,
                        startLifetime = 1.36f
                    }, 1);
                    steam.Emit(new ParticleSystem.EmitParams
                    {
                        position = stack + Vector3.up * .18f,
                        velocity = Vector3.up * (6.4f + pulse) + direction * 8f,
                        startSize = 1.65f,
                        rotation = 60f * pulse,
                        startColor = new Color(1f, .98f, .88f, .9f),
                        startLifetime = .38f
                    }, 1);
                }
                if (smoke && near && engine.gameObject.activeSelf)
                {
                    for (int side = -1; side <= 1; side += 2)
                        EmitActionBurst(engine.TransformPoint(new Vector3(side*.85f,.1f,-1f)), new Color(1,.48f,.035f),
                            7, Vector3.up*2 - direction*5 + engine.right*side, .16f, .28f);
                }
                Vector3 localFeet = train.Lane.InverseTransformPoint(feet);
                float radius = playerCapsule.bounds.extents.x;
                // Only the first hit per pass spends sheep. Later contacts still launch the rider.
                float nose = train.Nose;
                // Sweep the nose against the shell independently of player damage.
                if (grounded && !train.Hit && !train.HitBall && ball && ball.gameObject.activeSelf)
                {
                    Vector3 p = train.Lane.InverseTransformPoint(ball.position);
                    Vector3 nearest = new Vector3(
                        Mathf.Clamp(p.x, -.69f * TrainScale * train.Scale, .69f * TrainScale * train.Scale),
                        Mathf.Clamp(p.y, 0, train.Height),
                        Mathf.Clamp(p.z, Mathf.Min(previous, travel) + nose, Mathf.Max(previous, travel) + nose));
                    if ((nearest - p).sqrMagnitude <= this.radius * this.radius)
                        StrikeTrainBall(train, direction);
                }
                if (!train.Hit && TrainTouches(train, feet, radius, playerCapsule.bounds.size.y))
                {
                    train.Side = Mathf.Abs(localFeet.x) > .1f ? Mathf.Sign(localFeet.x) :
                        PickTrainExit(gift, train, feet);
                    Vector3 push = (train.Lane.right * train.Side + direction * .35f).normalized;
                    float apex = train.Finale ? 4f : gift.TrainHits switch
                    {
                        0 => 1.5f, 1 => 2f, < 5 => 2.5f, _ => 3f
                    };
                    float height = Mathf.Min(TrainHeadroom(feet), Mathf.Max(.85f, apex - Mathf.Max(0, localFeet.y)));
                    if (player.TryReceiveTrainHit(push, height, train.Finale, TrainPushSpeed))
                    {
                        train.Hit = trainHasHit = true;
                        foreach (var tie in gift.FallingTies) tie.gameObject.SetActive(false);
                        train.Touching = true;
                        gift.TrainHits++;
                        gift.StarStart = gift.Age;
                        if (gift.TrainStars == null)
                        {
                            gift.TrainStars = new Transform[5];
                            for (int j = 0; j < gift.TrainStars.Length; j++)
                            {
                                var star = new GameObject("Train impact star");
                                star.transform.SetParent(gift.Root, false);
                                AddFlatStar(star);
                                gift.TrainStars[j] = star.transform;
                            }
                        }
                        if (!train.HitBall) StrikeTrainBall(train, push);
                        int beforeHit = Round.SheepCount;
                        Round.ApplyGiftDelta(gift.Slot, -ToyGiftQueue.Share(gift.SheepBudget, gift.TrainHits-1, TrainPassCount), gift.MetricTag);
                        LastDamage = beforeHit - Round.SheepCount;
                        trainLoss = LastDamage > 0;
                        PlayContactFeedback(false, feet, true, .92f + gift.TrainHits * .045f);
                        if (LastDamage > 0) ShowContactFlash(feet - push, LastDamage, trainHit: true);
                        TrainImpact(feet, push, true);
                        if (trainGrade) trainGrade.TrainStrike(playerCapsule.bounds.center);
                        ScatterTrainWool(feet, push, train.Scale);
                    }
                }
                var contacts = train.Contacts;
                foreach (var sheep in flock)
                {
                    var agent = sheep.Agent;
                    if (!agent || sheep.Trap != null || sheep.MagnetPull ||
                        sheep.JumpDuration > 0 || !agent.isOnNavMesh || agent.isOnOffMeshLink) continue;
                    Vector3 origin = agent.transform.position;
                    if ((origin - feet).sqrMagnitude > 29f * 29f || !TrainTouches(train, origin, agent.radius))
                    {
                        contacts.Remove(sheep);
                        continue;
                    }
                    if (!contacts.Add(sheep)) continue;

                    // Throw clear once per contact, allowing another hit after leaving the lane.
                    float side = Mathf.Sign(Vector3.Dot(origin - train.Lane.position, train.Lane.right));
                    Vector3 outward = (train.Lane.right * side + direction * .65f).normalized;
                    BounceSheep(sheep, origin, outward, 5f);
                    TrainImpact(origin, outward, false);
                }
            }
            ResolveTrainSides(gift);
            if (gift.TrainStars == null || !view) return;
            float t = Mathf.Clamp01((gift.Age - gift.StarStart) / .42f);
            for (int j = 0; j < gift.TrainStars.Length; j++)
            {
                var star = gift.TrainStars[j];
                star.gameObject.SetActive(t < 1f);
                if (t >= 1f) continue;
                float angle = 360f * j / gift.TrainStars.Length + t * 155f;
                var rotation = view.transform.rotation * Quaternion.Euler(0, 0, angle);
                Vector3 crown = playerCapsule.bounds.center + view.transform.up * playerCapsule.bounds.extents.y;
                star.SetPositionAndRotation(crown + rotation * Vector3.up * (.55f + .75f * t), rotation);
                star.localScale = Vector3.one * (.5f * (1f - t * t));
            }
        }

        private void ScatterTrainWool(Vector3 feet, Vector3 push, float scale)
        {
            bool shell = HasContactBall && view;
            Vector3 origin = shell ? ball.position - view.transform.forward*(radius*.8f) : feet + Vector3.up;
            for (int i = 0; i < 34; i++)
            {
                Vector3 ray = shell ? view.transform.rotation * Quaternion.Euler(0,0,i*137.5f)*Vector3.right
                    : Quaternion.AngleAxis(i*137.5f, Vector3.up)*push.normalized;
                Vector3 velocity = (ray*(6+i%7) + Vector3.up*(2+i%4))*Mathf.Sqrt(scale);
                Vector3 start = origin + ray*(shell ? radius*.82f : scale);
                trainWool.Emit(new ParticleSystem.EmitParams {
                    position = start, velocity = velocity, startSize = .18f*scale,
                    startColor = Color.white, startLifetime = .36f }, 1);
                if (i%2 != 0) continue;
                trainWool.Emit(new ParticleSystem.EmitParams {
                    position = start, velocity = velocity*1.15f, startSize = (.61f+.13f*(i%4))*scale,
                    startColor = new Color(1,.98f,.91f), startLifetime = .62f, rotation = i*47 }, 1);
            }
        }

        private float TrainHeadroom(Vector3 feet)
        {
            Vector3 top = feet + Vector3.up * (playerCapsule.bounds.size.y + .08f);
            return Physics.Raycast(top, Vector3.up, out var roof, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, roof.distance - .18f) : 4f;
        }

        private float PickTrainExit(GiftEffect gift, Express incoming, Vector3 feet)
        {
            float Clearance(float side)
            {
                Vector3 axis = incoming.Lane.right * side;
                float space = Mathf.Min(6f, TrainBoundary(feet, axis) - 4f);
                if (Physics.SphereCast(playerCapsule.bounds.center, playerCapsule.bounds.extents.x,
                    axis, out var wall, space, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    space = wall.distance;
                foreach (var other in gift.Trains)
                {
                    if (other == null || !other.Hit) continue;
                    float x = other.Lane.InverseTransformPoint(feet).x;
                    float approach = -Mathf.Sign(x) * Vector3.Dot(axis, other.Lane.right);
                    if (approach > .01f) space = Mathf.Min(space, (Mathf.Abs(x) - 1.55f * other.Scale) / approach);
                }
                return space;
            }
            return Clearance(1f) >= Clearance(-1f) ? 1f : -1f;
        }

        private void TrainImpact(Vector3 origin, Vector3 outward, bool rider)
        {
            Vector3 hit = origin + Vector3.up * (rider ? 1f : .72f);
            EmitActionBurst(hit, Color.white, rider ? 10 : 4, outward * 2f, rider ? .48f : .32f, .13f);
            EmitActionBurst(hit, new Color(1f, .57f, .04f), rider ? 22 : 9,
                outward * 4f + Vector3.up * 5f, rider ? .26f : .19f, .44f);
            // A fan of sparks rises above the roof before fading.
            int rays = rider ? 14 : 7;
            for (int j = 0; j < rays; j++)
            {
                var radial = Quaternion.AngleAxis(360f * j / rays, Vector3.up) * outward;
                feedbackBurst.Emit(new ParticleSystem.EmitParams
                {
                    position = hit + radial * .35f,
                    velocity = radial * 5f + Vector3.up * (j % 2 == 0 ? 10f : 7f),
                    startColor = j % 2 == 0 ? Color.white : new Color(1f, .75f, .08f),
                    startSize = rider ? .54f : .39f,
                    startLifetime = .48f
                }, 1);
            }
        }

        private void ResolveTrainSides(GiftEffect gift)
        {
            float radius = playerCapsule.bounds.extents.x;
            float height = playerCapsule.bounds.size.y;
            // Keep the incoming side even if one movement step crosses the entire train.
            // Repeat projection at intersections so one correction cannot push through another lane.
            for (int iteration = 0; iteration < 4; iteration++)
            {
                bool moved = false;
                foreach (var train in gift.Trains)
                {
                    if (train == null || !train.Hit) continue;
                    Vector3 feet = player.FootPosition;
                    Vector3 local = train.Lane.InverseTransformPoint(feet);
                    float limit = TrainHalfWidth(train, local.z) + radius;
                    if (!InsideTrainSpan(train, local, radius, height))
                    {
                        train.Touching = false;
                        train.LastX = local.x;
                        continue;
                    }
                    if (!train.Touching)
                        train.Side = Mathf.Sign(Mathf.Abs(train.LastX) > .01f ? train.LastX : local.x);
                    float gap = local.x * train.Side - limit;
                    if (gap < 0f)
                    {
                        Vector3 away = train.Lane.right * train.Side;
                        // Multiple crossings can meet in mid-air. Limit the apex relative to the rail,
                        // rather than adding another full launch to the current flight.
                        float lift = Mathf.Max(.25f, 2.6f - Mathf.Max(0f, local.y));
                        if (!train.Touching && player.TrainFlip >= 1f &&
                            player.TryReceiveTrainHit(away, Mathf.Min(lift, TrainHeadroom(feet)), false, TrainPushSpeed))
                        {
                            TrainImpact(feet, away, true);
                            PlayContactFeedback(false, feet, false);
                        }
                        train.Touching = true;
                        playerCapsule.Move(away * (.045f - gap));
                        moved = true;
                    }
                    else if (gap > .18f) train.Touching = false;
                    train.LastX = local.x;
                }
                if (!moved) break;
            }
        }

        private static float TrainHalfWidth(Express train, float z) =>
            (z < train.Travel - train.Rear ? 1.06f : 1.44f) * GiftModelScale * train.Scale;

        private static bool InsideTrainSpan(Express train, Vector3 local, float radius, float height) =>
            local.z >= -train.Entry - radius && local.z <= train.Exit + radius &&
            local.z <= train.Travel + train.Nose + radius &&
            local.y + height >= 0 && local.y < (local.z < train.Travel - train.Rear ? 3f * GiftModelScale * train.Scale : train.Height);

        private static bool TrainTouches(Express train, Vector3 point, float radius, float height = .5f)
        {
            Vector3 local = train.Lane.InverseTransformPoint(point);
            return Mathf.Abs(local.x) < TrainHalfWidth(train, local.z) + radius &&
                   InsideTrainSpan(train, local, radius, height);
        }

        internal event Action<int, Vector3, int, string, string> OwnerFootImpact;
        private Material shoeLeather, shoeWhite, waveBlue;
        private AudioClip ownerLaugh;
        private static AudioClip MakeOwnerLaugh()
        {
            const int rate = 22050;
            var samples = new float[rate / 2];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float beat = i * 6f / rate;
                float t = Mathf.Repeat(beat, 1f);
                phase += 2f * Mathf.PI * (210f - 80f * t - 12f * Mathf.Floor(beat)) / rate;
                float vowel = Mathf.Sin(phase) + .42f * Mathf.Sin(phase * 4f) + .21f * Mathf.Sin(phase * 7f);
                samples[i] = vowel * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .77f)) * .3f;
            }
            var clip = AudioClip.Create("Owner laugh", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
#if UNITY_EDITOR
        public int LabFootContacts { get; private set; }
#endif
        private const float FootDuration = 15f;
        private const float FootWarningSeconds = .5f;
        private const float FootSwingStart = FootWarningSeconds - .2f;
        private const float PortraitHold = .5f;
        private const float PortraitReturn = .5f;
        private const float FootLeadIn = PortraitHold + PortraitReturn + .05f - FootSwingStart;
        private float ShoeScale => 1.45f * WorldGiftScale;
        private const float FootHalfWidth = 1.35f * GiftModelScale;
        private const float FootHalfLength = 1.9f * GiftModelScale;
        // Absolute contacts keep the accelerating finish independent of frame rate.
        private static readonly float[] FootHits = {
            FootWarningSeconds, 1.33f, 2.10f, 2.80f, 3.45f, 4.05f, 4.60f, 5.10f, 5.56f,
            6.56f, 7.36f, 8.03f, 8.59f, 9.04f, 9.40f, 9.68f, 9.90f, 10.06f, 12.61f, 14.24f
        };
        // Reserve the outer hits first. The fivefold finale absorbs integer rounding.
        private static int MainFootShare(int total, int hit)
        {
            int main = total - StormHits * StormPoints;
            int regular = main / (FootHits.Length + 4);
            return hit == FootHits.Length ? main - regular * (FootHits.Length - 1) : regular;
        }

        private const int SkyKick = 9;
        private const float SkyDropTime = .22f;
        internal static bool IsOwnerKick(int hit) => hit >= 1 && hit <= SkyKick;
        private Vector3 KickVelocity(int hit)
        {
            // Reverse the pass while shortening each beat. End with a near-vertical lob.
            Vector3 local = hit switch
            {
                1 => new Vector3(-19, 13, 5),
                2 => new Vector3(24, 8, -7),
                3 => new Vector3(-7, 10, 23),
                4 => new Vector3(6, 6, -25),
                5 => new Vector3(22, 10, 14),
                6 => new Vector3(-25, 6, -16),
                7 => new Vector3(-24, 9, 13),
                8 => new Vector3(28, 3, -14),
                SkyKick => new Vector3(2, 23, 1),
                _ => Vector3.zero
            };
            return Quaternion.LookRotation(ViewForward()) * local;
        }
        // Slot 19 is exclusive, so one rig covers queued and interrupted gifts.
        private Transform footRig;
        private Transform[] footActors;

        private void ReleaseGiftRoot(GiftEffect gift)
        {
            if (gift.Quake != null) EndQuake(gift.Quake);
            ClearRocketExtras(gift);
            if (gift.Slot == 19) EndMarch(gift);
            else Destroy(gift.Root.gameObject);
        }

        private void PrepareOwnerFoot()
        {
            if (footRig) return;
            EnsureGiftMaterials();
            footRig = GiftRoot(ToyGiftQueue.Effects[19]);
            footRig.gameObject.SetActive(false);
            if (!ownerLaugh) ownerLaugh = MakeOwnerLaugh();
            if (!footWarning) footWarning = new Material(Resources.Load<Shader>("ToyDash/FootWarning"));
            var warning = footProjector = new GameObject("Foot warning").AddComponent<Projector>();
            warning.transform.SetParent(footRig, false);
            warning.transform.localPosition = Vector3.up * 1.6f;
            warning.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            warning.orthographic = true;
            warning.orthographicSize = FootHalfLength + .1f;
            warning.aspectRatio = 1;
            warning.nearClipPlane = .01f;
            warning.farClipPlane = 3.2f;
            warning.material = footWarning;
            var opposite = CreateSneaker(footRig);
            opposite.name = "67 opposite foot";
            opposite.gameObject.SetActive(false);
            footActors = new[] { warning.transform, CreateSneaker(footRig), BuildStompWave(footRig), opposite };
            PrepareFootStorm();
        }

        private void BuildFoot(GiftEffect gift)
        {
            Round.EnterPhase(Polarity.Chase);
            PrepareOwnerFoot();
            // Pre-roll keeps the existing hits, storm and scoring on their shared clock.
            gift.Age = -FootLeadIn;
            gift.Root = footRig;
            gift.Actors = footActors;
            footActors[0].localPosition = Vector3.up * 1.6f;
            footActors[0].gameObject.SetActive(true);
            footActors[2].gameObject.SetActive(false);
            footActors[3].gameObject.SetActive(false);
            footRig.gameObject.SetActive(true);
            gift.Root.rotation = Quaternion.LookRotation(ViewForward()) * Quaternion.Euler(0, 108f, 0);
            BeginFootStorm(gift);
        }

        private Projector footProjector;
        private Material footWarning;
        private readonly RaycastHit[] footSurfaces = new RaycastHit[16];

        private Vector3 GroundBelowPlayer(Vector3 feet, Vector3? fallback = null)
            => TryGroundBelow(feet, out var ground) ? ground : (fallback ?? feet);

        private bool TryGroundBelow(Vector3 feet, out Vector3 ground)
        {
            ground = default;
            // Drop the warning onto the surface below an airborne shepherdess.
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * .25f, Vector3.down, footSurfaces,
                40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = footSurfaces[i];
                if (hit.distance >= nearest || hit.normal.y < .5f || hit.transform.IsChildOf(player.transform)
                    || hit.collider.GetComponentInParent<NavMeshAgent>()) continue;
                nearest = hit.distance;
                ground = hit.point;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        private void ReleaseOwnerFoot()
        {
            FootDusk = Vector4.zero;
            EndFootStorm();
            if (player) player.ClearFootPress();
            if (orbit)
            {
                orbit.FootPortrait = null;
                orbit.FootFocus = 0f;
            }
        }

        // Route only the airborne portion around the shell. The warning, contact
        // pose and the motor's knockback remain anchored to the shepherdess.
        Vector3 FootApproach(Vector3 position, Vector3 side, float airborne)
        {
            if (WorldGiftScale <= 1f || airborne <= 0f) return position;
            float reach = radius + FootHalfWidth * ShoeScale;
            float dy = position.y - flockCenter.y;
            var horizontal = Vector3.ProjectOnPlane(position - flockCenter, Vector3.up);
            float along = Vector3.Dot(horizontal, side);
            float penetration = reach * reach - dy * dy - horizontal.sqrMagnitude;
            if (penetration <= 0f) return position;
            // Limit the correction on the far side to avoid snapping across the entire ball.
            float travel = Mathf.Sqrt(penetration + along * along) - along;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(airborne * 2f));
            return position + side * (Mathf.Min(travel, 2f * penetration / reach) * weight);
        }

        // Blend, impact glow, final wind-up, animation clock (frozen on pause).
        internal Vector4 FootDusk { get; private set; }

        private void TickFoot(GiftEffect gift, Vector3 feet)
        {
            float age = gift.Age;
            float introAge = age + FootLeadIn;
            float finale = FootHits[^1];
            float blend = Mathf.SmoothStep(0, 1, introAge / .3f)
                * Mathf.SmoothStep(0, 1, (FootDuration - age) / (FootDuration - finale));
            float charge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FootHits[^2], finale, age))
                * Mathf.SmoothStep(1, 0, (age - finale) / .08f);
            FootDusk = new Vector4(blend, 0, charge, introAge);
            float shoeScale = ShoeScale;
            footProjector.orthographicSize = (FootHalfLength + .1f) * shoeScale;
            Transform shoe = gift.Actors[1];
            // A tracking warning follows free movement. Only the previous impact stays fixed.
            Vector3 target = GroundBelowPlayer(feet);
            Vector3 shoeOffset = gift.Root.InverseTransformDirection(ViewForward()) * (FootHalfWidth * .94f);
            if (orbit)
            {
                float intro = age + FootLeadIn;
                orbit.FootPortrait = intro < PortraitHold + PortraitReturn ? player.GiftVisuals : null;
                orbit.FootReturn = Mathf.SmoothStep(0f, 1f, (intro - PortraitHold) / PortraitReturn);
                orbit.FootFocus = Mathf.Clamp01(Mathf.Min(age / .45f, (FootDuration - age) / .28f));
            }
            if (gift.StompIndex == 0)
            {
                gift.Root.position = gift.Origin = target;
                footWarning.SetMatrix("_WorldToTarget", Matrix4x4.Scale(new Vector3(
                    1f / (FootHalfWidth * shoeScale), 1f, 1f / (FootHalfLength * shoeScale))) * gift.Root.worldToLocalMatrix);
                footWarning.SetFloat("_Progress", Mathf.Clamp01(age / FootWarningSeconds));
                if (age < FootWarningSeconds)
                {
                    float fall = Mathf.InverseLerp(FootSwingStart, FootWarningSeconds, age);
                    Vector3 opener = KickVelocity(1).normalized;
                    shoe.position = feet - opener * (1.55f * shoeScale + 9f * (1f - fall * fall))
                        + Vector3.up * (.24f + opener.y * 9f * (1f - fall * fall));
                    shoe.position = FootApproach(shoe.position, -Vector3.ProjectOnPlane(opener, Vector3.up).normalized, 1f - fall);
                    shoe.rotation = Quaternion.LookRotation(opener);
                    AnimateStomp(gift, 0f, shoeScale);
                    return;
                }
                gift.Actors[0].gameObject.SetActive(false);
            }

            bool impact = false;
            while (gift.StompIndex < FootHits.Length && age >= FootHits[gift.StompIndex])
            {
                gift.StompIndex++;
                impact = true;
                ScatterKickedWool(gift.StompIndex, feet);
                // Queued gifts can replay their animation across a round boundary.
                if (gift.StompIndex <= gift.PaidStomps) continue;
                gift.PaidStomps = gift.StompIndex;
                if (gift.StompIndex == FootHits.Length) gift.Applied = true;
#if UNITY_EDITOR
                int previousScore = Round.Score;
#endif
                int before = Round.SheepCount;
                Round.ApplyGiftDelta(gift.Slot, -MainFootShare(ToyGiftQueue.OwnerSheep, gift.StompIndex), gift.MetricTag);
                animatedLoss += Mathf.Max(0, before - Round.SheepCount);
#if UNITY_EDITOR
                LabFootContacts = gift.StompIndex;
                LabFootScoreDelta = Round.Score - previousScore;
#endif
                int points = MainFootShare(ToyGiftQueue.OwnerPrice, gift.StompIndex);
                Vector3 screen = view ? view.WorldToScreenPoint(feet + Vector3.up * .8f) : Vector3.zero;
                FlyGiftSheep(screen, true, before - Round.SheepCount);
                OwnerFootImpact?.Invoke(gift.StompIndex, screen, points, gift.Name, gift.Avatar);
            }
            int count = gift.StompIndex;
            float elapsed = age - FootHits[count - 1];
            bool last = count == FootHits.Length;
            float pulse = Mathf.SmoothStep(1, 0, elapsed / (last ? .54f : .22f));
            FootDusk = new Vector4(blend, pulse * (last ? 1f : .32f), charge, introAge);
            bool kick = IsOwnerKick(count);
            bool nextKick = IsOwnerKick(count + 1);
            Vector3 right = Vector3.Cross(Vector3.up, ViewForward());
            Vector3 launch = KickVelocity(count);
            Vector3 strike = launch.normalized;
            float interval = last ? FootDuration - FootHits[count - 1] : FootHits[count] - FootHits[count - 1];
            float remaining = interval - elapsed;
            if (count == SkyKick && remaining < SkyDropTime)
            {
                // Sweep the controller with the sole. The landing beat owns damage and squash.
                player.DriveOwnerSlam(Mathf.Max(0, feet.y - target.y), remaining);
                feet = player.FootPosition;
            }
            float mainShake = 0f;
            if (impact)
            {
                player.ReceiveOwnerFoot(launch);
                feet = player.FootPosition;
                gift.Root.position = gift.Origin = feet;
                mainShake = last || count == SkyKick + 1 ? 1.25f : kick ? 1.05f : Mathf.Lerp(.32f, 1f, Mathf.InverseLerp(.1f, .55f, interval));
                if (feedbackAudio != null && (count == 1 || count == 5 || count == 9 || last))
                    feedbackAudio.PlayOneShot(ownerLaugh, .65f);
                StompBurst(target, last ? 24f : 4f * shoeScale, Vector3.ProjectOnPlane(launch, Vector3.up).normalized);
                feedbackAudio.PlayOneShot(feedbackAudio.Stomp, last ? .46f : .38f, 3,
                    last ? .83f : kick ? 1.38f : Mathf.Lerp(.94f, 1.24f, count / (float)FootHits.Length));
            }

            // Hold the final squash until the fivefold shoe begins its longer lift.
            if (!kick) player.ShowFootPress(impact ? 0f : elapsed - (last ? .31f : 0f));
            float phase = impact ? 0f : elapsed / interval;
            bool suspense = count == FootHits.Length - 1;
            AnimateStomp(gift, Mathf.Max(.001f, elapsed), shoeScale);
            Transform opposite = gift.Actors[3];
            Vector3 offset = gift.Root.TransformDirection(shoeOffset);
            if (last || suspense)
            {
                opposite.gameObject.SetActive(false);
                shoe.position = gift.Origin + offset;
                shoe.localRotation = Quaternion.identity;
            }
            else
            {
                bool left = count % 2 == 1;
                Transform departing = left ? shoe : opposite;
                Transform arriving = left ? opposite : shoe;
                float side = left ? 1f : -1f;
                Vector3 lateral = right * side;
                float exit = kick ? Ramp(0f,.52f,phase) : Ramp(.66f,1f,elapsed / Mathf.Min(.24f,interval*.75f));
                float fall = Mathf.Clamp01(1f - (interval - elapsed) / Mathf.Min(.32f, interval * .4f));
                float height = Mathf.Lerp(3.5f, 10f, Mathf.InverseLerp(.1f, .7f, interval));
                departing.position = gift.Origin + offset + (Vector3.up * height + lateral * 2.6f) * exit;
                arriving.position = feet + offset + (Vector3.up * height - lateral * 2.6f) * (1f - fall * fall);
                departing.localRotation = Quaternion.Euler(20f * exit, left ? 0f : 144f, 0);
                arriving.localRotation = Quaternion.Euler(-14f * (1f - fall), left ? 144f : 0f, 0);
                if (kick)
                {
                    departing.position = gift.Origin + strike * ((-1.55f + exit * 3.6f) * shoeScale)
                        + Vector3.up * (.24f + exit * exit * 2.4f);
                    departing.rotation = Quaternion.LookRotation(strike) * Quaternion.Euler(-exit*27f,0,0);
                }
                if (nextKick)
                {
                    Vector3 incoming = KickVelocity(count + 1).normalized;
                    float wind = 1f - fall * fall;
                    arriving.position = feet - incoming * (1.55f * shoeScale + 8f * wind)
                        + Vector3.up * (.24f + Mathf.Max(.45f, incoming.y*8f) * wind);
                    arriving.rotation = Quaternion.LookRotation(incoming) * Quaternion.Euler(wind*16f,0,0);
                }
                if (count == SkyKick)
                {
                    fall = Mathf.InverseLerp(SkyDropTime + .24f, SkyDropTime, remaining);
                    arriving.position = feet + offset + Vector3.up * (1.45f + 10f * (1f - fall * fall))
                        * Mathf.Clamp01(remaining / .1f);
                    arriving.localRotation = Quaternion.identity;
                }
                departing.position = FootApproach(departing.position, lateral, exit);
                arriving.position = FootApproach(arriving.position, -lateral, 1f - fall);
                opposite.localScale = shoe.localScale;
                arriving.localScale *= Ramp(0f, .23f, fall);
                departing.localScale *= 1f - Ramp(.57f, 1f, exit);
                opposite.gameObject.SetActive(opposite.localScale.x > 0);
            }
            Transform warning = gift.Actors[0];
            bool preview = !last && !suspense && phase >= .25f && interval - elapsed <= FootWarningSeconds;
            warning.gameObject.SetActive(preview);
            if (preview)
            {
                warning.position = target + Vector3.up * 1.6f;
                footWarning.SetMatrix("_WorldToTarget", Matrix4x4.Scale(new Vector3(
                    1f / (FootHalfWidth * shoeScale), 1f, 1f / (FootHalfLength * shoeScale))) *
                    Matrix4x4.TRS(target, gift.Root.rotation, Vector3.one).inverse);
                footWarning.SetFloat("_Progress", 1f - (interval - elapsed) / Mathf.Min(.5f, interval * .75f));
            }
            TickFootStorm(gift, last ? gift.Origin : feet, last ? gift.Origin : target, mainShake);
            DrawKickEffects(gift, feet, elapsed, interval, kick, nextKick, impact);
            if (age < FootDuration) return;
            ReleaseOwnerFoot();
            gift.Applied = true;
            spectacleDone[19]++;
            GiantGiftLanded?.Invoke(19, gift.Name, gift.Avatar);
        }
        private void BuildGiant(GiftEffect gift)
        {
            gift.Actors = new Transform[2];
            var warning = GiftRoot("Impact Target");
            warning.SetParent(gift.Root, false);
            warning.position = gift.Origin;
            var targetRing = warning.gameObject.AddComponent<LineRenderer>();
            targetRing.useWorldSpace = false;
            targetRing.loop = true;
            targetRing.positionCount = 36;
            targetRing.widthMultiplier = .085f;
            targetRing.sharedMaterial = gift.Slot == 18 ? lightImpact : darkImpact;
            for (int i = 0; i < targetRing.positionCount; i++)
            {
                float angle = i * 2f * Mathf.PI / targetRing.positionCount;
                targetRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * 2.5f, .052f, Mathf.Sin(angle) * 2.5f));
            }
            gift.Actors[0] = warning;
            var model = GiftRoot(gift.Slot == 18 ? "Giant Toy Hand" : "Giant Toy Boot");
            model.SetParent(gift.Root, false);
            gift.Actors[1] = model;
            bool hand = gift.Slot == 18;
            Mark(model, PrimitiveType.Cube, Vector3.zero, new Vector3(2.2f, .65f, 2.5f), hand ? giftGold : giftViolet);
            Mark(model, PrimitiveType.Cylinder, new Vector3(0, .65f, -.78f), new Vector3(1.3f, .79f, 1.3f),
                hand ? giftCyan : giftPink);
            for (int i = 0; i < (hand ? 4 : 3); i++)
                Mark(model, PrimitiveType.Sphere, new Vector3((i - (hand ? 1.5f : 1f)) * .53f, 0, 1.23f),
                    new Vector3(.50f, .57f, hand ? 1.18f : .63f), hand ? giftGold : giftViolet);
            Vector3 forward = ViewForward();
            Vector3 ahead = gift.Origin + forward * 4.1f;
            if (roomFloorY.HasValue) ahead.y = roomFloorY.Value + .035f;
            if (NavMesh.SamplePosition(ahead, out var ground, 1.1f, NavMesh.AllAreas))
                gift.Origin = ground.position + Vector3.up * .035f;
            else
                gift.Origin = ahead;
            warning.position = gift.Origin;
            var shockwave = new GameObject("Impact Shockwave").AddComponent<LineRenderer>();
            shockwave.transform.SetParent(gift.Root, false);
            shockwave.sharedMaterial = hand ? lightImpact : darkImpact;
            shockwave.loop = true;
            shockwave.positionCount = 36;
            shockwave.enabled = false;
            gift.Shockwave = shockwave;
        }

        private void TickGiant(GiftEffect gift)
        {
            var model = gift.Actors[1];
            float fall = Mathf.Clamp01((gift.Age - .23f) / .35f);
            model.localScale = Vector3.one * GiftModelScale;
            model.position = gift.Origin + Vector3.up * (.32f * GiftModelScale + (1f - fall * fall) * 7f);
            model.rotation = Quaternion.Euler(0, 22f, (1f - fall) * 17f);
            gift.Actors[0].localScale = Vector3.one * GiftModelScale * (.92f + .08f * Mathf.Sin(gift.Age * 28f));
            if (fall < 1f) return;
            float pulse = Mathf.Clamp01((gift.Age - .58f) / .47f);
            gift.Shockwave.enabled = true;
            gift.Shockwave.widthMultiplier = .21f * (1f - pulse);
            float radius = .55f + 5.4f * pulse;
            for (int i = 0; i < gift.Shockwave.positionCount; i++)
            {
                float angle = i * 2f * Mathf.PI / gift.Shockwave.positionCount;
                gift.Shockwave.SetPosition(i, gift.Origin + new Vector3(Mathf.Cos(angle) * radius, .15f, Mathf.Sin(angle) * radius));
            }
            if (gift.Applied) return;
            gift.Applied = true;
            gift.Actors[0].gameObject.SetActive(false);
            for (int i = 0; i < 18; i++)
            {
                Vector3 radial = Quaternion.Euler(0, i * 20f, 0) * Vector3.forward;
                EmitActionBurst(gift.Origin + radial * 1.1f, gift.Slot == 18 ? Color.cyan : Color.magenta, 4, radial * 6f + Vector3.up * 2f);
            }
            for (int i = flock.Count - 1; i >= 0; i--)
            {
                var sheep = flock[i];
                if (sheep.Trap == null && !sheep.Boosted && (sheep.Agent.transform.position - gift.Origin).sqrMagnitude <= 6.25f) RemoveGiftSheep(sheep);
            }
            if (gift.Slot == 18)
            {
                GiftStarted?.Invoke(18, 1);
                Round.ApplyModeGift(Polarity.Catch);
            }
            GiftCue(gift.Slot);
            spectacleDone[gift.Slot]++;
            GiantGiftLanded?.Invoke(gift.Slot, gift.Name, gift.Avatar);
        }

        private void RemoveGiftSheep(Sheep sheep)
        {
            if (sheep == king) ResetKing();
            // Transfer the identity on the next flock update.
            if (sheep.NameTag) sheep.NameTag = null;
            if (sheep.Follows) followers--;
            flock.Remove(sheep);
            sheep.Agent.gameObject.SetActive(false);
            Destroy(sheep.Agent.gameObject);
        }
    }
}
