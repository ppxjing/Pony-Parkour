using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly int[] DiePoints = { 10, 14, 18, 22, 26, 30 };

        // Difference of rounded subtotals preserves the hand total across individual flyouts.
        private static int DieAward(DiceHand hand, int index)
        {
            int previous = 0;
            for (int j = 0; j < index; j++) previous += DiePoints[hand.rolls[j].face];
            int total = previous + DiePoints[hand.rolls[index].face];
            return (total * hand.tenths + 5) / 10 - (previous * hand.tenths + 5) / 10;
        }
        private readonly Queue<(int slot, string name, string avatar)> pendingDice = new();
        private readonly Text[] diceTiles = new Text[10];
        private readonly (int slot, string name, string avatar, int face)[] diceRolls =
            new (int, string, string, int)[10];
        private Text commentNotice;
        private readonly Text[] diceCaptions = new Text[2];
        private readonly RawImage[,] emptyDiceSlots = new RawImage[2, 4];
        private readonly Queue<DiceHand>[] diceHands = { new(), new() };
        private readonly DiceHand[] collecting = new DiceHand[2];
        private readonly RawImage[] diceWatches = new RawImage[2];
        private readonly RawImage[] diceRibbons = new RawImage[2];
        private readonly Image[] diceRings = new Image[2];
        private readonly RectTransform[] diceHandsUI = new RectTransform[2];
        private readonly RawImage[] diceNamePlates = new RawImage[10];
        private Font diceSenderFont;
        private Sprite diceRingSprite;
        private float diceClock;

        private sealed class DiceHand
        {
            public readonly (int slot, string name, string avatar, int face)[] rolls =
                new (int, string, string, int)[5];
            public int count, shown, paid;
            public float deadline, limit, elapsed;
            public int tenths = 10;
            public string caption;
        }
        private long pendingPurifyComments, pendingRageComments, displayedPurify, displayedRage;
        private float commentSeconds;
        private int diceCount;

        private static string FullAudienceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Viewer";
            return name.Replace('\n', ' ').Replace('\r', ' ').Trim();
        }

        internal static string AudienceName(string name)
        {
            name = FullAudienceName(name);
            return name.Length > 18 ? name.Substring(0, 18) + "…" : name;
        }

        private static int CommentSide(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return 0;
            string command = message.Trim();
            const System.StringComparison ignoreCase = System.StringComparison.OrdinalIgnoreCase;
            if (command.Equals("CATCH", ignoreCase) || command.Equals("HUNTER", ignoreCase)) return 1;
            if (command.Equals("RUN", ignoreCase) || command.Equals("PREY", ignoreCase)) return -1;
            return 0;
        }

        public bool ReceiveLiveComment(string message) => ReceiveLiveComment("AudienceComment", message, 1);

        internal bool ReceiveLiveComment(string instruction, string text, int count)
        {
            if (count < 1 || string.IsNullOrWhiteSpace(instruction)) return false;
            const System.StringComparison ignoreCase = System.StringComparison.OrdinalIgnoreCase;
            instruction = instruction.Trim();
            if (instruction.Equals("ADD", ignoreCase) ||
                ((instruction.Equals("AudienceComment", ignoreCase) || instruction.Equals("web_comment", ignoreCase)) &&
                 string.Equals(text?.Trim(), "ADD", ignoreCase)))
                return arena && arena.QueueCommentAnimals(count);
            int side = CommentSide(instruction);
            if (side == 0)
            {
                if (!instruction.Equals("AudienceComment", ignoreCase) && !instruction.Equals("web_comment", ignoreCase))
                    return false;
                side = CommentSide(text);
                if (side == 0) return false;
            }
            // TT already matched CATCH/RUN using its "contains" rule. Only legacy
            // aliases retain the original body consistency check.
            else if ((instruction.Equals("HUNTER", ignoreCase) || instruction.Equals("PREY", ignoreCase)) &&
                     !string.IsNullOrWhiteSpace(text) && CommentSide(text) != side) return false;
            if (side > 0) pendingPurifyComments += count;
            else pendingRageComments += count;
            return true;
        }

        private void UpdateDiceWatch(int lane, float seconds)
        {
            float remaining = Mathf.Clamp01(seconds / 3f);
            var ring = diceRings[lane];
            ring.fillAmount = remaining;
            ring.color = seconds <= 1 ? new Color32(255, 99, 46, 255) :
                lane == 0 ? new Color32(46, 245, 198, 255) : new Color32(229, 125, 255, 255);
            diceHandsUI[lane].localRotation = Quaternion.Euler(0, 0, 360f * remaining);
            float tick = seconds <= 1 ? Mathf.Sin(seconds * 22f) : 0;
            var watch = diceWatches[lane].rectTransform;
            watch.localRotation = Quaternion.Euler(0, 0, 6 * tick);
            watch.localScale = Vector3.one * (1 + .07f * Mathf.Abs(tick));
        }

        private void BuildAudienceEffects()
        {
            commentNotice = Instantiate(sideLabel, gameplay.transform);
            Place(commentNotice.rectTransform, 0, -267, 580, 34);
            commentNotice.fontSize = 18;
            commentNotice.raycastTarget = false;
            commentNotice.gameObject.SetActive(false);
            var atlas = Resources.Load<Texture2D>("ToyDash/GiftDice/DiceHud");
            // Atlas rectangles use top-left design coordinates at half texture resolution.
            RawImage Art(Transform parent, string title, int x, int y, int w, int h)
            {
                var image = Artwork(parent, atlas, title);
                image.uvRect = new Rect(x / 512f, 1 - (y + h) / 256f, w / 512f, h / 256f);
                return image;
            }
            diceRingSprite = Sprite.Create(atlas, new Rect(512, 256, 96, 96), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            var font = diceSenderFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 32);
            for (int lane = 0; lane < 2; lane++)
            {
                float x = lane == 0 ? -392 : 392;
                int row = lane * 128;
                var watch = diceWatches[lane] = Art(gameplay.transform, "Dice stopwatch", 0, row, 128, 128);
                Place(watch.rectTransform, x, 146, 72, 72);
                var ring = diceRings[lane] = new GameObject("Time left", typeof(Image)).GetComponent<Image>();
                ring.transform.SetParent(watch.transform, false);
                Place(ring.rectTransform, 0, -.56f, 54, 54);
                ring.sprite = diceRingSprite;
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.fillClockwise = false;
                ring.raycastTarget = false;
                var needle = diceHandsUI[lane] = Art(watch.transform, "Minute hand", 304, 80, 48, 48).rectTransform;
                Place(needle, 0, -.56f, 42, 42);
                watch.gameObject.SetActive(false);
                var ribbon = diceRibbons[lane] = Art(gameplay.transform, "Dice combo", 128, row, 256, 80);
                Place(ribbon.rectTransform, x, 160, 242, 76);
                ribbon.gameObject.SetActive(false);
                var caption = Instantiate(sideLabel, ribbon.transform);
                Place(caption.rectTransform, 0, 3, 145, 46);
                caption.alignment = TextAnchor.MiddleCenter;
                caption.font = font;
                caption.fontStyle = FontStyle.Bold;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 12;
                caption.resizeTextMaxSize = 26;
                caption.color = new Color32(255, 242, 171, 255);
                caption.raycastTarget = false;
                var outline = caption.gameObject.AddComponent<Outline>();
                outline.effectColor = lane == 0 ? new Color32(89, 47, 14, 255) : new Color32(65, 12, 94, 255);
                outline.effectDistance = new Vector2(2, -2);
                diceCaptions[lane] = caption;
                // The first die opens the hand, so only positions two through five can be vacant.
                for (int j = 0; j < emptyDiceSlots.GetLength(1); j++)
                {
                    var slot = Art(gameplay.transform, "Empty die slot", 384, row, 128, 128);
                    var position = DiceOffsets[j + 1] + new Vector2(x, 0);
                    Place(slot.rectTransform, position.x, position.y, 98, 98);
                    slot.color = lane == 0 ? new Color32(255, 222, 135, 255) : new Color32(228, 176, 255, 255);
                    slot.enabled = false;
                    emptyDiceSlots[lane, j] = slot;
                }
            }
            for (int i = 0; i < diceTiles.Length; i++)
            {
                var tile = new GameObject("Dice Result", typeof(RectTransform), typeof(CanvasGroup));
                tile.transform.SetParent(gameplay.transform, false);
                diceGroups[i] = tile.GetComponent<CanvasGroup>();
                diceGroups[i].blocksRaycasts = false;
                BuildDicePreview(tile.transform, i);
                var namePlate = diceNamePlates[i] = Art(tile.transform, "Sender", 128, i < 5 ? 80 : 208, 128, 48);
                Place(namePlate.rectTransform, 0, -73, 122, 38);
                var label = Instantiate(sideLabel, namePlate.transform);
                Place(label.rectTransform, 0, 1, 102, 28);
                label.rectTransform.localScale = Vector3.one;
                label.font = font;
                label.fontStyle = FontStyle.Bold;
                label.fontSize = 18;
                label.resizeTextForBestFit = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.alignment = TextAnchor.MiddleCenter;
                label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .85f);
                label.supportRichText = false;
                label.raycastTarget = false;
                diceTiles[i] = label;
                var delta = Instantiate(label, gameplay.transform);
                delta.name = "Progress per die";
                Place(delta.rectTransform, 0, 70, 134, 48);
                delta.resizeTextForBestFit = false;
                delta.fontStyle = FontStyle.BoldAndItalic;
                delta.fontSize = 30;
                delta.GetComponent<Outline>().effectColor = PkColor(1 - i / 5);
                delta.GetComponent<Outline>().effectDistance = new Vector2(2, -2);
                delta.color = PkColor(i / 5);
                delta.gameObject.SetActive(false);
                flights[i / 5, ButtonFlights + i % 5] = new PushFlight { Label = delta };
                tile.SetActive(false);
            }
        }

        private void ResetAudienceEffects()
        {
            pendingDice.Clear();
            ClearDiceModels();
            pendingPurifyComments = pendingRageComments = displayedPurify = displayedRage = 0;
            diceCount = 0;
            System.Array.Clear(diceThrows, 0, diceThrows.Length);
            System.Array.Clear(diceRolls, 0, diceRolls.Length);
            commentSeconds = 0f;
            if (commentNotice) commentNotice.gameObject.SetActive(false);
            diceClock = 0;
            for (int lane = 0; lane < 2; lane++)
            {
                diceHands[lane].Clear();
                collecting[lane] = null;
                if (diceRibbons[lane]) diceRibbons[lane].gameObject.SetActive(false);
                if (diceWatches[lane]) diceWatches[lane].gameObject.SetActive(false);
            }
            foreach (var slot in emptyDiceSlots)
                if (slot) slot.enabled = false;
            foreach (var tile in diceGroups)
                if (tile) tile.gameObject.SetActive(false);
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
                chatRun = pendingRageComments;
                chatCatch = pendingPurifyComments;
                pendingPurifyComments = pendingRageComments = 0;
                commentSeconds = 2.5f;
                commentNotice.text = $"{GameLanguage.T("Comments")}  ·  CATCH +{displayedPurify}  ·  RUN +{displayedRage}";
            }
            commentNotice.gameObject.SetActive(commentSeconds > 0f);

            if (diceHands[0].Count == 0 && diceHands[1].Count == 0 && pendingDice.Count == 0) return;
            UpdateDice(round, dt);
        }

        private void UpdateDice(SheepRound round, float dt)
        {
            diceClock += dt;
            while (pendingDice.Count > 0)
            {
                var gift = pendingDice.Dequeue();
                int lane = gift.slot - 7;
                var hand = collecting[lane];
                if (hand == null || diceClock >= hand.deadline)
                {
                    hand = new DiceHand { limit = diceClock + 6f };
                    diceHands[lane].Enqueue(hand);
                    collecting[lane] = hand;
                }
                int face = Random.Range(0, DiceDirections.Length);
                hand.rolls[hand.count++] = (gift.slot, gift.name, gift.avatar, face);
                hand.deadline = Mathf.Min(hand.limit, diceClock + 3f);
                if (hand.count == 5) collecting[lane] = null;
            }
            for (int lane = 0; lane < 2; lane++)
                if (diceHands[lane].Count > 0) UpdateDiceHand(lane, round, dt);
            DrawDiceModels();
        }

        private static (string label, int tenths, int gold, int cyan) DiceCombo(DiceHand hand)
        {
            if (hand.count < 5) return ("", 10, 0, 0);
            var counts = new int[6];
            foreach (var die in hand.rolls) counts[die.face]++;
            // Each bit identifies a face value, so matching dice share an outline.
            int primary = 0, secondary = 0, highest = 0;
            for (int face = 0; face < counts.Length; face++)
            {
                int n = counts[face];
                if (n < 2) continue;
                if (n > highest)
                {
                    secondary = primary;
                    primary = 1 << face;
                    highest = n;
                }
                else secondary = 1 << face;
            }
            if (highest == 5) return ("Five of a Kind", 50, primary, 0);
            if (highest == 4) return ("Four of a Kind", 30, primary, 0);
            if (highest == 3) return secondary != 0 ? ("Full House", 25, primary, secondary) : ("Three of a Kind", 18, primary, 0);
            if (secondary != 0) return ("Two Pair", 15, primary, secondary);
            if (highest == 2) return ("One Pair", 12, primary, 0);
            return counts[0] == 0 || counts[5] == 0 ? ("Straight", 20, 0b111111, 0) : ("High Card", 10, 0, 0);
        }

        private void UpdateDiceHand(int lane, SheepRound round, float dt)
        {
            var queue = diceHands[lane];
            var hand = queue.Peek();
            if (arena.HoldFieldStarts && hand.shown == 0) return;
            int start = lane * 5;
            var caption = diceCaptions[lane];
            float center = DiceCenter(lane);
            var ribbon = diceRibbons[lane].rectTransform;
            if (!Mathf.Approximately(ribbon.anchoredPosition.x, center))
            {
                float shift = center - ribbon.anchoredPosition.x;
                ribbon.anchoredPosition += Vector2.right * shift;
                diceWatches[lane].rectTransform.anchoredPosition += Vector2.right * shift;
                for (int j = 0; j < emptyDiceSlots.GetLength(1); j++)
                    emptyDiceSlots[lane, j].rectTransform.anchoredPosition += Vector2.right * shift;
                for (int j = 0; j < hand.shown; j++)
                    diceThrows[start + j].landing.x += shift;
            }
            while (hand.shown < hand.count)
            {
                int i = start + hand.shown;
                diceRolls[i] = hand.rolls[hand.shown++];
                diceCount++;
                StartDiceModel(i);
                LiveMetrics.Current?.Started(diceRolls[i].slot);
                AdvanceReceipt(diceRolls[i].slot, 1);
                arena.GiftCue(diceRolls[i].slot);
                diceNamePlates[i].enabled = diceTiles[i].enabled = false;
                dicePreviews[i].rectTransform.anchoredPosition = Vector2.zero;
                diceGroups[i].gameObject.SetActive(true);
            }

            float speed = queue.Count >= 5 ? 3f : queue.Count >= 2 ? 1.6f : 1f;
            bool landed = true;
            for (int i = start; i < start + hand.count; i++)
            {
                ref var motion = ref diceThrows[i];
                motion.age += dt * speed;
                if (motion.age < motion.delay + motion.duration) landed = false;
                else if (!diceNamePlates[i].enabled) ShowDiceSender(i);
            }
            bool waiting = hand.count < 5 && diceClock < hand.deadline;
            for (int j = 0; j < emptyDiceSlots.GetLength(1); j++)
                emptyDiceSlots[lane, j].enabled = waiting && j + 1 >= hand.count;
            var watch = diceWatches[lane].gameObject;
            if (watch.activeSelf != waiting) watch.SetActive(waiting);
            if (waiting)
            {
                UpdateDiceWatch(lane, hand.deadline - diceClock);
                return;
            }
            if (!landed) return;
            if (hand.caption == null)
            {
                var combo = DiceCombo(hand);
                for (int j = 0; j < hand.count; j++)
                {
                    int bit = 1 << hand.rolls[j].face;
                    if ((combo.gold & bit) != 0) OutlineDie(start + j, new Color32(255, 183, 66, 255));
                    if ((combo.cyan & bit) != 0) OutlineDie(start + j, new Color32(66, 202, 232, 255));
                }
                hand.tenths = combo.tenths;
                hand.caption = hand.count == 5 ? $"{GameLanguage.T(combo.label)} ×{combo.tenths / 10f:0.#}" : "";
                caption.text = hand.caption;
                caption.fontSize = caption.resizeTextMaxSize;
                diceRibbons[lane].gameObject.SetActive(hand.count == 5);
                diceRibbons[lane].transform.SetAsLastSibling();
            }
            hand.elapsed += dt * speed;
            float pulse = Mathf.Clamp01(hand.elapsed / .32f);
            diceRibbons[lane].rectTransform.localScale = Vector3.one * (1 + .12f * Mathf.Sin(pulse * Mathf.PI));
            const float beat = .18f;
            while (hand.paid < hand.count && hand.elapsed >= hand.paid * beat)
            {
                int i = start + hand.paid++;
                diceThrows[i].resolved = true;
                ResolveDie(i, DieAward(hand, i - start));
            }
            float afterLast = hand.elapsed - (hand.count - 1) * beat;
            for (int j = 0; j < hand.count; j++)
            {
                diceThrows[start + j].scoreAge = hand.elapsed - j * beat;
                diceThrows[start + j].exit = Mathf.SmoothStep(0, 1, (afterLast - .83f) / .28f);
            }
            if (afterLast < 1.11f) return;
            diceRibbons[lane].gameObject.SetActive(false);
            for (int i = start; i < start + hand.count; i++)
            {
                diceThrows[i] = default;
                diceRolls[i] = default;
                diceGroups[i].gameObject.SetActive(false);
            }
            diceCount -= hand.count;
            queue.Dequeue();
            if (collecting[lane] == hand) collecting[lane] = null;
        }

        private void ResolveDie(int i, int points)
        {
            var result = diceRolls[i];
            bool dark = result.slot == 8;
            int delta = (dark ? 1 : -1) * points;
            var motion = diceThrows[i];
            var flight = flights[i / 5, ButtonFlights + i % 5];
            flight.PopupOrigin = motion.landing + Vector2.up * (65f * motion.size);
            flight.Label.transform.SetAsLastSibling();
            StartFlight(flight, delta, result.name, result.avatar, false);
            flight.Label.gameObject.SetActive(true);
            DrawFlight(flight, i / 5);
            LiveMetrics.Current?.Done(result.slot, points: delta);
#if UNITY_EDITOR
            executed[result.slot]++;
#endif
        }

        private void ShowDiceSender(int i)
        {
            var result = diceRolls[i];
            var tile = diceTiles[i];
            tile.color = result.slot == 8 ? new Color32(248, 226, 255, 255) : new Color32(255, 246, 205, 255);
            string name = FullAudienceName(result.name);
            if (!diceModels[i]) name = $"[{result.face + 1}]  {name}";
            SetViewerFont(tile, name, diceSenderFont);
            tile.fontSize = 18;
            while (tile.fontSize > 14 && !FitsRank(tile, name)) tile.fontSize--;
            SetRankName(tile, name, diceSenderFont);
            diceNamePlates[i].enabled = tile.enabled = true;
        }
    }
}
