using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // Line-of-sheep feedback (design doc: "排队小羊的提示"):
    //  1. On a catch: "+1" pops above the sheep and a heart flies to the score plate.
    //  2. A colourful shepherd's rope runs from the shepherd's hand through every sheep in the line.
    // Driven from UpdateConversation / ResetConversation; it only reads the arena's state.
    public sealed partial class SheepArena
    {
        private sealed class CatchPop
        {
            public Sheep Sheep;
            public Vector3 Head;
            public RectTransform Plus;
            public Text PlusText;
            public RectTransform Heart;
            public Vector2 HeartFrom;
            public float Start;
            public bool Arrived;
        }

        private const float PlusDuration = .8f;
        private const float HeartDuration = .6f;
        private const float RopeOpacity = .3f; // rope is 50% see-through
        private readonly HashSet<Sheep> knownFollowers = new HashSet<Sheep>();
        private readonly List<CatchPop> catchPops = new List<CatchPop>();
        private readonly List<Vector3> ropePoints = new List<Vector3>();
        private LineRenderer rope;
        private Transform ropeHand;
        private RectTransform scorePlate;
        private Vector3 scorePlateScale = Vector3.one;
        private float scorePulseStart = float.NegativeInfinity;
        private static Texture2D heartTexture;

        private void UpdateFollowerFeedback()
        {
            // The catch/hit particle burst is created without a material, which Unity draws as magenta
            // squares; give it a plain vertex-colour particle material so its colours show.
            if (feedbackBurst != null)
            {
                var burstRenderer = feedbackBurst.GetComponent<ParticleSystemRenderer>();
                if (burstRenderer != null && burstRenderer.sharedMaterial == null)
                    burstRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            }

            bool active = Round.Status == RoundStatus.Playing && Round.Side == Polarity.Catch;
            foreach (Sheep sheep in flock)
                if (sheep.Follows && knownFollowers.Add(sheep) && active)
                    SpawnCatchPop(sheep);
            knownFollowers.RemoveWhere(s => !s.Follows || !flock.Contains(s));

            UpdateCatchPops();
            UpdateScorePulse();
            UpdateRope(active);
        }

        private void HideFollowerFeedback()
        {
            foreach (CatchPop pop in catchPops)
            {
                if (pop.Plus) Destroy(pop.Plus.gameObject);
                if (pop.Heart) Destroy(pop.Heart.gameObject);
            }
            catchPops.Clear();
            if (rope) rope.enabled = false;
            if (scorePlate) scorePlate.localScale = scorePlateScale;
            scorePulseStart = float.NegativeInfinity;
        }

        // ---------------------------------------------------------------- +1 and heart
        private void SpawnCatchPop(Sheep sheep)
        {
            var canvas = GameObject.Find("Toy Dash Canvas");
            if (canvas == null || view == null) return;
            if (scorePlate == null)
            {
                var plate = canvas.transform.Find("Gameplay HUD/Score");
                if (plate != null)
                {
                    scorePlate = (RectTransform)plate;
                    scorePlateScale = scorePlate.localScale;
                }
            }

            var pop = new CatchPop
            {
                Sheep = sheep,
                Head = sheep.Agent.transform.position + Vector3.up * .9f,
                Start = Time.time
            };

            var plus = new GameObject("Catch +1", typeof(RectTransform), typeof(Text), typeof(Outline));
            plus.transform.SetParent(canvas.transform, false);
            pop.Plus = (RectTransform)plus.transform;
            pop.Plus.sizeDelta = new Vector2(80, 44);
            pop.PlusText = plus.GetComponent<Text>();
            pop.PlusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            pop.PlusText.text = "+1";
            pop.PlusText.fontSize = 30;
            pop.PlusText.fontStyle = FontStyle.Bold;
            pop.PlusText.alignment = TextAnchor.MiddleCenter;
            pop.PlusText.color = new Color(.55f, 1f, .35f);
            pop.PlusText.raycastTarget = false;
            var outline = plus.GetComponent<Outline>();
            outline.effectColor = new Color(.12f, .25f, .1f, .9f);
            outline.effectDistance = new Vector2(2, -2);

            var heart = new GameObject("Catch heart", typeof(RectTransform), typeof(RawImage));
            heart.transform.SetParent(canvas.transform, false);
            pop.Heart = (RectTransform)heart.transform;
            pop.Heart.sizeDelta = new Vector2(34, 34);
            var image = heart.GetComponent<RawImage>();
            image.texture = HeartTexture();
            image.raycastTarget = false;

            Vector3 start = view.WorldToViewportPoint(pop.Head);
            pop.HeartFrom = start.z > 0 ? new Vector2(start.x, start.y) : new Vector2(.5f, .35f);
            catchPops.Add(pop);
            UpdateCatchPop(pop);
        }

        private void UpdateCatchPops()
        {
            for (int i = catchPops.Count - 1; i >= 0; i--)
            {
                CatchPop pop = catchPops[i];
                if (!UpdateCatchPop(pop))
                {
                    if (pop.Plus) Destroy(pop.Plus.gameObject);
                    if (pop.Heart) Destroy(pop.Heart.gameObject);
                    catchPops.RemoveAt(i);
                }
            }
        }

        private bool UpdateCatchPop(CatchPop pop)
        {
            float age = Time.time - pop.Start;

            // "+1" rises above the sheep and fades out.
            if (pop.Plus)
            {
                float t = age / PlusDuration;
                if (t >= 1f || view == null)
                {
                    Destroy(pop.Plus.gameObject);
                    pop.Plus = null;
                }
                else
                {
                    Vector3 head = (pop.Sheep != null && pop.Sheep.Agent ? pop.Sheep.Agent.transform.position + Vector3.up * .9f : pop.Head)
                                   + Vector3.up * (.7f * t);
                    Vector3 p = view.WorldToViewportPoint(head);
                    pop.Plus.gameObject.SetActive(p.z > 0);
                    pop.Plus.anchorMin = pop.Plus.anchorMax = new Vector2(p.x, p.y);
                    float pop0 = t < .15f ? Mathf.Lerp(.6f, 1.25f, t / .15f) : Mathf.Lerp(1.25f, 1f, (t - .15f) / .2f);
                    pop.Plus.localScale = Vector3.one * pop0;
                    Color c = pop.PlusText.color;
                    c.a = 1f - Mathf.Clamp01((t - .55f) / .45f);
                    pop.PlusText.color = c;
                }
            }

            // Heart arcs from the sheep to the score plate, then the plate bumps.
            if (pop.Heart)
            {
                float t = Mathf.Clamp01(age / HeartDuration);
                Vector2 to = ScorePlateViewport();
                float eased = t * t * (3f - 2f * t);
                Vector2 p = Vector2.Lerp(pop.HeartFrom, to, eased) + Vector2.up * (.12f * Mathf.Sin(t * Mathf.PI));
                pop.Heart.anchorMin = pop.Heart.anchorMax = p;
                pop.Heart.localScale = Vector3.one * (1f + .35f * Mathf.Sin(t * Mathf.PI));
                if (t >= 1f)
                {
                    Destroy(pop.Heart.gameObject);
                    pop.Heart = null;
                    if (!pop.Arrived)
                    {
                        pop.Arrived = true;
                        scorePulseStart = Time.time;
                    }
                }
            }
            return pop.Plus != null || pop.Heart != null;
        }

        private Vector2 ScorePlateViewport()
        {
            if (scorePlate == null) return new Vector2(.5f, .88f);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, scorePlate.position);
            return new Vector2(screen.x / Mathf.Max(1, Screen.width), screen.y / Mathf.Max(1, Screen.height));
        }

        private void UpdateScorePulse()
        {
            if (scorePlate == null) return;
            float t = (Time.time - scorePulseStart) / .22f;
            scorePlate.localScale = t >= 0f && t < 1f
                ? scorePlateScale * (1f + .12f * Mathf.Sin(t * Mathf.PI))
                : scorePlateScale;
        }

        private static Texture2D HeartTexture()
        {
            if (heartTexture) return heartTexture;
            const int size = 64;
            var pixels = new Color32[size * size];
            var fill = new Color32(255, 92, 150, 255);
            var edge = new Color32(150, 30, 80, 255);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Classic implicit heart (x² + y² − 1)³ − x²y³ ≤ 0, scaled into the texture.
                float u = (x + .5f) / size * 2.6f - 1.3f;
                float v = (y + .5f) / size * 2.6f - 1.25f;
                float f = Mathf.Pow(u * u + v * v - 1f, 3f) - u * u * v * v * v;
                pixels[y * size + x] = f > 0f ? new Color32(0, 0, 0, 0) : f > -.06f ? edge : fill;
            }
            heartTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Catch heart", wrapMode = TextureWrapMode.Clamp };
            heartTexture.SetPixels32(pixels);
            heartTexture.Apply();
            return heartTexture;
        }

        // ---------------------------------------------------------------- shepherd's rope
        private void UpdateRope(bool active)
        {
            ropePoints.Clear();
            if (active)
            {
                if (ropeHand == null)
                    foreach (Transform t in player.transform.root.GetComponentsInChildren<Transform>())
                        if (t.name == "mixamorig_RightHand") { ropeHand = t; break; }
                Vector3 previous = ropeHand != null ? ropeHand.position : player.FootPosition + Vector3.up * .8f;
                ropePoints.Add(previous);
                // Followers are kept in line order (each new catch joins the end).
                foreach (Sheep sheep in flock)
                {
                    if (!sheep.Follows || !sheep.Agent) continue;
                    Vector3 neck = sheep.Agent.transform.position + Vector3.up * .42f;
                    if ((neck - previous).sqrMagnitude > 7f * 7f) break; // a sheep still catching up: end the rope here
                    AddSaggingSegment(previous, neck);
                    previous = neck;
                }
            }

            if (ropePoints.Count < 2)
            {
                if (rope) rope.enabled = false;
                return;
            }
            if (rope == null) rope = CreateRope();
            rope.enabled = true;
            rope.positionCount = ropePoints.Count;
            for (int i = 0; i < ropePoints.Count; i++)
                rope.SetPosition(i, ropePoints[i]);
        }

        private void AddSaggingSegment(Vector3 from, Vector3 to)
        {
            float sag = Mathf.Min(.25f, Vector3.Distance(from, to) * .12f);
            for (int s = 1; s <= 4; s++)
            {
                float t = s / 4f;
                ropePoints.Add(Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t)));
            }
        }

        private LineRenderer CreateRope()
        {
            var go = new GameObject("Shepherd Rope");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = .045f;
            line.numCornerVertices = 3;
            line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = new Material(Shader.Find("Sprites/Default"));
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, .45f, .65f), 0f),
                    new GradientColorKey(new Color(1f, .85f, .35f), .35f),
                    new GradientColorKey(new Color(.45f, .95f, .6f), .7f),
                    new GradientColorKey(new Color(.45f, .75f, 1f), 1f)
                },
                new[] { new GradientAlphaKey(RopeOpacity, 0f), new GradientAlphaKey(RopeOpacity, 1f) });
            line.colorGradient = gradient;
            return line;
        }
    }
}
