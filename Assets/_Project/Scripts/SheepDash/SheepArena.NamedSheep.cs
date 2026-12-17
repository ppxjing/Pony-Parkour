using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            internal Transform NameTag;
            internal int DisplayedCount;
            internal float LastCombo, LastStep;
            internal Transform Orbit, FlashRing;
            internal float FlashStart;
            internal string Badge;
            internal string Viewer, Nickname, AvatarUrl;
            internal float BoostSeconds, NameSeconds;
            internal bool Boosted => BoostSeconds > 0;
            internal Texture2D Portrait;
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
            SetFollowerOutfit(sheep, (IntroRound ?? Round).Side == Polarity.Catch);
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
            foreach (var sheep in namedSheep) ClearNaming(sheep);
            namedSheep.Clear();
            if (!clearQueue) return;
            namingQueue.Clear();
            lastQueuedName = null;
            NamedSheepApplied = 0;
        }

        private const float NamedScale = 3f;

        private static float NamedSheepScale(Sheep sheep) => sheep.Boosted ? NamedScale : 1f;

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

        private void TickNamedSheep()
        {
            for (int i = 0; i < namedSheep.Count; i++)
            {
                var previous = namedSheep[i];
                if (NamingExpired(previous, Time.deltaTime))
                {
                    namedSheep.RemoveAt(i--);
                    ClearNaming(previous);
                    continue;
                }
                if (previous.NameTag) continue;
                // A gameplay removal keeps the identity without replaying the gift.
                var next = ExistingNamingSheep();
                if (next == null) continue;
                next.Portrait = previous.Portrait;
                previous.Portrait = null;
                next.NamedCount = previous.NamedCount;
                next.NameSeconds = previous.NameSeconds;
                next.BoostSeconds = previous.BoostSeconds;
                next.DisplayedCount = next.NamedCount;
                next.Badge = previous.Badge;
                AssignName(next, new NamingRequest { Viewer = previous.Viewer, Nickname = previous.Nickname,
                    Avatar = previous.AvatarUrl });
                next.Agent.autoTraverseOffMeshLink = !next.Boosted;
                DressViewerSheep(next, ComboTier(next.NamedCount));
                namedSheep[i] = next;
            }
            for (int i = 0; i < NamingBudget && namingQueue.Count > 0; i++)
            {
                var request = namingQueue.Peek();
                var sheep = NamingSlot(request.Viewer);
                if (sheep != null)
                {
                    if (!sheep.NameTag) break;
                    namedSheep.Remove(sheep);
                    if (sheep.Viewer != request.Viewer) ClearNaming(sheep);
                }
                else
                {
                    if (!view) break;
                    sheep = FindNamingSheep();
                    if (sheep == null) break;
                }

                namingQueue.Dequeue();
                if (namingQueue.Count == 0) lastQueuedName = null;
                namedSheep.Add(sheep);
                if (!sheep.NameTag)
                {
                    GiftCue(2);
                    AssignName(sheep, request);
                }
                ExtendName(sheep, request.Count);
            }
            foreach (var sheep in namedSheep) if (sheep.NameTag) UpdateNamedLook(sheep);
        }

        private Sheep FindNamingSheep()
        {
            if ((Round.Side != Polarity.Chase || flock.Count < Round.ChaseCapacity) &&
                TryFindNamedSpawn(out var position))
                return CreateSheep(position);

            return ExistingNamingSheep();
        }

        private Sheep ExistingNamingSheep()
        {
            // Use an existing sheep when the camera is crowded or the chase flock is full.
            Sheep nearest = null;
            float best = float.PositiveInfinity;
            foreach (var sheep in flock)
            {
                if (sheep.NameTag || sheep.Follows || sheep == king || sheep.Trap != null ||
                    sheep.HammerReserved || sheep.StarReserved || sheep.MagnetPull || sheep.BubbleBouncing ||
                    sheep.JumpDuration > 0 || !sheep.Visual.gameObject.activeSelf || driftingFlock.ContainsKey(sheep) ||
                    clawLocks.Contains(sheep) || !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink) continue;
                float distance = (sheep.Agent.transform.position - player.FootPosition).sqrMagnitude;
                if (!OnScreenAny(sheep, out _)) distance += 10000f;
                if (distance >= best) continue;
                best = distance;
                nearest = sheep;
            }
            return nearest;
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
            if (!sheep.Portrait && System.Uri.TryCreate(request.Avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                StartCoroutine(LoadNamedPortrait(sheep, tag, request.Avatar));
        }

        private bool TryFindNamedSpawn(out Vector3 position)
        {
            position = default;
            var feet = player.FootPosition;
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            var forward = ViewForward();
            for (int i = 0; i < 16; i++)
            {
                var direction = Quaternion.AngleAxis(Random.Range(-43f, 43f), Vector3.up) * forward;
                var candidate = feet + direction * Random.Range(5f, 9f);
                if (!NavMesh.SamplePosition(candidate, out var hit, 1.5f, filter) ||
                    OnStationTop(hit.position) || SpawnClearance(hit.position, feet) < .8f || !VisibleNamingSite(hit.position)) continue;
                position = hit.position;
                return true;
            }
            return false;
        }

        private bool VisibleNamingSite(Vector3 feet)
        {
            // Test the enlarged silhouette, including the space above the head for its badge.
            var origin = view.transform.position;
            var right = view.transform.right;
            float scale = NamedScale * (Round.Enraged ? 1.2f : 1f);
            for (int row = 0; row < 3; row++)
            for (int column = -1; column <= 1; column++)
            {
                var sample = feet + scale * (Vector3.up * (.08f + .18f * row) + right * (.18f * column));
                var vp = view.WorldToViewportPoint(sample);
                if (vp.z <= view.nearClipPlane || vp.z >= view.farClipPlane ||
                    vp.x < .04f || vp.x > .96f || vp.y < .05f || vp.y > .91f ||
                    Physics.Linecast(origin, sample, view.cullingMask, QueryTriggerInteraction.Ignore))
                    return false;
            }
            var badge = view.WorldToViewportPoint(feet + Vector3.up * (1f + scale * .5f));
            if (badge.y > .88f || badge.z <= view.nearClipPlane) return false;

            // NavMesh agents can lack colliders, especially when several gifts arrive in one frame.
            var center = feet + Vector3.up * (.25f * scale);
            foreach (var other in namedSheep)
            {
                if (!other.NameTag) continue;
                var offset = other.Agent.transform.position + Vector3.up * (.25f * scale) - origin;
                var ray = center - origin;
                float t = Mathf.Clamp01(Vector3.Dot(offset, ray) / ray.sqrMagnitude);
                if ((offset - ray * t).sqrMagnitude < 1.44f) return false;
            }
            return true;
        }

        private System.Collections.IEnumerator LoadNamedPortrait(Sheep sheep, Transform tag, string url)
        {
            using var request = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url, true);
            yield return request.SendWebRequest();
            if (!tag || sheep.NameTag != tag || request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            sheep.Portrait = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
        }

        // Project the visible model, not the navigation pivot. Close followers can fill the
        // viewport even when the top of the fleece is beyond the camera's upper edge.
        private Vector3 NamedBadgeAnchor(Sheep sheep, float bubbleHeight)
        {
            var bounds = sheep.Model ? sheep.Model.bounds :
                new Bounds(sheep.Visual.TransformPoint(Vector3.up * .25f), sheep.Visual.lossyScale * .5f);
            var center = view.WorldToScreenPoint(bounds.center);
            if (center.z <= view.nearClipPlane) return center;

            var top = view.WorldToScreenPoint(bounds.center + Vector3.up * bounds.extents.y);
            float rise = top.z > view.nearClipPlane ? Mathf.Max(0, top.y - center.y) : 0f;
            // Small sheep get the pointer at their head. On a close-up keep it on the fleece.
            float y = center.y + rise - Mathf.Max(0, rise - bubbleHeight) * .28f;
            float ceiling = view.pixelHeight - bubbleHeight;
            if (y > ceiling && center.y - rise <= ceiling) y = ceiling;
            return new Vector3(center.x, y, center.z);
        }

        private const float NamedBadgeScale = .60f;
        private Canvas namedBubbleCanvas;

        private void OnGUI()
        {
            if (SheepHud.CinematicPlaying) return;
            DrawWaterSight();
            DrawToyStation();
            DrawDanceHint();
            DrawClawHud();
            DrawVacuumHud();
            DrawParcelHint();
            if (VacuumActive || !view || namedSheep.Count == 0) return;
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            Vector2 center = new Vector2(Screen.width, Screen.height) * .5f;
            if (!namedBubbleCanvas)
                namedBubbleCanvas = GameObject.Find("Toy Dash Canvas")?.GetComponent<Canvas>();
            if (!namedBubbleCanvas) return;
            // SheepEmoji atlas cells are 96px square, including transparent margins.
            float unit = NamedBadgeScale * SheepEmojiSize * namedBubbleCanvas.scaleFactor / 96f;
            float size = 56f * unit;
            var half = Vector2.one * (37f * unit);
            float tail = 18f * unit;
            var skin = MamaBubbleTexture();
            foreach (var sheep in namedSheep)
            {
                if (!sheep.Agent || !sheep.NameTag) continue;
                var screen = NamedBadgeAnchor(sheep, 106f * unit);
                Vector2 target = new Vector2(screen.x, Screen.height - screen.y);
                Vector2 dir = target - center;
                bool outside = screen.z <= 0 || Mathf.Abs(dir.x) > center.x || Mathf.Abs(dir.y) > center.y;
                if (screen.z <= 0) dir = -dir;
                if (dir.sqrMagnitude < .001f) dir = Vector2.down;
                Vector2 bodyCenter = target - Vector2.up * (half.y + tail);
                if (outside)
                {
                    var limit = center - half - Vector2.one * (tail + 3);
                    float ratio = Mathf.Max(Mathf.Abs(dir.x) / Mathf.Max(1, limit.x),
                        Mathf.Abs(dir.y) / Mathf.Max(1, limit.y));
                    bodyCenter = center + dir / ratio;
                }
                bodyCenter.x = Mathf.Clamp(bodyCenter.x, 48f * unit, Screen.width - 48f * unit);
                bodyCenter.y = Mathf.Clamp(bodyCenter.y, 48f * unit, Screen.height - 48f * unit);
                var body = new Rect(bodyCenter - half, half * 2);
                // Draw the original bubble tail independently so it can point toward any screen edge.
                Vector2 aim = (outside ? dir : target - bodyCenter).normalized;
                if (aim == Vector2.zero) aim = Vector2.up;
                float distance = 1f / Mathf.Max(Mathf.Abs(aim.x) / half.x, Mathf.Abs(aim.y) / half.y);
                var basePoint = bodyCenter + aim * (distance - 2);
                var matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f, basePoint);
                GUI.DrawTextureWithTexCoords(new Rect(basePoint.x-tail, basePoint.y-2, tail*2, tail+2),
                    skin, new Rect(.38f, 0, .24f, 32f/132f));
                GUI.matrix = matrix;
                var portrait = new Rect(body.center.x - size * .5f, body.center.y - size * .5f, size, size);
                DrawNamedBadge(sheep, portrait, unit);
            }
        }

        private void ExtendName(Sheep sheep, int count)
        {
            if (!sheep.Boosted)
            {
                sheep.NextPathUpdate = 0;
                sheep.Agent.autoTraverseOffMeshLink = sheep.Follows;
            }
            RenewNaming(sheep, count);
            if (sheep.Follows) followerOrderDirty = true;
            LiveMetrics.Current?.Instant(2, count);
            NamedSheepApplied += count;

        }
    }
}

