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
            internal int DisplayedCount, RemainingCount;
            internal float LastCombo, LastStep;
            internal Transform Orbit, FlashRing;
            internal float FlashStart;
            internal string Badge;
            internal string Viewer;
            internal Texture2D Portrait;
            internal int NamedCount;
            internal long CatchOrder;
            internal float NamingExpiresAt;
        }

        private sealed class NamingRequest
        {
            internal string Viewer, Avatar;
            internal int Count;
        }

        private readonly Queue<NamingRequest> namingQueue = new();
        private readonly Dictionary<string, NamingRequest> queuedNames = new();
        private readonly Dictionary<string, Sheep> namedSheep = new();
        private Texture2D defaultViewerPortrait;
        internal long NamedSheepApplied { get; private set; }

        private long nextCatchOrder;
        private bool followerOrderDirty;
        private readonly List<Sheep> rankedFollowers = new();

        private static float FollowerPadding(Sheep sheep) =>
            (sheep.Dressed ? -WildRadius * (1f - FollowerScale) : 0f) +
            (sheep.Follows && sheep.NamedCount > 0 ? .25f * (NamedScale - 1f) : 0f);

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

        internal void QueueNamedSheep(string viewer, string name, string avatar = null)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Viewer" : name.Trim();
            viewer = string.IsNullOrEmpty(viewer) ? "name:" + name : "id:" + viewer;
            if (namedSheep.TryGetValue(viewer, out var sheep) && sheep.Agent && Time.time < sheep.NamingExpiresAt)
            {
                ExtendName(sheep, 1);
                return;
            }
            if (queuedNames.TryGetValue(viewer, out var pending))
            {
                pending.Count++;
                if (!string.IsNullOrEmpty(avatar)) pending.Avatar = avatar;
                return;
            }
            var request = new NamingRequest { Viewer = viewer, Avatar = avatar, Count = 1 };
            queuedNames.Add(viewer, request);
            namingQueue.Enqueue(request);
        }

        internal void ResetNamedSheep(bool clearQueue = true)
        {
            foreach (var sheep in namedSheep.Values) ClearNaming(sheep);
            namedSheep.Clear();
            if (!clearQueue) return;
            namingQueue.Clear();
            queuedNames.Clear();
            NamedSheepApplied = 0;
        }

        private const float NamingBaseSeconds = 5f;
        private const float NamingExtraSeconds = 1f;
        private const float NamedScale = 3f;

        private static float NamedSheepScale(Sheep sheep) => sheep.NameTag ? NamedScale : 1f;

        private static int ComboTier(int count) => count >= 100 ? 3 : count >= 50 ? 2 : count >= 10 ? 1 : 0;

        private static float NamingDuration(int count) => NamingBaseSeconds + (count - 1) * NamingExtraSeconds;

        private static int RemainingCombo(Sheep sheep, float now) =>
            Mathf.Clamp(1 + Mathf.CeilToInt((sheep.NamingExpiresAt - now - NamingBaseSeconds) / NamingExtraSeconds),
                1, sheep.NamedCount);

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
            sheep.Viewer = sheep.Badge = null;
            sheep.NamedCount = sheep.DisplayedCount = sheep.RemainingCount = 0;
            sheep.NamingExpiresAt = 0;
            sheep.NextPathUpdate = 0;
            if (sheep.Agent) sheep.Agent.autoTraverseOffMeshLink = true;
        }

        private void TickNamedSheep()
        {
            if (namedSheep.Count > 0)
            {
                for (int i = flock.Count - 1; i >= 0; i--)
                {
                    var sheep = flock[i];
                    if (!sheep.NameTag) continue;
                    if (Time.time >= sheep.NamingExpiresAt)
                    {
                        namedSheep.Remove(sheep.Viewer);
                        ClearNaming(sheep);
                    }
                    else
                        UpdateNamedLook(sheep);
                }
            }
            while (namingQueue.Count > 0 && view && TryFindNamedSpawn(out var position))
            {
                if (Round.Side == Polarity.Chase && flock.Count >= Round.ChaseCapacity)
                {
                    if (Round.ChaseCapacity == 0) break;
                    TrimChaseFlock(Round.ChaseCapacity - 1);
                    if (flock.Count >= Round.ChaseCapacity) break;
                }
                var sheep = CreateSheep(position);
                var request = namingQueue.Dequeue();
                GiftCue(2);
                queuedNames.Remove(request.Viewer);
                sheep.Viewer = request.Viewer;
                namedSheep.Add(request.Viewer, sheep);
                sheep.NamedCount = 0;
                sheep.NamingExpiresAt = Time.time;
                sheep.NextPathUpdate = 0;
                sheep.Agent.autoTraverseOffMeshLink = false;
                sheep.Agent.ResetPath();
                var tag = new GameObject("Viewer costume").transform;
                tag.SetParent(sheep.Visual, false);
                sheep.NameTag = tag;
                if (System.Uri.TryCreate(request.Avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                    StartCoroutine(LoadNamedPortrait(sheep, tag, request.Avatar));
                ExtendName(sheep, request.Count);
                UpdateNamedLook(sheep);
            }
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
            foreach (var other in namedSheep.Values)
            {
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

        private Canvas namedBubbleCanvas;

        private void OnGUI()
        {
            if (SheepHud.CinematicPlaying) return;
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
            float unit = SheepEmojiSize * namedBubbleCanvas.scaleFactor / 96f;
            float size = 56f * unit;
            var half = Vector2.one * (37f * unit);
            float tail = 18f * unit;
            var skin = MamaBubbleTexture();
            foreach (var sheep in namedSheep.Values)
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
            sheep.NamingExpiresAt += sheep.NamedCount == 0 ? NamingDuration(count) : count * NamingExtraSeconds;
            sheep.NamedCount += count;
            if (sheep.Follows) followerOrderDirty = true;
            LiveMetrics.Current?.Instant(2, count);
            NamedSheepApplied += count;

        }
    }
}

