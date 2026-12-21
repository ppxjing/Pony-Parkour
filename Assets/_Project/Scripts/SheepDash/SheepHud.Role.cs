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
                    countIncreased = round.SheepCount > shownCount.Value;
                    countJumpStart = Time.time;
                }
                else countJumpStart = float.NegativeInfinity;
                shownCount = round.SheepCount;
                score.text = round.SheepCount.ToString();
                if(forestView) forestView.Progress(round.SheepCount);
            }
            float t = Mathf.Clamp01((Time.time - countJumpStart) / .3f);
            float jump = t < 1f ? Mathf.Sin(Mathf.PI * t) : 0f;
            score.color = Color.Lerp(scoreBase.color, countIncreased ? new Color(0,.65f,.23f) : Color.red, jump);
            score.rectTransform.anchoredPosition = scoreBase.position + Vector2.up * (10f * jump);
            score.rectTransform.localScale = scoreBase.scale * (1f + .12f * jump);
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
