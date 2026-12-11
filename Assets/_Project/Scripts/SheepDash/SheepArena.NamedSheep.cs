using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            internal TextMesh NameTag;
            internal string Viewer;
            internal Texture2D Portrait;
            internal int NamedCount;
            internal float NamingExpiresAt;
        }

        private sealed class NamingRequest
        {
            internal string Viewer, Name, Avatar;
            internal int Count;
        }

        private readonly Queue<NamingRequest> namingQueue = new();
        private readonly Dictionary<string, NamingRequest> queuedNames = new();
        private readonly Dictionary<string, Sheep> namedSheep = new();
        private Texture2D defaultViewerPortrait;
        internal long NamedSheepApplied { get; private set; }

        internal void QueueNamedSheep(string viewer, string name, string avatar = null)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Viewer" : name.Trim();
            viewer = string.IsNullOrEmpty(viewer) ? "name:" + name : "id:" + viewer;
            if (namedSheep.TryGetValue(viewer, out var sheep) && sheep.Agent)
            {
                ExtendName(sheep, name, 1);
                return;
            }
            if (queuedNames.TryGetValue(viewer, out var pending))
            {
                pending.Count++;
                pending.Name = name;
                return;
            }
            var request = new NamingRequest { Viewer = viewer, Name = name, Avatar = avatar, Count = 1 };
            queuedNames.Add(viewer, request);
            namingQueue.Enqueue(request);
        }

        internal void ResetNamedSheep(bool clearQueue = true)
        {
            foreach (var sheep in namedSheep.Values)
            {
                if (sheep.NameTag)
                {
                    sheep.NameTag.gameObject.SetActive(false);
                    if (sheep.Portrait) Destroy(sheep.Portrait);
                    Destroy(sheep.NameTag.gameObject);
                }
                sheep.NameTag = null;
                sheep.NextPathUpdate = 0;
                if (sheep.Agent) sheep.Agent.autoTraverseOffMeshLink = true;
            }
            namedSheep.Clear();
            if (!clearQueue) return;
            namingQueue.Clear();
            queuedNames.Clear();
            NamedSheepApplied = 0;
        }

        private static float NamedSheepScale(Sheep sheep) =>
            sheep.NameTag ? 1.15f + Mathf.Min(10, sheep.NamedCount - 1) * .085f : 1f;

        private void TickNamedSheep()
        {
            if (namedSheep.Count > 0)
            {
                for (int i = flock.Count - 1; i >= 0; i--)
                {
                    var sheep = flock[i];
                    if (sheep.NameTag && Time.time >= sheep.NamingExpiresAt)
                        RemoveGiftSheep(sheep);
                }
            }
            while (namingQueue.Count > 0 && view && TryFindNamedSpawn(out var position))
            {
                var sheep = CreateSheep(position);
                var request = namingQueue.Dequeue();
                queuedNames.Remove(request.Viewer);
                sheep.Viewer = request.Viewer;
                namedSheep.Add(request.Viewer, sheep);
                sheep.NamedCount = 0;
                sheep.NamingExpiresAt = Time.time + 5f;
                sheep.NextPathUpdate = 0;
                sheep.Agent.autoTraverseOffMeshLink = false;
                sheep.Agent.ResetPath();
                var tag = new GameObject("Named Sheep Label").AddComponent<TextMesh>();
                tag.transform.SetParent(sheep.Agent.transform, false);
                tag.transform.localPosition = Vector3.up * 1.5f;
                tag.anchor = TextAnchor.MiddleCenter;
                tag.fontSize = 48;
                tag.characterSize = .075f;
                tag.richText = false;
                tag.color = new Color(1f, .86f, .46f);
                tag.GetComponent<Renderer>().enabled = false;
                sheep.NameTag = tag;
                if (System.Uri.TryCreate(request.Avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                    StartCoroutine(LoadNamedPortrait(sheep, tag, request.Avatar));
                ExtendName(sheep, request.Name, request.Count);
            }
        }

        private bool TryFindNamedSpawn(out Vector3 position)
        {
            position = default;
            float bestClearance = -1f;
            var feet = player.FootPosition;
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            for (int i = 0; i < 8; i++)
            {
                var direction = Quaternion.AngleAxis(Random.Range(-35f, 35f), Vector3.up) * ViewForward();
                var candidate = feet + direction * Random.Range(5f, 8f);
                if (!NavMesh.SamplePosition(candidate, out var hit, 1.5f, filter) ||
                    (hit.position - feet).sqrMagnitude < 25f || IsHiddenSpawn(hit.position)) continue;
                var vp = view.WorldToViewportPoint(hit.position + Vector3.up);
                if (vp.z <= 0 || vp.x < .06f || vp.x > .94f || vp.y < .06f || vp.y > .94f) continue;
                float clearance = SpawnClearance(hit.position, feet);
                if (clearance <= bestClearance) continue;
                bestClearance = clearance;
                position = hit.position;
                if (clearance >= .8f) return true;
            }
            return bestClearance >= 0f;
        }

        private System.Collections.IEnumerator LoadNamedPortrait(Sheep sheep, TextMesh tag, string url)
        {
            using var request = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url, true);
            yield return request.SendWebRequest();
            if (!tag || sheep.NameTag != tag || request.result != UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            sheep.Portrait = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
        }

        private Canvas namedBubbleCanvas;

        private void OnGUI()
        {
            if (!view || namedSheep.Count == 0) return;
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            Vector2 center = new Vector2(Screen.width, Screen.height) * .5f;
            if (!namedBubbleCanvas)
                namedBubbleCanvas = GameObject.Find("Toy Dash Canvas")?.GetComponent<Canvas>();
            if (!namedBubbleCanvas) return;
            // SheepEmoji atlas cells are 96px square, including transparent margins.
            float unit = SheepEmojiSize * namedBubbleCanvas.scaleFactor / 96f;
            float size = 56f * unit;
            var half = new Vector2(43f, 37f) * unit;
            float tail = 18f * unit;
            var skin = MamaBubbleTexture();
            foreach (var sheep in namedSheep.Values)
            {
                if (!sheep.Agent || !sheep.NameTag) continue;
                var screen = view.WorldToScreenPoint(sheep.Agent.transform.position + Vector3.up * (1f + sheep.Size * .5f));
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
                bodyCenter.x = Mathf.Clamp(bodyCenter.x, half.x, Screen.width - half.x);
                bodyCenter.y = Mathf.Clamp(bodyCenter.y, half.y, Screen.height - half.y);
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
                GUI.DrawTextureWithTexCoords(body, skin, new Rect(0, 30f/132f, 1, 102f/132f));
                var portrait = new Rect(body.center.x - size * .5f, body.center.y - size * .5f, size, size);
                GUI.DrawTexture(portrait, sheep.Portrait ? sheep.Portrait : defaultViewerPortrait, ScaleMode.ScaleAndCrop);
            }
        }

        private void ExtendName(Sheep sheep, string name, int count)
        {
            sheep.NamedCount += count;
            NamedSheepApplied += count;
            sheep.NameTag.text = SheepHud.AudienceName(name) + "  ×" + sheep.NamedCount;
        }
    }
}

