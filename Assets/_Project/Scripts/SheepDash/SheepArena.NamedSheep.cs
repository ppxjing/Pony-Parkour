using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            // Keep damage in sheep units so upgrading mid-attack never restores spent damage.
            internal long DamageLeft;
            internal int BitesDone;
            internal float HuntAge;
            internal int BiteLimit => WolfTier == 2 ? 6 : WolfTier == 1 ? 5 : BitesPerWolf;
            internal int BitesRemaining => Mathf.Max(1,BiteLimit-BitesDone);
            internal int WolfTier => NamedCount >= ThunderCount ? 2 : NamedCount >= FireCount ? 1 : 0;
            internal float WolfSize => 1 + .5f * WolfTier;
            internal int LastBite, VisualTier, StormAttacker;
            internal ParticleSystem Fire;
            internal MeshRenderer[] Echoes;
            internal Vector3[] StormPositions;
            internal LineRenderer[] Arcs;
            internal float StormAge, FireAngle;
            internal Renderer Dusk;
            internal float Recoil, PursuitTime, Strike, Flank;
            internal Vector3 Launch, ExitDirection, Aim;
            internal RectTransform Plate;
            internal Image Rim;
            internal Image[] Gems;
            internal Transform Diadem;
            internal RawImage Face;
            internal Text Caption;
            internal Transform NameTag;
            internal int DisplayedCount;
            internal float LastCombo, LastStep;
            internal Transform Orbit, FlashRing;
            internal float FlashStart;
            internal string Badge;
            internal string Viewer, Nickname, AvatarUrl;
            internal float BoostSeconds, NameSeconds;
            internal bool Boosted => BoostSeconds > 0;
            internal Texture Portrait;
            internal int NamedCount;
            internal long CatchOrder;
        }

        private sealed class NamingRequest
        {
            internal string Viewer, Avatar, Nickname;
            internal int Count;
        }

        private readonly Queue<NamingRequest> namingQueue = new();
        private NamingRequest lastQueuedName;
        private const int NamedLimit = 50;
        private const int NamingBudget = 4;
        // Oldest first, independent of follower ranking.
        private readonly List<Sheep> namedSheep = new(NamedLimit);
        private Texture2D defaultViewerPortrait;
        internal long NamedSheepApplied { get; private set; }

        private long nextCatchOrder;
        private bool followerOrderDirty;
        private readonly List<Sheep> rankedFollowers = new();

        private static float FollowerPadding(Sheep sheep) =>
            (sheep.Dressed ? -WildRadius * (1f - FollowerScale) : 0f) +
            (sheep.Follows && sheep.Boosted ? .25f * (NamedScale - 1f) : 0f);

        private void JoinFollowerChain(Sheep sheep)
        {
            sheep.Follows = true;
            SetFollowerOutfit(sheep, (Round).Side == Polarity.Catch);
            sheep.CatchTime = Time.time;
            sheep.CatchOrder = ++nextCatchOrder;
            sheep.NextPathUpdate = 0f;
            followers++;
            if (!sheep.NameTag) return;
            sheep.Agent.autoTraverseOffMeshLink = true;
            followerOrderDirty = true;
        }

        private void RefreshFollowerOrder()
        {
            if (!followerOrderDirty) return;
            followerOrderDirty = false;
            foreach (var sheep in flock)
                if (sheep.Follows) rankedFollowers.Add(sheep);

            // Only replace follower slots. Wild sheep retain their original update order.
            rankedFollowers.Sort((a, b) =>
            {
                int value = b.NamedCount.CompareTo(a.NamedCount);
                return value != 0 ? value : a.CatchOrder.CompareTo(b.CatchOrder);
            });
            int rank = 0;
            for (int i = 0; i < flock.Count; i++)
            {
                if (!flock[i].Follows) continue;
                var follower = rankedFollowers[rank++];
                flock[i] = follower;
                follower.NextPathUpdate = 0f;
            }
            rankedFollowers.Clear();
        }

        private static string NamingKey(string viewer, string name) => string.IsNullOrEmpty(viewer)
            ? "name:" + (string.IsNullOrWhiteSpace(name) ? "Viewer" : name.Trim()) : "id:" + viewer;

        internal int NamingProgress(string viewer, string name)
        {
            string key = NamingKey(viewer, name);
            int total = 0;
            foreach (var sheep in namedSheep) if (sheep.Viewer == key) total += sheep.NamedCount;
            foreach (var request in namingQueue) if (request.Viewer == key) total += request.Count;
            return total;
        }

        internal void QueueNamedSheep(string viewer, string name, string avatar = null)
        {
            viewer = NamingKey(viewer, name);
            // Only merge adjacent gifts to preserve receipt order between viewers.
            if (lastQueuedName?.Viewer == viewer)
            {
                lastQueuedName.Count++;
                if (!string.IsNullOrEmpty(avatar)) lastQueuedName.Avatar = avatar;
                return;
            }
            lastQueuedName = new NamingRequest { Viewer = viewer, Nickname = name, Avatar = avatar, Count = 1 };
            namingQueue.Enqueue(lastQueuedName);
        }

        internal void ResetNamedSheep(bool clearQueue = true)
        {
            while (namedSheep.Count > 0) RemoveGiftWolf(namedSheep[^1]);
            if (!clearQueue) return;
            namingQueue.Clear();
            lastQueuedName = null;
            NamedSheepApplied = 0;
        }

        private const float NamedScale = 3f;

        private static float NamedSheepScale(Sheep sheep) => sheep.Boosted ? NamedScale : 1f;

        internal const int FireCount = 10, ThunderCount = 20;
        internal const int BellCount = 5, CrownCount = 10, StarCount = 30;
        private static int ComboTier(int count) => count >= StarCount ? 3 : count >= CrownCount ? 2 : count >= BellCount ? 1 : 0;

        private void ClearNaming(Sheep sheep)
        {
            if (sheep.NameTag)
            {
                sheep.NameTag.gameObject.SetActive(false);
                Destroy(sheep.NameTag.gameObject);
            }
            if (sheep.Portrait) Destroy(sheep.Portrait);
            if (sheep.Model) sheep.Model.SetPropertyBlock(null);
            if (sheep.Follows) followerOrderDirty = true;
            sheep.NameTag = sheep.Orbit = sheep.FlashRing = null;
            sheep.Portrait = null;
            sheep.Viewer = sheep.Badge = sheep.Nickname = sheep.AvatarUrl = null;
            sheep.BoostSeconds = sheep.NameSeconds = 0;
            sheep.NamedCount = sheep.DisplayedCount = 0;
            sheep.NextPathUpdate = 0;
            if (sheep.Agent) sheep.Agent.autoTraverseOffMeshLink = true;
        }

        // A merged batch earns the same time as individual gifts delivered on this frame.
        private static void RenewNaming(Sheep sheep, int count)
        {
            int before = sheep.NamedCount;
            sheep.NamedCount += count;
            var (threshold, boost, name) = ComboTier(sheep.NamedCount) switch
            {
                1 => (BellCount, 40f, 150f),
                2 => (CrownCount, 75f, 240f),
                3 => (StarCount, 150f, float.PositiveInfinity),
                _ => (1, 15f, 60f)
            };
            if (before < threshold)
            {
                sheep.BoostSeconds = boost;
                sheep.NameSeconds = name;
                count = sheep.NamedCount - threshold;
            }
            else
            {
                sheep.BoostSeconds = Mathf.Max(15f, sheep.BoostSeconds + 5f);
                sheep.NameSeconds = Mathf.Max(60f, sheep.NameSeconds + 15f);
                count--;
            }
            sheep.BoostSeconds = Mathf.Min(150f, sheep.BoostSeconds + 5f * count);
            sheep.NameSeconds += 15f * count;
        }

        private static bool NamingExpired(Sheep sheep, float dt)
        {
            sheep.NameSeconds = Mathf.Max(0, sheep.NameSeconds - dt);
            if (sheep.Boosted)
            {
                sheep.BoostSeconds = Mathf.Max(0, sheep.BoostSeconds - dt);
                if (!sheep.Boosted)
                {
                    sheep.NextPathUpdate = 0;
                    if (sheep.Agent) sheep.Agent.autoTraverseOffMeshLink = true;
                }
            }
            return sheep.NameSeconds <= 0;
        }

        // Renewals move to the tail. The oldest slot is replaceable even at star tier.
        private Sheep NamingSlot(string viewer)
        {
            foreach (var current in namedSheep)
                if (current.Viewer == viewer) return current;
            return namedSheep.Count == NamedLimit ? namedSheep[0] : null;
        }

        private const int BitesPerWolf = 3;

        private void RemoveGiftWolf(Sheep wolf)
        {
            if (wolf.NamedCount>0) LiveMetrics.Current?.Done(2,wolf.NamedCount,interrupted:wolf.DamageLeft>0,tag:wolf);
            if (wolf.Plate) Destroy(wolf.Plate.gameObject);
            ClearNaming(wolf);
            Destroy(wolf.Visual.gameObject);
            namedSheep.Remove(wolf);
        }

        private void SetGiftWolvesVisible(bool visible)
        {
            foreach (var wolf in namedSheep)
            {
                wolf.Visual.gameObject.SetActive(visible);
                if (wolf.Plate) wolf.Plate.gameObject.SetActive(visible);
            }
        }

        private void TickNamedSheep()
        {
            if (marchFrame || !view || Round.Status != RoundStatus.Playing) return;
            // Keep pending gifts and remaining bites until control returns.
            if (creatorActive && Round.Side == Polarity.Chase) return;
            for (int i = 0; i < NamingBudget && namingQueue.Count > 0; i++)
            {
                var request = namingQueue.Peek();
                var wolf = NamingSlot(request.Viewer);
                if (wolf != null && wolf.Viewer != request.Viewer) break;
                namingQueue.Dequeue();
                if (namingQueue.Count == 0) lastQueuedName = null;
                if (wolf == null)
                {
                    if (!wolfMesh) LoadWolf();
                    var root = new GameObject("Named Wolf", typeof(MeshFilter), typeof(MeshRenderer));
                    root.transform.SetParent(transform, false);
                    root.transform.localScale = Vector3.one * (3.22f * WolfModelScale);
                    float flank = namedSheep.Count % 2 == 0 ? -1 : 1;
                    var forward = ViewForward();
                    var side = Vector3.Cross(Vector3.up, forward) * flank;
                    var entry = forward * 6f + side * 1.9f;
                    float scale = WorldGiftScale;
                    var feet = player.FootPosition;
                    if (HasContactBall && request.Count < FireCount)
                    {
                        // Measure the run-up from the ball, so its forward offset cannot consume it.
                        var center = Vector3.ProjectOnPlane(ball.position - feet, Vector3.up);
                        var start = center + side * (radius + 2.4f * scale) + forward * (6f * scale);
                        entry = Vector3.Lerp(entry, start, WolfFlankBlend);
                    }
                    root.transform.position = feet + GiftFlankOffset(feet, entry, side, 1.4f + 3.5f * (scale - 1f));
                    root.GetComponent<MeshFilter>().sharedMesh = wolfMesh;
                    wolf = new Sheep { Visual = root.transform, Wolf = root.GetComponent<MeshRenderer>(), Pursuing = true, Flank = flank };
                    wolf.Wolf.sharedMaterial = wolfMaterial;
                    AssignName(wolf, request);
                    DressGiftWolf(wolf);
                    namedSheep.Add(wolf);
                    GiftCue(2);
                }
                wolf.NamedCount += request.Count;
                wolf.Badge = "×" + wolf.NamedCount;
                wolf.DamageLeft += (long)ToyGiftQueue.WolfPrice * request.Count;
                LiveMetrics.Current?.Started(2, request.Count, tag:wolf);
                NamedSheepApplied += request.Count;
            }
            for (int i = namedSheep.Count - 1; i >= 0; i--)
                ChaseBall(namedSheep[i], Time.deltaTime);
            LayoutWolfPlates();
        }

        private void DressGiftWolf(Sheep wolf)
        {
            if (!fineryMaterial) fineryMaterial = new Material(Resources.Load<Shader>("ToyDash/EnamelFinery"));
            AddFinery(wolf.NameTag,5);
            wolf.Diadem = AddFinery(wolf.NameTag,6);
            wolf.Diadem.localScale = Vector3.one*.53f;
            EnsureInk();
            var tail = new GameObject("Velvet wake").transform;
            tail.SetParent(wolf.Visual,false);
            tail.localPosition = new Vector3(0,.28f,-.28f);
            var trail = wolf.Trail = tail.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = emberInk;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.time = .19f;
            trail.minVertexDistance = .035f;
            trail.widthMultiplier = .32f;
            trail.widthCurve = AnimationCurve.EaseInOut(0,1,1,0);
            trail.startColor = new Color(1,.79f,.23f,.92f);
            trail.endColor = new Color(1,.08f,.04f,0);
        }

        private static readonly int SponsorGlow = Shader.PropertyToID("_SponsorGlow");
        private MaterialPropertyBlock wolfHighlight;
        const float WolfRetreat = .64f;
        const float WolfWindup = .24f;
        const float WolfLeap = .26f;
        float WolfFlankBlend => HasContactBall ? Mathf.SmoothStep(0, 1,
            Mathf.InverseLerp(1f, GiftReferenceDiameter * .5f, radius)) : 0;

        private void ChaseBall(Sheep wolf, float dt)
        {
            var tr = wolf.Visual;
            float size = wolf.WolfSize * WolfModelScale;
            wolf.HuntAge += dt;
            float tempo = wolf.WolfTier == 1 ? 2.72f : wolf.WolfTier == 2 ? 2.32f : 1.43f;
            dt *= tempo;
            bool hasBall = Round.FlockCount > 0 && ball && ball.gameObject.activeInHierarchy;
            var feet = player.FootPosition;
            var target = hasBall ? ball.position : feet;
            target.y = feet.y;
            var forward = ViewForward();
            var side = Vector3.Cross(Vector3.up, forward).normalized * wolf.Flank;
            var offset = Vector3.ProjectOnPlane(tr.position - target, Vector3.up);
            var outward = offset.sqrMagnitude > .001f ? offset.normalized : side;
            float strideScale = WorldGiftScale;
            // Match the scaled muzzle to the shell at the wolf's head height.
            float reach = (hasBall ? 1.32f * size * strideScale + Mathf.Sqrt(Mathf.Max(0, radius*radius -
                Mathf.Pow(ball.position.y - feet.y - .5f * strideScale, 2))) : 1.04f * size + playerCapsule.bounds.extents.x);
            bool fire = wolf.WolfTier == 1;
            var previous = tr.position;
            float speed = 0, pitch = 0, squash = 0;
            // Bound prolonged evasions and late top-ups to the same five-second appearance.
            if (wolf.HuntAge >= 4.9f)
            {
                if (wolf.DamageLeft > 0)
                {
                    wolf.Recoil = 0;
                    wolf.BitesDone = wolf.BiteLimit-1;
                    tr.position = target + outward*reach;
                    ResolveWolfContact(wolf,tr.position,target,outward,reach,size,hasBall);
                }
                RemoveGiftWolf(wolf);
                return;
            }
            if (wolf.WolfTier == 2)
            {
                if (!StormHunt(wolf, target, forward, reach, hasBall, dt, out speed, out pitch)) return;
            }
            else if (fire)
            {
                if (!CircleFlock(wolf,target,reach,hasBall,dt,out speed,out pitch)) return;
            }
            else if (wolf.Recoil > 0)
            {
                wolf.Recoil = Mathf.Max(0, wolf.Recoil - dt);
                float t = 1 - wolf.Recoil / WolfRetreat;
                // Pause on contact, then spring back along a curved path to a clear flank.
                float u = Mathf.InverseLerp(.19f, 1, t);
                var away = (wolf.ExitDirection + forward * .62f + side * .3f).normalized;
                tr.position = wolf.Launch + away * (2.18f * strideScale * u * (2-u))
                    + (Vector3.up * (.46f * 4*u*(1-u)) + forward * (.65f * Mathf.Sin(u*Mathf.PI))) * strideScale;
                pitch = 19 * (1 - Mathf.SmoothStep(0,1,u*3)) - 14 * Mathf.Sin(2 * Mathf.PI * u);
                if (wolf.DamageLeft == 0)
                {
                    tr.localScale = Vector3.one * (3.22f * size * (1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,1,t))));
                    if (wolf.Recoil <= 0) { RemoveGiftWolf(wolf); return; }
                }
            }
            else
            {
                wolf.PursuitTime += dt;
                if (wolf.Strike <= 0)
                {
                    float flankBlend = WolfFlankBlend;
                    var approach = (side + forward * 1.04f).normalized * (reach + 1.4f * strideScale);
                    var flank = side * (radius + 1.85f * strideScale) + forward * (1.5f * strideScale);
                    var staging = target + GiftOffset(target, Vector3.Lerp(approach, flank, flankBlend), .6f * strideScale);
                    speed = (Mathf.Max(9f, 10f * player.ArenaSpeedScale) + wolf.PursuitTime * 9) * strideScale;
                    // Cross on the camera side between bites instead of cutting through the flock.
                    var next = staging;
                    if (flankBlend > 0 && Vector3.Dot(offset, side) < 0)
                    {
                        var around = target - forward * (radius + .35f * strideScale);
                        next = Vector3.Lerp(staging, around, flankBlend);
                        if ((tr.position-next).sqrMagnitude <= speed*speed*dt*dt) next = staging;
                    }
                    tr.position = Vector3.MoveTowards(tr.position, next, speed*dt);
                    if (flankBlend > 0 && Vector3.Dot(tr.position - target, forward) < 0)
                    {
                        // Follow the near rim without dipping below the camera at mid-crossing.
                        var delta = tr.position - target;
                        float rim = radius + .35f * strideScale;
                        if (delta.sqrMagnitude < rim * rim)
                            tr.position = target + delta.normalized * rim;
                    }
                    if ((tr.position-staging).sqrMagnitude < .16f * strideScale * strideScale || wolf.PursuitTime > 1.2f)
                    {
                        wolf.Strike = WolfWindup + WolfLeap;
                        wolf.Launch = tr.position;
                        // Turn inward as the wolf jumps so the bite reads in profile.
                        wolf.ExitDirection = (side + forward * Mathf.Lerp(.34f, -.28f, flankBlend)).normalized;
                        wolf.Aim = target + wolf.ExitDirection * reach;
                    }
                }
                else
                {
                    wolf.Strike = Mathf.Max(0, wolf.Strike - dt);
                    if (wolf.Strike > WolfLeap)
                    {
                        squash = Mathf.Sin(Mathf.PI * (wolf.Strike-WolfLeap)/WolfWindup);
                        tr.position = wolf.Launch + wolf.ExitDirection * (.34f * squash * strideScale);
                        pitch = 10 * squash;
                    }
                    else
                    {
                        float t = 1 - wolf.Strike/WolfLeap;
                        // Keep tracking through the leap. Only the last few frames commit to a point.
                        if (t < .82f || wolf.Strike == 0 && wolf.PursuitTime > 1.6f)
                            wolf.Aim = target + wolf.ExitDirection * reach;
                        tr.position = Vector3.Lerp(wolf.Launch, wolf.Aim, t) + Vector3.up * (1.65f*t*(1-t)*strideScale);
                        pitch = Mathf.Lerp(-13, 19, Mathf.SmoothStep(0,1,t));
                        speed = 7;
                        if (wolf.Strike == 0)
                        {
                            ResolveWolfContact(wolf,tr.position,target,outward,reach,size,hasBall);
                        }
                    }
                }
            }
            var face = Vector3.ProjectOnPlane(target - tr.position, Vector3.up);
            if (fire ? speed > 0 : wolf.WolfTier == 0 && speed > 0 && wolf.Strike == 0 && wolf.Recoil <= 0)
                face = Vector3.ProjectOnPlane(tr.position-previous, Vector3.up);
            if (face.sqrMagnitude > .001f)
                tr.rotation = Quaternion.RotateTowards(tr.rotation, Quaternion.LookRotation(face) * Quaternion.Euler(pitch,0,0), 830f*dt);
            if (wolf.DamageLeft > 0) tr.localScale = new Vector3(1,1-.18f*squash,1+.06f*squash)*3.22f*size;
            wolfHighlight ??= new MaterialPropertyBlock();
            // The running loop starts suspended. Settle on a planted stride before springing.
            Vector4 pose = AnimateGiftWolf(wolf, speed, dt);
            if (fire ? speed == 0 : wolf.Strike > WolfLeap || wolf.Recoil > 0)
                pose.x = pose.y = WolfFrame(Running, wolfClips[Running].duration*.31f);
            if (wolf.WolfTier == 2 && wolf.StormAttacker != 2) pose.w = 0;
            wolfHighlight.SetVector(WolfPoseId, pose);
            float cycle = (pose.x-wolfClips[Running].first)/wolfClips[Running].count;
            float snapTime = 1 - pose.w;
            float snap = (.35f + .65f * Mathf.SmoothStep(0,1,snapTime/.18f))
                * (1 - Mathf.SmoothStep(0,1,(snapTime-.2f)/.8f));
            wolf.Diadem.localPosition = new Vector3(0,.318f+.032f*Mathf.Cos((cycle+.1f)*Mathf.PI*2),.195f+.095f*snap);
            wolf.Diadem.localRotation = Quaternion.Euler(-9,0,-7);
            wolf.Trail.emitting = speed > 0 || wolf.Recoil > .25f;
            wolf.Trail.widthMultiplier = wolf.Strike > 0 ? .46f : .22f;
            wolfHighlight.SetFloat(SponsorGlow, .54f + squash * .4f + wolf.WolfImpact);
            UpdateWolfElements(wolf, target, pose, dt/tempo);
            wolf.Wolf.SetPropertyBlock(wolfHighlight);
        }

        private void ResolveWolfContact(Sheep wolf, Vector3 origin, Vector3 target, Vector3 outward,
            float reach, float size, bool hasBall)
        {
            var gap = origin - target;
            float miss = Mathf.Max(0, gap.magnitude - reach - .32f);
            int visibleBefore = Round.FlockCount;
            if (!TryWolfBite(wolf, Round, miss*miss)) return;
            wolf.Launch = origin;
            wolf.ExitDirection = gap.sqrMagnitude > .01f ? gap.normalized : outward;
            player.PushFromWolf(-wolf.ExitDirection);
            wolf.Flank *= -1;
            LastDamage = wolf.LastBite;
            if (hasBall && LastDamage > 0) SpawnFlockDrops(Mathf.Min(burst.Length,Mathf.Min(LastDamage, visibleBefore)));
            var hit = origin - wolf.ExitDirection * (1.39f * size * WorldGiftScale) + Vector3.up * (.34f * WorldGiftScale);
            ShowWolfBite(hit, sponsored: true);
            EmitActionBurst(hit, wolf.WolfTier == 2 ? new Color(.32f,.8f,1) : new Color(1,.66f,.16f),
                10 + 8*wolf.WolfTier, Vector3.up, .13f, .29f);
        }

        private static bool TryWolfBite(Sheep wolf, SheepRound round, float distanceSquared)
        {
            if (distanceSquared > .04f || wolf.Recoil > 0 || wolf.DamageLeft <= 0)
                return false;
            int before = round.SheepCount;
            if (round.Status != RoundStatus.Playing) return false;
            int remaining = wolf.BitesRemaining;
            long spent = (wolf.DamageLeft+remaining-1)/remaining;
            int loss = (int)System.Math.Min(int.MaxValue,spent);
            wolf.BitesDone++;
            round.ApplyGiftDelta(2, -loss, wolf);
            wolf.LastBite = before - round.SheepCount;
            // A bite still lands at the score floor. Never carry unused damage into another pass.
            wolf.DamageLeft -= spent;
            wolf.Recoil = WolfRetreat;
            wolf.PursuitTime = 0;
            wolf.WolfImpact = .36f;
            return true;
        }

        private void AssignName(Sheep sheep, NamingRequest request)
        {
            sheep.Nickname = request.Nickname;
            sheep.AvatarUrl = request.Avatar;
            sheep.Viewer = request.Viewer;
            sheep.NextPathUpdate = 0;
            var tag = new GameObject("Viewer costume").transform;
            tag.SetParent(sheep.Visual, false);
            sheep.NameTag = tag;
            sheep.Portrait = ViewerInitial(request.Nickname);
            if (System.Uri.TryCreate(request.Avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                StartCoroutine(LoadNamedPortrait(sheep, tag, request.Avatar));
        }

        private System.Collections.IEnumerator LoadNamedPortrait(Sheep sheep, Transform tag, string url)
        {
            using var request = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url, true);
            yield return request.SendWebRequest();
            if (!tag || sheep.NameTag != tag || request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            if (sheep.Portrait) Destroy(sheep.Portrait);
            sheep.Portrait = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
        }

        private Canvas namedBubbleCanvas;
        private Sprite wolfPill;

        private void UpdateWolfPlate(Sheep wolf)
        {
            if (!wolf.Plate)
            {
                if (!wolfPill)
                {
                    var tex = new Texture2D(48,48,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
                    for (int row=0;row<48;row++)
                    for (int col=0;col<48;col++)
                        tex.SetPixel(col,row,new Color(1,1,1,Mathf.Clamp01(24-Vector2.Distance(new Vector2(col,row),new Vector2(23.5f,23.5f)))));
                    tex.Apply(false,true);
                    wolfPill = Sprite.Create(tex,new Rect(0,0,48,48),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*23);
                }
                RectTransform Part(string name, Transform parent, float width, float height, float x)
                {
                    var rt = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
                    rt.SetParent(parent,false);
                    rt.sizeDelta = new Vector2(width,height);
                    rt.anchoredPosition = new Vector2(x,0);
                    return rt;
                }
                Image Pill(RectTransform rt, Color color)
                {
                    var image = rt.gameObject.AddComponent<Image>();
                    image.raycastTarget = false;
                    image.sprite = wolfPill;
                    image.type = Image.Type.Sliced;
                    image.color = color;
                    return image;
                }
                if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
                wolf.Plate = Part("Wolf sponsor", namedBubbleCanvas.transform,232,54,0);
                wolf.Rim = Pill(wolf.Plate,new Color32(255,197,68,255));
                Pill(Part("Ink",wolf.Plate,226,48,0),new Color32(40,21,54,247));
                var mask = Part("Portrait",wolf.Plate,42,42,-88);
                Pill(mask,Color.white);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                wolf.Face = Part("Avatar",mask,42,42,0).gameObject.AddComponent<RawImage>();
                wolf.Face.raycastTarget = false;
                wolf.Caption = Part("Sponsor",wolf.Plate,166,44,22).gameObject.AddComponent<Text>();
                wolf.Caption.font = GameLanguage.Font;
                wolf.Caption.fontStyle = FontStyle.Bold;
                wolf.Gems = new Image[6];
                for (int i=0;i<wolf.Gems.Length;i++)
                {
                    var socket = Part("Bite",wolf.Plate,17,17,(i-1)*25);
                    socket.anchoredPosition += Vector2.down*27;
                    socket.localRotation = Quaternion.Euler(0,0,45);
                    var gemBack = socket.gameObject.AddComponent<Image>();
                    gemBack.raycastTarget = false;
                    gemBack.color = new Color32(38,15,50,255);
                    var bezel = Part("Bezel",socket,13,13,0).gameObject.AddComponent<Image>();
                    bezel.color = new Color32(255,197,71,255);
                    bezel.raycastTarget = false;
                    wolf.Gems[i] = Part("Jewel",socket,9,9,0).gameObject.AddComponent<Image>();
                    wolf.Gems[i].raycastTarget = false;
                }
                wolf.Caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                wolf.Caption.verticalOverflow = VerticalWrapMode.Truncate;
                wolf.Caption.fontSize = 26;
                wolf.Caption.resizeTextForBestFit = false;
                wolf.Caption.supportRichText = false;
                wolf.Caption.alignment = TextAnchor.MiddleCenter;
                wolf.Caption.raycastTarget = false;
            }
            wolf.Face.texture = wolf.Portrait ? wolf.Portrait : defaultViewerPortrait;
            if (wolf.DisplayedCount != wolf.NamedCount)
            {
                wolf.DisplayedCount = wolf.NamedCount;
                wolf.Caption.text = string.IsNullOrEmpty(wolf.Nickname) ? wolf.Badge : wolf.Nickname + "  " + wolf.Badge;
                wolf.Caption.fontSize = 26;
                float width = wolf.Caption.preferredWidth;
                float fit = Mathf.Min(1,164/Mathf.Max(1,width));
                wolf.Caption.rectTransform.sizeDelta = new Vector2(166/fit,44/fit);
                wolf.Caption.rectTransform.localScale = Vector3.one*fit;
            }
            int tier = wolf.WolfTier;
            Color rim = tier == 2 ? new Color32(97,215,255,255) : tier == 1 ? new Color32(255,102,22,255) : new Color32(255,199,75,255);
            int remaining = wolf.DamageLeft > 0 ? wolf.BitesRemaining : 0;
            int sockets = wolf.BiteLimit;
            for (int i=0;i<wolf.Gems.Length;i++)
            {
                var socket = (RectTransform)wolf.Gems[i].transform.parent;
                socket.gameObject.SetActive(i<sockets);
                socket.anchoredPosition = new Vector2((i-(sockets-1)*.5f)*25,-29);
                wolf.Gems[i].color = i>=remaining ? new Color32(49,26,66,255) : tier==0 ? new Color32(255,51,75,255) : rim;
            }
            float pulse = Mathf.Clamp01(wolf.WolfImpact/.36f);
            wolf.Rim.color = Color.Lerp(rim,Color.white,pulse);
        }

        // Layout after removals so all sponsors use the same grid for this frame.
        private void LayoutWolfPlates()
        {
            int count = namedSheep.Count;
            if (count == 0) return;
            if (!namedBubbleCanvas) namedBubbleCanvas = GameObject.Find("Toy Dash Canvas")?.GetComponent<Canvas>();
            if (!namedBubbleCanvas) return;
            var rect = ((RectTransform)namedBubbleCanvas.transform).rect;
            float width = rect.width * (rect.width > rect.height ? .43f : .92f);
            float height = rect.height * .22f;
            float scale = 0;
            int columns = 1;
            // Include the bite jewels below the pill in the row spacing.
            for (int n = 1; n <= count; n++)
            {
                int rows = (count + n - 1) / n;
                float fit = Mathf.Min(width / (244 * n), height / (78 * rows));
                if (fit <= scale) continue;
                scale = fit;
                columns = n;
            }
            scale = Mathf.Min(scale, 2 * Mathf.Clamp(rect.height / 1240f, .64f, .91f));
            for (int i = 0; i < count; i++)
            {
                var wolf = namedSheep[i];
                UpdateWolfPlate(wolf);
                var plate = wolf.Plate;
                plate.anchorMin = plate.anchorMax = new Vector2(.5f, .76f);
                plate.localScale = Vector3.one * scale;
                int row = i / columns;
                int inRow = Mathf.Min(columns, count - row * columns);
                float x = (i % columns - (inRow - 1) * .5f) * 244;
                plate.anchoredPosition = new Vector2(x, -31 - row * 78) * scale;
            }
        }

        private void OnGUI()
        {
            if (SheepHud.CinematicPlaying) return;
            DrawWaterSight();
            DrawToyStation();
            DrawDanceHint();
            DrawClawHud();
            DrawGiftPortraits(bananas: false);
            DrawCourierFaces();
            DrawParcelHint();
        }
    }
}
