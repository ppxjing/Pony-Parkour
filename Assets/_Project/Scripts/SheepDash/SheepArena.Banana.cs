using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly Dictionary<Transform, Transform> bananaRoots = new();
        private const float PeelFallSeconds = .45f, PeelBounceSeconds = .32f;
        private float bananaLandingUntil;

        static readonly int[] PeelLanes = { 0, 30, -30, 60, -60, 90, -90, 120, -120, 150, -150, 180 };
        static readonly int[] LargeFlockPeelLanes = { 65, -65, 90, -90, 35, -35, 0, 120, -120, 150, -150, 180 };

        private bool TryBananaLanding(out Vector3 ground)
        {
            Vector3 feet = player.FootPosition;
            Vector3 forward = ViewForward();
            float margin = PeelClearance;
            bool blocked = !ClearOfFlock(feet + forward * 4f, margin);
            // Prefer visible flanks when the ball covers the original centre lane.
            foreach (int angle in blocked ? LargeFlockPeelLanes : PeelLanes)
            {
                var offset = GiftOffset(feet, Quaternion.Euler(0, angle, 0) * forward * 4f, margin + .75f);
                if (TryPeelLane(feet, offset, margin, out ground)) return true;
            }
            ground = default;
            return false;
        }

        float PeelClearance => playerCapsule.bounds.size.x * 2.5f * WorldGiftScale + .65f;

        bool SafePeelPoint(Vector3 point, float margin)
        {
            if (!ClearOfFlock(point, margin)) return false;
            // Test the projected contact footprint too, without moving the warning after launch.
            return WorldGiftScale <= 1f || ClearOfFlock(point - player.PlanarVelocity * PeelFallSeconds, margin);
        }

        private bool TryPeelLane(Vector3 feet, Vector3 offset, float margin, out Vector3 ground)
        {
            Vector3 forward = offset.normalized;
            Vector3 target = feet + offset;
            // A ray starting off the baked surface can report a hit at the player's feet.
            if (NavMesh.SamplePosition(feet, out var source, 1.5f, NavMesh.AllAreas) &&
                NavMesh.Raycast(source.position, target, out var edge, NavMesh.AllAreas) &&
                Vector3.Dot(edge.position - feet, forward) > 2.5f)
                target = edge.position - forward * .2f;
            if (NavMesh.SamplePosition(target, out var floor, 1.5f, NavMesh.AllAreas) &&
                Vector3.Dot(floor.position - feet, forward) > 2.3f)
                target = floor.position;

            // NavMesh suggests a spot. Only a physics hit can support the peel.
            // Over a gap, shorten the throw until there is solid ground.
            for (int i = 0; i < 4; i++)
                if (TryGroundBelow(Vector3.Lerp(target, feet, i * .25f), out ground) &&
                    SafePeelPoint(ground, margin) && BananaInView(ground))
                    return true;
            ground = default;
            return false;
        }

        private bool BananaInView(Vector3 ground)
        {
            if (!view) return true;
            var point = view.WorldToViewportPoint(ground);
            return point.z > view.nearClipPlane && point.z < view.farClipPlane &&
                   point.x > .05f && point.x < .95f && point.y > .05f && point.y < .95f;
        }

        private Vector3 SpreadBananaLanding(Vector3 target, float width)
        {
            if (bananaRoots.Count == 0) return target;
            width *= WorldGiftScale;
            Vector3 forward = ViewForward();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            // Fill the centre first, then alternate sides in camera space.
            // Each anchor reserves its landing spot while the peel is still in flight.
            for (int i = 0; i < 35; i++)
            {
                int column = i % 5;
                int side = (column + 1) / 2 * (column % 2 == 0 ? -1 : 1);
                Vector3 point = target + width * (right * (.30f * side) +
                    forward * (.42f * (i / 5) + .10f * (column % 2)));
                bool occupied = false;
                foreach (var peel in bananaRoots.Keys)
                {
                    if (!peel) continue;
                    Vector3 delta = peel.position - point;
                    delta.y = 0f;
                    if (delta.sqrMagnitude >= width * width * .28f * .28f) continue;
                    occupied = true;
                    break;
                }
                if (occupied) continue;
                if (i == 0) return target;
                if (TryGroundBelow(point, out var floor) && Mathf.Abs(floor.y - target.y) < .3f &&
                    SafePeelPoint(floor, PeelClearance) && BananaInView(floor))
                    return floor;
            }
            return target;
        }

        private const int PeelsPerGift = 3, PeelCapacity = 32;
        // Only untriggered traps occupy landing slots. A triggered peel can finish its flip.
        private readonly List<(GiftPortrait gift, Transform root)> livePeels = new(PeelCapacity);
        private const float PeelLifetime = 60f;
        private sealed class GiftPortrait
        {
            internal readonly List<Transform> Targets = new(PeelsPerGift);
            internal Texture Portrait;
            internal bool IsBanana, Replaced;
            internal float ProtectedUntil;
        }

        private readonly List<GiftPortrait> giftPortraits = new();
        private Material peelPortraitMaterial;
        private Mesh peelPortraitQuad;
        private MaterialPropertyBlock peelPortraitProperties;

        private void ClearBananaPortraits()
        {
            foreach (var gift in giftPortraits)
                if (gift.Portrait) Destroy(gift.Portrait);
            giftPortraits.Clear();
            livePeels.Clear();
            if (peelPortraitMaterial) Destroy(peelPortraitMaterial);
        }

        private void DrawGiftPortraits(bool bananas)
        {
            if (!view || giftPortraits.Count == 0 || SheepHud.CinematicPlaying) return;
            if (!bananas && Event.current.type != EventType.Repaint) return;
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            float maxSize = Mathf.Clamp(Screen.height * .044f, 24f, 72f);
            float focalPixels = view.pixelHeight * .5f * view.projectionMatrix.m11;
            foreach (var gift in giftPortraits)
            {
                if (gift.IsBanana != bananas) continue;
                var face = gift.Portrait ? gift.Portrait : defaultViewerPortrait;
                if (!face) continue;
                if (bananas)
                {
                    if (!peelPortraitMaterial)
                    {
                        peelPortraitMaterial = new Material(Resources.Load<Shader>("ToyDash/PeelPortrait"));
                        peelPortraitQuad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                        peelPortraitProperties = new MaterialPropertyBlock();
                    }
                    peelPortraitProperties.SetTexture("_MainTex", face);
                }
                foreach (var peel in gift.Targets)
                {
                    if (!peel) continue;
                    var anchor = peel.position + Vector3.up * .65f;
                    var point = view.WorldToScreenPoint(anchor);
                    if (point.z <= view.nearClipPlane || point.z >= view.farClipPlane) continue;
                    if (bananas)
                    {
                        // Keep the lower edge at the peel anchor and let scene depth occlude the face.
                        float diameter = Mathf.Min(.25f, maxSize * point.z / focalPixels);
                        var center = anchor + view.transform.up * (diameter * .5f);
                        var settings = new RenderParams(peelPortraitMaterial) { camera = view, matProps = peelPortraitProperties };
                        Graphics.RenderMesh(settings, peelPortraitQuad, 0,
                            Matrix4x4.TRS(center, view.transform.rotation, Vector3.one * diameter));
                        continue;
                    }
                    float size = maxSize;
                    var rect = new Rect(point.x - size / 2, Screen.height - point.y - size, size, size);
                    GUI.DrawTexture(rect, face, ScaleMode.ScaleAndCrop, true, 0, Color.white, 0, size / 2);
                }
            }
        }

        private GiftPortrait CreateGiftPortrait(string avatar, string sender)
        {
            var gift = new GiftPortrait();
            giftPortraits.Add(gift);
            RequestViewerPhoto(avatar, texture =>
            {
                if (!giftPortraits.Contains(gift)) return;
                if (gift.Portrait) Destroy(gift.Portrait);
                gift.Portrait = Instantiate(texture);
            });
            if (!gift.Portrait) gift.Portrait = ViewerInitial(sender);
            return gift;
        }

        internal void DropBanana(string avatar, string sender)
        {
            if (!TryBananaLanding(out var target)) { LiveMetrics.Current?.Failed(ToyGiftQueue.BananaSlot); return; }
            ReservePeelSlots();
            var gift = CreateGiftPortrait(avatar, sender);
            gift.IsBanana = true;
            gift.ProtectedUntil = actionTime + PeelFallSeconds + PeelBounceSeconds + .5f;
            LiveMetrics.Current?.Started(ToyGiftQueue.BananaSlot, tag:gift);
#if UNITY_EDITOR
            LabApplied[ToyGiftQueue.BananaSlot] += 1;
#endif
            bananaLandingUntil = Time.time + PeelFallSeconds + PeelBounceSeconds;
            for (int i = 0; i < PeelsPerGift; i++) SpawnPeel(gift, target);
        }

        // All three slots must be ready before accepting a gift. Contact removes a peel from this FIFO.
        private bool CanReservePeels(float now)
        {
            int needed = livePeels.Count + PeelsPerGift - PeelCapacity;
            return needed <= 0 || livePeels[needed - 1].gift.ProtectedUntil <= now;
        }

        private void ReservePeelSlots()
        {
            while (livePeels.Count + PeelsPerGift > PeelCapacity)
            {
                var oldest = livePeels[0];
                oldest.gift.Replaced = true;
                LiveMetrics.Current?.PeelReplaced();
                RemovePeel(oldest.gift, oldest.root);
            }
        }

        private void SpawnPeel(GiftPortrait gift, Vector3 target)
        {
            var root = new GameObject("Banana Peel").transform;
            var model = Instantiate(Resources.Load<GameObject>("ToyDash/BananaPeel"), root);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var renderer = model.GetComponentInChildren<Renderer>();
            float width = playerCapsule.bounds.size.x * 5f;
            target = SpreadBananaLanding(target, width);
            model.transform.localScale *= width / Mathf.Max(.01f, renderer.bounds.size.x, renderer.bounds.size.z);
            model.transform.position += root.position - new Vector3(renderer.bounds.center.x, renderer.bounds.min.y, renderer.bounds.center.z);
            var anchor = new GameObject("Peel landing").transform;
            anchor.SetParent(transform, true);
            anchor.position = target;
            root.SetParent(anchor, true);
            bananaRoots.Add(anchor, root);
            gift.Targets.Add(root);
            livePeels.Add((gift, root));
            StartCoroutine(TrackBanana(gift, root, model.transform, target, width));
        }

        private Material bananaInk, peelSurface, peelSpots, odorInk;
        private Mesh odorMesh;

        private Transform AddPeelOdor(Transform model)
        {
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            if (!odorMesh)
            {
                peelSurface = new Material(model.GetComponent<MeshRenderer>().sharedMaterial);
                peelSurface.DisableKeyword("_EMISSION");
                peelSpots = new Material(Resources.Load<Shader>("ToyDash/PeelGloss"));
                var bounds = mesh.bounds;
                var center = bounds.center;
                peelSpots.SetVector("_PeelBounds", new Vector4(center.x, center.y, center.z,
                    1f / Mathf.Max(bounds.size.x, bounds.size.z)));
                odorInk = new Material(Resources.Load<Shader>("ToyDash/PeelGlints"));
                odorMesh = BuildOdorMesh(mesh);
            }
            model.GetComponent<MeshRenderer>().sharedMaterials = new[] { peelSurface, peelSpots };
            var clouds = new GameObject("Peel odor", typeof(MeshFilter), typeof(MeshRenderer));
            clouds.transform.SetParent(model, false);
            clouds.GetComponent<MeshFilter>().sharedMesh = odorMesh;
            var renderer = clouds.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = odorInk;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return clouds.transform;
        }

        // Five drifting clouds and three flies share a single camera-facing mesh.
        private static Mesh BuildOdorMesh(Mesh peel)
        {
            const int count = 8;
            var size = Mathf.Max(peel.bounds.size.x, peel.bounds.size.z);
            var vertices = new Vector3[count * 4];
            var corners = new Vector2[count * 4];
            var timing = new Vector2[count * 4];
            var indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int first = 4 * i;
                for (int k = 0; k < 4; k++)
                {
                    vertices[first + k] = peel.bounds.center;
                    corners[first + k] = new Vector2(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1);
                    timing[first + k] = new Vector2(i, size);
                }
                int t = 6 * i;
                indices[t] = indices[t + 3] = first;
                indices[t + 1] = first + 1;
                indices[t + 2] = indices[t + 4] = first + 2;
                indices[t + 5] = first + 3;
            }
            return new Mesh { name = "Banana odor", vertices = vertices, uv = corners,
                uv2 = timing, triangles = indices, bounds = new Bounds(peel.bounds.center, Vector3.one * size * 3f) };
        }
        private AudioClip peelWhistle, peelBounce, peelChime;
        private float nextPeelWhistle;
        private Transform bananaReaction;
        private static readonly Color PeelGold = new(1f, .61f, .045f);
        private static readonly Color PeelLight = new(1f, .96f, .63f);

        private LineRenderer PeelLine(Transform parent, int count, float width, float tip)
        {
            if (!bananaInk)
            {
                bananaInk = new Material(Resources.Load<Shader>("ToyDash/GiftStar/StarSilk"));
                bananaInk.SetFloat("_Shape", 1f);
            }
            var line = new GameObject("Gold stroke").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.useWorldSpace = false;
            line.sharedMaterial = bananaInk;
            line.positionCount = count;
            line.startColor = PeelGold;
            line.endColor = PeelLight;
            line.startWidth = width * 2.6f;
            line.endWidth = tip * 2.6f;
            line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private static Vector3 PeelDirection(float turns)
        {
            float angle = turns * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        private LineRenderer PeelRing(Transform parent, float radius, float width)
        {
            var ring = PeelLine(parent, 48, width, width);
            ring.loop = true;
            for (int i = 0; i < 48; i++) ring.SetPosition(i, PeelDirection(i / 48f) * radius);
            return ring;
        }

        private ParticleSystem peelPuffs;
        private Texture2D puffTexture;
        private Material puffMaterial;

        private void PreparePeelPuffs()
        {
            if (peelPuffs) return;
            const int size = 64;
            puffTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            puffTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var uv = new Vector2(x + .5f, y + .5f) * (2f / size) - Vector2.one;
                float fade = 1f - Mathf.SmoothStep(0, 1, (uv.magnitude - .52f) / .47f);
                float light = .88f + .12f * uv.y;
                puffTexture.SetPixel(x, y, new Color(light, light, light, fade));
            }
            puffTexture.Apply(false, true);
            puffMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = puffTexture };
            peelPuffs = Instantiate(feedbackBurst, transform);
            peelPuffs.name = "Banana dust";
            peelPuffs.GetComponent<ParticleSystemRenderer>().sharedMaterial = puffMaterial;
            var sizeOverLife = peelPuffs.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0, .6f), new Keyframe(.24f, 1), new Keyframe(1, 0)));
        }

        private void PeelDust(Vector3 point, float radius)
        {
            PreparePeelPuffs();
            for (int i = 0; i < 22; i++)
            {
                Vector3 direction = Quaternion.Euler(90, 0, 0) * PeelDirection(i / 22f);
                peelPuffs.Emit(new ParticleSystem.EmitParams
                {
                    position = point + direction * radius + Vector3.up * .07f,
                    velocity = direction * Random.Range(.6f, 1.4f) + Vector3.up * Random.Range(.4f, 1.1f),
                    startSize = Random.Range(.24f, .43f),
                    startColor = new Color(1f, .9f, .7f, .85f),
                    startLifetime = Random.Range(.22f, .42f)
                }, 1);
            }
        }

        private void EnsurePeelSounds()
        {
            if (!peelWhistle)
            {
                peelWhistle = MakeContactSound("Peel whistle", 1050, 260, .45f);
                peelBounce = MakeContactSound("Peel spring", 190, 1250, .34f);
                peelChime = MakeContactSound("Dizzy stars", 1420, 1750, .21f);
            }
        }

        private void TriggerBananaSlip()
        {
            EnsurePeelSounds();
            GiftRipple(player.FootPosition, new Color(1,.76f,.04f));
            player.StepOnGiftBanana();
            if (feedbackAudio != null) feedbackAudio.PlayOneShot(peelBounce, .36f);
            if (bananaReaction) Destroy(bananaReaction.gameObject);
            bananaReaction = new GameObject("Banana reaction").transform;
            bananaReaction.SetParent(transform, true);
            StartCoroutine(AnimateBananaReaction(bananaReaction));
        }

        private bool TouchesPeel(Vector3 feet, Vector3 ground, float peelRadius)
        {
            Vector3 offset = feet - ground;
            return (Mathf.Abs(offset.y) < .3f && offset.x * offset.x + offset.z * offset.z < peelRadius * peelRadius)
                || TouchesBall(ground, collect: true, targetRadius: peelRadius);
        }

        private IEnumerator TrackBanana(GiftPortrait gift, Transform root, Transform model, Vector3 ground, float width)
        {
            float start = Time.time;
            EnsurePeelSounds();
            if (feedbackAudio != null && start >= nextPeelWhistle)
            {
                feedbackAudio.PlayOneShot(peelWhistle, .16f);
                nextPeelWhistle = start + .2f;
            }
            Vector3 scale = model.localScale;
            Vector3 pivot = model.localPosition;
            var warning = new GameObject("Landing marker").transform;
            warning.SetParent(root.parent, false);
            warning.localScale = Vector3.one * WorldGiftScale;
            var launch = ground + Vector3.up * 3f;
            if (view)
            {
                // Sample the camera once so turning after release cannot drag the throw.
                var screen = view.WorldToViewportPoint(ground);
                float lane = gift.Targets.Count - 2f;
                float x = Mathf.Clamp(screen.x, .26f, .74f) + lane * .11f;
                float depth = Mathf.Max(view.nearClipPlane + width, screen.z * .70f);
                launch = view.ViewportToWorldPoint(new Vector3(x, .71f + .05f * (1f - Mathf.Abs(lane)), depth));
            }
            for (int i = 0; i < 20; i++)
            {
                var dash = PeelLine(warning, 2, .045f, .045f);
                dash.SetPosition(0, PeelDirection(i / 20f) * (width * .5f));
                dash.SetPosition(1, PeelDirection((i + .58f) / 20f) * (width * .5f));
            }
            var streaks = new GameObject("Drop streaks").transform;
            streaks.SetParent(root, false);
            for (int i = 0; i < 7; i++)
            {
                var streak = PeelLine(streaks, 2, .05f, 0f);
                streak.transform.localPosition = Quaternion.Euler(90, 0, 0) * PeelDirection(i / 7f) * width * .28f;
                streak.SetPosition(1, Vector3.up * (1.4f + i % 3 * .42f));
            }
            var odor = AddPeelOdor(model);
            bool landed = false;
            while (root && root.parent.gameObject.activeSelf)
            {
                // A placed trap keeps its lifetime while the player cannot use the field.
                bool suspended = Round.Status != RoundStatus.Playing || (!marchFrame && (HoldFieldStarts || PremiumActive)) || MiniGame;
                if (landed && suspended && Time.time - start >= PeelFallSeconds + PeelBounceSeconds)
                    start += Time.deltaTime;
                float age = Time.time - start;
                if (age >= PeelLifetime)
                {
                    RemovePeel(gift, root);
                    yield break;
                }
                float fall = Mathf.Clamp01(age / PeelFallSeconds);
                if (!landed)
                {
                    root.position = Vector3.Lerp(launch, ground, fall) +
                        Vector3.up * ((launch.y - ground.y) * fall * (1f - fall));
                    warning.position = ground + Vector3.up * .045f;
                    warning.rotation = Quaternion.Euler(90, fall * 50, 0);
                    if (fall >= 1f)
                    {
                        landed = true;
                        Destroy(warning.gameObject);
                        Destroy(streaks.gameObject);
                        PeelDust(ground, width * .38f);
                    }
                }
                float bounce = Mathf.Clamp01((age - PeelFallSeconds) / PeelBounceSeconds);
                float squash = landed ? Mathf.Cos(bounce * Mathf.PI * 2f) * (1f - bounce) * (1f - bounce) : 0;
                var stretch = new Vector3(1 + .18f * squash, 1 - .42f * squash, 1 + .18f * squash);
                model.localScale = Vector3.Scale(scale, stretch);
                model.localPosition = Vector3.Scale(pivot, stretch);
                if (landed && !suspended && player.enabled && !player.Swimming && !player.BananaAirborne &&
                    TouchesPeel(player.FootPosition, ground, width * .5f))
                    break;
                yield return null;
            }
            if (!root || !root.parent.gameObject.activeSelf) yield break;
            livePeels.Remove((gift, root));
            odor.gameObject.SetActive(false);
            int before = Round.SheepCount;
            Round.ApplyGiftDelta(ToyGiftQueue.BananaSlot, -1, gift);
            if (Round.SheepCount < before && ball && view)
            {
                animatedLoss++;
                SpawnFlockDrops(1, banana: true);
            }
            TriggerBananaSlip();
            float hit = Time.time;
            while (root)
            {
                float t = Mathf.Clamp01((Time.time - hit) / .35f);
                root.rotation = Quaternion.AngleAxis(180f * t, Vector3.right);
                root.position = ground + Vector3.up * width * (.5f * Mathf.Sin(Mathf.PI * t) + .35f * t);
                root.localScale = Vector3.one * (1f - Mathf.SmoothStep(0, 1, (t - .62f) / .38f));
                if (t >= 1f) break;
                yield return null;
            }
            if (!root) yield break;
            PeelDust(root.position, .08f);
            RemovePeel(gift, root);
        }

        private void RemovePeel(GiftPortrait gift, Transform root)
        {
            if (!gift.Targets.Remove(root)) return;
            livePeels.Remove((gift, root));
            if (gift.Targets.Count == 0 && giftPortraits.Remove(gift))
            {
                if (gift.Portrait) DisposeCourierObject(gift.Portrait);
                LiveMetrics.Current?.Done(ToyGiftQueue.BananaSlot, interrupted: gift.Replaced, tag:gift, replaced:gift.Replaced);
            }
            if (!root) return;
            var anchor = root.parent;
            bananaRoots.Remove(anchor);
            anchor.gameObject.SetActive(false);
            DisposeCourierObject(anchor.gameObject);
        }

        private IEnumerator AnimateBananaReaction(Transform effect)
        {
            float height = playerCapsule.bounds.size.y;
            Vector3 origin = player.FootPosition + Vector3.up * .14f;
            PeelDust(origin, .1f);
            var flash = new GameObject("Slip impact").transform;
            flash.SetParent(effect, false);
            flash.position = origin;
            if (view) flash.rotation = view.transform.rotation;
            for (int i = 0; i < 13; i++)
            {
                var ray = PeelLine(flash, 2, .15f, 0f);
                Vector3 direction = PeelDirection(i / 26f);
                ray.SetPosition(0, direction * .1f);
                ray.SetPosition(1, direction * height * (i % 2 == 0 ? .86f : .46f));
            }
            var arc = PeelLine(effect, 32, .004f, .095f);
            float start = Time.time;
            while (effect && player.BananaAirborne)
            {
                float t = Mathf.Clamp01((Time.time - start) / .19f);
                flash.localScale = Vector3.one * Mathf.Sin(Mathf.PI * t);
                arc.transform.position = playerCapsule.bounds.center;
                if (view) arc.transform.rotation = view.transform.rotation;
                float progress = player.BananaFlip;
                arc.endWidth = .26f * Mathf.Sin(progress * Mathf.PI);
                for (int i = 0; i < 32; i++)
                {
                    float angle = progress - Mathf.Min(progress, .53f) * (1f - i / 31f);
                    arc.SetPosition(i, PeelDirection(.75f - angle) * height * .64f);
                }
                yield return null;
            }
            if (!effect) yield break;
            Destroy(flash.gameObject);
            Destroy(arc.gameObject);
            if (player.BananaSlowRemaining > 0f)
            {
                PeelDust(player.FootPosition, .28f);
                if (feedbackAudio != null)
                {
                    feedbackAudio.PlayOneShot(peelBounce, .28f, 2, .68f);
                    feedbackAudio.PlayOneShot(peelChime, .15f);
                }
                var orbit = PeelRing(effect, .65f, .023f);
                orbit.transform.localRotation = Quaternion.Euler(76, 0, 0);
                var stars = new Transform[3];
                for (int i = 0; i < stars.Length; i++)
                {
                    stars[i] = new GameObject("Dizzy star").transform;
                    stars[i].SetParent(effect, false);
                    AddFlatStar(stars[i].gameObject);
                }
                while (effect && player.BananaSlowRemaining > 0f)
                {
                    float remaining = player.BananaSlowRemaining;
                    effect.position = player.FootPosition + Vector3.up * (height + .36f);
                    if (view) effect.rotation = view.transform.rotation;
                    effect.localScale = Vector3.one * Mathf.SmoothStep(0, 1, remaining / .16f);
                    for (int i = 0; i < stars.Length; i++)
                    {
                        float turn = i / 3f + remaining * 1.5f;
                        stars[i].localPosition = orbit.transform.localRotation * PeelDirection(turn) * .65f;
                        stars[i].localScale = Vector3.one * .34f;
                        stars[i].localRotation = Quaternion.Euler(0, 0, turn * 180);
                    }
                    yield return null;
                }
            }
            if (effect) Destroy(effect.gameObject);
        }
    }
}
