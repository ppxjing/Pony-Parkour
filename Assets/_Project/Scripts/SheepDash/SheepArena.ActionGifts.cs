using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed class GiftDrop
        {
            public int Slot;
            public Sheep Target;
            public Transform Visual;
            public float LandsAt;
        }

        private float lastHammerEnd;
        private readonly long[] actionWaiting = new long[Commands.Length];
        private readonly long[] actionDone = new long[Commands.Length];
        private readonly List<GiftDrop> fallingGifts = new();
        private const float ActionGiftVisualScale = 2.2f * GiftModelScale;
        private const float ActionGiftFallSeconds = .45f;
        private const int PillowCapacity = 16;
        private readonly Rect[] pillowFootprints = new Rect[PillowCapacity];
        private readonly float[] pillowAngles = new float[PillowCapacity];
        private GameObject[] pillowStyles;
        private readonly Vector2[] pillowTargets = new Vector2[PillowCapacity];
        private readonly Transform[] giftPillows = new Transform[PillowCapacity];
        private readonly float[] pillowStarted = new float[PillowCapacity];
        private readonly float[] gustEnds = new float[8];
        private float actionTime, nextGust, lastGust = -10f;
        private int gustCombo, gustDirection;
        private Material hammerInk, handleInk, starInk;
        private sealed class TornadoVisual
        {
            public Transform Root;
            public LineRenderer[] Strands;
            public float Started, NextDust;
        }
        private readonly List<TornadoVisual> tornadoes = new();
        private Material tornadoInk;
        private Mesh starMesh;
        private GameObject starModel;
        private Material candyStar;
        private bool starLookedUp;
        private static readonly int StarMeshMin = Shader.PropertyToID("_ModelMin");
        private static readonly int StarMeshSize = Shader.PropertyToID("_ModelSize");
        private static readonly int StarPhase = Shader.PropertyToID("_Phase");
        private GameObject hammerModel;
        private Material hammerSurface;
        private bool hammerModelLookedUp;

        internal bool IsActionGift(int slot) => slot is HammerSlot or StarSlot or PillowSlot or TornadoSlot or HairDryerSlot;
        internal long ActionGiftDone(int slot) => actionDone[slot];

        internal bool QueueActionGift(int slot, string avatar = null, string sender = null)
        {
            if (!IsActionGift(slot)) return false;
            if (slot == StarSlot) courierQueue.AddLast((avatar, sender));
            actionWaiting[slot]++;
            return true;
        }

        internal void ResetActionGifts(bool resetCounts = true)
        {
            foreach (int slot in new[] { PalmSlot, StarSlot, TornadoSlot, PillowSlot })
                LiveMetrics.Current?.Done(slot, int.MaxValue, interrupted: true);
            StopFlockPose();
            ResetPalms(resetCounts);
            if (resetCounts) carryBoost = 0;
            ClearCouriers(resetCounts);
            ClearPlayerStar(true);
            if (resetCounts)
            {
                LiveMetrics.Current?.Done(ToyGiftQueue.BananaSlot, int.MaxValue, interrupted: true);
                foreach (var peel in bananaRoots.Keys) if (peel) Destroy(peel.gameObject);
                bananaRoots.Clear();
                ClearBananaPortraits();
                bananaLandingUntil = 0;
            }
            ClearDiceRuns();
            if (bananaReaction) Destroy(bananaReaction.gameObject);
            if (resetCounts)
            {
                pendingPillowCombos.Clear();
                System.Array.Clear(actionWaiting, 0, actionWaiting.Length);
                System.Array.Clear(actionDone, 0, actionDone.Length);
            }
            else
                foreach (var drop in fallingGifts) actionWaiting[drop.Slot]++;

            foreach (var drop in fallingGifts) Destroy(drop.Visual.gameObject);
            fallingGifts.Clear();
            foreach (var tornado in tornadoes)
                if (tornado.Root) Destroy(tornado.Root.gameObject);
            tornadoes.Clear();
            foreach (var sheep in flock)
            {
                sheep.HammerReserved = sheep.StarReserved = false;
                sheep.HammerUntil = sheep.StarUntil = sheep.NextStarTrail = sheep.RecoverUntil = 0;
                sheep.NextPathUpdate = 0;
            }
            ClearPillowPreview();
            nextPillowSound = 0;
            if (roomFeathers) roomFeathers.Clear();
            if (lensFeathers) lensFeathers.Clear();
            System.Array.Clear(pillowStarted, 0, pillowStarted.Length);
            System.Array.Clear(gustEnds, 0, gustEnds.Length);
            ClearDryer(keepProgress: !resetCounts);
            // Peels can survive a round transition, but their gameplay clock restarts at zero.
            if (!resetCounts)
                foreach (var gift in giftPortraits)
                    if (gift.IsBanana) gift.ProtectedUntil = Mathf.Max(0, gift.ProtectedUntil - actionTime);
            lastHammerEnd = actionTime = nextGust = nextAttackSelection = rescueUntil = starGuardUntil = 0;
            rescueWasActive = false;
            lastGust = -10f;
            gustCombo = gustDirection = 0;
            SetPillowVisible(false);
        }

        private float ActionGiftSpeed(Sheep sheep) =>
            (sheep.HammerUntil > actionTime ? .5f : 1f) * (sheep.StarUntil > actionTime ? 1.3f : 1f);


        private sealed class PalmHand
        {
            public Transform Root, Flash;
            public string Avatar, Sender;
            public GiftPortrait Badge;
            public Renderer Ink;
            public Vector3 Direction;
            public float Side, Size;
        }

        private sealed class PalmStrike
        {
            public PalmHand First, Second;
            public float Age;
            public bool Hit, AimAtShepherd;
            public Vector3 Target;
            public int Count => Second == null ? 1 : 2;
        }

        private readonly List<PalmStrike> palmStrikes = new();
        private MaterialPropertyBlock palmProperties;
        private Material glovePaint, palmInk;
        private readonly List<(string avatar, string sender)> pendingPalms = new();
        private float nextPalm, lastPalmSide, lastPalmHit = float.NegativeInfinity;
        private const float PalmContact = .45f;
        private const float PalmHold = .08f, PalmFade = .23f;
        private PalmStrike soundingPalm;
        private bool PalmsBusy => pendingPalms.Count > 0 || palmStrikes.Count > 0;

        internal void BeginPalm(string avatar, string sender) => pendingPalms.Add((avatar, sender));

        private PalmHand MakeHand(float side)
        {
            if (!glovePaint) glovePaint = new Material(Resources.Load<Shader>("ToyDash/GloveLeather"));
            if (!palmInk) palmInk = new Material(Resources.Load<Shader>("ToyDash/PalmImpact"));
            var root = GiftRoot("Palm");
            var glove = Instantiate(Resources.Load<GameObject>("ToyDash/StarGlove"), root);
            glove.transform.localRotation = Quaternion.Euler(0, 90, 0);
            glove.GetComponentInChildren<Renderer>().sharedMaterial = glovePaint;
            var flash = DeliveryQuad(transform, palmInk, "Palm brush and clouds");
            var (avatar, sender) = pendingPalms[0];
            pendingPalms.RemoveAt(0);
            var badge = CreateGiftPortrait(avatar, sender);
            badge.Targets.Add(root);
            return new PalmHand { Avatar = avatar, Sender = sender, Badge = badge, Root = root, Flash = flash, Ink = flash.GetComponent<Renderer>(),
                Side = side, Direction = Vector3.Cross(Vector3.up, ViewForward()).normalized * side };
        }

        private void RemoveHand(PalmHand hand)
        {
            if (hand == null) return;
            giftPortraits.Remove(hand.Badge);
            if (hand.Badge.Portrait) Destroy(hand.Badge.Portrait);
            if (hand.Root) Destroy(hand.Root.gameObject);
            if (hand.Flash) Destroy(hand.Flash.gameObject);
        }

        private void ResetPalms(bool resetCounts)
        {
            feedbackAudio?.StopPalm();
            soundingPalm = null;
            if (resetCounts) pendingPalms.Clear();
            foreach (var strike in palmStrikes)
            {
                if (!resetCounts && !strike.Hit) {
                    pendingPalms.Add((strike.First.Avatar, strike.First.Sender));
                    if (strike.Second != null) pendingPalms.Add((strike.Second.Avatar, strike.Second.Sender));
                }
                RemoveHand(strike.First);
                RemoveHand(strike.Second);
            }
            palmStrikes.Clear();
            nextPalm = lastPalmSide = 0;
            lastPalmHit = float.NegativeInfinity;
        }

        // Positive values flatten the flock. Negative values stretch it on rebound.
        private static readonly AnimationCurve PalmCompression = new AnimationCurve(
            new Keyframe(0f, .42f, 15f, 15f),
            new Keyframe(.045f, 1f),
            new Keyframe(.085f, .96f),
            new Keyframe(.215f, -.44f),
            new Keyframe(.34f, .21f),
            new Keyframe(.46f, -.09f),
            new Keyframe(.565f, .035f),
            new Keyframe(.68f, 0f));

        private static Vector3 PalmScale(float elapsed)
        {
            if (elapsed < 0 || elapsed >= .68f) return Vector3.one;
            float press = PalmCompression.Evaluate(elapsed);
            float width = 1f + .38f * press;
            return new Vector3(width, 1f - .74f * press, width);
        }

        private void DrawHand(PalmHand hand, PalmStrike strike, float dt, bool hit)
        {
            if (hand == null) return;
            float age = strike.Age;
            var target = strike.Target;
            float t = age - PalmContact;
            var root = hand.Root;
            if (hit)
            {
                float fade = Mathf.Clamp01((t - PalmHold) / PalmFade);
                float recoil = 1f - (1f - fade) * (1f - fade);
                root.position = target + (Vector3.up * (.18f + .85f * recoil) - hand.Direction * (.42f + .32f * recoil)) * hand.Size;
                hand.Flash.position = target - view.transform.forward * (.5f * hand.Size);
                root.Rotate(Vector3.forward, -dt * 240f * recoil, Space.Self);
                root.localScale = Vector3.one * (hand.Size * (1 - fade * fade));
            }
            else
            {
                // Pull up and away as the glove appears, then accelerate into contact.
                const float swingStart = .27f;
                float windup = Mathf.SmoothStep(0f, 1f, (age - .08f) / (swingStart - .08f));
                float swing = Mathf.InverseLerp(swingStart, PalmContact, age);
                swing *= swing;
                float wide = Mathf.InverseLerp(1f, 2f, WorldGiftScale);
                float height = Mathf.Lerp(1.25f + .65f * windup - wide * 1.4f, .18f, swing);
                float reach = Mathf.Lerp(1.05f + .50f * windup + wide * 1.35f, .42f, swing);
                float tilt = Mathf.Lerp(-45f + 30f * windup - wide * 34f, -90f, swing);
                float size = hand.Size = strike.AimAtShepherd ? .35f * GiftModelScale :
                    Mathf.Max(.35f * GiftModelScale, radius * Mathf.Lerp(.48f, .27f, wide));
                root.localScale = Vector3.one * (size * Mathf.SmoothStep(0, 1, age / .16f));
                root.position = target + (Vector3.up * height - hand.Direction * reach) * size;
                root.rotation = Quaternion.LookRotation(Vector3.Cross(hand.Direction, Vector3.up))
                    * Quaternion.Euler(0, 0, tilt);
                hand.Flash.position = target - view.transform.forward * (size * .5f);
            }
            hand.Flash.gameObject.SetActive(t >= -.205f && t < .49f);
            if (!hand.Flash.gameObject.activeSelf) return;
            hand.Flash.rotation = view.transform.rotation;
            hand.Flash.localScale = new Vector3(hand.Side, 1, 1) * (4.8f * hand.Size);
            palmProperties ??= new MaterialPropertyBlock();
            palmProperties.SetFloat("_Age", t);
            hand.Ink.SetPropertyBlock(palmProperties);
        }

        private void ResolvePalmContact(PalmStrike strike)
        {
            strike.Age = PalmContact;
            strike.Hit = true;
            if (strike.AimAtShepherd)
            {
                if (CanBonk) StartBonkStars();
                return;
            }
            lastPalmHit = actionTime;
            // Both hands in a paired strike share one impact.
            int before = Round.SheepCount;
            if (before <= 0) return;
            Round.ApplyGiftDelta(PalmSlot, -strike.Count, strike);
            int lost = before - Round.SheepCount;
            if (lost > 0 && view)
            {
                animatedLoss += lost;
                SpawnFlockDrops(lost, palmSide: strike.First.Side);
            }
        }

        private void TickPalms(float dt)
        {
            // Keep excess gifts in the dispatcher while impacts are blocked.
            if (!MiniGame && (marchFrame || (!HoldFieldStarts && !PremiumActive && !OwnerBusy)) &&
                pendingPalms.Count > 0 && actionTime >= nextPalm && palmStrikes.Count < 7 && player && view)
            {
                int mode = Random.Range(0, pendingPalms.Count >= 2 ? 3 : 2);
                if (lastPalmSide == 0) lastPalmSide = Random.value < .5f ? -1 : 1;
                if (mode == 1) lastPalmSide *= -1;
                var strike = new PalmStrike { First = MakeHand(lastPalmSide) };
                if (mode == 2) strike.Second = MakeHand(-lastPalmSide);
                palmStrikes.Add(strike);
                nextPalm = actionTime + .2f;
            }


            for (int i = 0; i < palmStrikes.Count; i++)
            {
                var strike = palmStrikes[i];
                bool recovering = strike.Hit;
                // Never redirect an empty-handed swing to a newly caught sheep.
                // Keep the last contact point during recoil if the flock disappears.
                if (!recovering && (!HasContactBall || radius <= 0)) strike.AimAtShepherd = true;
                if (strike.AimAtShepherd)
                    strike.Target = player.FootPosition + Vector3.up *
                        (SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y));
                else if (ball && radius > 0)
                    strike.Target = ball.position + Vector3.up * (radius * palmSquash.localScale.y);
                strike.Age += dt;
                if (!strike.Hit && strike.Age >= PalmContact)
                {
                    LiveMetrics.Current?.Started(PalmSlot,strike.Count,tag:strike);
                    ResolvePalmContact(strike);
                    soundingPalm = strike;
                    GiftCue(PalmSlot);
                    GiftStarted?.Invoke(PalmSlot, strike.Count);
                    if (orbit) orbit.ShakeForStomp();
#if UNITY_EDITOR
                    LabApplied[PalmSlot] += strike.Count;
#endif
                }
                DrawHand(strike.First, strike, dt, recovering);
                DrawHand(strike.Second, strike, dt, recovering);
                if (strike == soundingPalm && strike.Age >= PalmContact + PalmHold + PalmFade)
                {
                    feedbackAudio.StopPalm();
                    soundingPalm = null;
                }
                if (strike.Age < PalmContact + .5f) continue;
                RemoveHand(strike.First);
                RemoveHand(strike.Second);
                LiveMetrics.Current?.Done(PalmSlot, strike.Count, tag:strike);
                palmStrikes.RemoveAt(i--);
            }
        }

        private void TickActionGifts(Vector3 feet)
        {
            actionTime += Time.deltaTime;
            TickDiceRuns();
            if (PalmsBusy) TickPalms(Time.deltaTime);

            for (int i = fallingGifts.Count - 1; i >= 0; i--)
            {
                var drop = fallingGifts[i];
                if (drop.Target.Agent)
                {
                    float fall = 1f - Mathf.Clamp01((drop.LandsAt - actionTime) / ActionGiftFallSeconds);
                    drop.Visual.position = drop.Target.Agent.transform.position + Vector3.up * (.65f + 2.4f * (1f - fall * fall));
                    drop.Visual.rotation = drop.Slot == HammerSlot
                        ? Quaternion.Euler(0, 20, Mathf.Lerp(-65, 12, fall))
                        : Quaternion.LookRotation(view ? view.transform.forward : Vector3.forward) * Quaternion.Euler(0, 0, fall * 160f);
                    if (actionTime < drop.LandsAt) continue;

                    bool hammer = drop.Slot == HammerSlot;
                    GiftCue(drop.Slot);
                    if (hammer)
                    {
                        drop.Target.HammerReserved = false;
                        lastHammerEnd = drop.Target.HammerUntil = actionTime + 2f;
                    }
                    else
                    {
                        drop.Target.StarReserved = false;
                        drop.Target.StarUntil = actionTime + 3f;
                    }
                    drop.Target.NextPathUpdate = 0;
                    EmitActionBurst(drop.Visual.position, hammer ? new Color(1f, .38f, .52f) : StarTrailColor(actionTime, drop.Target.Agent.GetInstanceID()), 20, Vector3.up, .32f, .8f);
                    actionDone[drop.Slot]++;
                    GiftStarted?.Invoke(drop.Slot, 1);
                }
                else actionWaiting[drop.Slot]++;
                Destroy(drop.Visual.gameObject);
                fallingGifts.RemoveAt(i);
            }

            // Reserve the nearest eligible sheep for each queued gift, including multi-gifts.
            for (int i = 0; i < 16 && !HoldFieldStarts && actionWaiting[HammerSlot] > 0 && fallingGifts.Count < 48; i++)
            {
                var target = NearestActionGiftSheep(feet, HammerSlot);
                if (target == null) break;
                StartHammer(target);
            }
            TickPlayerStar();
            TickPreviewPillow();
            TickPillows();
            TickTornadoes();
            if (!HoldFieldStarts && actionWaiting[TornadoSlot] > 0 && actionTime >= nextGust)
            {
                int available = System.Array.FindIndex(gustEnds, end => end <= actionTime);
                if (available >= 0 && TryTornado(feet))
                {
                    gustEnds[available] = actionTime + 2f;
                    nextGust = actionTime + .18f;
                    actionWaiting[TornadoSlot]--;
                    GiftCue(TornadoSlot);
                    actionDone[TornadoSlot]++;
                    GiftStarted?.Invoke(TornadoSlot, 1);
                }
            }
        }

        private Sheep NearestActionGiftSheep(Vector3 feet, int slot)
        {
            Sheep nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var sheep in flock)
            {
                if (!sheep.Agent || sheep.Trap != null || sheep == king || sheep.Follows) continue;
                if (slot == HammerSlot ? sheep.HammerReserved || sheep.HammerUntil > actionTime :
                    sheep.StarReserved || sheep.StarUntil > actionTime) continue;
                float candidate = (sheep.Agent.transform.position - feet).sqrMagnitude;
                if (candidate >= distance) continue;
                distance = candidate;
                nearest = sheep;
            }
            return nearest;
        }

        private void StartHammer(Sheep sheep)
        {
            var root = new GameObject("Gift Hammer").transform;
            root.SetParent(transform, false);
            root.position = sheep.Agent.transform.position + Vector3.up * 3f;
            if (!TryAddHammerModel(root))
            {
                if (!hammerInk)
                {
                    hammerInk = new Material(redEye) { color = new Color(.8f, .24f, .45f) };
                    handleInk = new Material(redEye) { color = new Color(1f, .75f, .42f) };
                }
                Mark(root, PrimitiveType.Cube, Vector3.right * .23f, new Vector3(.8f, .35f, .45f), hammerInk);
                Mark(root, PrimitiveType.Cylinder, new Vector3(-.15f, .35f, 0f), new Vector3(.13f, .35f, .13f), handleInk);
            }
            root.localScale = Vector3.one * ActionGiftVisualScale;
            fallingGifts.Add(new GiftDrop { Slot = HammerSlot, Target = sheep, Visual = root, LandsAt = actionTime + ActionGiftFallSeconds });
            sheep.HammerReserved = true;
            actionWaiting[HammerSlot]--;
        }

        private bool TryAddHammerModel(Transform root)
        {
            if (!hammerModelLookedUp)
            {
                hammerModel = Resources.Load<GameObject>("ToyDash/GiftHammer/hammer");
                hammerSurface = Resources.Load<Material>("ToyDash/GiftHammer/HammerSurface");
                hammerModelLookedUp = true;
            }
            if (!hammerModel) return false;

            var model = Instantiate(hammerModel, root).transform;
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(model.gameObject);
                return false;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 size = bounds.size;
            float longest = Mathf.Max(size.x, size.y, size.z);
            if (longest < .001f)
            {
                Destroy(model.gameObject);
                return false;
            }

            // Keep the shaft roughly horizontal at contact and the head toward the sheep.
            Vector3 shaft = size.y >= size.x && size.y >= size.z ? Vector3.up :
                size.x >= size.z ? Vector3.right : Vector3.forward;
            if (hammerSurface)
                foreach (var renderer in renderers) renderer.sharedMaterial = hammerSurface;

            Vector3 center = model.InverseTransformPoint(bounds.center);
            model.localRotation = Quaternion.FromToRotation(shaft, Vector3.left) * model.localRotation;
            model.localScale *= 1.12f / longest;
            model.localPosition += Vector3.left * .30f - root.InverseTransformPoint(model.TransformPoint(center));
            return true;
        }

        private float lastStarImpact;
        private float boostEnds, boostStarted, carryBoost;
        private StarGiftVfx starVfx;
        private Material[][] starMaterials;
        private readonly Dictionary<Material, Material> starCostumes = new();

        private Material StarCostume(Material source)
        {
            if (!source || source.name.Contains("ShepherdEye") || source.name.Contains("ShepherdMouth"))
                return source;
            if (starCostumes.TryGetValue(source, out var existing)) return existing;
            var costume = new Material(candyStar) { mainTexture = source.mainTexture };
            costume.SetFloat("_Costume", 1);
            starCostumes.Add(source, costume);
            return costume;
        }

        private void TickPlayerStar()
        {
            TickCouriers();
            if (HoldFieldStarts)
            {
                if (player.StarBoostActive)
                {
                    carryBoost = Mathf.Max(0, boostEnds - actionTime);
                    starGuardUntil = 0;
                    ClearPlayerStar(true);
                }
                return;
            }
            if (carryBoost > 0 && !player.StarBoostActive)
            {
                BeginStarBoost(playerCapsule.bounds, carryBoost);
                carryBoost = 0;
            }
            if (player.StarBoostActive && actionTime >= boostEnds)
            {
                ClearPlayerStar(false);
            }
            if (player.StarBoostActive) UpdateStarSprint();
        }

        private void BeginStarBoost(Bounds bounds, float remaining = 0, bool fromChest = false)
        {
            bool extending = player.StarBoostActive;
            player.StarBoostActive = true;
            if (!extending) boostStarted = actionTime;
            lastStarImpact = actionTime;
            boostEnds = extending ? boostEnds + 1f : actionTime + (remaining > 0 ? remaining : 1f);
            starGuardUntil = boostEnds + .5f;
            GiftCue(StarSlot);
            starVfx ??= new StarGiftVfx(transform);
            starVfx.Impact(bounds);
            if (!extending && candyStar && originalMaterials != null)
            {
                starMaterials ??= System.Array.ConvertAll(originalMaterials,
                    slots => System.Array.ConvertAll(slots, StarCostume));
                ApplyPlayerMaterials();
            }
            UpdateStarSprint();
        }

        private void UpdateStarSprint()
        {
            float elapsed = actionTime - boostStarted;
            var bounds = playerCapsule.bounds;
            starVfx.Sprint(bounds, player.GiftFacing, actionTime - lastStarImpact);
            var body = new Vector4(bounds.min.y, 1f / Mathf.Max(.01f, bounds.size.y), Mathf.Clamp01(elapsed / .13f), 0);
            foreach (var material in starCostumes.Values) material.SetVector("_Body", body);
        }

        private void ClearPlayerStar(bool clear)
        {
            starVfx?.Stop(clear);
            if (shellMaterial) shellMaterial.SetVector("_StarBody", Vector4.zero);
            if (!player) return;
            if (player.StarBoostActive)
            {
                player.StarBoostActive = false;
                ApplyPlayerMaterials();
            }
            if (clear) player.ClearStarPuffs();
        }
        private static Color StarTrailColor(float time, int seed)
        {
            float phase = Mathf.Repeat(time * .65f + seed * .127f, 1f) * 3f;
            var peach = new Color(1f, .37f, .50f);
            var lemon = new Color(1f, .88f, .25f);
            var mint = new Color(.23f, 1f, .85f);
            return phase < 1f ? Color.Lerp(peach, lemon, Mathf.SmoothStep(0f, 1f, phase)) : phase < 2f
                ? Color.Lerp(lemon, mint, Mathf.SmoothStep(0f, 1f, phase - 1f))
                : Color.Lerp(mint, peach, Mathf.SmoothStep(0f, 1f, phase - 2f));
        }

        private bool TryAddStarModel(Transform root, int seed)
        {
            if (!starLookedUp)
            {
                starModel = Resources.Load<GameObject>("ToyDash/GiftStar/star-pickup");
                candyStar = Resources.Load<Material>("ToyDash/GiftStar/CandyStar");
                starLookedUp = true;
            }
            if (!starModel || !candyStar) return false;
            var model = Instantiate(starModel, root).transform;
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
            {
                Destroy(model.gameObject);
                return false;
            }

            Bounds bounds = renderers[0].bounds;
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.sharedMaterial = candyStar;
                Bounds local = renderer.localBounds;
                properties.SetVector(StarMeshMin, local.min);
                properties.SetVector(StarMeshSize, local.size);
                properties.SetFloat(StarPhase, Mathf.Repeat(seed * .127f, 1f));
                renderer.SetPropertyBlock(properties);
            }
            float diameter = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (diameter < .001f)
            {
                Destroy(model.gameObject);
                return false;
            }
            Vector3 center = model.InverseTransformPoint(bounds.center);
            model.localScale *= 1.02f / diameter;
            model.localPosition -= root.InverseTransformPoint(model.TransformPoint(center));
            return true;
        }

        private void AddFlatStar(GameObject root)
        {
            if (!starMesh)
            {
                starInk = new Material(Shader.Find("Sprites/Default") ?? redEye.shader)
                {
                    color = new Color(1f, .81f, .18f)
                };
                var points = new Vector3[11];
                var triangles = new int[30];
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * Mathf.PI / 5f;
                    float radius = i % 2 == 0 ? .52f : .24f;
                    points[i + 1] = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                    triangles[3 * i] = 0;
                    triangles[3 * i + 1] = i + 1;
                    triangles[3 * i + 2] = (i + 1) % 10 + 1;
                }
                starMesh = new Mesh { name = "Gift Star", vertices = points, triangles = triangles };
                starMesh.RecalculateNormals();
            }

            root.AddComponent<MeshFilter>().sharedMesh = starMesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = starInk;
        }

        private void EmitActionBurst(Vector3 at, Color color, int count, Vector3 drift, float size = .16f, float lifetime = .55f)
        {
            for (int i = 0; i < count; i++)
            {
                feedbackBurst.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * .13f,
                    velocity = drift + Random.insideUnitSphere * 1.7f,
                    startColor = color,
                    startSize = size,
                    startLifetime = lifetime
                }, 1);
            }
        }

        // A visual-only sheep never enters the navigation, scoring or follower lists.
        private GameObject poseSheep;
        private Renderer poseWool;
        private Animator poseAnimator;
        private Adventure.Player.ShepherdAnimator poseRider;
        private float poseAge;
        private float rideRemaining, dropRemaining;
        private bool dropNext;
        private float nextMintRing, nextRoseRing;
        private bool poseDark;
        private bool FlockPoseBlocked => vacuumRoot || usingClaw || toySeated || disco ||
            dryerModel || player.Swimming || player.BananaAirborne || player.RocketEquipped;

        private void BeginFlockPose(bool dark)
        {
            poseRider = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (!poseRider) return;
            if (!poseSheep)
            {
                poseSheep = new GameObject("Flock reaction");
                poseSheep.transform.SetParent(transform, false);
                var model = Instantiate(sheepModel, poseSheep.transform, false);
                poseWool = model.GetComponentInChildren<Renderer>();
                var bounds = poseWool.bounds;
                float scale = 1f / Mathf.Max(.001f, bounds.size.y);
                model.transform.localScale *= scale;
                var pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                model.transform.localPosition = poseSheep.transform.InverseTransformPoint(pivot) * -scale;
                poseAnimator = model.GetComponentInChildren<Animator>();
                if (sheepAnimator)
                {
                    if (!poseAnimator) poseAnimator = model.AddComponent<Animator>();
                    poseAnimator.runtimeAnimatorController = sheepAnimator;
                    poseAnimator.applyRootMotion = false;
                    poseAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }
            poseSheep.SetActive(true);
            poseDark = dark;
            poseAge = 0;
            poseRider.FlockPose = true;
            poseWool.sharedMaterial = dark ? chaseModelMaterial : wildModelMaterial;
            if (poseAnimator && sheepAnimator) poseAnimator.Play(dark ? ShakeState : RunState, 0, 0);
            SignalFlockGift(dark);
        }

        private void StopFlockPose()
        {
            System.Array.Clear(flockTimes, 0, flockTimes.Length);
            if (player) player.FlockPace = 1f;
            nextFlockTrail = nextFlockNova = 0;
            rideRemaining = dropRemaining = 0;
            nextMintRing = nextRoseRing = 0;
            HideFlockPose();
        }

        private void HideFlockPose()
        {
            if (poseSheep) poseSheep.SetActive(false);
            if (poseRider) poseRider.FlockPose = false;
        }

        private void TickFlockPose(Vector3 feet, float height)
        {
            if (!sheepModel || FlockPoseBlocked)
            {
                player.FlockPace = 1f;
                if (poseSheep && poseSheep.activeSelf) HideFlockPose();
                return;
            }
            TickFlockPower();
            if (!poseSheep || !poseSheep.activeSelf)
            {
                if (rideRemaining <= 0 && dropRemaining < .65f) return;
                BeginFlockPose(dropRemaining >= .65f && (dropNext || rideRemaining <= 0));
                if (!poseRider) return;
                dropNext = !poseDark;
            }
            var power = powers[poseDark ? 1 : 0];
            float before = poseAge;
            float t = poseAge += Time.deltaTime * (poseDark ? 1 + .42f * power.Strength : 1);
            if (!poseRider || (poseDark ? t >= 1.32f : rideRemaining <= 0 || (dropRemaining >= .65f && t >= 1.2f)))
            {
                HideFlockPose();
                return;
            }
            var root = poseSheep.transform;
            var facing = player.GiftVisuals.rotation;
            FlockTrail(feet, facing, height, power, poseDark);
            if (!poseDark)
            {
                float left = dropRemaining >= .65f ? Mathf.Min(rideRemaining, 1.2f-t) : rideRemaining;
                float mount = Mathf.SmoothStep(0, 1, t / .28f) * Mathf.SmoothStep(0, 1, left/.36f);
                float bob = (.014f + .032f * power.Strength) * (1 + Mathf.Sin(Time.time * (14 + 5 * power.Strength)));
                float size = .78f + .51f * power.Strength;
                if (feedbackBurst && before < .25f && t >= .25f)
                    GiftRipple(feet, new Color(.1f,1,.8f));
                root.localScale = Vector3.one * (size * height * mount);
                root.SetPositionAndRotation(feet + Vector3.up * (bob * height) +
                    facing * Vector3.forward * (.31f * height), facing);
                poseRider.PoseFlock(false, mount, feet.y + (.71f * size + bob) * height);
                return;
            }

            const float hit = .47f;
            float fall = Mathf.Clamp01(t / hit);
            float bounce = Mathf.Clamp01((t-hit-.14f)/.71f);
            float squash = Mathf.SmoothStep(0, 1, (t-hit)/.09f) * Mathf.SmoothStep(1, 0, (t-hit-.13f)/.43f);
            float y = 1 + 1.55f * (1-fall*fall) - .27f*squash + bounce*(2.1f-3.1f*bounce);
            Vector3 offset = new Vector3(1.22f*bounce, y, .45f*bounce);
            root.SetPositionAndRotation(feet + facing * offset * height,
                facing * Quaternion.Euler(0, 128, 24*(1-fall) + 300*bounce));
            root.localScale = Vector3.one * ((.53f + .43f * power.Strength) * height * Mathf.SmoothStep(1, 0, (bounce-.62f)/.38f));
            poseRider.PoseFlock(true, squash * (.74f + .42f * power.Strength), 0);
            if (before < hit && t >= hit && feedbackBurst)
            {
                EmitActionBurst(feet + Vector3.up * height, new Color(1,.42f,.18f),
                    10 + 4 * power.Tier + 6 * power.Stage, Vector3.up, .045f + .055f * power.Strength, .31f);
                if (power.Tier + power.Stage > 0) GiftRipple(feet, new Color(1,.08f,.36f), true);
                if (power.Stage >= 2) GiftRipple(feet + Vector3.up * (.53f * height), new Color(.74f,.24f,1));
            }
        }

        // Expanding mint rings and contracting rose rings share the HUD track colors.
        internal void SignalFlockGift(bool dark)
        {
            if (!view || !feedbackBurst || vacuumRoot || usingClaw) return;
            if (Time.time < (dark ? nextRoseRing : nextMintRing)) return;
            if (dark) nextRoseRing = Time.time + .37f;
            else nextMintRing = Time.time + .37f;
            int remaining = 6;
            foreach (var sheep in flock)
            {
                if (!sheep.Agent || !sheep.Visual || !sheep.Visual.gameObject.activeInHierarchy || sheep.Follows) continue;
                var feet = sheep.Agent.transform.position;
                var uv = view.WorldToViewportPoint(feet);
                if (uv.z <= 0 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) continue;
                GiftRipple(feet, dark ? new Color(1,.15f,.32f) : new Color(.12f,1,.68f), dark);
                if (--remaining == 0) break;
            }
        }

        private void GiftRipple(Vector3 center, Color tint, bool inward = false)
        {
            if (!feedbackBurst) return;
            const int count = 16;
            for (int i = 0; i < count; i++)
            {
                float angle = i * (2 * Mathf.PI / count);
                float phase = Mathf.Sin(3 * angle);
                bool highlight = i % 4 == 0;
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                feedbackBurst.Emit(new ParticleSystem.EmitParams
                {
                    position = center + radial * (inward ? 1.05f : .22f) + Vector3.up * .12f,
                    velocity = radial * (inward ? -1.85f : 1.85f) + Vector3.up * (2.35f + .24f * phase),
                    startLifetime = .46f + .07f * phase,
                    startSize = highlight ? .155f : .09f + .022f * phase,
                    rotation = 18f * phase,
                    startColor = highlight ? Color.Lerp(tint, Color.white, .72f) : tint
                }, 1);
            }
        }

        private ParticleSystem roomFeathers, lensFeathers;
        private Texture2D featherTexture;
        private Material featherInk;
        private AudioClip pillowThump;
        private float nextPillowSound;
        private readonly bool[] pillowHit = new bool[PillowCapacity];

        private ParticleSystem CreateDown(Transform parent, bool lens)
        {
            if (!featherInk)
            {
                // A tapered, curved vane with a warm shaft and small splits along the edges.
                featherTexture = new Texture2D(64, 64, TextureFormat.RGBA32, true);
                featherTexture.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float t = y / 63f;
                    float axis = x - 26f - 13f * t * t;
                    float width = 10f * Mathf.Pow(Mathf.Max(0, Mathf.Sin((t - .17f) * 3.8f)), .72f);
                    float nick = Mathf.Repeat(y - Mathf.Abs(axis) * .75f, 9f);
                    if (nick < 1.4f) width *= .53f;
                    float alpha = Mathf.Clamp01(Mathf.Max(1f, width) + .5f - Mathf.Abs(axis));
                    Color tint = Mathf.Abs(axis) < 1 ? new Color(1f, .8f, .49f) : Color.white;
                    tint.a = alpha;
                    featherTexture.SetPixel(x, y, tint);
                }
                featherTexture.Apply(true, true);
                featherInk = new Material(Shader.Find("Sprites/Default")) { mainTexture = featherTexture };
            }
            var fx = Instantiate(feedbackBurst, parent);
            fx.name = "Pillow feathers";
            var featherSize = fx.sizeOverLifetime;
            featherSize.enabled = false;
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            fx.transform.localPosition = Vector3.zero;
            fx.transform.localRotation = Quaternion.identity;
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = featherInk;
            var main = fx.main;
            main.simulationSpace = lens ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.gravityModifier = lens ? .1f : .54f;
            main.maxParticles = 160;
            var spin = fx.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            return fx;
        }

        private void ScatterDown(Vector3 point, int count, bool lens)
        {
            if (feedbackAudio != null && actionTime >= nextPillowSound)
            {
                if (!pillowThump) pillowThump = MakeContactSound("Pillow poof", 235, 52, .19f);
                feedbackAudio.PlayOneShot(pillowThump, lens ? .17f : .36f);
                nextPillowSound = actionTime + .12f;
            }
            if (!feedbackBurst) return;
            if (lens && !lensFeathers) lensFeathers = CreateDown(view.transform, true);
            if (!lens && !roomFeathers) roomFeathers = CreateDown(transform, false);
            var fx = lens ? lensFeathers : roomFeathers;
            if (lens) point = view.transform.InverseTransformPoint(point);
            for (int i = 0; i < count; i++)
            {
                Vector3 radial = PeelDirection(Random.value);
                Vector3 velocity = lens ? radial * .55f + Vector3.up * .21f :
                    new Vector3(radial.x, Random.Range(.6f, 1.6f), radial.y) * 2.8f;
                fx.Emit(new ParticleSystem.EmitParams
                {
                    position = point + velocity * .13f,
                    velocity = velocity * Random.Range(.65f, 1.2f),
                    rotation = Random.Range(0f, 360f),
                    startColor = Color.white,
                    startLifetime = Random.Range(.75f, 1.25f),
                    startSize = (lens ? .085f : .48f) * Random.Range(.7f, 1.3f)
                }, 1);
            }
        }

        private GameObject previewPillows;
        private Renderer pressingPillow;
        private float dropStarted;
        private bool pillowLanded;
        private Vector3 landingOffset;
        private float cageEnd, cageDropStart;
        private const float CageWarning = .55f, CageFall = .9f;
        private bool cageClosed;
        private LineRenderer pillowOutline;
        private Vector3 cageCenter;
        private Mesh pressMesh;
        private Vector3[] pressRest, pressVertices;
        private Bounds pressBounds;
        private float escapedAt;
        private Vector3 pressScale;
        private Vector2 pressHalfSize;
        private readonly Queue<int> pendingPillowCombos = new();

        internal void QueuePillowBatch(int count)
        {
            pendingPillowCombos.Enqueue(count);
        }
        private readonly List<(Transform item, Vector3 landing, float delay, Quaternion rotation, Vector3 scale)> cageDrops = new();
        private readonly List<Behaviour> cageObstacles = new();
        private readonly List<BoxCollider> cageWalls = new();

        private int trackedPillows;
        private void ClearPillowPreview()
        {
            if (trackedPillows > 0) LiveMetrics.Current?.Done(PillowSlot, trackedPillows);
            trackedPillows = 0;
            if (orbit) orbit.PillowFocus = 0;
            if (player) player.PillowPressed = false;
            if (previewPillows)
            {
                previewPillows.SetActive(false);
                Destroy(previewPillows);
            }
            if (pressMesh) Destroy(pressMesh);
            pressMesh = null;
            pressRest = pressVertices = null;
            pillowOutline = null;
            cageClosed = false;
            cageDrops.Clear();
            cageWalls.Clear();
            cageObstacles.Clear();
            previewPillows = null;
            pressingPillow = null;
        }

        internal void PreviewPillow(bool cage)
        {
            ClearPillowPreview();
            var prefab = Resources.Load<GameObject>("ToyDashGiftPillow");
            if (!prefab || !player) return;
            previewPillows = new GameObject("Pillow Combo");
            previewPillows.transform.SetParent(transform, false);
            Vector3 center = player.FootPosition;
            if (cage)
            {
                BuildPillowCage(center, prefab);
                cageDropStart = actionTime;
                cageEnd = actionTime + CageWarning + CageFall + 5f;
                return;
            }

            var pillow = Instantiate(prefab, previewPillows.transform).transform;
            var mesh = pillow.GetComponent<MeshFilter>().sharedMesh.bounds;
            pressingPillow = pillow.GetComponent<Renderer>();
            dropStarted = actionTime;
            pillowLanded = false;
            escapedAt = -1f;
            var filter = pillow.GetComponent<MeshFilter>();
            if (filter.sharedMesh.isReadable)
            {
                pressMesh = filter.mesh;
                pressMesh.MarkDynamic();
                pressRest = pressMesh.vertices;
                pressVertices = new Vector3[pressRest.Length];
            }
            var body = player.GetComponent<CharacterController>().bounds;
            float span = Mathf.Max(body.size.x, body.size.z, body.size.y) * 1.65f;
            // Face the wide edge toward the camera once, then keep the escape area fixed.
            var forward = ViewForward();
            if (forward.sqrMagnitude > .001f) pillow.rotation = Quaternion.LookRotation(forward);
            pressHalfSize = new Vector2(span, span * .7f);
            pillow.localScale = new Vector3(2f * pressHalfSize.x / mesh.size.x, body.size.y * 1.1f / mesh.size.y,
                2f * pressHalfSize.y / mesh.size.z);
            pressScale = pillow.localScale;
            pillowOutline = PeelLine(previewPillows.transform, 48, .085f, .085f);
            pillowOutline.loop = true;
            pillowOutline.transform.SetPositionAndRotation(center + Vector3.up * .055f, pillow.rotation);
            // The same rounded rectangle defines the warning and the release boundary.
            for (int i = 0; i < pillowOutline.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / pillowOutline.positionCount;
                float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                float radius = Mathf.Pow(x * x * x * x + z * z * z * z, -.25f);
                pillowOutline.SetPosition(i, new Vector3(x * pressHalfSize.x, 0, z * pressHalfSize.y) * radius);
            }
            landingOffset = body.center - player.FootPosition - pillow.TransformVector(mesh.center);
            pillow.position = player.FootPosition + landingOffset + Vector3.up * 7f;
        }

        private void BuildPillowCage(Vector3 feet, GameObject prefab)
        {
            previewPillows.AddComponent<Adventure.Player.CameraObstructionIgnore>();
            var nearest = feet;
            float distance = float.PositiveInfinity;
            foreach (var sheep in flock)
            {
                if (!sheep.Agent || !sheep.Agent.gameObject.activeInHierarchy) continue;
                var pos = sheep.Agent.transform.position;
                float d = Vector3.Distance(pos, feet);
                if (d >= distance) continue;
                distance = d;
                nearest = pos;
            }
            var center = (feet + nearest) * .5f;
            float radius = Mathf.Max(9f, Vector3.ProjectOnPlane(feet - center, Vector3.up).magnitude + 3f);
            float bottom = Mathf.Min(feet.y, nearest.y) - .4f;
            float top = Mathf.Max(feet.y, nearest.y) + 3.6f;
            foreach (var sheep in flock)
            {
                if (!sheep.Agent || !sheep.Agent.gameObject.activeInHierarchy) continue;
                var pos = sheep.Agent.transform.position;
                if (Vector3.Distance(pos, nearest) > 9f) continue;
                radius = Mathf.Max(radius, Vector3.ProjectOnPlane(pos - center, Vector3.up).magnitude + 3f);
                bottom = Mathf.Min(bottom, pos.y - .4f);
                top = Mathf.Max(top, pos.y + 3.6f);
            }
            radius = Mathf.Max(radius * .5f, Vector3.ProjectOnPlane(feet - center, Vector3.up).magnitude + 1.5f);
            cageCenter = center;
            pillowOutline = PillowRing(new Vector3(center.x, feet.y, center.z), radius / Mathf.Cos(Mathf.PI / 8f), 8);
            center.y = bottom;
            var alternate = Resources.Load<GameObject>("ToyDashGiftPillow02");
            var rose = new MaterialPropertyBlock();
            var pink = new Color(1f, .45f, .63f);
            rose.SetColor("_BaseColor", pink);
            rose.SetColor("_Color", pink);
            const float pillowScale = 2f * GiftModelScale;
            float originalLength = 2f * radius * Mathf.Tan(Mathf.PI / 8f);
            float originalPitch = originalLength / Mathf.Clamp(Mathf.CeilToInt(originalLength / 3f), 3, 10);
            var pillowSize = new Vector3(originalPitch * 1.65f, (top - bottom) * .55f, 2.1f) * pillowScale;
            // Grow outwards so the inner face stays at the original collision boundary.
            float wallRadius = radius - .75f + pillowSize.z * .5f;
            float length = 2f * wallRadius * Mathf.Tan(Mathf.PI / 8f);
            float height = pillowSize.y * 1.45f;
            int columns = Mathf.Max(2, Mathf.CeilToInt(length / (originalPitch * pillowScale)));
            float pitch = length / columns;
            for (int i = 0; i < 8; i++)
            {
                var side = new GameObject("Pillow wall").transform;
                side.SetParent(previewPillows.transform, false);
                side.rotation = Quaternion.Euler(0f, i * 45f, 0f);
                side.position = center + side.forward * wallRadius;
                var wall = side.gameObject.AddComponent<BoxCollider>();
                wall.center = Vector3.up * (height * .5f);
                wall.size = new Vector3(length + pillowSize.z * Mathf.Tan(Mathf.PI / 8f), height, pillowSize.z);
                var obstacle = side.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obstacle.center = wall.center;
                obstacle.size = wall.size;
                obstacle.carving = true;
                wall.enabled = obstacle.enabled = false;
                cageWalls.Add(wall);
                cageObstacles.Add(obstacle);
                for (int row = 0; row < 2; row++)
                {
                    bool stagger = row == 1;
                    int count = columns + (stagger ? 1 : 0);
                    for (int j = 0; j < count; j++)
                    {
                        var style = alternate && UnityEngine.Random.value < .5f ? alternate : prefab;
                        var item = Instantiate(style, side).transform;
                        if (style == alternate && Random.value < .5f)
                            item.GetComponent<Renderer>().SetPropertyBlock(rose);
                        var bounds = item.GetComponent<MeshFilter>().sharedMesh.bounds;
                        float x = (j + (stagger ? 0f : .5f)) * pitch - length * .5f;
                        var target = new Vector3(x + UnityEngine.Random.Range(-.05f, .05f) * pitch,
                            pillowSize.y * (.38f + row * .57f), UnityEngine.Random.Range(-.15f, .15f));
                        item.localRotation = Quaternion.Euler(UnityEngine.Random.Range(-4f, 4f),
                            UnityEngine.Random.Range(-7f, 7f), UnityEngine.Random.Range(-5f, 5f));
                        item.localScale = new Vector3(pillowSize.x / bounds.size.x,
                            pillowSize.y / bounds.size.y, pillowSize.z / bounds.size.z);
                        item.position += side.TransformPoint(target) - item.TransformPoint(bounds.center);
                        cageDrops.Add((item, item.position, row * .18f + UnityEngine.Random.Range(0f, .07f), item.rotation, item.localScale));
                        item.position += Vector3.up * 10f;
                        item.gameObject.SetActive(false);
                    }
                }
                side.gameObject.AddComponent<Adventure.Obstacles.CompressibleBumper>().ConfigurePillowWall();
            }
        }

        private LineRenderer PillowRing(Vector3 center, float radius, int sides)
        {
            var line = PeelLine(previewPillows.transform, sides, .085f, .085f);
            line.loop = true;
            line.transform.position = center + Vector3.up * .055f;
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + .5f) * Mathf.PI * 2f / sides;
                line.SetPosition(i, new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius);
            }
            return line;
        }

        private void TickPreviewPillow()
        {
            if (!HoldFieldStarts && !previewPillows && pendingPillowCombos.Count > 0)
            {
                var batch = pendingPillowCombos.Dequeue();
                PreviewPillow(batch >= 50);
                trackedPillows = batch;
                Round.ApplyGiftDelta(PillowSlot, -(int)System.Math.Min(int.MaxValue,(long)ToyGiftQueue.PillowPrice*batch));
                actionDone[PillowSlot] += batch;
                GiftStarted?.Invoke(PillowSlot, batch);
            }
            if (!previewPillows) return;
            if (pressingPillow) TickPillowPress();
            else TickPillowCage();
        }

        private void TickPillowPress()
        {
            var pillow = pressingPillow.transform;
            float age = actionTime - dropStarted;
            if (!pillowLanded)
            {
                float t = Mathf.Clamp01(age / .65f);
                pillowOutline.transform.position = player.FootPosition + Vector3.up * .055f;
                pillowOutline.transform.localScale = Vector3.one * Mathf.Lerp(.45f, 1f, t);
                pillow.position = player.FootPosition + landingOffset + Vector3.up * (7f * (1f - t * t));
                if (t < 1f) return;
                pillowLanded = true;
                player.PillowPressed = true;
                pressBounds = pressingPillow.bounds;
                if (orbit) orbit.ShakeForStomp();
                ScatterDown(player.FootPosition + Vector3.up * .45f, 28, false);
            }
            float impact = age - .65f;
            pillowOutline.transform.localScale = Vector3.one * (1f + impact * 3f);
            pillowOutline.widthMultiplier = Mathf.Clamp01(1f - impact / .42f);
            var feet = player.FootPosition;
            feet.y = pressBounds.center.y;
            Vector3 local = pillow.InverseTransformDirection(feet - pressBounds.center);
            float x = local.x / pressHalfSize.x, z = local.z / pressHalfSize.y;
            if (escapedAt < 0 && x * x * x * x + z * z * z * z > 1f)
            {
                player.PillowPressed = false;
                escapedAt = actionTime;
                ScatterDown(pressBounds.center, 18, false);
            }
            if (escapedAt >= 0)
            {
                float u = Mathf.Clamp01((actionTime - escapedAt) / .55f);
                pillow.Rotate(Vector3.forward, 240f * Time.deltaTime);
                pillow.localScale = pressScale * (1f - u * u);
                pillow.position += pressBounds.center + Vector3.up * (3f * u) - pressingPillow.bounds.center;
                if (u >= 1f) ClearPillowPreview();
                return;
            }
            if (!pressMesh) return;
            // Deform only the render mesh. Escape uses the original landing footprint.
            float squash = .48f * Mathf.Exp(-impact * 10f) * Mathf.Cos(impact * 24f);
            for (int i = 0; i < pressRest.Length; i++)
            {
                var v = pressRest[i];
                Vector3 offset = pillow.TransformPoint(v) - feet;
                float upper = Mathf.Clamp01(.5f + offset.y / pressBounds.size.y);
                offset.y = 0;
                float bulge = Mathf.Exp(-offset.sqrMagnitude * 16f / (pressHalfSize.x * pressHalfSize.x));
                v.y += upper * pressBounds.size.y / pillow.localScale.y *
                    (bulge * (.36f + .045f * Mathf.Sin(age * 16f)) - squash);
                pressVertices[i] = v;
            }
            pressMesh.vertices = pressVertices;
            pressMesh.RecalculateNormals();
        }

        private void TickPillowCage()
        {
            float age = actionTime - cageDropStart;
            float release = actionTime - cageEnd;
            if (orbit) orbit.PillowFocus = Mathf.SmoothStep(0, 1, age / .65f) * (1f - Mathf.SmoothStep(0, 1, release / .8f));
            if (release >= .8f) { ClearPillowPreview(); return; }
            if (age < CageWarning)
            {
                pillowOutline.widthMultiplier = 1f + .55f * Mathf.Sin(age * 20f);
                return;
            }
            if (age >= CageWarning + CageFall && !cageClosed && release < 0)
            {
                cageClosed = true;
                pillowOutline.enabled = false;
                foreach (var drop in cageDrops) drop.item.localScale = drop.scale;
                foreach (var wall in cageWalls) wall.enabled = true;
                foreach (var obstacle in cageObstacles) obstacle.enabled = true;
                if (orbit) orbit.ShakeForStomp();
                foreach (var wall in cageWalls) ScatterDown(wall.transform.position + Vector3.up, 5, false);
            }
            if (release >= 0 && cageClosed)
            {
                cageClosed = false;
                foreach (var wall in cageWalls)
                {
                    wall.enabled = false;
                    // Cancel any compression that has not yet launched the player.
                    wall.GetComponent<Adventure.Obstacles.CompressibleBumper>().enabled = false;
                }
                foreach (var obstacle in cageObstacles) obstacle.enabled = false;
                foreach (var wall in cageWalls) ScatterDown(wall.transform.position + Vector3.up * 2f, 8, false);
            }
            foreach (var drop in cageDrops)
            {
                float elapsed = age - CageWarning - drop.delay;
                if (elapsed < 0) continue;
                var item = drop.item;
                if (!item.gameObject.activeSelf) item.gameObject.SetActive(true);
                if (release >= 0)
                {
                    float u = release / .8f;
                    Vector3 outward = Vector3.ProjectOnPlane(drop.landing - cageCenter, Vector3.up).normalized;
                    item.position = drop.landing + outward * (u * 7f) + Vector3.up * (14f * u * (1f - u));
                    item.rotation = drop.rotation * Quaternion.Euler(220f * u, 0, drop.delay * 900f * u);
                    item.localScale = drop.scale * (1f - Mathf.SmoothStep(0, 1, u));
                    continue;
                }
                if (cageClosed)
                {
                    // The bumper owns scale while the cage is solid.
                    float tremor = Mathf.Clamp01(1f + release / .45f) * Mathf.Sin(elapsed * 43f);
                    item.position = drop.landing + Vector3.up * (.08f * tremor);
                    item.rotation = drop.rotation * Quaternion.Euler(0, 0, tremor * 4f);
                    continue;
                }
                float t = Mathf.Clamp01(elapsed / .65f);
                float hit = Mathf.Max(0, elapsed - .65f);
                float bounce = Mathf.Max(0, Mathf.Sin(hit * 17f)) * Mathf.Clamp01(1f - hit / .35f);
                item.position = drop.landing + Vector3.up * (10f * (1f - t * t) + .22f * bounce);
                item.rotation = drop.rotation * Quaternion.Euler(0, 0, (1f - t) * (drop.delay * 600f - 65f));
                item.localScale = Vector3.Scale(drop.scale, new Vector3(1f + bounce * .09f, 1f - bounce * .17f, 1));
            }
        }

        internal void SetPillowVisible(bool playing)
        {
            if (lensFeathers) lensFeathers.gameObject.SetActive(playing);
            if (playing) return;
            foreach (var pillow in giftPillows)
                if (pillow) pillow.gameObject.SetActive(false);
        }

        private static float LensPillowScale(float halfWidth, float halfHeight, Bounds mesh)
        {
            // Match the marked 1240 x 1115 px silhouette in the 3816 x 1844 game view.
            return Mathf.Min(halfWidth * 1.2f, halfHeight * 1.47f) / mesh.size.magnitude;
        }

        private bool TryPlacePillow(int slot, Bounds mesh)
        {
            float depth = view.nearClipPlane + .75f;
            float halfY = depth * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float halfX = halfY * view.aspect;
            float scale = LensPillowScale(halfX, halfY, mesh);
            var rotation = Quaternion.AngleAxis(pillowAngles[slot], Vector3.forward) * Quaternion.Euler(90, 0, 0);
            for (int attempt = 0; attempt < 48; attempt++)
            {
                var target = new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f));
                Vector2 min = target, max = target;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1,
                        (corner & 4) == 0 ? -1 : 1);
                    var offset = rotation * Vector3.Scale(sign, mesh.extents) * scale;
                    float perspective = depth / (depth + offset.z);
                    var point = new Vector2(target.x + offset.x / halfX, target.y + offset.y / halfY) * perspective;
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                if (min.x < -1 || min.y < -1 || max.x > 1 || max.y > 1) continue;
                var rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                bool occupied = false;
                for (int j = 0; j < PillowCapacity; j++)
                    if (pillowStarted[j] > 0 && pillowFootprints[j].Overlaps(rect)) { occupied = true; break; }
                if (occupied) continue;
                pillowTargets[slot] = target;
                pillowFootprints[slot] = rect;
                return true;
            }
            return false;
        }

        private void TickPillows()
        {
            if (!view) return;
            var camera = view.transform;
            int placementAttempts = 0;
            for (int i = 0; i < giftPillows.Length; i++)
            {
                if (pillowStarted[i] > 0f && actionTime - pillowStarted[i] >= 3f)
                {
                    LiveMetrics.Current?.Done(PillowSlot);
                    pillowStarted[i] = 0f;
                }

                if (!HoldFieldStarts && pillowStarted[i] == 0f && actionWaiting[PillowSlot] > 0 && placementAttempts < 2)
                {
                    pillowStyles ??= new[] { Resources.Load<GameObject>("ToyDashGiftPillow"),
                        Resources.Load<GameObject>("ToyDashGiftPillow02") };
                    var style = pillowStyles[UnityEngine.Random.Range(0, pillowStyles.Length)];
                    if (!style) return;
                    Bounds shape = style.GetComponent<MeshFilter>().sharedMesh.bounds;
                    pillowAngles[i] = UnityEngine.Random.Range(-180f, 180f);
                    if (!TryPlacePillow(i, shape))
                    {
                        placementAttempts++;
                        if (giftPillows[i]) giftPillows[i].gameObject.SetActive(false);
                        continue;
                    }
                    if (!giftPillows[i]) giftPillows[i] = Instantiate(style, camera).transform;
                    var visual = giftPillows[i];
                    visual.GetComponent<MeshFilter>().sharedMesh = style.GetComponent<MeshFilter>().sharedMesh;
                    visual.GetComponent<Renderer>().sharedMaterial = style.GetComponent<Renderer>().sharedMaterial;

                    pillowHit[i] = false;
                    pillowStarted[i] = Mathf.Max(actionTime, Mathf.Epsilon);
                    actionWaiting[PillowSlot]--;
                    actionDone[PillowSlot]++;
                    GiftStarted?.Invoke(PillowSlot, 1);
                }
                Transform pillow = giftPillows[i];
                if (!pillow) continue;
                bool active = pillowStarted[i] > 0f;
                pillow.gameObject.SetActive(active);
                if (!active) continue;
                float elapsed = actionTime - pillowStarted[i];

                float entry = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .32f));
                float exit = Mathf.SmoothStep(0f, 1f, (elapsed - 2.52f) / .48f);
                float depth = view.nearClipPlane + .75f;
                float halfHeight = Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) * depth;
                float halfWidth = halfHeight * view.aspect;
                float flightDepth = Mathf.Lerp(depth * 4f, depth, entry);
                Vector3 center = camera.TransformPoint(new Vector3(pillowTargets[i].x * halfWidth * flightDepth / depth,
                    halfHeight * pillowTargets[i].y * flightDepth / depth, flightDepth));
                if (!pillowHit[i] && elapsed >= .32f)
                {
                    pillowHit[i] = true;
                    Round.ApplyGiftDelta(PillowSlot, -ToyGiftQueue.PillowPrice);
                    ScatterDown(center - camera.forward * .12f, 7, true);
                }
                float impact = Mathf.Max(0f, elapsed - .32f);
                float spring = Mathf.Exp(-impact * 12f) * Mathf.Sin(impact * 31f);
                center -= camera.up * (halfHeight * exit * .18f);
                pillow.rotation = camera.rotation * Quaternion.AngleAxis(pillowAngles[i] + (1f - entry) * 115f, Vector3.forward) * Quaternion.Euler(90, 0, 0);
                Bounds mesh = pillow.GetComponent<MeshFilter>().sharedMesh.bounds;
                float size = (1f - exit) * LensPillowScale(halfWidth, halfHeight, mesh);
                pillow.localScale = new Vector3(1f, 1f - .62f * spring, 1f - .14f * spring) * size;
                pillow.position = center - pillow.TransformVector(mesh.center);
            }

        }

        private bool TryTornado(Vector3 feet)
        {
            Vector3 direction = Quaternion.Euler(0, (gustDirection * 137.5f) % 360, 0) * ViewForward();
            int combo = actionTime - lastGust < .75f ? gustCombo + 1 : 0;
            float height = Mathf.Min(3f, 1.5f + .75f * combo);
            if (!player.TryReceiveGiftGust(direction, height)) return false;

            gustCombo = Mathf.Min(combo, 2);
            gustDirection = (gustDirection + 1) % 720;
            lastGust = actionTime;
            CreateTornado(feet);

            foreach (var sheep in flock)
            {
                var agent = sheep.Agent;
                if (!agent || sheep == king || sheep.Boosted || (agent.transform.position - feet).sqrMagnitude > 6.25f ||
                    !agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.JumpDuration > 0f) continue;
                Vector3 start = agent.transform.position;
                Vector3 target = start + direction * 2.5f;
                if (agent.Raycast(target, out NavMeshHit edge))
                    target = Vector3.MoveTowards(edge.position, start, .4f);
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (!NavMesh.SamplePosition(target, out NavMeshHit landing, .5f, filter)) continue;
                Vector3 lift = Vector3.up * height;
                if (JumpArcIsClear(start, landing.position, lift))
                    BeginSheepJump(sheep, start, landing.position, direction, .68f, lift);
            }
            return true;
        }

        private void CreateTornado(Vector3 at)
        {
            if (!tornadoInk)
                tornadoInk = new Material(Shader.Find("Sprites/Default") ?? redEye.shader)
                    { color = Color.white };
            var root = new GameObject("Gift Tornado").transform;
            root.SetParent(transform, false);
            root.position = at;
            var tornado = new TornadoVisual { Root = root, Started = actionTime, Strands = new LineRenderer[4] };
            for (int i = 0; i < tornado.Strands.Length; i++)
            {
                var strand = new GameObject("Spiral wind " + i).AddComponent<LineRenderer>();
                strand.transform.SetParent(root, false);
                strand.useWorldSpace = false;
                strand.positionCount = 96;
                strand.sharedMaterial = tornadoInk;
                strand.widthMultiplier = .085f + i * .018f;
                strand.startColor = new Color(.60f, .91f, 1f, .9f);
                strand.endColor = new Color(.90f, .98f, 1f, .15f);
                tornado.Strands[i] = strand;
            }
            tornadoes.Add(tornado);
            DrawTornado(tornado, 0f);
        }

        private static void DrawTornado(TornadoVisual tornado, float age)
        {
            float fade = Mathf.Clamp01((2f - age) / .4f);
            tornado.Root.localScale = Vector3.one * Mathf.Min(1f, .25f + age * 7f) * fade;
            for (int s = 0; s < tornado.Strands.Length; s++)
            {
                var strand = tornado.Strands[s];
                for (int i = 0; i < strand.positionCount; i++)
                {
                    float t = i / (float)(strand.positionCount - 1);
                    float angle = t * Mathf.PI * 7f + age * 12f + s * Mathf.PI * .5f;
                    float radius = .18f + t * 1.3f;
                    strand.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, t * 3.5f,
                        Mathf.Sin(angle) * radius));
                }
            }
        }

        private void TickTornadoes()
        {
            for (int i = tornadoes.Count - 1; i >= 0; i--)
            {
                var tornado = tornadoes[i];
                float age = actionTime - tornado.Started;
                if (age >= 2f)
                {
                    Destroy(tornado.Root.gameObject);
                    LiveMetrics.Current?.Done(TornadoSlot);
                    tornadoes.RemoveAt(i);
                    continue;
                }
                DrawTornado(tornado, age);
                if (actionTime < tornado.NextDust) continue;
                tornado.NextDust = actionTime + .08f;
                float angle = age * 12f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                EmitActionBurst(tornado.Root.position + radial * .65f + Vector3.up * .2f,
                    new Color(.74f, .91f, 1f, .8f), 3, Vector3.Cross(Vector3.up, radial) * 2f + Vector3.up * 2f);
            }
        }

        private void DestroyActionGiftMaterials()
        {
            if (featherInk) Destroy(featherInk);
            if (featherTexture) Destroy(featherTexture);
            if (pillowThump) Destroy(pillowThump);
            if (pressMesh) Destroy(pressMesh);
            if (hammerInk) Destroy(hammerInk);
            if (handleInk) Destroy(handleInk);
            if (starInk) Destroy(starInk);
            if (bananaInk) Destroy(bananaInk);
            if (peelSurface) Destroy(peelSurface);
            if (odorMesh) Destroy(odorMesh);
            if (odorInk) Destroy(odorInk);
            if (peelSpots) Destroy(peelSpots);
            if (puffTexture) Destroy(puffTexture);
            if (puffMaterial) Destroy(puffMaterial);
            if (peelWhistle) Destroy(peelWhistle);
            if (peelBounce) Destroy(peelBounce);
            if (peelChime) Destroy(peelChime);
            if (starMesh) Destroy(starMesh);
            if (tornadoInk) Destroy(tornadoInk);
        }
    }
}

