using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly int[] DicePoints = { 60, 80, 100, 140, 220, 300 };
        private static readonly int[] DiceCutoffs = { 40, 65, 80, 90, 97 };
        private readonly Queue<(int slot, string name, string avatar)> pendingDice = new();
        private readonly Text[] diceTiles = new Text[10];
        private readonly (int slot, string name, string avatar, int face)[] diceRolls =
            new (int, string, string, int)[10];
        private Text commentNotice, diceQueueNotice;
        private long pendingPurifyComments, pendingRageComments, displayedPurify, displayedRage;
        private float commentSeconds, diceAge;
        private int diceCount;
        private bool diceResolved;

        internal static string AudienceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Viewer";
            name = name.Replace('\n', ' ').Replace('\r', ' ').Trim();
            return name.Length > 18 ? name.Substring(0, 18) + "…" : name;
        }

        public bool ReceiveLiveComment(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;
            bool purify = message.IndexOf('6') >= 0;
            bool rage = message.IndexOf('8') >= 0;
            if (purify == rage) return false;
            if (purify) pendingPurifyComments++;
            else pendingRageComments++;
            return true;
        }

        private void BuildAudienceEffects()
        {
            commentNotice = Instantiate(sideLabel, gameplay.transform);
            Place(commentNotice.rectTransform, 0, -267, 580, 34);
            commentNotice.fontSize = 18;
            commentNotice.raycastTarget = false;
            commentNotice.gameObject.SetActive(false);
            diceQueueNotice = Instantiate(commentNotice, gameplay.transform);
            Place(diceQueueNotice.rectTransform, 0, 110, 450, 26);
            diceQueueNotice.gameObject.SetActive(false);
            for (int i = 0; i < diceTiles.Length; i++)
            {
                var tile = new GameObject("Dice Result", typeof(RectTransform), typeof(Image));
                tile.transform.SetParent(gameplay.transform, false);
                Place((RectTransform)tile.transform, (i % 5 - 2) * 121, 46 - (i / 5) * 105, 115, 98);
                var background = tile.GetComponent<Image>();
                background.color = new Color(.13f, .1f, .23f, .94f);
                background.raycastTarget = false;
                BuildDicePreview(tile.transform, i);
                var label = Instantiate(sideLabel, tile.transform);
                Place(label.rectTransform, 0, -25, 109, 44);
                label.fontSize = 17;
                label.resizeTextForBestFit = false;
                label.supportRichText = false;
                label.raycastTarget = false;
                diceTiles[i] = label;
                tile.SetActive(false);
            }
        }

        private void ResetAudienceEffects()
        {
            pendingDice.Clear();
            ClearDiceModels();
            pendingPurifyComments = pendingRageComments = displayedPurify = displayedRage = 0;
            diceCount = 0;
            commentSeconds = 0f;
            if (commentNotice) commentNotice.gameObject.SetActive(false);
            if (diceQueueNotice) diceQueueNotice.gameObject.SetActive(false);
            foreach (var tile in diceTiles)
                if (tile) tile.transform.parent.gameObject.SetActive(false);
        }

        private void UpdateAudienceEffects(SheepRound round)
        {
            float dt = Time.deltaTime;
            commentSeconds = Mathf.Max(0f, commentSeconds - dt);
            if (pendingPurifyComments + pendingRageComments > 0)
            {
                if (commentSeconds == 0f) displayedPurify = displayedRage = 0;
                displayedPurify += pendingPurifyComments;
                displayedRage += pendingRageComments;
                round.ApplyExactAudiencePoints(pendingRageComments - pendingPurifyComments);
                pendingPurifyComments = pendingRageComments = 0;
                commentSeconds = 2.5f;
                commentNotice.text = $"Comments  ·  Purify +{displayedPurify}  ·  Blacken +{displayedRage}";
            }
            commentNotice.gameObject.SetActive(commentSeconds > 0f);

            if (diceCount == 0 && pendingDice.Count > 0)
            {
                diceAge = 0;
                diceResolved = false;
                while (diceCount < diceRolls.Length && pendingDice.Count > 0)
                {
                    var gift = pendingDice.Dequeue();
                    int roll = Random.Range(0, 100);
                    int face = System.Array.FindIndex(DiceCutoffs, cutoff => roll < cutoff);
                    diceRolls[diceCount++] = (gift.slot, gift.name, gift.avatar, face < 0 ? 5 : face);
                }
                StartDiceModels();
            }
            diceQueueNotice.gameObject.SetActive(pendingDice.Count > 0);
            if (pendingDice.Count > 0) diceQueueNotice.text = $"Dice queued ×{pendingDice.Count}";
            if (diceCount == 0) return;

            diceAge += dt;
            if (!diceResolved && diceAge >= diceBatchLanding)
            {
                bool wasKing = round.King;
                string name = null, avatar = null;
                long points = 0;
                for (int i = 0; i < diceCount; i++)
                {
                    var result = diceRolls[i];
                    bool dark = result.slot == 8;
                    points += (dark ? 1 : -1) * DicePoints[result.face];
                    if (dark) { name = result.name; avatar = result.avatar; }
#if UNITY_EDITOR
                    executed[result.slot]++;
#endif
                }
                round.ApplyExactAudiencePoints(points);
                CreditKing(wasKing, round, name, avatar);
                diceResolved = true;
            }

            if (diceAge >= diceBatchLanding + 1.25f) diceCount = 0;
            DrawDiceModels();
            for (int i = 0; i < diceTiles.Length; i++)
            {
                var tile = diceTiles[i];
                var plate = tile.rectTransform.parent;
                plate.gameObject.SetActive(i < diceCount);
                if (i >= diceCount) continue;
                var result = diceRolls[i];
                bool dark = result.slot == 8;
                tile.color = dark ? new Color(1f, .49f, .67f) : new Color(.48f, 1f, .8f);
                int rollingFace = ((int)(diceAge * 25f) + i) % 6 + 1;
                tile.text = diceAge >= diceThrows[i].delay + diceThrows[i].duration
                    ? $"[{result.face + 1}] {(dark ? "+" : "−")}{DicePoints[result.face]}\n{AudienceName(result.name)}"
                    : diceModels[i] ? $"\n{AudienceName(result.name)}" : $"[ {rollingFace} ]\n{AudienceName(result.name)}";
            }
        }
    }
}

