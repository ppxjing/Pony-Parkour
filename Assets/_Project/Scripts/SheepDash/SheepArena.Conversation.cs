using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly RawImage[] bubbles = new RawImage[2];
        private readonly Sheep[] speakers = new Sheep[2];
        private readonly float[] expires = new float[2];
        private int slot, lines, mood;
        private ulong usedIcons;
        private Sheep target, voice;
        private Vector3 sampledFeet;
        private float sampleAt, pursuitTime, nextLine;
        private bool taunting;

        private void ResetConversation()
        {
            lines = 0;
            target = voice = null;
            pursuitTime = 0;
            sampleAt = Time.time;
            sampledFeet = player.FootPosition;
            nextLine = Time.time + 1;
            taunting = false;
            for (int i = 0; i < bubbles.Length; i++)
                if (bubbles[i]) bubbles[i].enabled = false;
            System.Array.Clear(speakers, 0, speakers.Length);
        }

        private bool OnScreen(Sheep sheep, out Vector3 point)
        {
            point = default;
            if (sheep == null || sheep.Follows || !sheep.Agent) return false;
            Vector3 head = sheep.Agent.transform.position + Vector3.up * .85f;
            point = view.WorldToViewportPoint(head);
            if (point.z <= 0 || point.z > 38 || point.x <= .05f || point.x >= .95f ||
                point.y <= .07f || point.y >= .82f) return false;
            Vector3 body = sheep.Agent.transform.position + Vector3.up * .42f;
            Vector3 ray = body - view.transform.position;
            return !Physics.Raycast(view.transform.position, ray.normalized, out var hit, ray.magnitude - .45f,
                view.cullingMask, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(sheep.Agent.transform);
        }

        private void UpdateConversation(Vector3 feet)
        {
            if (!view || Round.Status != RoundStatus.Playing) return;
            if (Round.Side != Polarity.Catch)
            {
                if (voice != null || target != null || speakers[0] != null || speakers[1] != null)
                    ResetConversation();
                sampledFeet = feet;
                sampleAt = Time.time;
                return;
            }

            if (Time.time - sampleAt >= .12f)
            {
                Vector3 travel = Vector3.ProjectOnPlane(feet - sampledFeet, Vector3.up);
                Sheep best = null;
                float alignment = .8660254f;
                if (travel.magnitude > .5f * (Time.time - sampleAt))
                {
                    Vector3 direction = travel.normalized;
                    foreach (Sheep sheep in flock)
                    {
                        if (!sheep.WasFleeing || !OnScreen(sheep, out _)) continue;
                        Vector3 offset = Vector3.ProjectOnPlane(sheep.Agent.transform.position - feet, Vector3.up);
                        float dot = Vector3.Dot(direction, offset.normalized);
                        if (dot <= alignment || offset.sqrMagnitude > fleeNoticeDistance * fleeNoticeDistance) continue;
                        alignment = dot;
                        best = sheep;
                    }
                }
                bool sameGroup = best != null && target != null &&
                    Vector3.Distance(best.Agent.transform.position, target.Agent.transform.position) < 4f;
                pursuitTime = sameGroup ? pursuitTime + Time.time - sampleAt : 0;
                target = best;
                sampledFeet = feet;
                sampleAt = Time.time;
            }

            if (pursuitTime >= 1 && !taunting && lines > 0)
                lines = 0;
            if (Time.time >= nextLine)
            {
                if (lines == 0)
                {
                    taunting = pursuitTime >= 1;
                    voice = taunting ? target : Nearby(null);
                    if (voice != null && (taunting || Nearby(voice) != null))
                    {
                        lines = taunting ? Random.Range(3,8) : Random.Range(2,5);
                        mood = taunting ? 0 : Random.Range(3,6);
                        usedIcons = 0;
                    }
                }
                else voice = Nearby(voice);
                if (voice == null) lines = 0;
                if (lines > 0)
                {
                    Speak(voice);
                    lines--;
                    if (Random.value < .72f)
                        mood = taunting ? Random.Range(0,3) : Random.Range(3,6);
                }
                nextLine = Time.time + (lines > 0 ? Random.Range(.4f,.8f) : Random.Range(3f,5f));
            }
            for (int i = 0; i < bubbles.Length; i++)
            {
                if (!bubbles[i]) continue;
                Vector3 p = default;
                bubbles[i].enabled = Time.time < expires[i] && OnScreen(speakers[i], out p);
                if (bubbles[i].enabled)
                    bubbles[i].rectTransform.anchorMin = bubbles[i].rectTransform.anchorMax = new Vector2(p.x,p.y);
            }
        }

        private Sheep Nearby(Sheep from)
        {
            Sheep result = null;
            float totalWeight = 0f;
            foreach (Sheep sheep in flock)
            {
                if (sheep == from || !OnScreen(sheep, out var p)) continue;
                if (from != null && Vector3.Distance(from.Agent.transform.position, sheep.Agent.transform.position) > 5f) continue;
                if (from == null && (p.z > 32 || p.x < .16f || p.x > .84f)) continue;
                float weight = from == null ? 1f / Mathf.Max(1f, p.z * p.z) : 1f;
                totalWeight += weight;
                if (Random.value * totalWeight < weight) result = sheep;
            }
            return result;
        }

        private void Speak(Sheep sheep)
        {
            if (!bubbles[slot])
            {
                var canvas = GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();
                var image = new GameObject("Sheep emoji", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                image.transform.SetParent(canvas.transform,false);
                image.transform.SetAsFirstSibling();
                image.texture = Resources.Load<Texture2D>("SheepEmoji");
                image.raycastTarget = false;
                image.rectTransform.sizeDelta = new Vector2(68,68);
                image.rectTransform.pivot = new Vector2(.5f,0);
                bubbles[slot] = image;
            }
            int icon = mood * 8 + Random.Range(0,8);
            for (int i = 0; i < 8 && (usedIcons & (1UL << icon)) != 0; i++)
                icon = mood * 8 + (icon + 1) % 8;
            usedIcons |= 1UL << icon;
            bubbles[slot].uvRect = new Rect(icon % 8 / 8f, (5 - icon / 8) / 6f, 1/8f, 1/6f);
            speakers[slot] = sheep;
            expires[slot] = Time.time + 1f;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("ToyDash.EmojiRecording", false))
                Debug.Log($"Sheep emoji {(taunting ? "pursuit" : "idle")} speaker={sheep.Agent.GetInstanceID()} icon={icon} time={Time.time:F2}");
#endif
            slot = 1 - slot;
        }
    }
}
