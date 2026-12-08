using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed partial class Sheep
        {
            internal TextMesh NameTag;
            internal string Viewer;
            internal int NamedCount;
            internal float NamedUntil;
        }

        private sealed class NamingRequest
        {
            internal string Viewer, Name;
            internal int Count;
        }

        private readonly Queue<NamingRequest> namingQueue = new();
        private readonly Dictionary<string, NamingRequest> queuedNames = new();
        private readonly Dictionary<string, Sheep> namedSheep = new();
        private float namingTime;
        internal long NamedSheepApplied { get; private set; }

        internal void QueueNamedSheep(string viewer, string name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Viewer" : name.Trim();
            viewer = string.IsNullOrEmpty(viewer) ? "name:" + name : "id:" + viewer;
            if (namedSheep.TryGetValue(viewer, out var sheep) && sheep.Agent && sheep.NamedUntil > namingTime)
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
            var request = new NamingRequest { Viewer = viewer, Name = name, Count = 1 };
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
                    Destroy(sheep.NameTag.gameObject);
                }
                sheep.NameTag = null;
                sheep.NextPathUpdate = 0;
                if (sheep.Agent) sheep.Agent.autoTraverseOffMeshLink = true;
            }
            namedSheep.Clear();
            namingTime = 0f;
            if (!clearQueue) return;
            namingQueue.Clear();
            queuedNames.Clear();
            NamedSheepApplied = 0;
        }

        private static float NamedSheepScale(Sheep sheep) =>
            sheep.NameTag ? 1.15f + Mathf.Min(10, sheep.NamedCount - 1) * .085f : 1f;

        private void TickNamedSheep()
        {
            if (namedSheep.Count == 0 && namingQueue.Count == 0) return;
            namingTime += Time.deltaTime;
            foreach (Sheep sheep in flock)
            {
                if (sheep.NameTag)
                {
                    if (sheep.NamedUntil <= namingTime || sheep == king)
                    {
                        namedSheep.Remove(sheep.Viewer);
                        sheep.NameTag.gameObject.SetActive(false);
                        Destroy(sheep.NameTag.gameObject);
                        sheep.NameTag = null;
                        sheep.Agent.autoTraverseOffMeshLink = true;
                        sheep.NextPathUpdate = 0;
                    }
                    else if (view)
                    {
                        sheep.NameTag.transform.position = sheep.Agent.transform.position + Vector3.up * (1f + sheep.Size * .5f);
                        sheep.NameTag.transform.rotation = view.transform.rotation;
                    }
                    continue;
                }
            }
            foreach (Sheep sheep in flock)
            {
                if (sheep.NameTag || namingQueue.Count == 0 || sheep == king || sheep.Follows || sheep.JumpDuration > 0f ||
                    !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink ||
                    (roomFloorY.HasValue && Mathf.Abs(sheep.Agent.transform.position.y - roomFloorY.Value) > .6f)) continue;

                var request = namingQueue.Dequeue();
                queuedNames.Remove(request.Viewer);
                sheep.Viewer = request.Viewer;
                namedSheep.Add(request.Viewer, sheep);
                sheep.NamedCount = 0;
                sheep.NamedUntil = namingTime + 4f;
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
                sheep.NameTag = tag;
                ExtendName(sheep, request.Name, request.Count);
            }
        }

        private void ExtendName(Sheep sheep, string name, int count)
        {
            sheep.NamedCount += count;
            sheep.NamedUntil += count;
            NamedSheepApplied += count;
            sheep.NameTag.text = SheepHud.AudienceName(name) + "  ×" + sheep.NamedCount;
        }
    }
}

