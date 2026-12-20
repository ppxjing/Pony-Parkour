using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // Line-of-sheep feedback (design doc: "排队小羊的提示"):
    //  1. On a catch: "+1" pops above the sheep and a white sheep flies to the count.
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
            public RectTransform SheepIcon;
            public Vector2 SheepIconFrom;
            public Vector2 BurstOffset;
            public bool TrainHit;
            public DiscoStage Concert;
            public float Arrival;
            public float Start;
        }

        private const float PlusDuration = .8f;
        private const float SheepIconDuration = .6f;
        private const float RopeOpacity = .3f; // rope is 50% see-through
        private RectTransform clawIconLayer;
        private readonly List<CatchPop> catchPops = new List<CatchPop>();
        private readonly Stack<GameObject> spareSheepIcons = new(48);
        private GameObject giftCanvas;
        private readonly List<Vector3> ropePoints = new List<Vector3>();
        private LineRenderer rope;
        private Transform ropeHand;
        internal RectTransform CatchCountTarget { get; set; }
        private Texture2D catchPortraits;
        private RawImage contactFlash;
        private Text damageLabel;
        private Texture2D catchRing, hitRays;
        private float flashStart = float.NegativeInfinity;
        private Vector2 contactSide;
        private float contactStrength;

        // xy points toward the sheep, z is normalized age, w is signed intensity.
        internal Vector4 ContactScreen
        {
            get
            {
                if (!contactFlash || !contactFlash.gameObject.activeSelf || RocketViewActive ||
                    usingClaw || vacuumRoot || (IntroRound ?? Round).Status != RoundStatus.Playing) return Vector4.zero;
                float age = (Time.time - flashStart) / (flashDamage > 0 ? .42f : .32f);
                return age >= 1 ? Vector4.zero : new Vector4(contactSide.x, contactSide.y, age, contactStrength);
            }
        }
        private Vector3 flashOrigin;
        private int flashDamage;
        private bool sponsorFlash;

        // Reuse one accent even if several sheep touch the shepherd in the same frame.
        private Vector3 HitCenter => player.FootPosition + Vector3.up * .95f;

        private void ShowContactFlash(Vector3 origin, int damage, bool trainHit = false, bool sponsored = false)
        {
            if (!view) return;
            if (!contactFlash)
            {
                var canvas = GameObject.Find("Toy Dash Canvas");
                if (!canvas) return;
                contactFlash = new GameObject("Sheep contact", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                contactFlash.transform.SetParent(canvas.transform, false);
                contactFlash.raycastTarget = false;
                damageLabel = new GameObject("Sheep damage", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
                damageLabel.transform.SetParent(contactFlash.transform, false);
                damageLabel.rectTransform.sizeDelta = new Vector2(150, 80);
                damageLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                damageLabel.fontStyle = FontStyle.Bold;
                damageLabel.alignment = TextAnchor.MiddleCenter;
                damageLabel.raycastTarget = false;
                var outline = damageLabel.GetComponent<Outline>();
                outline.effectColor = new Color(.46f, .04f, .09f);
                outline.effectDistance = new Vector2(3, -3);
            }
            // Keep the first sweep continuous when running through a tight flock.
            if (damage == 0 && flashDamage == 0 && contactFlash.gameObject.activeSelf &&
                Time.time - flashStart < .18f) return;
            Vector3 toward = Vector3.ProjectOnPlane(origin - player.FootPosition, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            contactSide = new Vector2(Vector3.Dot(toward, Vector3.Cross(Vector3.up, forward)), Vector3.Dot(toward, forward));
            contactStrength = sponsored ? -.52f : damage == 0 ? .78f : damage > 1 ? -1.25f : -.88f;
            flashStart = Time.time;
            flashOrigin = origin;
            sponsorFlash = sponsored;
            flashDamage = damage;
            if (damage > 0)
            {
                contactFlash.texture = hitRays;
                damageLabel.text = "-" + damage;
                damageLabel.fontSize = damage > 1 ? 54 : 42;
                FlyGiftSheep(view.WorldToScreenPoint(HitCenter), loss: true,
                    count: damage, trainHit: trainHit);
            }
            else
            {
                contactFlash.texture = catchRing;
            }
            if (!contactMotes[0]) CreateContactMotes();
            SelectContactMotes(damage > 0);
            damageLabel.transform.SetAsLastSibling();
            contactFlash.gameObject.SetActive(true);
            damageLabel.gameObject.SetActive(damage > 0);
        }

        private void UpdateContactFlash()
        {
            if (orbit)
            {
                Vector4 pulse = ContactScreen;
                float phase = Mathf.Clamp01(pulse.z * 1.55f);
                float kick = Mathf.Sin(phase * Mathf.PI * 2) * (1 - phase) * (1 - phase);
                orbit.ContactTilt = pulse.w < 0
                    ? new Vector2(-1.05f, 1.85f * pulse.x) * (-pulse.w * kick)
                    : new Vector2(.52f * pulse.w * kick, 0);
            }
            if (!contactFlash || !contactFlash.gameObject.activeSelf) return;
            bool hit = flashDamage > 0;
            float age = Time.time - flashStart;
            if (!view || age >= (hit ? .56f : .62f))
            {
                contactFlash.gameObject.SetActive(false);
                return;
            }
            Vector3 center = sponsorFlash ? flashOrigin : hit ? HitCenter : flashOrigin + Vector3.up * .55f;
            Vector3 p = view.WorldToViewportPoint(center);
            if (p.z <= 0)
            {
                contactFlash.gameObject.SetActive(false);
                return;
            }
            var rect = contactFlash.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(p.x, p.y);
            float t = Mathf.Clamp01(age / (hit ? .26f : .36f));
            float expand = 1 - (1 - t) * (1 - t);
            rect.sizeDelta = Vector2.one * Mathf.Lerp(sponsorFlash ? 36 : 86, sponsorFlash ? 124 : hit ? 320 : 222, expand);
            contactFlash.color = new Color(1, 1, 1, 1 - t * t);
            if (!hit)
            {
                AnimateCatchMotes(age);
                return;
            }
            AnimateHitMotes(age, contactSide, flashDamage > 1);
            float u = age / .56f;
            damageLabel.rectTransform.anchoredPosition = new Vector2(52 + 32 * u, 76 + 120 * u - 54 * u * u);
            damageLabel.rectTransform.localScale = Vector3.one * (1 + .38f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 3)));
            damageLabel.color = new Color(1, .77f, .36f, 1 - Mathf.SmoothStep(0, 1, (u - .6f) / .4f));
        }

        private readonly RawImage[] contactMotes = new RawImage[18];
        private Texture2D moteAtlas;

        private void CreateContactMotes()
        {
            // Both sets of shapes share one atlas and the same UI material.
            moteAtlas = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[128 * 128];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float u = (x - 31.5f) / 32, v = (y - 31.5f) / 32;
                float r = Mathf.Sqrt(u*u + v*v);
                float star = .94f - Mathf.Abs(u) * 1.28f - Mathf.Abs(v) - 7 * Mathf.Abs(u*v);
                Color gold = Color.Lerp(new Color(1,.57f,.04f), new Color(1,1,.91f), Mathf.Clamp01(star * 4));
                gold.a = Mathf.Max(Mathf.Clamp01(star * 16), .58f * Mathf.Exp(-5*r*r));
                pixels[y*128+x] = gold;

                float angle = Mathf.Atan2(v,u);
                float fluff = .76f + .068f * Mathf.Cos(6*angle) + .032f * Mathf.Sin(3*angle);
                float shade = Mathf.Clamp01(.98f + .48f*v - .28f*u - .46f*r*r);
                Color wool = Color.Lerp(new Color(1,.68f,.36f), new Color(1,1,.96f), shade);
                wool.a = Mathf.Clamp01((fluff-r)*24);
                pixels[y*128+x+64] = wool;

                // A two-piece lightning bolt with a hot centre, and a narrow ember.
                float upper = Mathf.Min(Mathf.Min(.88f-v, v+.13f), .24f - Mathf.Abs(u-.49f*v+.15f));
                float lower = Mathf.Min(Mathf.Min(.13f-v, v+.94f), .23f+.17f*v - Mathf.Abs(u-.54f*v-.15f));
                float bolt = Mathf.Max(upper, lower);
                Color fire = Color.Lerp(new Color(.93f,.08f,.04f), new Color(1,.93f,.42f), Mathf.Clamp01((bolt+.04f)*13));
                fire.a = Mathf.Clamp01((bolt+.085f)*28);
                pixels[(y+64)*128+x] = fire;
                float shard = .93f - Mathf.Abs(v) - Mathf.Abs(u)*2.3f;
                Color ember = Color.Lerp(new Color(1,.15f,.03f), new Color(1,1,.74f), Mathf.Clamp01(shard*2));
                ember.a = Mathf.Clamp01(shard*12);
                pixels[(y+64)*128+x+64] = ember;
            }
            moteAtlas.SetPixels32(pixels);
            moteAtlas.Apply(false, true);
            for (int i = 0; i < contactMotes.Length; i++)
            {
                var mote = new GameObject("Contact spark", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                mote.transform.SetParent(contactFlash.transform, false);
                mote.raycastTarget = false;
                mote.texture = moteAtlas;

                contactMotes[i] = mote;
            }
        }

        private void SelectContactMotes(bool hit)
        {
            for (int i = 0; i < contactMotes.Length; i++)
                contactMotes[i].uvRect = new Rect((hit ? i < 4 : i >= 6) ? 0 : .5f, hit ? .5f : 0, .5f, .5f);
        }

        private void AnimateHitMotes(float age, Vector2 side, bool heavy)
        {
            float heading = Mathf.Atan2(side.y,side.x);
            for (int i = 0; i < contactMotes.Length; i++)
            {
                bool bolt = i < 4;
                float seed = (i * 11 % 19) / 19f;
                float t = Mathf.Clamp01((age - seed*.042f) / (bolt ? .31f : .29f + seed*.19f));
                var mote = contactMotes[i];
                mote.enabled = t > 0 && t < 1 && !(sponsorFlash && bolt);
                if (!mote.enabled) continue;
                float travel = 1 - (1-t)*(1-t)*(1-t);
                float a = heading + (bolt ? (i-1.5f)*.92f : i*2.39996f);
                Vector2 axis = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float range = bolt ? 92 + seed*32 : 71 + seed*84;
                Vector2 point = axis * (32 + range * travel * (heavy ? 1.19f : 1));
                if (!bolt) point.y += t*33 - t*t*85;
                float scale = (heavy ? 1.2f : 1) * (1 - Mathf.SmoothStep(0,1,(t-.4f)/.6f));
                var rect = mote.rectTransform;
                if (sponsorFlash) { point *= .66f; scale *= .60f; }
                rect.anchoredPosition = point;
                rect.sizeDelta = (bolt ? new Vector2(43,58) : new Vector2(11+seed*10,42-23*t)) * scale;
                rect.localRotation = Quaternion.Euler(0,0,a*Mathf.Rad2Deg - 90 + (bolt ? -25+22*t : seed*t*105));
                mote.color = new Color(1,1,1,1 - t*t);
            }
        }

        private void AnimateCatchMotes(float age)
        {
            for (int i = 0; i < contactMotes.Length; i++)
            {
                bool wool = i < 6;
                float seed = (i * 7 % 17) / 17f;
                float delay = wool ? 0 : .015f + seed * .095f;
                float t = Mathf.Clamp01((age - delay) / (wool ? .42f : .36f + seed * .15f));
                RawImage mote = contactMotes[i];
                mote.enabled = t > 0 && t < 1;
                if (!mote.enabled) continue;
                float travel = 1 - (1-t)*(1-t)*(1-t);
                float angle = i * 2.39996f + .34f + (wool ? -.32f : .28f) * travel;
                float radius = 23 + travel * (wool ? 47 + seed*35 : 66 + seed*60);
                Vector2 point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)*.83f) * radius;
                point.y += wool ? 82*t - 112*t*t : 32*t;
                float size = wool ? 20 + 15*seed : i % 3 == 0 ? 52 : 17 + 16*seed;
                float twinkle = wool ? 1 : .84f + .16f*Mathf.Cos(14*t + i);
                float scale = Mathf.SmoothStep(.25f,1,t*6) * (1 - Mathf.SmoothStep(0,1,(t-.44f)/.56f));
                var rect = mote.rectTransform;
                rect.anchoredPosition = point;
                rect.sizeDelta = Vector2.one * (size * scale * twinkle);
                rect.localRotation = Quaternion.Euler(0,0, i*29 + (wool ? 115 : -76)*t);
                mote.color = new Color(1,1,1,1 - t*t);
            }
        }

        private static Texture2D ContactTexture(bool hit)
        {
            const int size = 192;
            var pixels = new Color32[size * size];
            float step = 2 * Mathf.PI / 14;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - size / 2, dy = y + .5f - size / 2;
                if (!hit)
                {
                    float distance = Mathf.Sqrt(dx*dx + dy*dy) - 73;
                    float core = Mathf.Clamp01(1 - Mathf.Abs(distance)/3);
                    float halo = Mathf.Exp(-distance*distance/122);
                    float echo = Mathf.Clamp01(1 - Mathf.Abs(distance+10)/1.6f);
                    Color ring = Color.Lerp(new Color(1,.6f,.04f), new Color(1,1,.82f), core);
                    ring.a = Mathf.Clamp01(core + .38f*halo + .44f*echo);
                    pixels[y * size + x] = ring;
                    continue;
                }
                float angle = Mathf.Atan2(dy,dx) / step;
                float tooth = 1 - 2*Mathf.Abs(angle - Mathf.Round(angle));
                float peak = 24 + 9*Mathf.Cos(Mathf.Round(angle)*step*5);
                float radius = Mathf.Sqrt(dx*dx + dy*dy);
                float outer = 55 + tooth*peak;
                float inner = 39 + tooth*peak*.76f;
                float edge = Mathf.Min(outer-radius, radius-inner);
                if (edge < -1) continue;
                Color color = Color.Lerp(new Color(.93f,.055f,.07f), new Color(1,.64f,.05f), Mathf.Clamp01(edge*.27f));
                float highlight = Mathf.Clamp01(1 - Mathf.Abs(radius-inner-5)/3.5f);
                color = Color.Lerp(color,new Color(1,1,.78f),highlight);
                color.a = Mathf.Clamp01((edge+1)*.5f);
                pixels[y * size + x] = color;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void UpdateFollowerFeedback()
        {
            var activeRound = IntroRound ?? Round;
            bool active = activeRound.Status == RoundStatus.Playing && (activeRound.Side == Polarity.Catch || DiscoEncore);

            UpdateCatchPops();
            UpdateContactFlash();
            UpdateRope(active && !RocketViewActive);
        }

        private void HideFollowerFeedback()
        {
            foreach (CatchPop pop in catchPops)
            {
                if (pop.Plus) Destroy(pop.Plus.gameObject);
                if (pop.SheepIcon) Destroy(pop.SheepIcon.gameObject);
            }
            catchPops.Clear();
            if (rope) rope.enabled = false;
        }

        // ---------------------------------------------------------------- +1 and sheepIcon
        private void SpawnCatchPop(Sheep sheep, int amount = 1, bool amountOnly = false)
        {
            var canvas = GameObject.Find("Toy Dash Canvas");
            if (canvas == null || view == null) return;
            var pop = new CatchPop
            {
                Sheep = sheep,
                Head = (sheep.SunTrail ? sheep.Visual.position : sheep.Agent.transform.position) + Vector3.up * .9f,
                Start = Time.time
            };

            AttachCatchAmount(canvas, pop, amount);
            if (amountOnly) catchPops.Add(pop);
            else AttachSheepIcon(canvas,pop,view.WorldToScreenPoint(pop.Head),false);
        }

        private void AttachCatchAmount(GameObject canvas, CatchPop pop, int amount)
        {
            string label = amount.ToString("+0;-0;0");
            var plus = new GameObject("Catch " + label, typeof(RectTransform), typeof(Text), typeof(Outline));
            plus.transform.SetParent(canvas.transform, false);
            pop.Plus = (RectTransform)plus.transform;
            pop.Plus.sizeDelta = new Vector2(80, 44);
            pop.PlusText = plus.GetComponent<Text>();
            pop.PlusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            pop.PlusText.text = label;
            pop.PlusText.fontSize = 30;
            pop.PlusText.fontStyle = FontStyle.Bold;
            pop.PlusText.alignment = TextAnchor.MiddleCenter;
            pop.PlusText.color = amount < 0 ? new Color(1f, .32f, .32f) : new Color(.55f, 1f, .35f);
            pop.PlusText.raycastTarget = false;
            var outline = plus.GetComponent<Outline>();
            outline.effectColor = amount < 0 ? new Color(.3f, .04f, .04f, .9f) : new Color(.12f, .25f, .1f, .9f);
            outline.effectDistance = new Vector2(2, -2);
        }

        internal const float DiscoFlightTime = 1.05f;
        private Vector3 DiscoTarget => ball && ball.gameObject.activeInHierarchy ? ball.position : player.FootPosition;
        internal Vector3 DiscoBallScreen() => view.WorldToScreenPoint(DiscoTarget);

        internal void LaunchDiscoSheep(int first, int end, float arrival)
        {
            if (!giftCanvas || !giftCanvas.activeInHierarchy) giftCanvas = GameObject.Find("Toy Dash Canvas");
            if (!giftCanvas) return;
            for (int i = first; i < end; i++)
            {
                // Seven visits every lane once in both the 16- and 17-sheep batches.
                float lane = ((i-first)*7 + first) % (end-first);
                var pop = new CatchPop {
                    Concert = disco, Arrival = arrival,
                    Start = arrival - DiscoFlightTime + .14f * Mathf.Repeat(i * .618034f, 1f),
                    SheepIconFrom = new Vector2((lane + .5f) / (end-first), 1.06f)
                };
                AttachSheepIcon(giftCanvas, pop, default, false, end-first);
            }
        }

        private float DrawDiscoSheep(CatchPop pop)
        {
            if (!disco || disco != pop.Concert) return 1f;
            float t = Mathf.InverseLerp(pop.Start, pop.Arrival, disco.ShowTime);
            // Vary the descent between beats without moving either endpoint.
            float pace = Mathf.Repeat(pop.SheepIconFrom.x * 9.73f + pop.Arrival * 3.1f, 1f) - .5f;
            float progress = t + pace * 1.15f * t * (1f - t);
            Vector2 target = view.WorldToViewportPoint(DiscoTarget);
            Vector2 position = Vector2.Lerp(pop.SheepIconFrom, target, progress * progress);
            position.y = Mathf.Lerp(pop.SheepIconFrom.y, target.y, progress * (.65f + .35f * progress));
            pop.SheepIcon.anchorMin = pop.SheepIcon.anchorMax = position;
            float size = .86f * (1f - Mathf.SmoothStep(0, 1, (t - .88f) / .12f));
            pop.SheepIcon.localScale = Vector3.one * size;
            return t;
        }

        internal void FlyGiftSheep(Vector3 screen, bool loss, int count = 1, Vector3? amountOrigin = null,
            bool trainHit = false)
        {
            if (count <= 0) return;
            if (!giftCanvas || !giftCanvas.activeInHierarchy) giftCanvas = GameObject.Find("Toy Dash Canvas");
            var canvas = giftCanvas;
            if (!canvas) return;
            for (int i = 0; i < count; i++)
            {
                var pop = new CatchPop { Start = Time.time + .12f * i / count, TrainHit = trainHit };
                if (i == 0 && amountOrigin.HasValue)
                {
                    pop.Head = amountOrigin.Value;
                    AttachCatchAmount(canvas, pop, loss ? -count : count);
                }
                if (count > 6 || trainHit)
                {
                    // A bounded spiral keeps large payouts on screen and the damage label clear.
                    float angle = i * 2.399963f;
                    float radius = (trainHit ? 84f : 28f) + Mathf.Min(226f, 34f * Mathf.Sqrt(count)) * Mathf.Sqrt((i + .5f) / count);
                    pop.BurstOffset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .72f) * radius;
                }
                else if (count > 1)
                {
                    // Fan out in canvas units before converging on the flock counter.
                    float angle = Mathf.Lerp(-1.48f, 1.48f, i / (count - 1f));
                    float radius = 62 + count * 7 + (i % 2) * 48;
                    pop.BurstOffset = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle) * .8f) * radius;
                }
                AttachSheepIcon(canvas, pop, screen, loss, count);
            }
        }

        private void AttachSheepIcon(GameObject canvas, CatchPop pop, Vector3 screen, bool loss, int count = 1)
        {
            GameObject sheepIcon = null;
            while (spareSheepIcons.Count > 0 && !sheepIcon)
                sheepIcon = spareSheepIcons.Pop();
            string iconName = loss ? "Lose white sheep" : "Catch white sheep";
            if (!sheepIcon)
                sheepIcon = new GameObject(iconName, typeof(RectTransform), typeof(RawImage));
            else
                sheepIcon.name = iconName;
            if (usingClaw && !clawIconLayer)
            {
                var layer = new GameObject("Claw sheep icons", typeof(RectTransform), typeof(Canvas));
                clawIconLayer = (RectTransform)layer.transform;
                clawIconLayer.SetParent(canvas.transform, false);
                clawIconLayer.anchorMin = Vector2.zero;
                clawIconLayer.anchorMax = Vector2.one;
                clawIconLayer.sizeDelta = Vector2.zero;
                var overlay = layer.GetComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingOrder = 92;
            }
            sheepIcon.transform.SetParent(usingClaw ? clawIconLayer : canvas.transform, false);
            sheepIcon.transform.SetAsLastSibling();
            pop.SheepIcon = (RectTransform)sheepIcon.transform;
            pop.SheepIcon.anchoredPosition = Vector2.zero;
            pop.SheepIcon.sizeDelta = Vector2.one * Mathf.Min(pop.TrainHit ? 58f : 44f, Mathf.Max(14f, 200f / Mathf.Sqrt(count)));
            var image = sheepIcon.GetComponent<RawImage>();
            if (!catchPortraits) catchPortraits = Resources.Load<Texture2D>("HunterHUD/PK/ModeSheep");
            image.texture = catchPortraits;
            image.uvRect = new Rect(0, 0, .5f, 1); // Gains and losses both depict the white sheep in the flock.
            image.raycastTarget = false;

            if (!pop.Concert) pop.SheepIconFrom = screen.z > 0
                ? new Vector2(Mathf.Clamp(screen.x / Screen.width,.03f,.97f), Mathf.Clamp(screen.y / Screen.height,.04f,.94f))
                : new Vector2(.5f, .35f);
            catchPops.Add(pop);
            sheepIcon.SetActive(true);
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
                    if (pop.SheepIcon) Destroy(pop.SheepIcon.gameObject);
                    catchPops.RemoveAt(i);
                }
            }
        }

        private bool UpdateCatchPop(CatchPop pop)
        {
            float age = Time.time - pop.Start;

            // The signed amount rises and fades out.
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

            // Fly the sheep to the current count.
            if (pop.SheepIcon)
            {
                float t;
                if (pop.Arrival > 0) t = DrawDiscoSheep(pop);
                else
                {
                    t = Mathf.Clamp01(age / SheepIconDuration);
                    Vector2 to = CatchCountViewport();
                    float eased = t * t * (3f - 2f * t);
                    Vector2 p = Vector2.Lerp(pop.SheepIconFrom, to, eased);
                    if (!pop.TrainHit) p += Vector2.up * (.12f * Mathf.Sin(t * Mathf.PI));
                    pop.SheepIcon.anchorMin = pop.SheepIcon.anchorMax = p;
                    if (pop.BurstOffset != Vector2.zero)
                    {
                        float spread = 1 - Mathf.Pow(1 - Mathf.Clamp01(t * 3), 3);
                        pop.SheepIcon.anchoredPosition = pop.BurstOffset * (spread * (1 - eased));
                    }
                    float scale = pop.TrainHit
                        ? Mathf.SmoothStep(0, 1.12f, t / .13f) * (1f - Mathf.SmoothStep(0, 1, (t - .72f) / .28f))
                        : 1f + .35f * Mathf.Sin(t * Mathf.PI);
                    pop.SheepIcon.localScale = age < 0 ? Vector3.zero : Vector3.one * scale;
                }
                if (t >= 1f)
                {
                    var icon = pop.SheepIcon.gameObject;
                    if (spareSheepIcons.Count < 400)
                    {
                        icon.SetActive(false);
                        spareSheepIcons.Push(icon);
                    }
                    else Destroy(icon);
                    pop.SheepIcon = null;
                }
            }
            return pop.Plus != null || pop.SheepIcon != null;
        }

        private Vector2 CatchCountViewport()
        {
            if (CatchCountTarget == null) return new Vector2(.5f, .88f);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, CatchCountTarget.position);
            return new Vector2(screen.x / Mathf.Max(1, Screen.width), screen.y / Mathf.Max(1, Screen.height));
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
                // Trace the same ranked chain as the movement targets.
                foreach (Sheep sheep in flock)
                {
                    if (!sheep.Follows || !sheep.Agent) continue;
                    Vector3 neck = sheep.Agent.transform.position + Vector3.up * (.42f * NamedSheepScale(sheep));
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
