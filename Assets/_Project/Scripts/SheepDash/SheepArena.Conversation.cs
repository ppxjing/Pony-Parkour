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
            HideConversationBubbles();
            // Mode switches and minigame exits can reset dialogue on the payout frame.
            if (Round.Status != RoundStatus.Playing) HideFollowerFeedback();
        }

        private void HideConversationBubbles()
        {
            for (int i = 0; i < bubbles.Length; i++)
                if (bubbles[i]) bubbles[i].enabled = false;
            System.Array.Clear(speakers, 0, speakers.Length);
            HideFollowerCalls();
        }

        private void HideFollowerCalls()
        {
            for (int i = 0; i < mamaBubbles.Length; i++)
            {
                if (mamaBubbles[i]) mamaBubbles[i].gameObject.SetActive(false);
                mamaSpeakers[i] = null;
            }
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
            UpdateFollowerFeedback(); // +1 / white sheep / shepherd's rope (SheepArena.FollowerFeedback.cs)
            if (!view || Round.Status != RoundStatus.Playing) return;
            if (Round.Side != Polarity.Catch)
            {
                if (voice != null || target != null || speakers[0] != null || speakers[1] != null)
                    ResetConversation();
                HideFollowerCalls(); // on the chase side the line turns into the berserk pack
                sampledFeet = feet;
                sampleAt = Time.time;
                return;
            }

            // A gift can remove a speaker or pursuit target between dialogue updates.
            if (voice != null && !voice.Agent)
            {
                voice = null;
                lines = 0;
            }
            if (target != null && !target.Agent)
            {
                target = null;
                pursuitTime = 0;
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
            UpdateFollowerCalls();
        }

        // ---- Caught sheep in the line call "MAMA" at the shepherd now and then. ----
        private const int MaxMamaBubbles = 6; // at most this many "MAMA" bubbles on screen at once
        private readonly RawImage[] mamaBubbles = new RawImage[MaxMamaBubbles];
        private readonly Sheep[] mamaSpeakers = new Sheep[MaxMamaBubbles];
        private readonly float[] mamaExpires = new float[MaxMamaBubbles];
        private int mamaSlot;
        private float nextMama;
        private static Texture2D mamaBubbleTexture;

        private void UpdateFollowerCalls()
        {
            if (Time.time >= nextMama)
            {
                nextMama = Time.time + Random.Range(.25f, .8f);
                Sheep pick = null;
                int seen = 0;
                foreach (Sheep sheep in flock)
                {
                    if (!sheep.Follows || sheep.NameTag || System.Array.IndexOf(mamaSpeakers, sheep) >= 0 || !OnScreenAny(sheep, out _))
                        continue;
                    if (Random.Range(0, ++seen) == 0) pick = sheep; // uniform pick among visible followers
                }
                // Use a free slot only, so at most MaxMamaBubbles show at once and none is cut short.
                int free = -1;
                for (int k = 0; k < MaxMamaBubbles && free < 0; k++)
                {
                    int s = (mamaSlot + k) % MaxMamaBubbles;
                    if (mamaSpeakers[s] == null || Time.time >= mamaExpires[s]) free = s;
                }
                if (pick != null && free >= 0)
                {
                    mamaSlot = free;
                    RawImage bubble = MamaBubble(mamaSlot);
                    mamaSpeakers[mamaSlot] = pick;
                    mamaExpires[mamaSlot] = Time.time + Random.Range(1.3f, 1.9f);
                    bubble.transform.localScale = Vector3.one * Random.Range(.75f, 0.88f);
                    mamaSlot = (mamaSlot + 1) % mamaBubbles.Length;
                }
            }
            for (int i = 0; i < mamaBubbles.Length; i++)
            {
                if (!mamaBubbles[i]) continue;
                Vector3 p = default;
                bool show = !RocketViewActive && Time.time < mamaExpires[i] && mamaSpeakers[i] != null && mamaSpeakers[i].Follows && !mamaSpeakers[i].NameTag &&
                            OnScreenAny(mamaSpeakers[i], out p);
                mamaBubbles[i].gameObject.SetActive(show);
                if (show)
                    mamaBubbles[i].rectTransform.anchorMin = mamaBubbles[i].rectTransform.anchorMax = new Vector2(p.x, p.y);
                else
                    mamaSpeakers[i] = null;
            }
        }

        private bool OnScreenAny(Sheep sheep, out Vector3 point)
        {
            point = default;
            if (sheep == null || !sheep.Agent || !sheep.Visual.gameObject.activeInHierarchy) return false;
            Vector3 head = sheep.Dressed && sheep.Model is SkinnedMeshRenderer skin && skin.rootBone
                ? skin.rootBone.TransformPoint(bonnetTopInBody)
                : sheep.Model ? new Vector3(sheep.Model.bounds.center.x, sheep.Model.bounds.max.y, sheep.Model.bounds.center.z)
                : sheep.Visual.TransformPoint(Vector3.up * .85f);
            point = view.WorldToViewportPoint(head + view.transform.up * .035f);
            if (point.z <= 0 || point.z > 38 || point.x <= .05f || point.x >= .95f || point.y <= .07f || point.y >= .82f)
                return false;
            // Same rule as the emoji bubbles: no bubble for a sheep hidden behind furniture.
            Vector3 body = Vector3.Lerp(sheep.Visual.position, head, .5f);
            Vector3 ray = body - view.transform.position;
            return !Physics.Raycast(view.transform.position, ray.normalized, out var hit, ray.magnitude - .45f,
                view.cullingMask, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(sheep.Agent.transform) ||
                hit.transform.IsChildOf(player.transform.root);
        }

        private RawImage MamaBubble(int index)
        {
            if (mamaBubbles[index]) return mamaBubbles[index];
            var canvas = GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();
            var image = new GameObject("Sheep MAMA bubble", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(canvas.transform, false);
            image.transform.SetAsFirstSibling();
            image.texture = MamaBubbleTexture();
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(88, 66);
            image.rectTransform.pivot = new Vector2(.5f, 0);

            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(image.transform, false);
            label.rectTransform.anchorMin = new Vector2(0, .25f);
            label.rectTransform.anchorMax = new Vector2(1, 1);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = "MAMA";
            label.fontSize = 22;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(.85f, .25f, .45f);
            label.raycastTarget = false;
            image.gameObject.SetActive(false);
            mamaBubbles[index] = image;
            return image;
        }

        // A speech bubble drawn to match the emoji bubbles: white fill, dark outline, tail at the bottom.
        private static Texture2D MamaBubbleTexture()
        {
            if (mamaBubbleTexture) return mamaBubbleTexture;
            return mamaBubbleTexture = CreateSpeechBubble(176);
        }

        private static Texture2D CreateSpeechBubble(int w)
        {
            const int h = 132, tail = 30, border = 6;
            const float radius = 34f;
            var outline = new Color32(66, 44, 58, 255);
            var fill = new Color32(255, 255, 255, 255);
            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[w * h];
            float BodyDistance(float x, float y)
            {
                // Signed distance to the rounded rectangle above the tail (negative inside).
                float cx = w / 2f, cy = tail + (h - tail) / 2f;
                float hx = w / 2f - 2f - radius, hy = (h - tail) / 2f - 2f - radius;
                float qx = Mathf.Abs(x - cx) - hx, qy = Mathf.Abs(y - cy) - hy;
                return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
            }
            float TailDistance(float x, float y)
            {
                // Triangle pointing down from the body to (w/2, 2).
                float halfWidth = 16f * Mathf.Clamp01((y - 2f) / (tail + 6f - 2f));
                if (y < 2f || y > tail + 6f) return 99f;
                return Mathf.Abs(x - w / 2f) - halfWidth;
            }
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Min(BodyDistance(x + .5f, y + .5f), TailDistance(x + .5f, y + .5f));
                pixels[y * w + x] = d > 0 ? clear : d > -border ? outline : fill;
            }
            var bubble = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "MAMA bubble", wrapMode = TextureWrapMode.Clamp };
            bubble.SetPixels32(pixels);
            bubble.Apply();
            return bubble;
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

        private const float SheepEmojiSize = 68f;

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
                image.rectTransform.sizeDelta = Vector2.one * SheepEmojiSize;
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
