using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private RawImage rolePin, goalFace;
        private RectTransform roleOverlay;
        private Texture2D catchPin, runPin;
        private Polarity? shownRole;
        private int? shownCount;
        private float countJumpStart = float.NegativeInfinity;
        private bool countIncreased;
        private float countPower, lastCountHit;
        private readonly Image[] countSparks = new Image[8];

        private void PunchCount(int delta, bool milestone)
        {
            bool gain = delta > 0;
            bool chain = gain == countIncreased && Time.time - lastCountHit < .24f;
            float power = Mathf.Clamp01(Mathf.Log10(Mathf.Abs(delta)) * .36f);
            countPower = milestone ? 1f : chain ? Mathf.Max(power, Mathf.Min(1f, countPower + .14f)) : power;
            lastCountHit = Time.time;
            // Let each beat reach its peak even when several gifts land in one frame.
            if (chain && Time.time - countJumpStart < .135f && !milestone) return;
            countIncreased = gain;
            countJumpStart = Time.time;
            if (arena && arena.Round.Status == RoundStatus.Playing)
                arena.PulsePlayerFlock(gain);
        }

        private void DrawCountSparks(float t, Color tint)
        {
            if (t >= 1f && (!countSparks[0] || !countSparks[0].enabled)) return;
            for (int i = 0; i < countSparks.Length; i++)
            {
                var spark = countSparks[i];
                if (t >= 1f) { spark.enabled = false; continue; }
                float angle = (i % 4 - 1.5f) * 25f + (i >= 4 ? 270f : 90f);
                if (!spark)
                {
                    spark = countSparks[i] = new GameObject("Flock spark", typeof(Image)).GetComponent<Image>();
                    spark.raycastTarget = false;
                    spark.transform.SetParent(score.transform.parent, false);
                    spark.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                }
                spark.enabled = true;
                float travel = 1f - (1f-t)*(1f-t);
                float radius = 34f + (countIncreased ? travel : 1f-travel) * (8f + 4f*countPower);
                Vector2 ray = spark.rectTransform.localRotation * Vector3.right;
                spark.rectTransform.anchoredPosition = scoreBase.position +
                    new Vector2(ray.x * radius * 1.65f, Mathf.Sign(ray.y) * radius);
                spark.rectTransform.sizeDelta = new Vector2((7f+4f*countPower)*(1f-t), 3f);
                spark.color = new Color(tint.r,tint.g,tint.b,1f-t*t);
            }
        }

        private static Texture2D RoleArt(string id) => Resources.Load<Texture2D>("ToyDash/RoleHUD/" + id);

        private void BuildRoleHud()
        {
            catchPin = RoleArt("CatchPin");
            runPin = RoleArt("RunPin");
            var g = gameplay.transform;
            BuildHunterBoard();
            BuildClawGoal();
            roleOverlay = new GameObject("Field cues", typeof(RectTransform)).GetComponent<RectTransform>();
            // Project into the entire viewport, regardless of the fixed-height top HUD.
            roleOverlay.SetParent(g.parent, false);
            roleOverlay.SetAsFirstSibling();
            roleOverlay.anchorMin = Vector2.zero;
            roleOverlay.anchorMax = Vector2.one;
            roleOverlay.offsetMin = roleOverlay.offsetMax = Vector2.zero;
            roleOverlay.gameObject.SetActive(false);
            rolePin = Artwork(roleOverlay, catchPin, "Shepherdess role");
            Place(rolePin.rectTransform, 0, 0, 128, 56);
            rolePin.rectTransform.pivot = new Vector2(.5f, 0);
            rolePin.enabled = false;
            // The supplied HUD uses the top meter and a brief transition cue.
            arena.SetRingVisible(false);
        }

        private Transform countHome;
        private RectTransform clawCountDock;

        private void BuildClawGoal()
        {
            countHome = score.transform.parent.parent;
            clawCountDock = Dock(gameplay.transform.parent, "Claw goal", .5f, 1);
            var overlay = clawCountDock.gameObject.AddComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 91;
        }

        private bool PlaceClawGoal(RoundStatus status)
        {
            bool show = arena.ClawPlaying && status == RoundStatus.Playing;
            var parent = show ? clawCountDock : countHome;
            if (score.transform.parent.parent != parent)
                score.transform.parent.SetParent(parent, false);
            return show;
        }

        private void DrawRoleHud(SheepRound round)
        {
            if (shownRole != round.Side)
            {
                shownRole = round.Side;
                bool catching = round.Side == Polarity.Catch;
                rolePin.texture = catching ? catchPin : runPin;
            }
            RefreshHunterBoard(round);
            DrawFlockCount(round);
        }

        private void DrawFlockCount(SheepRound round)
        {
            if (shownCount != round.SheepCount)
            {
                if (shownCount.HasValue)
                {
                    bool crossed = (shownCount.Value >= SheepRound.MaxSheep) != (round.SheepCount >= SheepRound.MaxSheep);
                    PunchCount(round.SheepCount - shownCount.Value, crossed || round.SheepCount == 0);
                }
                else countJumpStart = float.NegativeInfinity;
                shownCount = round.SheepCount;
                score.text = round.SheepCount.ToString();
                if(forestView) forestView.Progress(round.SheepCount);
            }
            float t = Mathf.Clamp01((Time.time - countJumpStart) / .42f);
            float hit = t < .18f ? Mathf.Lerp(.45f,1f,t/.18f) : 1f-Mathf.SmoothStep(0,1,(t-.18f)/.52f);
            float rebound = t > .55f && t < 1f ? Mathf.Sin((t-.55f)*Mathf.PI/.45f) : 0f;
            float punch = (hit - .24f*rebound) * (1f + .5f*countPower);
            Color tint = countIncreased ? new Color(.12f,1f,.47f) : new Color(1f,.21f,.24f);
            score.color = Color.Lerp(scoreBase.color, tint, 1f-Mathf.SmoothStep(0,1,(t-.38f)/.62f));
            float shake = countIncreased ? 0f : 3f*Mathf.Sin(t*25f)*hit;
            score.rectTransform.anchoredPosition = scoreBase.position + new Vector2(shake,(countIncreased ? 6f : -5f)*punch);
            float stretch = round.SheepCount >= 1000 ? .065f : countIncreased ? .14f : .2f;
            score.rectTransform.localScale = Vector3.Scale(scoreBase.scale,
                new Vector3(1f + stretch*punch, 1f + (countIncreased ? .27f : -.12f)*punch, 1f));
            DrawCountSparks(t,tint);
            goalFace.color = round.SheepCount >= .9f * SheepRound.MaxSheep ?
                Color.Lerp(Color.white, new Color(1,.88f,.48f), Mathf.PingPong(Time.time * 2, 1)) : Color.white;
        }

        internal void RefreshRoleCues()
        {
            if (!roleOverlay || !arena || arena.Round == null) return;
            bool visible = gameplay.activeInHierarchy && arena.Round.Status == RoundStatus.Playing &&
                !arena.RocketViewActive && !arena.ClawActive;
            arena.SetRingVisible(visible);
            roleOverlay.gameObject.SetActive(visible);
            if (!visible) return;
            arena.PositionRoleCues(rolePin, roleOverlay.rect.size);
        }
    }

    public sealed partial class SheepArena
    {
        private RawImage groundRing;

        internal void PulsePlayerFlock(bool gain)
        {
            if (!player || usingClaw || vacuumRoot || !player.gameObject.activeInHierarchy) return;
            GiftRipple(player.transform.position, gain ? new Color(.12f,1,.68f) : new Color(1,.15f,.32f), !gain);
        }

        internal void SetRingVisible(bool visible)
        {
            if (groundRing) groundRing.enabled = visible;
        }

        internal void PositionRoleCues(RawImage pin, Vector2 size)
        {
            if (!view) view = Camera.main;
            if (!view) return;
            bool catching = Round.Side == Polarity.Catch;
            Vector3 feet = player.FootPosition;
            Vector3 head = view.WorldToViewportPoint(feet + Vector3.up * (playerCapsule.bounds.size.y * .86f));
            float time = Time.time;
            var marker = pin.rectTransform;
            marker.anchorMin = marker.anchorMax = new Vector2(head.x,head.y);
            float bodyHeight = (head.y - view.WorldToViewportPoint(feet).y) * size.y;
            float pinWidth = view.aspect < 1f ? Mathf.Clamp(bodyHeight * .6f, 240, 284)
                                             : Mathf.Clamp(bodyHeight * .6f, 168, 224);
            pin.enabled = head.z > 0 && head.x > 0 && head.x < 1 && head.y > 0 &&
                (1-head.y)*size.y > 182 + pinWidth * .44f;
            marker.localScale = Vector3.one * (pinWidth / 128);
            float margin = pinWidth * .51f;
            float offset = Mathf.Clamp(head.x * size.x, margin, size.x - margin) - head.x * size.x;
            if (equippedPrizes[0])
                offset = (head.x > .65f ? -1 : 1) * (margin + bodyHeight * .34f);
            marker.anchoredPosition = new Vector2(offset, 6 + 2 * Mathf.Sin(time * 4));
            marker.localRotation = Quaternion.Euler(0,0,catching ? 0 : Mathf.Sin(time * 13) * 3);

            if (!groundRing)
            {
                var canvas = new GameObject("Shepherdess ground marker", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
                canvas.transform.SetParent(transform, false);
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                groundRing = canvas.GetComponent<RawImage>();
                groundRing.texture = Resources.Load<Texture2D>("ToyDash/RoleHUD/Ring");
                groundRing.raycastTarget = false;
                groundRing.rectTransform.sizeDelta = Vector2.one;
            }
            groundRing.enabled = true;
            groundRing.transform.SetPositionAndRotation(feet + Vector3.up*.035f, Quaternion.Euler(90,time*26,0));
            groundRing.transform.localScale = Vector3.one * (playerCapsule.bounds.extents.x * 4.1f);
            groundRing.color = catching ? new Color(.39f,1,.21f,.93f) : new Color(1,.09f,.12f,.84f+.16f*Mathf.Sin(time*9));
        }
    }
}
