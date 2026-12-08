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
            internal int Slot, Captures;
            internal float Age, NextTick;
            internal string Name, Avatar;
            internal Vector3 Origin;
            internal bool Applied;
            internal Transform Root;
            internal LineRenderer Shockwave;
            internal Transform[] Actors;
            internal readonly HashSet<Sheep>[] Contacts = { new(), new(), new() };
            internal readonly bool[] PlayerContact = new bool[3];
        }

        private readonly List<GiftEffect> spectacle = new();
        private readonly Queue<GiftEffect> cloneGifts = new(), blasterGifts = new(), trainGifts = new(), giantGifts = new();
        private readonly long[] spectacleDone = new long[ToyGiftQueue.Commands.Length];
        private readonly Transform[] giftWings = new Transform[2];
        private readonly int[] giftWingTier = new int[2];
        private Material giftGold, giftViolet, giftCyan, giftPink, giftInk, lightImpact, darkImpact;
        private float nextWingParticles, trainHitClock;
        private int trainCombo;
        private bool trainHasHit;
        private readonly RaycastHit[] blasterRayHits = new RaycastHit[24];

        public event Action<int, string, string> GiantGiftLanded;
        public event Action<int, string> SpectacleStarted;

        internal bool IsSpectacleGift(int slot) => slot is 9 or 13 or 17 or 18 or 19;
        internal long SpectacleDone(int slot) => spectacleDone[slot];

        internal bool TryGetBlasterState(out int ammo, out float seconds)
        {
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 13) continue;
                ammo = 100 - gift.Captures;
                seconds = Mathf.Max(0f, 10f - gift.Age);
                return true;
            }
            ammo = 0;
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
            var carry = clearQueue ? null : new Queue<GiftEffect>();
            foreach (var gift in spectacle)
            {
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
                wing.position = feet + Vector3.up * 1.17f + pose * new Vector3(sign * .22f, 0, -.34f);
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
            for (int i = 0; i < spectacle.Count; i++)
            {
                GiftEffect gift = spectacle[i];
                gift.Age += dt;
                float duration;
                switch (gift.Slot)
                {
                    case 9: TickClones(gift, feet, dt); duration = 10f; break;
                    case 13: TickBlaster(gift, feet); duration = 10f; break;
                    case 17: TickTrain(gift, feet); duration = 20f; break;
                    default: TickGiant(gift); duration = 1.05f; break;
                }
                if (gift.Age < duration) continue;
                Destroy(gift.Root.gameObject);
                spectacle.RemoveAt(i--);
            }
        }

        private void StartQueuedSpectacle(Queue<GiftEffect> waiting, int capacity, Vector3 feet)
        {
            if (waiting.Count == 0) return;
            int active = 0;
            int slot = waiting.Peek().Slot;
            foreach (var candidate in spectacle)
                if (candidate.Slot == slot || (slot >= 18 && candidate.Slot >= 18)) active++;
            if (active >= capacity) return;

            EnsureGiftMaterials();
            var gift = waiting.Dequeue();
            gift.Origin = feet;
            gift.Root = GiftRoot(ToyGiftQueue.Effects[gift.Slot]);
            if (slot == 9) BuildClones(gift, feet);
            else if (slot == 13) BuildBlaster(gift);
            else if (slot == 17) BuildTrain(gift);
            else BuildGiant(gift);
            spectacle.Add(gift);
            if (slot < 18) spectacleDone[slot]++;
            SpectacleStarted?.Invoke(slot, gift.Name);
        }

        private void BuildClones(GiftEffect gift, Vector3 feet)
        {
            gift.Actors = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var actor = new GameObject("Shepherd Echo").transform;
                actor.SetParent(gift.Root, false);
                actor.position = feet + Quaternion.Euler(0, i * 120, 0) * Vector3.forward * 1.25f;
                Mark(actor, PrimitiveType.Capsule, Vector3.up * .63f, new Vector3(.46f, .57f, .43f), giftCyan);
                Mark(actor, PrimitiveType.Sphere, Vector3.up * 1.29f, Vector3.one * .38f, giftGold);
                Mark(actor, PrimitiveType.Cylinder, Vector3.up * 1.43f, new Vector3(.57f, .075f, .53f), giftViolet);
                Mark(actor, PrimitiveType.Sphere, Vector3.up * 1.49f, new Vector3(.39f, .16f, .39f), giftPink);
                if (i == 1 && !string.IsNullOrWhiteSpace(gift.Name))
                {
                    var tag = new GameObject("Clone Owner").AddComponent<TextMesh>();
                    tag.transform.SetParent(actor, false);
                    tag.transform.localPosition = Vector3.up * 1.82f;
                    tag.anchor = TextAnchor.MiddleCenter;
                    tag.fontSize = 38;
                    tag.characterSize = .061f;
                    tag.richText = false;
                    tag.text = SheepHud.AudienceName(gift.Name);
                }
                gift.Actors[i] = actor;
            }
        }

        private void TickClones(GiftEffect gift, Vector3 feet, float dt)
        {
            bool chasing = Round.Side == Polarity.Chase;
            gift.Root.rotation = Quaternion.identity;
            if (gift.Age >= gift.NextTick)
            {
                gift.NextTick = gift.Age + .22f;
                if (chasing)
                    gift.Origin = feet + Quaternion.Euler(0, gift.Root.GetInstanceID() % 360, 0) * Vector3.forward * 3.5f;
                else
                {
                    var target = NearestGiftSheep(gift.Actors[1].position, 18f);
                    gift.Origin = target == null ? feet : target.Agent.transform.position;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                Transform actor = gift.Actors[i];
                if (!actor.gameObject.activeSelf) continue;
                Vector3 target = gift.Origin + Vector3.right * ((i - 1) * .64f);
                Vector3 step = Vector3.MoveTowards(actor.position, target, SheepWalkSpeed * .8f * dt);
                if (NavMesh.SamplePosition(step, out var ground, .55f, NavMesh.AllAreas))
                    actor.position = ground.position;
                if (view && actor.childCount > 4) actor.GetChild(4).rotation = view.transform.rotation;
                if (!chasing && gift.Captures >= 2) continue;
                var hit = NearestGiftSheep(actor.position, .64f);
                if (hit == null) continue;
                if (chasing)
                {
                    EmitActionBurst(actor.position + Vector3.up, new Color(.3f, 1, .9f), 13, Vector3.up);
                    actor.gameObject.SetActive(false);
                }
                else if (Round.TryCatch())
                {
                    hit.Follows = true;
                    hit.CatchTime = Time.time;
                    hit.NextPathUpdate = 0;
                    flock.Remove(hit);
                    flock.Add(hit);
                    followers++;
                    gift.Captures++;
                    PlayContactFeedback(true, hit.Agent.transform.position);
                }
            }
        }

        private Vector3 CloneLure(Vector3 position, Vector3 fallback)
        {
            float closest = (position - fallback).sqrMagnitude;
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 9) continue;
                foreach (var actor in gift.Actors)
                {
                    if (!actor.gameObject.activeSelf) continue;
                    float distance = (actor.position - position).sqrMagnitude;
                    if (distance >= closest || distance >= 81f) continue;
                    fallback = actor.position;
                    closest = distance;
                }
            }
            return fallback;
        }

        private Sheep NearestGiftSheep(Vector3 center, float range)
        {
            Sheep nearest = null;
            float distance = range * range;
            foreach (var sheep in flock)
            {
                if (sheep.Follows || sheep == king) continue;
                float score = (sheep.Agent.transform.position - center).sqrMagnitude;
                if (score >= distance) continue;
                nearest = sheep;
                distance = score;
            }
            return nearest;
        }

        private void BuildBlaster(GiftEffect gift)
        {
            Mark(gift.Root, PrimitiveType.Cube, Vector3.zero, new Vector3(.22f, .23f, .44f), giftCyan);
            Mark(gift.Root, PrimitiveType.Cylinder, Vector3.forward * .35f, new Vector3(.15f, .23f, .15f), giftGold)
                .localRotation = Quaternion.Euler(90f, 0, 0);
            Mark(gift.Root, PrimitiveType.Cube, new Vector3(0, -.21f, -.11f), new Vector3(.16f, .28f, .22f), giftViolet);
        }

        private void TickBlaster(GiftEffect gift, Vector3 feet)
        {
            Vector3 direction = view ? view.transform.forward : player.GiftFacing * Vector3.forward;
            gift.Root.SetPositionAndRotation(feet + Vector3.up * .72f + player.GiftFacing * new Vector3(.39f, 0, .40f),
                Quaternion.LookRotation(direction));
#if UNITY_EDITOR
            if (SheepHud.GiftPanelOpen) return;
#endif
            if (Mouse.current == null || !Mouse.current.leftButton.isPressed || gift.Age < gift.NextTick || gift.Captures >= 100) return;
            gift.NextTick = gift.Age + .1f;
            gift.Captures++;
            if (feedbackAudio && hitSound) feedbackAudio.PlayOneShot(hitSound, .17f);
            Vector3 rayOrigin = view ? view.transform.position : gift.Root.position;
            float best = 35f;
            int walls = Physics.RaycastNonAlloc(rayOrigin, direction, blasterRayHits, best,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < walls; i++)
            {
                var wall = blasterRayHits[i];
                if (wall.collider == playerCapsule || wall.collider.transform.IsChildOf(player.transform)) continue;
                best = Mathf.Min(best, wall.distance);
            }
            Sheep hit = null;
            foreach (var sheep in flock)
            {
                if (sheep.Follows) continue;
                Vector3 offset = sheep.Agent.transform.position + Vector3.up * (.42f * ActorScale * sheep.Size) - rayOrigin;
                float along = Vector3.Dot(offset, direction);
                float radius = .41f * ActorScale * sheep.Size;
                float perpendicular = (offset - along * direction).sqrMagnitude;
                if (along <= 0f || perpendicular > radius * radius) continue;
                float entry = along - Mathf.Sqrt(radius * radius - perpendicular);
                if (entry < 0f || entry >= best) continue;
                hit = sheep;
                best = entry;
            }
            Vector3 start = gift.Root.position + gift.Root.forward * .7f;
            Vector3 end = rayOrigin + direction * best;
            EmitActionBurst(start, Color.cyan, 7, direction * 3f);
            var beam = Mark(gift.Root, PrimitiveType.Cube, Vector3.zero, Vector3.one, lightImpact);
            beam.SetParent(transform, true);
            beam.SetPositionAndRotation((start + end) * .5f, Quaternion.LookRotation(end - start));
            beam.localScale = new Vector3(.045f, .045f, Vector3.Distance(start, end));
            Destroy(beam.gameObject, .11f);
            if (hit == null) return;
            if (hit.BlasterDamageAge + 10f < Time.time) hit.BlasterHits = 0;
            hit.BlasterDamageAge = Time.time;
            EmitActionBurst(end, Color.magenta, 4, Vector3.up);
            if (++hit.BlasterHits >= 5 && Round.TryScoreGiftDefeat())
                RemoveGiftSheep(hit);
        }

        private void BuildTrain(GiftEffect gift)
        {
            gift.Actors = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var engine = new GameObject("Toy Locomotive").transform;
                engine.SetParent(gift.Root, false);
                gift.Actors[i] = engine;
                Mark(engine, PrimitiveType.Cube, Vector3.up * .42f, new Vector3(1.06f, .56f, 1.95f), giftViolet);
                Mark(engine, PrimitiveType.Cube, new Vector3(0, .87f, -.49f), new Vector3(.94f, .74f, .65f), giftPink);
                Mark(engine, PrimitiveType.Cylinder, new Vector3(0, .71f, .33f), new Vector3(.63f, .54f, .63f), giftCyan)
                    .localRotation = Quaternion.Euler(90, 0, 0);
                Mark(engine, PrimitiveType.Cylinder, new Vector3(0, 1.08f, .62f), new Vector3(.22f, .26f, .22f), giftGold);
                for (int wheel = 0; wheel < 6; wheel++)
                    Mark(engine, PrimitiveType.Cylinder, new Vector3((wheel < 3 ? -1 : 1) * .57f, .25f, (wheel % 3 - 1) * .59f),
                        new Vector3(.38f, .07f, .38f), giftGold).localRotation = Quaternion.Euler(0, 0, 90);
            }
            if (roomFloorY.HasValue) gift.Origin.y = roomFloorY.Value;
        }

        private void TickTrain(GiftEffect gift, Vector3 feet)
        {
            float travel = Mathf.Repeat(gift.Age / 3.8f, 1f) * 24f - 12f;
            bool smoke = gift.Age >= gift.NextTick;
            if (smoke) gift.NextTick = gift.Age + .11f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 direction = Quaternion.Euler(0, i * 120 + gift.Root.GetInstanceID() % 80, 0) * Vector3.forward;
                var engine = gift.Actors[i];
                engine.SetPositionAndRotation(gift.Origin + direction * travel + Vector3.Cross(Vector3.up, direction) * (i - 1) * 1.4f,
                    Quaternion.LookRotation(direction));
                if (smoke) EmitActionBurst(engine.position + Vector3.up * 1.32f, new Color(.46f, .9f, 1f), 2, -direction);
                bool touching = TrainTouches(engine, feet + Vector3.up * .3f);
                if (touching && !gift.PlayerContact[i])
                {
                    trainCombo = trainHasHit && trainHitClock < 3f ? Mathf.Min(3, trainCombo + 1) : 0;
                    trainHasHit = true;
                    trainHitClock = 0f;
                    float height = Mathf.Min(1.35f + .65f * trainCombo, TrainHeadroom(feet));
                    player.TryReceiveGiftGust(direction, height);
                    if (feedbackAudio && hitSound) feedbackAudio.PlayOneShot(hitSound, .62f);
                    EmitActionBurst(feet + Vector3.up, Color.yellow, 15, direction * 4f);
                }
                gift.PlayerContact[i] = touching;
                var contacts = gift.Contacts[i];
                contacts.RemoveWhere(sheep => !sheep.Agent || !TrainTouches(engine, sheep.Agent.transform.position));
                foreach (var sheep in flock)
                    if (TrainTouches(engine, sheep.Agent.transform.position) && contacts.Add(sheep))
                        LaunchTrainSheep(sheep, direction);
            }
        }

        private float TrainHeadroom(Vector3 feet)
        {
            Vector3 top = feet + Vector3.up * (playerCapsule.bounds.size.y + .08f);
            return Physics.Raycast(top, Vector3.up, out var roof, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, roof.distance - .18f) : 4f;
        }

        private static bool TrainTouches(Transform engine, Vector3 point)
        {
            Vector3 local = engine.InverseTransformPoint(point);
            return Mathf.Abs(local.x) < .8f && Mathf.Abs(local.z) < 1.25f && Mathf.Abs(local.y) < 1.3f;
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
                if ((sheep.Agent.transform.position - gift.Origin).sqrMagnitude <= 6.25f) RemoveGiftSheep(sheep);
            }
            Round.Force(gift.Slot == 18 ? Polarity.Catch : Polarity.Chase);
            if (feedbackAudio && hitSound) feedbackAudio.PlayOneShot(hitSound, .8f);
            spectacleDone[gift.Slot]++;
            GiantGiftLanded?.Invoke(gift.Slot, gift.Name, gift.Avatar);
        }

        private void RemoveGiftSheep(Sheep sheep)
        {
            if (sheep == king) ResetKing();
            if (sheep.NameTag) namedSheep.Remove(sheep.Viewer);
            if (sheep.Follows) followers--;
            flock.Remove(sheep);
            sheep.Agent.gameObject.SetActive(false);
            Destroy(sheep.Agent.gameObject);
        }
    }
}

