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
            internal int Slot, StompIndex;
            internal bool SuperActive;
            internal float FootSide;
            internal MirrorBurst Mirror;
            internal float FiredAt = -1f;
            internal Vector3 Muzzle, Landing;
            internal bool RocketLanded;
            internal Renderer[] Charges;
            internal Transform[] Fins;
            internal Light Flash;
            internal Renderer AimRing;
            internal LineRenderer RocketTrail;
            internal Renderer[] BurstLayers;
            internal TextMesh HitCount;
            internal float Age, NextTick;
            internal string Name, Avatar;
            internal Vector3 Origin;
            internal bool Applied;
            internal Transform Root;
            internal LineRenderer Shockwave;
            internal Transform[] Actors;
            internal Express[] Trains;
            internal float TrainEnd;
            internal Vector3[] Landings, RecallOrigins;
            internal float[] RecallTimes, DropVelocity;
            internal bool[] Dropping;
            internal Transform CloneLabel;
            internal Adventure.Player.ShepherdAnimator[] CloneAnimations;
            internal Vector3[] VisualOffsets, Directions;
            internal Sheep[] Targets;
            internal CloneDelivery[] Deliveries;
            internal readonly HashSet<Sheep>[] Contacts = { new(), new(), new() };
            internal readonly bool[] PlayerContact = new bool[3];
            internal CloneRoute[] Routes;
        }

        private sealed class CloneDelivery
        {
            internal Sheep Sheep;
            internal Transform Model;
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
        private readonly Transform[] giftWings = new Transform[2];
        private readonly int[] giftWingTier = new int[2];
        private Material trainBlue, trainSignal;
        private Material giftGold, giftViolet, giftCyan, giftPink, giftInk, lightImpact, darkImpact;
        private float nextWingParticles, trainHitClock;
        private int trainCombo;
        private bool trainHasHit;
        private const float RocketRadius = 2.6f;

        public event Action<int, string, string> GiantGiftLanded;
        public event Action<int, string> SpectacleStarted;

        internal bool IsSpectacleGift(int slot) => slot is 9 or 13 or 17 or 18 or 19;
        internal long SpectacleDone(int slot) => spectacleDone[slot];

        private const float RocketDuration = 10f;
        private const float RocketSuperStart = RocketDuration - 1f;

        internal bool TryGetBlasterState(out float seconds, out bool super)
        {
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 13 || gift.Age >= RocketDuration) continue;
                seconds = RocketDuration - gift.Age;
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
            EndRocketView();
            foreach (var net in netCatches) if (net.Root) Destroy(net.Root.gameObject);
            netCatches.Clear();
            NetGlow = 0;
            var carry = clearQueue ? null : new Queue<GiftEffect>();
            foreach (var gift in spectacle)
            {
                if (gift.Deliveries != null)
                    foreach (var delivery in gift.Deliveries)
                        if (delivery != null && delivery.Sheep.Visual) delivery.Sheep.Visual.gameObject.SetActive(true);
                if (gift.Root) Destroy(gift.Root.gameObject);
                if (carry != null && gift.Slot >= 18 && !gift.Applied)
                    carry.Enqueue(new GiftEffect { Slot = gift.Slot, Name = gift.Name, Avatar = gift.Avatar });
            }
            if (carry != null && carry.Count > 0)
            {
                foreach (var waiting in giantGifts) carry.Enqueue(waiting);
                giantGifts.Clear();
                foreach (var waiting in carry) giantGifts.Enqueue(waiting);
            }
            spectacle.Clear();
            SetGiftWings(0, 0);
            if (steam) steam.Clear();
            if (orbit) orbit.TrainFocus = 0;
            if (trainGrade) trainGrade.SetMidnight(0);
            trainHasHit = false;
            trainCombo = 0;
            trainHitClock = nextWingParticles = 0;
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
            Destroy(catchBowl);
            Destroy(netThreads);
            Destroy(rocketArmor);
            Destroy(guideMaterial);
            Destroy(rocketBurstInk);
            Destroy(rocketThump);
            Destroy(rocketBoom);
            if (rocketPaint != null)
                foreach (var paint in rocketPaint) Destroy(paint);
            Destroy(footWarning);
            Destroy(ownerLaugh);
            Destroy(shoeLeather);
            Destroy(shoeWhite);
            Destroy(waveBlue);
            Destroy(sneakerMesh);
            Destroy(steamPaint);
            Destroy(steamTexture);
            if (steam) Destroy(steam.gameObject);
            Destroy(trackPaint);
            Destroy(windowPaint);
            Destroy(trainRuby);
            Destroy(trainTeal);
            Destroy(trainBlue);
            Destroy(trainSignal);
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

        internal void SetGiftWings(int light, int dark)
        {
            SetWingSide(0, light);
            SetWingSide(1, dark);
        }

        private void SetWingSide(int side, int tier)
        {
            if (giftWingTier[side] == tier) return;
            giftWingTier[side] = tier;
            if (giftWings[side]) Destroy(giftWings[side].gameObject);
            giftWings[side] = null;
            if (tier == 0) return;
            EnsureGiftMaterials();
            var wing = GiftRoot(side == 0 ? "Golden Purification Wing" : "Violet Corruption Wing");
            giftWings[side] = wing;
            float direction = side == 0 ? -1f : 1f;
            if (tier == 2)
            {
                Material glass = side == 0 ? giftCyan : giftPink;
                Material edge = side == 0 ? giftGold : giftViolet;
                for (int lobe = 0; lobe < 2; lobe++)
                {
                    float height = lobe == 0 ? .52f : -.14f;
                    float width = lobe == 0 ? .88f : .60f;
                    Vector3 center = new(direction * (lobe == 0 ? .53f : .40f), height, 0f);
                    Quaternion tilt = Quaternion.Euler(0, 0, -direction * (lobe == 0 ? 37f : -29f));
                    Mark(wing, PrimitiveType.Sphere, center, new Vector3(width, lobe == 0 ? 1.08f : .76f, .11f), edge)
                        .localRotation = tilt;
                    Mark(wing, PrimitiveType.Sphere, center + Vector3.back * .053f,
                        new Vector3(width * .72f, lobe == 0 ? .80f : .54f, .065f), glass).localRotation = tilt;
                    Mark(wing, PrimitiveType.Sphere, center + new Vector3(direction * .13f, .11f, -.092f),
                        new Vector3(.20f, .33f, .03f), edge).localRotation = tilt;
                }
                return;
            }
            int feathers = tier == 1 ? 4 : 9;
            for (int i = 0; i < feathers; i++)
            {
                float f = (float)i / (feathers - 1);
                var feather = Mark(wing, PrimitiveType.Sphere, new Vector3(direction * (.28f + f * .46f), .34f - f * .45f, 0),
                    new Vector3(.18f + .05f * tier, (.47f + f * .42f) * (1f + tier * .15f), .10f),
                    side == 0 ? (i % 3 == 0 ? giftCyan : giftGold) : (i % 3 == 0 ? giftPink : giftViolet));
                feather.localRotation = Quaternion.Euler(0, 0, direction * (-55f + f * 45f));
                if (tier == 3 && i % 2 == 0)
                {
                    var shard = Mark(wing, PrimitiveType.Cube,
                        new Vector3(direction * (.67f + f * .68f), .55f - f * .33f, -.04f),
                        Vector3.one * (.095f + f * .05f), side == 0 ? giftCyan : giftPink);
                    shard.localRotation = Quaternion.Euler(20f, 30f, 45f);
                }
            }
        }

        private void TickSpectacleGifts(Vector3 feet)
        {
            float dt = Time.deltaTime;
            trainHitClock += dt;
            nextWingParticles -= dt;
            for (int i = 0; i < giftWings.Length; i++)
            {
                var wing = giftWings[i];
                if (!wing) continue;
                float sign = i == 0 ? -1f : 1f;
                Quaternion pose = player.GiftFacing;
                wing.position = feet + Vector3.up * (1.17f + rideLift + springLift) + pose * new Vector3(sign * .22f, 0, -.34f);
                wing.rotation = pose * Quaternion.Euler(0, sign * (18 + Mathf.Sin(Time.time * 10f) * 36f), 0);
                if (nextWingParticles <= 0f)
                    EmitActionBurst(wing.position + wing.right * sign * .52f,
                        i == 0 ? new Color(1f, .72f, .26f) : new Color(.48f, .19f, .9f), giftWingTier[i] + 1, -wing.forward);
            }
            if (nextWingParticles <= 0f) nextWingParticles = .095f;

            StartQueuedSpectacle(cloneGifts, 30, feet);
            StartQueuedSpectacle(blasterGifts, 1, feet);
            StartQueuedSpectacle(trainGifts, 3, feet);
            StartQueuedSpectacle(giantGifts, 4, feet);
            float midnight = 0;
            for (int i = 0; i < spectacle.Count; i++)
            {
                GiftEffect gift = spectacle[i];
                gift.Age += dt;
                float duration;
                switch (gift.Slot)
                {
                    case 9: TickClones(gift, feet, dt); duration = 10f; break;
                    case 13:
                        if (toySeated) LeaveToyStation();
                        if (usingClaw || vacuumRoot || !orbit || !orbit.enabled)
                        {
                            gift.Age -= dt;
                            gift.Root.gameObject.SetActive(false);
                            EndRocketView();
                            continue;
                        }
                        gift.Root.gameObject.SetActive(true);
                        TickBlaster(gift, feet);
                        duration = Mathf.Max(RocketDuration, gift.FiredAt + .55f);
                        if (gift.Age >= duration) EndRocketView();
                        break;
                    case 17:
                        TickTrain(gift, feet);
                        duration = gift.TrainEnd;
                        midnight = Mathf.Max(midnight, Mathf.Clamp01(Mathf.Min(gift.Age, duration - gift.Age) * 2));
                        break;
                    case 19: TickFoot(gift, feet); duration = FootDuration; break;
                    default: TickGiant(gift); duration = 1.05f; break;
                }
                if (gift.Age < duration) continue;
                Destroy(gift.Root.gameObject);
                spectacle.RemoveAt(i--);
            }
            if (orbit) orbit.TrainFocus = Mathf.SmoothStep(0, 1, midnight);
            if (trainGrade) trainGrade.SetMidnight(midnight);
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
            gift.Root = GiftRoot(ToyGiftQueue.Effects[gift.Slot]);
            if (slot == 9)
            {
                BuildClones(gift, feet);
                gift.Mirror = gift.Root.gameObject.AddComponent<MirrorBurst>();
                gift.Mirror.Setup(view, gift.Actors, feet, active == 0);
                if (active == 0 && view && view.TryGetComponent<ToyDashColorGrade>(out var grade))
                    grade.Mirror = gift.Mirror;
            }
            else if (slot == 13) BuildBlaster(gift);
            else if (slot == 17) BuildTrain(gift);
            else if (slot == 19) BuildFoot(gift);
            else BuildGiant(gift);
            spectacle.Add(gift);
            if (slot != 18) GiftCue(slot);
            if (slot < 18) spectacleDone[slot]++;
            SpectacleStarted?.Invoke(slot, gift.Name);
        }

        private void BuildClones(GiftEffect gift, Vector3 feet)
        {
            gift.Actors = new Transform[3];
            gift.Landings = new Vector3[3];
            gift.RecallOrigins = new Vector3[3];
            gift.DropVelocity = new float[3];
            gift.Dropping = new bool[3];
            gift.RecallTimes = new[] { 9f, 9f, 9f };
            gift.CloneAnimations = new Adventure.Player.ShepherdAnimator[3];
            gift.VisualOffsets = new Vector3[3];
            gift.Directions = new Vector3[3];
            gift.Targets = new Sheep[3];
            gift.Deliveries = new CloneDelivery[3];
            gift.Routes = new[] { new CloneRoute(), new CloneRoute(), new CloneRoute() };
            float spread = Random.Range(0f, 120f);
            var visual = player.transform.Find("Visuals/Selected Player Visual");
            if (!visual) visual = player.transform.Find("Selected Player Visual");
            for (int i = 0; i < 3; i++)
            {
                var actor = new GameObject("Shepherd Echo").transform;
                actor.SetParent(gift.Root, false);
                actor.position = feet;
                actor.rotation = player.GiftFacing * Quaternion.Euler(0, spread + i * 120, 0);
                gift.Directions[i] = actor.forward;
                var landing = feet + actor.forward * 1.6f;
                gift.Landings[i] = NavMesh.SamplePosition(landing, out var ground, 2f, NavMesh.AllAreas)
                    ? ground.position : feet;
                gift.RecallOrigins[i] = feet;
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
                if (i == 1 && !string.IsNullOrWhiteSpace(gift.Name))
                {
                    var tag = new GameObject("Clone Owner").AddComponent<TextMesh>();
                    tag.transform.SetParent(actor, false);
                    tag.transform.localPosition = Vector3.up * 1.82f;
                    tag.anchor = TextAnchor.MiddleCenter;
                    tag.fontSize = 38;
                    tag.characterSize = .061f;
                    tag.richText = false;
                    gift.CloneLabel = tag.transform;
                    tag.text = SheepHud.AudienceName(gift.Name);
                }
                gift.Actors[i] = actor;
            }
        }

        private void TickClones(GiftEffect gift, Vector3 feet, float dt)
        {
            gift.Mirror.Age = gift.Age;
            gift.Mirror.Feet = feet;
            bool chasing = Round.Side == Polarity.Chase;
            gift.Root.rotation = Quaternion.identity;
            if (gift.CloneLabel && view) gift.CloneLabel.rotation = view.transform.rotation;
            bool refresh = gift.Age >= gift.NextTick;
            if (refresh) gift.NextTick = gift.Age + .3f;
            for (int i = 0; i < 3; i++)
            {
                Transform actor = gift.Actors[i];
                if (!actor.gameObject.activeSelf) continue;
                var animation = gift.CloneAnimations[i];
                if (gift.Age < .6f)
                {
                    float t = Mathf.InverseLerp(i * .08f, .6f, gift.Age);
                    if (animation) animation.AnimateClone(0f, t > 0f);
                    actor.position = Vector3.Lerp(gift.Origin, gift.Landings[i], t)
                        + Vector3.up * (.35f * Mathf.Sin(t * Mathf.PI));
                    if (!gift.Mirror.enabled && t > 0 && gift.Age - dt <= i * .08f)
                        EmitActionBurst(actor.position + Vector3.up, Color.cyan, 4, -actor.forward);
                    continue;
                }
                if (gift.Deliveries[i] != null)
                {
                    TickCloneDelivery(gift, i, feet);
                    continue;
                }
                if (gift.Age >= gift.RecallTimes[i])
                {
                    float t = Mathf.Clamp01(gift.Age - gift.RecallTimes[i]);
                    if (animation)
                    {
                        animation.transform.localPosition = gift.VisualOffsets[i];
                        animation.AnimateClone(0f, true);
                    }
                    actor.position = Vector3.Lerp(gift.RecallOrigins[i], feet, Mathf.SmoothStep(0, 1, t))
                        + Vector3.up * (.8f * Mathf.Sin(t * Mathf.PI));
                    if (t >= 1f) actor.gameObject.SetActive(false);
                    continue;
                }
                Vector3 direction = gift.Directions[i];
                Vector3 target = feet + direction * (5f + Mathf.Sin(gift.Age + i));
                if (!chasing)
                {
                    if (refresh)
                    {
                        Sheep best = null;
                        float bestScore = float.PositiveInfinity;
                        foreach (var candidate in flock)
                        {
                            if (candidate.Trap != null || candidate.Follows || candidate == king) continue;
                            var position = candidate.Agent.transform.position;
                            var radial = Vector3.ProjectOnPlane(position - feet, Vector3.up);
                            // Three non-overlapping 120-degree sectors, each with its own search point.
                            if (Vector3.Dot(direction, radial) <= .5f * radial.magnitude) continue;
                            float score = (position - target).sqrMagnitude;
                            if (score >= bestScore || (position - actor.position).sqrMagnitude > 324f) continue;
                            best = candidate;
                            bestScore = score;
                        }
                        gift.Targets[i] = best;
                    }
                    var sheep = gift.Targets[i];
                    if (sheep != null && sheep.Agent && !sheep.Follows) target = sheep.Agent.transform.position;
                }
                var facing = Vector3.ProjectOnPlane(target - actor.position, Vector3.up);
                if (target.y < actor.position.y - .65f && facing.sqrMagnitude < 1f) facing = direction;
                var before = actor.position;
                var route = gift.Routes[i];
                if (!gift.Dropping[i])
                    facing = CloneRouteDirection(route, before, target, facing, gift.Age);
                Vector3 stride = Vector3.ClampMagnitude(facing, SheepWalkSpeed * .8f * dt);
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
                if (Physics.Raycast(step + Vector3.up * .35f, Vector3.down, out var floor, 100f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y > .45f)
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
                gift.RecallOrigins[i] = actor.position;
                if (gift.Dropping[i]) continue;
                var hit = NearestGiftSheep(actor.position, .64f, chasing);
                if (hit == null) continue;
                if (chasing)
                {
                    EmitActionBurst(actor.position + Vector3.up, new Color(.3f, 1, .9f), 13, Vector3.up);
                    gift.RecallTimes[i] = gift.Age;
                }
                else if (Round.TryCatch())
                {
                    var model = Instantiate(hit.Visual, actor, false);
                    model.localPosition = new Vector3(0, .78f, .33f);
                    model.localRotation = Quaternion.Euler(0, 90, 0);
                    model.localScale = hit.Visual.lossyScale;
                    var woolAnimator = model.GetComponentInChildren<Animator>();
                    if (woolAnimator) woolAnimator.speed = 0f;
                    gift.Deliveries[i] = new CloneDelivery
                    {
                        Sheep = hit, Model = model, Start = actor.position, Started = gift.Age,
                        Duration = Mathf.Clamp(Vector3.Distance(actor.position, feet) / 8f, .65f, 1.35f)
                    };
                    gift.Targets[i] = null;
                    hit.Visual.gameObject.SetActive(false);
                    JoinFollowerChain(hit);
                    flock.Remove(hit);
                    flock.Add(hit);
                    PlayContactFeedback(true, hit.Agent.transform.position);
                }
            }
        }

        private void TickCloneDelivery(GiftEffect gift, int i, Vector3 feet)
        {
            var delivery = gift.Deliveries[i];
            var actor = gift.Actors[i];
            var animation = gift.CloneAnimations[i];
            float duration = Mathf.Min(delivery.Duration, 10f - delivery.Started);
            float t = Mathf.Clamp01((gift.Age - delivery.Started) / duration);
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
            delivery.Model.localPosition = Vector3.Lerp(new Vector3(0, .78f, .33f),
                new Vector3(0, 0, .4f), Mathf.InverseLerp(.78f, 1f, t));
            if (t < 1f && gift.Age < 10f) return;

            var sheep = delivery.Sheep;
            if (sheep.Visual && sheep.Agent && sheep.Agent.isActiveAndEnabled)
            {
                var agent = sheep.Agent;
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (NavMesh.SamplePosition(delivery.Model.position, out var floor, 2f, filter) && agent.Warp(floor.position))
                    sheep.PreviousPosition = agent.transform.position;
                sheep.Visual.gameObject.SetActive(true);
                sheep.CatchTime = Time.time;
                sheep.NextPathUpdate = 0;
            }
            EmitActionBurst(delivery.Model.position, Color.cyan, 6, Vector3.up);
            Destroy(delivery.Model.gameObject);
            gift.Deliveries[i] = null;
            gift.Routes[i].RefreshAt = 0f;
            gift.NextTick = 0f;
            gift.RecallOrigins[i] = actor.position;
            if (gift.Age >= 9f) actor.gameObject.SetActive(false);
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
                    if (!actor.gameObject.activeSelf || gift.Deliveries[i] != null ||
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
        private Sheep NearestGiftSheep(Vector3 center, float range, bool pursuing = false)
        {
            Sheep nearest = null;
            float distance = range * range;
            foreach (var sheep in flock)
            {
                if (sheep.Trap != null || (!pursuing && (sheep.Follows || sheep == king))) continue;
                float score = (sheep.Agent.transform.position - center).sqrMagnitude;
                if (score >= distance) continue;
                nearest = sheep;
                distance = score;
            }
            return nearest;
        }

        private void BuildBlaster(GiftEffect gift)
        {
            player.RocketEquipped = true;
            var tube = AssembleRocket(gift);
            var rocket = Mark(gift.Root, PrimitiveType.Sphere, Vector3.zero, Vector3.one, giftGold);
            rocket.gameObject.SetActive(false);
            gift.Actors = new[] { tube, rocket };
            gift.AimRing = BuildLandingGuide(gift.Root, RocketRadius);
            BuildRocketImpact(gift);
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
            gift.HitCount = new GameObject("Rocket hits").AddComponent<TextMesh>();
            gift.HitCount.transform.SetParent(gift.Root, false);
            gift.HitCount.anchor = TextAnchor.MiddleCenter;
            gift.HitCount.characterSize = .13f;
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
            bool armed = gift.Age < RocketDuration;
            if (!gift.SuperActive && gift.Age >= RocketSuperStart)
            {
                gift.SuperActive = true;
                foreach (var lamp in gift.Charges) lamp.sharedMaterial = rocketPaint[ArmorMesh.Heat];
            }
            bool pressed = orbit.RocketClickAllowed && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#if UNITY_EDITOR
            pressed &= !SheepHud.GiftPanelOpen;
#endif
            if (armed && pressed && gift.Age >= gift.NextTick && (gift.FiredAt < 0 || gift.RocketLanded))
            {
                gift.FiredAt = gift.Age;
                gift.NextTick = gift.Age + .4f;
                gift.Muzzle = grip + gift.Root.forward * (RocketTip * height);
                gift.Landing = aim;
                gift.RocketLanded = false;
                gift.HitCount.text = "";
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
                rocket.localScale = new Vector3(.17f,.17f,.50f) * (finale ? 1.65f : 1);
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
            // Allow a margin for the glow outside the actual effect radius.
            var scale = parent.lossyScale;
            quad.localScale = new Vector3(1/scale.x,1/scale.y,1/scale.z) * (2.32f*radius);
            var guide = quad.GetComponent<Renderer>();
            guide.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            guide.enabled = false;
            return guide;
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
            gift.HitCount.text = hits > 0 && !catchMode ? "+" + hits : "";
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
            gift.HitCount.gameObject.SetActive(impact);
            gift.HitCount.transform.position = gift.Landing + Vector3.up * (1.1f + pulse);
            if (view) gift.HitCount.transform.rotation = view.transform.rotation;
        }

        private int ResolveRocket(GiftEffect gift, bool catchMode)
        {
            int hits = 0;
            var net = catchMode ? new NetCatch { Center = gift.Landing } : null;
            for (int i = flock.Count - 1; i >= 0; i--)
            {
                var sheep = flock[i];
                Vector3 pos = sheep.Agent.transform.position;
                if (sheep.Follows || sheep.Trap != null || sheep == king || (!catchMode && sheep.NameTag) || (pos-gift.Landing).sqrMagnitude > RocketRadius * RocketRadius ||
                    gift.Contacts[0].Contains(sheep)) continue;
                if (!(catchMode ? Round.TryCatch() : Round.TryScoreGiftDefeat())) break;
                gift.Contacts[0].Add(sheep);
                hits++;
                if (!catchMode)
                {
                    LaunchDefeatedSheep(sheep, gift.Landing);
                    continue;
                }
                net.Members.Add((sheep,sheep.Visual.position));
                knownFollowers.Add(sheep); // One combo label replaces overlapping individual +1 popups.
                JoinFollowerChain(sheep);
                flock.RemoveAt(i);
                flock.Add(sheep);
            }
            if (catchMode && hits > 0) LaunchNet(net,hits);
            return hits;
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

        private const float TrainDuration = 10f;
        private const float TrainWarning = .45f;
        private const float TrainStagger = 1.05f;
        private const float TrainSpeed = 20f;
        private const float TrainScale = 2.4f;
        private const float ApproachTime = .85f;
        private const float TenderRear = 2.55f * TrainScale;
        private const float WagonPitch = 1.35f * TrainScale;


        private sealed class Wagon
        {
            internal Transform Body, Front, Back;
        }

        private sealed class Express
        {
            internal Transform Engine, Lane, Rod, SignalPost;
            internal bool TargetLocked;
            internal int LastWagon;
            internal float Tail;
            internal Wagon[] Wagons;
            internal float Entry, Exit, Speed;
            internal BoxCollider Barrier;
            internal float Travel;
            internal readonly Transform[] Wheels = new Transform[5];
            internal readonly Transform[] Signals = new Transform[2];
            internal Vector3 RodCenter;
            internal Renderer Track;
            internal readonly MaterialPropertyBlock Properties = new();
        }

        private GameObject trainModel;
        private AudioClip trainWhistle;
        private Material steamPaint;
        private Texture2D steamTexture;
        private ParticleSystem steam;

        private void PrepareSteam()
        {
            steamTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float radius = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32;
                    float alpha = Mathf.SmoothStep(1, 0, (radius - .28f) / .7f);
                    steamTexture.SetPixel(x, y, new Color(1, 1, 1, alpha));
                }
            steamTexture.Apply(false, true);
            steamPaint = new Material(trainSignal.shader) { mainTexture = steamTexture };
            steam = new GameObject("Express steam").AddComponent<ParticleSystem>();
            steam.transform.SetParent(transform, false);
            var main = steam.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = steam.emission;
            emission.enabled = false;
            var fade = steam.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.92f, 0), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var growth = steam.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .4f, 1, 1.6f));
            steam.GetComponent<ParticleSystemRenderer>().sharedMaterial = steamPaint;
        }

        private Material trackPaint, windowPaint, trainRuby, trainTeal;
        private ToyDashColorGrade trainGrade;

        private Express CreateExpress(Transform root, int index)
        {
            if (!trainModel)
            {
                PrepareSteam();
                trainWhistle = Resources.Load<AudioClip>("ToyDash/ExpressWhistle");
                trainModel = Resources.Load<GameObject>("ToyDash/MidnightExpress");
                trackPaint = new Material(Resources.Load<Shader>("ToyDash/MidnightTrack"));
                windowPaint = new Material(trainSignal) { color = new Color(1, .79f, .32f) };
                trainRuby = GiftPaint(new Color(.77f, .05f, .09f));
                trainTeal = GiftPaint(new Color(.035f, .49f, .41f));
                trainGrade = view ? view.GetComponent<ToyDashColorGrade>() : null;
            }
            var train = new Express();
            var engine = Instantiate(trainModel, root, false).transform;
            engine.name = "Toy Locomotive";
            engine.localScale = Vector3.one * TrainScale;
            train.Engine = engine;
            foreach (var renderer in engine.GetComponentsInChildren<MeshRenderer>())
            {
                var paints = renderer.sharedMaterials;
                for (int m = 0; m < paints.Length; m++)
                {
                    paints[m] = paints[m].name switch
                    {
                        "Enamel" => index == 0 ? trainBlue : index == 1 ? trainRuby : trainTeal,
                        "Cherry" => trainRuby,
                        "Glass" => windowPaint,
                        "Brass" or "Lemon" => giftGold,
                        "Coal" => giftInk,
                        "Mint" => trainTeal,
                        _ => paints[m]
                    };
                }
                renderer.sharedMaterials = paints;
            }
            for (int j = 0; j < 5; j++) train.Wheels[j] = engine.Find("Axle" + j);
            train.Rod = engine.Find("Coupling");
            train.RodCenter = train.Rod.localPosition;
            var lamp = new GameObject("Headlight").AddComponent<Light>();
            lamp.transform.SetParent(engine, false);
            lamp.transform.localPosition = new Vector3(0, .925f, 1.22f);
            lamp.transform.localRotation = Quaternion.Euler(19, 0, 0);
            lamp.type = LightType.Spot;
            lamp.color = new Color(1, .68f, .3f);
            lamp.spotAngle = 62;
            lamp.intensity = 5;
            lamp.range = 10;

            train.Lane = new GameObject("Train warning").transform;
            train.Lane.SetParent(root, false);
            var barrier = new GameObject("Train body") { layer = 2 };
            barrier.transform.SetParent(train.Lane, false);
            barrier.AddComponent<Adventure.Player.CameraObstructionIgnore>();
            train.Barrier = barrier.AddComponent<BoxCollider>();
            train.Barrier.enabled = false;
            var surface = Mark(train.Lane, PrimitiveType.Quad, Vector3.zero, new Vector3(4, 34, 1), trackPaint);
            surface.localRotation = Quaternion.Euler(90, 0, 0);
            train.Track = surface.GetComponent<Renderer>();
            train.Track.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            train.SignalPost = new GameObject("Crossing light").transform;
            train.SignalPost.SetParent(train.Lane, false);
            train.SignalPost.localPosition = new Vector3(-2.05f, 0, 5.5f);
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
            engine.gameObject.SetActive(false);
            train.Lane.gameObject.SetActive(false);
            return train;
        }

        private void BuildTrain(GiftEffect gift)
        {
            gift.TrainEnd = TrainDuration;
            gift.Trains = new Express[3];
            Vector3 across = view ? Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized : Vector3.right;
            for (int i = 0; i < 3; i++)
            {
                var train = gift.Trains[i] = CreateExpress(gift.Root, i);
                Vector3 direction = Quaternion.Euler(0, i * 120 + 8, 0) * across;
                train.Lane.rotation = Quaternion.LookRotation(direction);
            }
        }

        private float TrainBoundary(Vector3 origin, Vector3 direction)
        {
            float x = direction.x >= 0 ? roomBounds.max.x : roomBounds.min.x;
            float z = direction.z >= 0 ? roomBounds.max.z : roomBounds.min.z;
            float dx = Mathf.Abs(direction.x) < .0001f ? float.PositiveInfinity : (x - origin.x) / direction.x;
            float dz = Mathf.Abs(direction.z) < .0001f ? float.PositiveInfinity : (z - origin.z) / direction.z;
            // Clear the wall with the full width of the carriage before recycling it.
            return Mathf.Max(0, Mathf.Min(dx, dz)) + 4f;
        }

        private void LockTrainRoute(GiftEffect gift, int index, Vector3 feet)
        {
            var train = gift.Trains[index];
            train.TargetLocked = true;
            train.Lane.position = GroundBelowPlayer(feet) + Vector3.up * (.05f + index * .008f);
            train.Entry = TrainBoundary(feet, -train.Lane.forward);
            train.Exit = TrainBoundary(feet, train.Lane.forward);
            train.Speed = Mathf.Max(TrainSpeed, train.Entry / ApproachTime);
            float length = train.Entry + train.Exit;
            train.Track.transform.localScale = new Vector3(4, length, 1);
            train.Track.transform.localPosition = Vector3.forward * ((train.Exit - train.Entry) * .5f);
            train.Properties.SetFloat("_Length", length);
            train.Properties.SetFloat("_Entry", train.Entry);
            float start = TrainWarning + index * TrainStagger;
            float atDeadline = (TrainDuration - start) * train.Speed - train.Entry;
            train.LastWagon = Mathf.CeilToInt((atDeadline - TenderRear) / WagonPitch);
            float exitTime = start + (length + train.LastWagon * WagonPitch + TenderRear) / train.Speed;
            gift.TrainEnd = Mathf.Max(gift.TrainEnd, exitTime);
            train.Wagons = new Wagon[Mathf.CeilToInt(length / WagonPitch) + 2];
            var tender = train.Engine.Find("Tender");
            for (int j = 0; j < train.Wagons.Length; j++)
            {
                var body = new GameObject("Express wagon").transform;
                body.SetParent(train.Lane, false);
                body.localScale = Vector3.one * TrainScale;
                Instantiate(tender, body, false);
                train.Wagons[j] = new Wagon
                {
                    Body = body,
                    Front = Instantiate(train.Wheels[3], body, false),
                    Back = Instantiate(train.Wheels[4], body, false)
                };
                body.gameObject.SetActive(false);
            }
            train.Lane.gameObject.SetActive(true);
            if (feedbackAudio != null && trainWhistle) feedbackAudio.PlayOneShot(trainWhistle, .38f);
        }

        private void TickTrain(GiftEffect gift, Vector3 feet)
        {
            bool smoke = gift.Age >= gift.NextTick;
            if (smoke) gift.NextTick = gift.Age + .095f;
            for (int i = 0; i < 3; i++)
            {
                var train = gift.Trains[i];
                var engine = train.Engine;
                float phase = gift.Age - i * TrainStagger;
                if (phase < 0) continue;
                if (!train.TargetLocked) LockTrainRoute(gift, i, feet);
                train.Travel = (phase - TrainWarning) * train.Speed - train.Entry;
                train.Tail = train.Travel - train.LastWagon * WagonPitch - TenderRear;
                if (train.Tail >= train.Exit)
                {
                    train.Lane.gameObject.SetActive(false);
                    continue;
                }
                if (view) train.SignalPost.rotation = Quaternion.Euler(0, view.transform.eulerAngles.y, 0);
                train.SignalPost.gameObject.SetActive(train.Tail < train.SignalPost.localPosition.z);
                train.Properties.SetFloat("_Tail", train.Tail);
                train.Properties.SetFloat("_Phase", phase);
                train.Track.SetPropertyBlock(train.Properties);
                for (int j = 0; j < 2; j++)
                    train.Signals[j].localScale = Vector3.one * (.34f + .105f * Mathf.Sin(phase * 12 + j * Mathf.PI));
                if (phase < TrainWarning) continue;
                Vector3 direction = train.Lane.forward;
                float travel = train.Travel;
                engine.gameObject.SetActive(travel < train.Exit + TenderRear);
                UpdateWagons(train);
                engine.SetPositionAndRotation(train.Lane.position + direction * travel, train.Lane.rotation);
                float distance = (travel + train.Entry) / TrainScale;
                float crank = distance / .31f;
                for (int j = 0; j < train.Wheels.Length; j++)
                {
                    float angle = j == 1 || j == 2 ? crank : distance / .235f;
                    train.Wheels[j].localRotation = Quaternion.Euler(angle * Mathf.Rad2Deg, 0, 0);
                }
                train.Rod.localPosition = train.RodCenter + new Vector3(0, Mathf.Cos(crank), Mathf.Sin(crank)) * .119f;
                if (smoke && engine.gameObject.activeSelf)
                {
                    steam.Emit(new ParticleSystem.EmitParams
                    {
                        position = engine.TransformPoint(new Vector3(0, 1.7f, .67f)),
                        velocity = Vector3.up * 1.85f - direction,
                        startSize = 1.65f,
                        startColor = new Color(1, .93f, .88f),
                        startLifetime = .85f
                    }, 1);
                    EmitActionBurst(engine.TransformPoint(new Vector3(.54f, .07f, -.46f)), new Color(1,.67f,.09f),
                        5, Vector3.up - direction * 3, .095f, .26f);
                }
                Vector3 localFeet = train.Lane.InverseTransformPoint(feet);
                float radius = playerCapsule.bounds.extents.x;
                bool touching = TrainTouches(train, feet, radius + (gift.PlayerContact[i] ? .12f : 0));
                if (touching && !gift.PlayerContact[i])
                {
                    trainCombo = trainHasHit && trainHitClock < 3f ? Mathf.Min(3, trainCombo + 1) : 0;
                    trainHasHit = true;
                    trainHitClock = 0f;
                    float height = Mathf.Min(1.35f + .65f * trainCombo, TrainHeadroom(feet));
                    Vector3 outward = train.Lane.right * Mathf.Sign(localFeet.x);
                    Vector3 push = localFeet.z > travel ? (direction + outward).normalized : outward;
                    LastDamage = Round.PenalizeTrainHit();
                    player.TryReceiveGiftGust(push, height);
                    PlayContactFeedback(false, feet);
                    EmitActionBurst(feet + Vector3.up, Color.yellow, 15, push * 4f);
                }
                gift.PlayerContact[i] = touching;
                var contacts = gift.Contacts[i];
                contacts.RemoveWhere(sheep => !sheep.Agent || !TrainTouches(train, sheep.Agent.transform.position));
                foreach (var sheep in flock)
                    if (TrainTouches(train, sheep.Agent.transform.position) && contacts.Add(sheep))
                        LaunchTrainSheep(sheep, direction);
            }
        }

        private float TrainHeadroom(Vector3 feet)
        {
            Vector3 top = feet + Vector3.up * (playerCapsule.bounds.size.y + .08f);
            return Physics.Raycast(top, Vector3.up, out var roof, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, roof.distance - .18f) : 4f;
        }

        private static void UpdateWagons(Express train)
        {
            float distance = train.Travel + train.Entry;
            var roll = Quaternion.Euler(distance / (TrainScale * .235f) * Mathf.Rad2Deg, 0, 0);
            for (int j = 0; j < train.Wagons.Length; j++)
            {
                var wagon = train.Wagons[j];
                int number = j + 1;
                float pastExit = train.Travel - number * WagonPitch - TenderRear - train.Exit;
                if (pastExit > 0)
                    number += Mathf.CeilToInt(pastExit / (train.Wagons.Length * WagonPitch)) * train.Wagons.Length;
                float z = train.Travel - number * WagonPitch;
                bool visible = number <= train.LastWagon && z - 1.27f * TrainScale >= -train.Entry;
                wagon.Body.gameObject.SetActive(visible);
                if (!visible) continue;
                wagon.Body.localPosition = Vector3.forward * z;
                wagon.Front.localRotation = wagon.Back.localRotation = roll;
            }

            // Keep the locomotive nose free to trigger the launch before the solid train arrives.
            float front = Mathf.Min(train.Exit, train.Travel - 1.1f * TrainScale);
            float rear = Mathf.Max(-train.Entry, train.Tail);
            float length = front - rear;
            train.Barrier.enabled = length > 0;
            if (length <= 0) return;
            train.Barrier.center = new Vector3(0, 1.28f, front - length * .5f);
            train.Barrier.size = new Vector3(2.95f, 2.56f, length);
        }

        private static bool TrainTouches(Express train, Vector3 point, float radius = 0)
        {
            Vector3 local = train.Lane.InverseTransformPoint(point);
            float offset = local.z - train.Travel;
            return Mathf.Abs(local.x) < .69f * TrainScale + radius &&
                   local.z >= Mathf.Max(-train.Entry, train.Tail) - radius &&
                   local.z <= train.Exit + radius && offset < 1.35f * TrainScale + radius &&
                   local.y >= -.15f * TrainScale && local.y < (offset < -1.1f * TrainScale ? 1.14f : 1.5f) * TrainScale;
        }

        private void LaunchTrainSheep(Sheep sheep, Vector3 direction)
        {
            var agent = sheep.Agent;
            if (sheep == king || sheep.NameTag || sheep.JumpDuration > 0 || !agent.isOnNavMesh || agent.isOnOffMeshLink) return;
            Vector3 origin = agent.transform.position;
            Vector3 end = origin + direction * 2.3f;
            if (agent.Raycast(end, out var edge)) end = Vector3.MoveTowards(edge.position, origin, .3f);
            Vector3 lift = Vector3.up * 1.12f;
            if (JumpArcIsClear(origin, end, lift)) BeginSheepJump(sheep, origin, end, direction, .57f, lift);
        }

        internal event Action<int> OwnerFootImpact;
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
        private const float FootDuration = 10f;
        private const float FootWarningSeconds = .5f;
        private const float FootHalfWidth = 1.35f;
        private const float FootHalfLength = 1.9f;
        // Absolute contacts keep the accelerating finish independent of frame rate.
        private static readonly float[] FootHits = {
            FootWarningSeconds, 1.95f, 3.2f, 4.3f, 5.2f, 6f, 6.65f, 7.2f, 7.65f, 8f,
            8.3f, 8.55f, 8.75f, 8.93f, 9.09f, 9.23f, 9.35f, 9.46f, 9.56f, 9.66f
        };
        // Camera-relative throws, then shorter crossover steps. Rapid hits stay in place.
        private static readonly Vector2[] FootSteps = {
            new(3.8f, 1.7f), new(-2.7f, 1f), new(-1.4f, -1.5f),
            new(3.4f, -1.4f), new(-2.2f, .7f), new(1.8f, 1f),
            new(-2.1f, -.8f), new(1.6f, -.6f), new(-1.1f, .4f)
        };

        private void BuildFoot(GiftEffect gift)
        {
            if (!ownerLaugh) ownerLaugh = MakeOwnerLaugh();
            if (!footWarning) footWarning = new Material(Resources.Load<Shader>("ToyDash/FootWarning"));
            var warning = new GameObject("Foot warning").AddComponent<Projector>();
            warning.transform.SetParent(gift.Root, false);
            warning.transform.localPosition = Vector3.up * 1.6f;
            warning.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            warning.orthographic = true;
            warning.orthographicSize = FootHalfLength + .1f;
            warning.aspectRatio = 1;
            warning.nearClipPlane = .01f;
            warning.farClipPlane = 3.2f;
            warning.material = footWarning;
            gift.Actors = new[] { warning.transform, CreateSneaker(gift.Root), BuildStompWave(gift.Root) };
            gift.Root.rotation = Quaternion.LookRotation(ViewForward()) * Quaternion.Euler(0, 108f, 0);
            gift.FootSide = UnityEngine.Random.value < .5f ? -1f : 1f;
        }

        private Material footWarning;
        private readonly RaycastHit[] footSurfaces = new RaycastHit[16];

        private Vector3 GroundBelowPlayer(Vector3 feet, Vector3? fallback = null)
        {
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
                feet = hit.point;
            }
            return float.IsPositiveInfinity(nearest) && fallback.HasValue ? fallback.Value : feet;
        }

        private Vector3 NextFootLanding(GiftEffect gift)
        {
            int index = gift.StompIndex - 1;
            if (index >= FootSteps.Length) return gift.Origin;
            Vector2 step = FootSteps[index];
            Vector3 delta = Quaternion.LookRotation(ViewForward()) * new Vector3(step.x * gift.FootSide, 0, step.y);
            // Reject walls, drops and raised props before flashing the destination.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (attempt == 4) delta *= .55f;
                Vector3 end = gift.Origin + delta;
                bool clear = true;
                int samples = Mathf.CeilToInt(delta.magnitude / .45f);
                for (int i = 1; i <= samples; i++)
                {
                    Vector3 point = Vector3.Lerp(gift.Origin, end, (float)i / samples);
                    Vector3 floor = GroundBelowPlayer(point, Vector3.positiveInfinity);
                    if (Mathf.Abs(floor.y - gift.Origin.y) > .10f)
                    {
                        clear = false;
                        break;
                    }
                    if (i == samples) end = floor;
                }
                float radius = playerCapsule.bounds.extents.x + .12f;
                // Leave room for the whole capsule, including the rim of a low step.
                if (clear && !Physics.CheckSphere(end + Vector3.up * (radius + .04f), radius,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !Physics.CapsuleCast(gift.Origin + Vector3.up * (radius + .12f),
                    gift.Origin + Vector3.up * (playerCapsule.bounds.size.y + 2.8f), radius,
                    delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return end;
                delta = Quaternion.Euler(0, 90f, 0) * delta;
            }
            return gift.Origin;
        }

        private void ReleaseOwnerFoot()
        {
            if (player) player.ClearFootPress();
            if (orbit) orbit.FootFocus = orbit.FootLift = 0f;
        }

        private void TickFoot(GiftEffect gift, Vector3 feet)
        {
            float age = gift.Age;
            Transform shoe = gift.Actors[1];
            // Catch her under the near edge so the raised sole doesn't hide her silhouette.
            Vector3 shoeOffset = gift.Root.InverseTransformDirection(ViewForward()) * (FootHalfWidth * .94f);
            if (orbit) orbit.FootFocus = Mathf.Clamp01(Mathf.Min(age / .45f, (FootDuration - age) / .28f));
            if (gift.StompIndex == 0)
            {
                gift.Root.position = gift.Origin = GroundBelowPlayer(feet);
                footWarning.SetMatrix("_WorldToTarget", Matrix4x4.Scale(new Vector3(
                    1f / FootHalfWidth, 1f, 1f / FootHalfLength)) * gift.Root.worldToLocalMatrix);
                footWarning.SetFloat("_Progress", Mathf.Clamp01(age / FootWarningSeconds));
                if (age < FootWarningSeconds)
                {
                    float fall = Mathf.InverseLerp(FootWarningSeconds - .2f, FootWarningSeconds, age);
                    shoe.localPosition = shoeOffset + Vector3.up * (9f * (1f - fall * fall));
                    AnimateStomp(gift, 0f);
                    return;
                }
                gift.Actors[0].gameObject.SetActive(false);
            }

            bool impact = false;
            while (gift.StompIndex < FootHits.Length && age >= FootHits[gift.StompIndex])
            {
                gift.StompIndex++;
                impact = true;
#if UNITY_EDITOR
                int previousScore = Round.Score;
#endif
                Round.PenalizeGiftHit();
#if UNITY_EDITOR
                LabFootContacts = gift.StompIndex;
                LabFootScoreDelta = Round.Score - previousScore;
#endif
                OwnerFootImpact?.Invoke(gift.StompIndex);
            }
            int count = gift.StompIndex;
            float elapsed = age - FootHits[count - 1];
            bool last = count == FootHits.Length;
            float interval = last ? FootDuration - FootHits[count - 1] : FootHits[count] - FootHits[count - 1];
            if (impact)
            {
                if (count > 1)
                    gift.Root.position = gift.Origin = GroundBelowPlayer(feet, gift.Landing);
                gift.Landing = NextFootLanding(gift);
                if (orbit) orbit.ShakeForOwnerFoot(last ? 1.25f : Mathf.Lerp(.32f, 1f, Mathf.InverseLerp(.1f, .55f, interval)));
                if (feedbackAudio != null && (count == 1 || count == 5 || count == 9 || last))
                    feedbackAudio.PlayOneShot(ownerLaugh, .65f);
                StompBurst(gift.Origin);
                feedbackAudio.PlayOneShot(feedbackAudio.Stomp, last ? .46f : .38f, 3,
                    last ? .83f : Mathf.Lerp(.94f, 1.24f, count / (float)FootHits.Length));
            }

            // Lift first, float across, then let the sole catch up before contact.
            float phase = elapsed / interval;
            Vector3 travel = gift.Landing - gift.Origin;
            bool moving = travel.sqrMagnitude > .01f;
            bool toss = moving && (count == 1 || count == 4 || count == 7);
            float drift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.26f, .86f, phase));
            Vector3 ground = Vector3.Lerp(gift.Origin, gift.Landing, drift);
            float free = moving ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.32f, .9f, phase)) : 0;
            float up = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, moving ? .48f : .62f, phase));
            float down = Mathf.InverseLerp(.68f, 1f, phase);
            float arc = last ? 0f : up * (1f - down * down);
            float lift = arc * Mathf.Lerp(.52f, 2.45f, Mathf.InverseLerp(.1f, 1.2f, interval));
            if (toss) lift += .35f * arc;
            float carry = Mathf.SmoothStep(0, 1, arc * 3f);
            float heightScale = Mathf.Lerp(.18f, .28f, carry);
            player.CarryByOwnerFoot(ground, lift, heightScale);
            float actualLift = Mathf.Max(0f, player.FootPosition.y - ground.y);
            if (orbit) orbit.FootLift = actualLift;
            float sole = actualLift + carry * heightScale * playerCapsule.bounds.size.y * .60f;
            if (last) sole += 9f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .34f, elapsed));
            Vector3 lag = travel * (free * (toss ? .42f : .15f));
            shoe.position = ground + gift.Root.TransformDirection(shoeOffset) - lag
                + Vector3.up * (sole + free * (toss ? 1.4f : .45f));
            float side = Mathf.Sign(Vector3.Dot(travel, gift.Root.forward));
            shoe.localRotation = Quaternion.Euler(side * free * (toss ? 24f : 12f), 0, 0);
            Transform warning = gift.Actors[0];
            bool preview = moving && phase >= .25f && interval - elapsed <= .5f;
            warning.gameObject.SetActive(preview);
            if (preview)
            {
                warning.position = gift.Landing + Vector3.up * 1.6f;
                footWarning.SetMatrix("_WorldToTarget", Matrix4x4.Scale(new Vector3(
                    1f / FootHalfWidth, 1f, 1f / FootHalfLength)) *
                    Matrix4x4.TRS(gift.Landing, gift.Root.rotation, Vector3.one).inverse);
                footWarning.SetFloat("_Progress", 1f - (interval - elapsed) / Mathf.Min(.5f, interval * .75f));
            }
            AnimateStomp(gift, Mathf.Max(.001f, elapsed));
            if (age < FootDuration || gift.Applied) return;
            ReleaseOwnerFoot();
            gift.Applied = true;
            Round.ApplyModeGift(Polarity.Chase);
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
            model.position = gift.Origin + Vector3.up * (.32f + (1f - fall * fall) * 7f);
            model.rotation = Quaternion.Euler(0, 22f, (1f - fall) * 17f);
            gift.Actors[0].localScale = Vector3.one * (.92f + .08f * Mathf.Sin(gift.Age * 28f));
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
                if (sheep.Trap == null && !sheep.NameTag && (sheep.Agent.transform.position - gift.Origin).sqrMagnitude <= 6.25f) RemoveGiftSheep(sheep);
            }
            Round.ApplyModeGift(gift.Slot == 18 ? Polarity.Catch : Polarity.Chase);
            GiftCue(gift.Slot);
            spectacleDone[gift.Slot]++;
            GiantGiftLanded?.Invoke(gift.Slot, gift.Name, gift.Avatar);
        }

        private void RemoveGiftSheep(Sheep sheep)
        {
            if (sheep == king) ResetKing();
            if (sheep.Portrait) Destroy(sheep.Portrait);
            if (sheep.NameTag) namedSheep.Remove(sheep.Viewer);
            if (sheep.Follows) followers--;
            flock.Remove(sheep);
            sheep.Agent.gameObject.SetActive(false);
            Destroy(sheep.Agent.gameObject);
        }
    }
}
