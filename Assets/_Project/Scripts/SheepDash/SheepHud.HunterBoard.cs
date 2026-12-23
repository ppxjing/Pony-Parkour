using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly Color BoardInk = new Color32(4,35,40,255);
        private RectTransform marker, likePanel, likeFill;
        private Text likes;
        private Font countFont;
        private HudPose scoreBase;
        private readonly struct HudPose
        {
            public readonly Vector2 position;
            public readonly Vector3 scale;
            public readonly Color color;
            public HudPose(Graphic g)
            {
                position=g.rectTransform.anchoredPosition;
                scale=g.rectTransform.localScale;
                color=g.color;
            }
        }
        private int previousLikes = -1, previousTarget = -1;
        private readonly Texture2D[] stickers = new Texture2D[47];

        [System.Serializable]
        public sealed class Receipt
        {
            public RectTransform root;
            public Text sender, gift, seconds;
            [System.NonSerialized] public Text nextEffect;
            [System.NonSerialized] public int nextTarget;
            [System.NonSerialized] public RawImage icon;
            [System.NonSerialized] public Font senderFont;
            [System.NonSerialized] public float until;
            [System.NonSerialized] public int previous;
        }
        private const int LeftRows = 4, RightRows = 6;
        private readonly Receipt[] receipts = new Receipt[LeftRows + RightRows];

        private static Receipt CloneReceipt(Receipt source, RectTransform dock)
        {
            var root = Instantiate(source.root, dock, false);
            if (source.nextEffect)
                root.GetChild(source.nextEffect.transform.GetSiblingIndex()).gameObject.SetActive(false);
            Text Copy(Text label) => root.GetChild(label.transform.GetSiblingIndex()).GetComponent<Text>();
            return new Receipt { root = root, sender = Copy(source.sender),
                gift = Copy(source.gift), seconds = Copy(source.seconds) };
        }

        private RectTransform Group(Transform parent, string title, float x, float y, float w, float h)
        {
            var r = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            Place(r,x,y,w,h);
            return r;
        }

        // Coordinates use the 1678 x 937 source canvas, centered on the gameplay viewport.
        private Texture2D StickerTexture(int id) => stickers[id] ??= Resources.Load<Texture2D>("HunterHUD/" + id);

        private RawImage Sticker(Transform parent, int id, float x, float y, float w=0, float h=0)
        {
            var tex = StickerTexture(id);
            var art = Artwork(parent,tex,"Layer " + id);
            Place(art.rectTransform,x,y,w>0?w:tex.width,h>0?h:tex.height);
            return art;
        }

        private Text BoardLabel(Transform parent, string caption, float x,float y,float w,float h,int size)
        {
            var t = new GameObject("Caption",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent,false);
            // Render dynamic type at twice the display resolution for fractional canvas scales.
            Place(t.rectTransform,x,y+2,w*2,h*2);
            t.rectTransform.localScale = Vector3.one * .5f;
            t.font = GameLanguage.English ? score.font : GameLanguage.Font;
            t.color = BoardInk;
            t.fontStyle = FontStyle.BoldAndItalic;
            t.alignment = TextAnchor.MiddleCenter;
            t.supportRichText = t.raycastTarget = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 20;
            t.resizeTextMaxSize = t.fontSize = size*2;
            t.text = caption;
            return t;
        }

        private RectTransform hudRect;
        private Rect lastSafeArea;
        private Vector2Int lastScreen;

        private void FitGameplayViewport()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (screen == lastScreen && safe == lastSafeArea) return;
            if (screen.x <= 0 || screen.y <= 0) return;
            lastScreen = screen;
            lastSafeArea = safe;
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0,0,screen.x,screen.y);

            // Expand already fits the entire window. Only compensate for hardware insets.
            float fit = Mathf.Min(safe.width / 1280f, safe.height / 720f)
                      / Mathf.Min(screen.x / 1280f, screen.y / 720f);
            Vector2 center = safe.center / (Vector2)screen;
            Vector2 half = safe.size / (Vector2)screen * (.5f / fit);
            hudRect.pivot = Vector2.one * .5f;
            hudRect.anchorMin = center - half;
            hudRect.anchorMax = center + half;
            hudRect.sizeDelta = hudRect.anchoredPosition = Vector2.zero;
            hudRect.localScale = Vector3.one * fit;
        }

        // Keep each cluster in artwork coordinates while its pivot follows a viewport edge.
        private RectTransform Dock(Transform parent, string title, float x, float y)
        {
            var dock = Group(parent,title,0,0,1678,937);
            dock.anchorMin = dock.anchorMax = dock.pivot = new Vector2(x,y);
            dock.localScale = Vector3.one * (1280f/1678);
            return dock;
        }

        private static void Pin(RectTransform item, float x, float y)
        {
            item.anchorMin = item.anchorMax = new Vector2(x,y);
            item.anchoredPosition += new Vector2((.5f-x)*1280,(.5f-y)*720);
        }

        HunterHudView forestView;
        private void BuildHunterBoard()
        {
            var v = Instantiate(Resources.Load<HunterHudView>("HunterHUD/HunterGameplayHUD"),gameplay.transform,false);
            var board=(RectTransform)v.transform;
            board.name="Hunter or Prey";
            board.anchorMin=Vector2.zero;
            board.anchorMax=Vector2.one;
            board.sizeDelta=Vector2.zero;
            board.SetAsFirstSibling();
            score.transform.parent.gameObject.SetActive(false);
            forestView=v;
            v.ConfigureFlockGoal();
            score=v.count;
            countFont=Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" },54);
            var fallback=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(System.Array.IndexOf(Font.GetOSInstalledFontNames(),"Comic Sans MS")>=0)
            {
                var comic=Font.CreateDynamicFontFromOSFont("Comic Sans MS",44);
                foreach(var t in v.GetComponentsInChildren<Text>(true))
                    if(t!=v.countTitle && t.font==fallback) t.font=comic;
            }
            if(v.countTitle.font==fallback) v.countTitle.font=countFont;
            arena.CatchCountTarget=score.rectTransform;
            arena.Round.SheepCountChanged -= DrawFlockCount;
            arena.Round.SheepCountChanged += DrawFlockCount;
            goalFace=v.plate;
            scoreBase=new HudPose(score);
            var guideDock=BuildReceiptDocks(v);
            BindPkBar(v);
            BindPhaseClock(v);
            BuildPushFlights(board);
            BindRanks(v);
            foreach(var label in new[]{sideLabel,warning,meterText,likeBoxLabel,commentNotice})
            {
                label.color = Color.white;
                label.gameObject.AddComponent<Outline>().effectColor = Plum;
            }
            likeBoxLabel.rectTransform.SetParent(guideDock, false);
            Place(likeBoxLabel.rectTransform,-564,-324,405,32);
            likeBoxLabel.rectTransform.localScale = Vector3.one * .8f;
            Place(meterText.rectTransform,0,-160,480,32);
            Place(commentNotice.rectTransform,0,-208,550,30);
            Place(sideLabel.rectTransform,-440,-86,228,46);
            Place(portrait.rectTransform,-576,-86,38,38);
            Pin(commentNotice.rectTransform,.5f,0);
            Pin(sideLabel.rectTransform,.5f,1);
            Pin(portrait.rectTransform,.5f,1);
            foreach(var ranks in new[]{catchRanks,chaseRanks})
                ranks.transform.parent.gameObject.SetActive(false);
        }

        private sealed class PendingReceipt
        {
            public int slot;
            public long count, started, dispatched;
            public bool rolledFiveOfAKind;
            public int batchSize;
            public float lastArrival, pulseAt, yieldAt;
            public string viewer, id;
            public bool dirty;
            public LinkedListNode<PendingReceipt> waiting;
        }

        private readonly LinkedList<PendingReceipt>[] receiptQueues = { new(), new() };
        private readonly PendingReceipt[] visibleNotices = new PendingReceipt[LeftRows + RightRows];
        // Every slot preserves FIFO order even when different prices overtake each other.
        private readonly LinkedList<PendingReceipt>[] playback = new LinkedList<PendingReceipt>[ToyGiftQueue.Effects.Length];
        private readonly PendingReceipt[] lastReceipt = new PendingReceipt[ToyGiftQueue.Effects.Length];
        // Single pillows and grouped previews can play out of order.
        private readonly Queue<PendingReceipt> singlePillows = new(), groupedPillows = new();
        private PendingReceipt rocketNotice, dryerNotice, clawNotice;
        private Receipt dryerReceipt, rocketReceipt, clawReceipt;
        private bool clawCardLeft;

        private void RefreshClawReceipt(bool playing)
        {
            if (clawReceipt == null) return;
            var root = clawReceipt.root;
            if (!playing || clawNotice == null || !arena.TryGetClawHud(out var center))
            {
                root.gameObject.SetActive(false);
                return;
            }
            if (clawNotice.dirty)
            {
                ShowReceipt(clawReceipt, clawNotice.slot, clawNotice.count, clawNotice.viewer, 0, clawNotice.started);
                clawNotice.dirty = false;
            }
            var size = ((RectTransform)root.parent).rect.size;
            var pos = Vector2.Scale(center, size);
            // Leave the aiming ring and the lock counter clear.
            float gap = Mathf.Clamp(size.y * .14f, 96, 156);
            pos.y += Mathf.Max(110, size.y * .15f);
            float scale = size.y > size.x ? 1.1f : .8f;
            root.localScale = Vector3.one * scale;
            float half = 173 * scale;
            if (pos.x + gap + 2 * half + 16 > size.x) clawCardLeft = true;
            else if (pos.x - gap > 2 * half + 52) clawCardLeft = false;
            pos.x += clawCardLeft ? -gap - half : gap + half;
            root.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, 212 * scale + 10, size.x - half - 10),
                Mathf.Clamp(pos.y, 94, size.y - 162));
            root.gameObject.SetActive(true);
        }

        private Text broomLoss;
        private int displayedBroomLoss;

        private void RefreshBroomLoss()
        {
            float age = 0;
            int lost = arena ? arena.BroomStrokeLoss(out age) : 0;
            const float duration = .84f;
            bool visible = lost > 0 && age >= 0 && age < duration;
            broomLoss.gameObject.SetActive(visible);
            if (!visible) return;
            if (displayedBroomLoss != lost)
            {
                displayedBroomLoss = lost;
                broomLoss.text = string.Format(GameLanguage.T("-{0}"), lost);
            }
            float pop = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .28f));
            var rect = broomLoss.rectTransform;
            rect.localScale = Vector3.one * (.5f + .12f * pop);
            rect.anchoredPosition = Vector2.up * (52f * age / duration);
            broomLoss.color = new Color(1f, .32f, .26f, Mathf.Clamp01((duration - age) / .22f));
        }

        private void RefreshDryerReceipt()
        {
            if (dryerReceipt == null) return;
            RefreshBroomLoss();
            var root = dryerReceipt.root;
            if (dryerNotice == null || !arena || !arena.TryGetDryerHud(out var center, out bool vertical, out float remaining))
            {
                root.gameObject.SetActive(false);
                return;
            }
            if (dryerNotice.dirty)
            {
                ShowReceipt(dryerReceipt, dryerNotice.slot, dryerNotice.count, dryerNotice.viewer, remaining, dryerNotice.started);
                dryerNotice.dirty = false;
            }
            int seconds = Mathf.CeilToInt(remaining);
            if (dryerReceipt.previous != seconds)
            {
                dryerReceipt.previous = seconds;
                dryerReceipt.seconds.text = seconds + "s";
            }
            var size = ((RectTransform)root.parent).rect.size;
            float unit = Mathf.Min(size.y, size.x * .684f);
            Vector2 pos = Vector2.Scale(center, size);
            // Stay on the inside of the grip, clear of both ranking columns.
            if (vertical)
            {
                pos.x -= unit * .12f + 146;
                pos.y += unit * (center.y <= .5f ? .065f : size.y > size.x ? -.155f : -.065f);
            }
            else
            {
                pos.x += center.x < .5f ? 158 : -128;
                pos.y -= unit * .16f;
            }
            if (size.x > size.y) pos = new Vector2(size.x*.5f, size.y*.12f);
            root.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, 176, size.x - 146),
                Mathf.Clamp(pos.y, 34, size.y - 34));
            root.gameObject.SetActive(true);
        }

        private void RequestReceipt(PendingReceipt notice)
        {
            // Individual dice identify their senders below the model. Keep combo progress in the dock.
            if (notice.slot is 7 or 8 && notice.count == 1) return;
            notice.dirty = true;
            // The intro and the creator scene already identify the sender.
            if (notice.slot == ToyGiftQueue.CreatorSlot) return;
            if (notice.slot is ToyGiftQueue.WakeSlot or 13 or 14 or ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin or ToyGiftQueue.HairDryerSlot or ToyGiftQueue.ParcelSlot or ToyGiftQueue.ClawSlot) return;
            if (notice.waiting != null || System.Array.IndexOf(visibleNotices, notice) >= 0) return;
            int lane = System.Array.IndexOf(pushSlots, notice.slot);
            int side = lane >= 0 && lane % 2 == 0 ? 0 : 1;
            notice.waiting = receiptQueues[side].AddLast(notice);
        }

        private void QueueReceipt(int slot, int count, string viewer, string id)
        {
            var line = playback[slot] ??= new();
            var notice = lastReceipt[slot];
            // Only consecutive gifts from a verified sender can share a progress counter.
            if (notice == null || string.IsNullOrWhiteSpace(id) || notice.id != id || notice.viewer != viewer ||
                (line.Last?.Value != notice && Time.unscaledTime - notice.lastArrival > 2f))
            {
                notice = new PendingReceipt { slot = slot, viewer = viewer, id = id };
                lastReceipt[slot] = notice;
            }
            if (line.Last?.Value != notice) line.AddLast(notice);
            notice.lastArrival = Time.unscaledTime;
            notice.count += count;
            notice.batchSize = giftQueue.LastAcceptedSlot == slot ? giftQueue.LastBatchSize : count;
            RequestReceipt(notice);
        }

        private void AdvanceReceipt(int slot, int copies)
        {
            if (slot == ToyGiftQueue.PillowSlot)
            {
                var pillows = copies == 1 ? singlePillows : groupedPillows;
                if (pillows.Count == 0) return;
                var pillow = pillows.Dequeue();
                pillow.started += copies;
                RequestReceipt(pillow);
                return;
            }
            var line = playback[slot];
            while (copies > 0 && line?.First != null)
            {
                var notice = line.First.Value;
                int step = (int)System.Math.Min(copies, notice.count - notice.started);
                notice.started += step;
                copies -= step;
                if (notice.started == notice.count) line.RemoveFirst();
                if (slot == ToyGiftQueue.WakeSlot) discoNotice = notice;
                if (slot == 13) rocketNotice = notice;
                if (slot == ToyGiftQueue.ClawSlot) clawNotice = notice;
                if (slot == ToyGiftQueue.HairDryerSlot) dryerNotice = notice;
                if (slot == ToyGiftQueue.ParcelSlot && arena) BindParcelReceipt(arena.LatestParcel, notice);
                RequestReceipt(notice);
            }
        }

        private void DispatchReceipt(int slot, int count)
        {
            // These effects have a second waiting queue after dispatch.
            if (slot == ToyGiftQueue.PillowSlot)
            {
                var line = playback[slot];
                if (line?.First == null) return;
                var notice = line.First.Value;
                (count == 1 ? singlePillows : groupedPillows).Enqueue(notice);
                notice.dispatched += count;
                if (notice.dispatched == notice.count) line.RemoveFirst();
                return;
            }
            // Naming, non-cinematic flock boosts and banana drops take effect on dispatch.
            if (slot is 2 or 5 or 6 or 11 or 12 or ToyGiftQueue.BananaSlot or ToyGiftQueue.DaySlot or ToyGiftQueue.NightSlot)
                AdvanceReceipt(slot, count);
        }

        private void ClearReceipts()
        {
            if (skyLayer) DrawSkyGift(2);
            foreach (var queue in receiptQueues) queue.Clear();
            discoNotice = null;
            singlePillows.Clear();
            groupedPillows.Clear();
            System.Array.Clear(lastReceipt, 0, lastReceipt.Length);
            foreach (var line in playback) line?.Clear();
            System.Array.Clear(visibleNotices, 0, visibleNotices.Length);
            rocketNotice = dryerNotice = clawNotice = null;
            if (clawReceipt != null) clawReceipt.root.gameObject.SetActive(false);
            for (int i = 0; i < parcelCards.Length; i++)
            {
                parcelTargets[i] = null;
                parcelCards[i]?.root.gameObject.SetActive(false);
            }
            if (dryerReceipt != null) dryerReceipt.root.gameObject.SetActive(false);
            if (broomLoss) broomLoss.gameObject.SetActive(false);
            if (rocketReceipt != null) rocketReceipt.root.gameObject.SetActive(false);
            foreach (var card in receipts) if (card != null) card.until = 0;
        }

        private Receipt CreateVideoReceipt(RectTransform parent)
        {
            var source = receipts[0];
            var card = CloneReceipt(source, parent);
            card.root.name = "Video sender";
            // Floating effects use the compact geometry assumed by their viewport clamps.
            card.root.localScale = Vector3.one * .8f;
            card.icon = card.root.GetChild(source.icon.transform.GetSiblingIndex()).GetComponent<RawImage>();
            Place(card.icon.rectTransform,-190,5,34,30);
            card.senderFont = source.senderFont;
            card.seconds.gameObject.SetActive(false);
            card.root.gameObject.SetActive(false);
            return card;
        }

        // A clip identifies its sender even when the arrival notice combined multiple gifts.
        private void ShowReceipt(Receipt card, int slot, long? count, string viewer, float duration, long started = 0)
        {
            if (card.nextEffect) card.nextEffect.gameObject.SetActive(false);
            card.nextTarget = 0;
            var icon = slot switch {3=>16,4=>20,_=>26};
            card.icon.texture = slot == ToyGiftQueue.VacuumSlot
                ? Resources.Load<Texture2D>("RoundResults/Happy_sheep")
                : Resources.Load<Texture2D>("HunterHUD/g"+slot) ?? StickerTexture(icon);
            var sender = card.sender;
            sender.text = FullAudienceName(viewer);
            SetViewerFont(sender, sender.text, card.senderFont);
            sender.supportRichText = sender.resizeTextForBestFit = false;
            sender.horizontalOverflow = HorizontalWrapMode.Overflow;
            sender.verticalOverflow = VerticalWrapMode.Overflow;
            sender.alignment = TextAnchor.MiddleLeft;
            string title = ToyGiftQueue.Effects[slot];
            if(!GameLanguage.English) GameLanguage.Fit(card.gift);
            string sent = GameLanguage.T("Sent"), gift = GameLanguage.T(title);
            string amount = count.HasValue ? $"×{count}" : "";
            if (started > 0 && count > 1) amount = $"×{started}/{count}";
            card.gift.text = GameLanguage.RightToLeft
                ? (count.HasValue ? amount+" " : "")+gift+" "+sent
                : sent+" "+gift+(count.HasValue ? " "+amount : "");
            LayoutReceipt(card, false);
            card.until = Time.time + duration;
            card.previous = 0;
        }

        private static void LayoutReceipt(Receipt card, bool preview)
        {
            var sender = card.sender;
            // The 346-wide card reserves its right end for the countdown.
            const float left = -155, width = 268;
            float nameWidth = sender.preferredWidth * .5f;
            if (preview)
            {
                // Burmese vowel signs extend well above and below the baseline.
                float scale = GameLanguage.Burmese ? .265f : .36f;
                float offset = Mathf.Min(150, nameWidth * .76f, width - 8 - Mathf.Min(145, card.gift.preferredWidth * scale)) + 8;
                FitReceiptLine(sender, left, 12, offset - 8, .38f);
                FitReceiptLine(card.gift, left + offset, 12, width - offset, scale);
                FitReceiptLine(card.nextEffect, left, -9, width, scale);
            }
            else if (nameWidth <= 84)
            {
                float offset = nameWidth + 8;
                FitReceiptLine(sender, left, 5, 84, .5f);
                FitReceiptLine(card.gift, left + offset, 5, width - offset, .5f);
            }
            else
            {
                FitReceiptLine(sender, left, 12, width, .38f);
                FitReceiptLine(card.gift, left, -8, width, .34f);
            }
        }

        // Only dock cards show a preview. Floating video labels identify an individual play.
        private void PreviewCombo(Receipt card, PendingReceipt notice)
        {
            int slot = notice.slot;
            int lane = System.Array.IndexOf(pushSlots, slot);
            int target;
            if (lane >= 0 && lane < 4)
            {
                int progress = giftQueue.FlockProgress(lane % 2, notice.id);
                target = progress == 0 ? 0 : progress < ToyGiftQueue.FlockM ? ToyGiftQueue.FlockM :
                    progress < ToyGiftQueue.FlockIntermediate ? ToyGiftQueue.FlockIntermediate : ToyGiftQueue.FlockL;
                if (target == card.nextTarget) return;
                if (target == 0)
                {
                    card.nextEffect.gameObject.SetActive(false);
                    card.nextTarget = 0;
                    LayoutReceipt(card, false);
                    return;
                }
            }
            else if (slot == 2)
            {
                long total = notice.count;
                if (arena)
                {
                    total = arena.NamingProgress(notice.id, notice.viewer);
                    foreach (var pending in playback[slot])
                        if (pending.id == notice.id && (!string.IsNullOrEmpty(notice.id) || pending.viewer == notice.viewer))
                            total += pending.count - pending.started;
                }
                if (total >= SheepArena.ThunderCount) return;
                target = total < SheepArena.FireCount ? SheepArena.FireCount :
                    SheepArena.ThunderCount;
            }
            else if (slot == ToyGiftQueue.BubbleSlot && notice.batchSize < ToyGiftQueue.MaxBubbleCombo)
            {
                target = ToyGiftQueue.MaxBubbleCombo;
            }
            else return;

            var hint = card.nextEffect;
            card.nextTarget = target;
            hint.text = string.Format(slot == ToyGiftQueue.BubbleSlot
                ? GameLanguage.T("{0} combo: Bubbles catch sheep")
                : GameLanguage.T("Special effect at {0} combo"), target);
            hint.gameObject.SetActive(true);
            LayoutReceipt(card, true);
        }

        private static void FitReceiptLine(Text label, float left, float y, float width, float maxScale)
        {
            float scale = Mathf.Min(maxScale, width / Mathf.Max(1, label.preferredWidth));
            var rect = label.rectTransform;
            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = new Vector2(left + rect.rect.width * scale * .5f, y);
        }

        private void RefreshHunterBoard(SheepRound round)
        {
            if(previousLikes!=likeRemainder || previousTarget!=LikesPerBox)
            {
                previousLikes = likeRemainder;
                previousTarget = LikesPerBox;
                likes.text = $"{likeRemainder} / {LikesPerBox}";
                likeFill.localScale = new Vector3((float)likeRemainder / LikesPerBox, 1, 1);
            }
            float rocketSeconds = 0;
            if (rocketNotice != null && arena) arena.TryGetBlasterState(out rocketSeconds, out _);
            RefreshReceipts(rocketSeconds);
        }

        private readonly Receipt[] parcelCards = new Receipt[SheepArena.ParcelCapacityInScene];
        private readonly Transform[] parcelTargets = new Transform[SheepArena.ParcelCapacityInScene];

        private Receipt discoReceipt;
        private PendingReceipt discoNotice;

        internal void BindDiscoReceipt(string viewer)
        {
            var card = discoReceipt ??= CreateVideoReceipt((RectTransform)gameplay.transform);
            card.root.name = "67 sender";
            card.root.anchorMin = card.root.anchorMax = Vector2.zero;
            card.root.pivot = new Vector2(.5f, 0);
            ShowReceipt(card, ToyGiftQueue.WakeSlot, discoNotice?.count > 1 ? discoNotice.count : null,
                viewer, 0, discoNotice?.started ?? 0);
            discoNotice = null;
        }

        internal void PositionDiscoReceipt(Vector3 head)
        {
            if (discoReceipt == null) return;
            var root = discoReceipt.root;
            bool visible = head.z > 0 && head.x >= 0 && head.x <= 1 && head.y >= 0 && head.y < 1;
            root.gameObject.SetActive(visible);
            var size = ((RectTransform)root.parent).rect.size;
            bool wide = size.x >= 1.5f * size.y;
            // The countdown is centered in its own dock. Flank the ball during the show.
            if (phaseReminder)
            {
                var timer = phaseReminder.rectTransform;
                var position = timer.anchoredPosition;
                position.x = visible && wide ? -.36f * size.y : 0;
                timer.anchoredPosition = position;
            }
            if (!visible) return;
            float scale = Mathf.Min(.85f, size.x / 440f);
            root.localScale = Vector3.one * scale;
            float x = Mathf.Clamp(head.x * size.x, 215 * scale, size.x - 180 * scale);
            float y = Mathf.Min(head.y * size.y + 5, size.y - 70 * scale);
            if (wide)
            {
                x = size.x * .5f + size.y * .15f + 215 * scale;
                y = size.y * .82f;
            }
            else if (size.x >= size.y) y = Mathf.Min(y, size.y * .71f);
            // In portrait the score and the race bar sit below the top of the viewport.
            if (size.y > size.x && score)
            {
                var parent = (RectTransform)root.parent;
                float scoreY = parent.InverseTransformPoint(score.rectTransform.position).y - parent.rect.yMin;
                float above = scoreY + 128;
                if (y + root.rect.height * scale > scoreY - 42 && y < above)
                    y = above + 70 * scale <= size.y ? above : scoreY - 42 - root.rect.height * scale;
            }
            // Keep the projection stable when the canvas resizes before rendering.
            root.anchorMin = root.anchorMax = new Vector2(x / size.x, y / size.y);
            root.anchoredPosition = Vector2.zero;
        }

        private void BindParcelReceipt(Transform target, PendingReceipt notice)
        {
            if (!target) return;
            for (int i = 0; i < parcelCards.Length; i++)
            {
                if (parcelTargets[i]) continue;
                parcelTargets[i] = target;
                var card = parcelCards[i] ??= CreateVideoReceipt((RectTransform)gameplay.transform);
                card.root.name = "Parcel sender";
                card.root.anchorMin = card.root.anchorMax = Vector2.zero;
                card.root.pivot = Vector2.one * .5f;
                ShowReceipt(card, notice.slot, notice.count, notice.viewer, 0, notice.started);
                return;
            }
        }

        private void RefreshParcelReceipts()
        {
            for (int i = 0; i < parcelCards.Length; i++)
            {
                if (parcelCards[i] == null) continue;
                var root = parcelCards[i].root;
                if (!arena || !arena.ParcelProjection(parcelTargets[i], out var center, out float radius))
                {
                    root.gameObject.SetActive(false);
                    continue;
                }
                var size = ((RectTransform)root.parent).rect.size;
                // Include the protruding gift icon and leave a gutter on all edges.
                float half = Mathf.Max(211, root.rect.width * .5f) * root.localScale.x + 10;
                float top = Mathf.Max(35, root.rect.height * .5f) * root.localScale.y + 10;
                float x = center.x * size.x;
                float offset = radius * size.x + half + 12;
                bool right = x + offset + half <= size.x || x < size.x * .5f;
                x = Mathf.Clamp(x + (right ? offset : -offset), half, size.x - half);
                float y = Mathf.Clamp(center.y * size.y, top, size.y - top);
                // Stack toward the middle. Recheck earlier rows after each displacement.
                float step = y > size.y * .5f ? -2 * top : 2 * top;
                for (int pass = 0; pass < i; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        var other = parcelCards[j].root;
                        if (!other.gameObject.activeSelf) continue;
                        var p = other.anchoredPosition;
                        if (Mathf.Abs(x - p.x) >= 2 * half || Mathf.Abs(y - p.y) >= 2 * top - .01f) continue;
                        y = p.y + step;
                        moved = true;
                    }
                    if (!moved) break;
                }
                root.anchoredPosition = new Vector2(x, Mathf.Clamp(y, top, size.y - top));
                root.gameObject.SetActive(true);
            }
        }

        private void RefreshReceipts(float rocketSeconds)
        {
            RefreshParcelReceipts();
            RefreshDryerReceipt();

            if (rocketSeconds <= 0) rocketNotice = null;
            if (rocketNotice != null)
            {
                if (rocketNotice.dirty)
                {
                    ShowReceipt(rocketReceipt, 13, rocketNotice.count, rocketNotice.viewer, rocketSeconds, rocketNotice.started);
                    rocketNotice.dirty = false;
                }
                int seconds = Mathf.CeilToInt(rocketSeconds);
                if (rocketReceipt.previous != seconds)
                {
                    rocketReceipt.previous = seconds;
                    rocketReceipt.seconds.text = seconds + "s";
                }
            }
            rocketReceipt.root.gameObject.SetActive(rocketNotice != null);
            // Fill the right dock first. Spare left rows take its overflow after local gifts.
            for (int side = 1; side >= 0; side--)
            for (int row = 0; row < (side == 1 ? RightRows : LeftRows); row++)
            {
                int i = side * LeftRows + row;
                var card = receipts[i];
                var queue = side == 0 && receiptQueues[0].Count > 0 ? receiptQueues[0] : receiptQueues[1];
                var notice = visibleNotices[i];
                // A rapid stream can keep refreshing its timer. Rotate it behind waiting viewers.
                if (notice != null && queue.Count > 0 &&
                    Time.time >= notice.yieldAt && (notice.dirty || card.until > Time.time))
                {
                    visibleNotices[i] = null;
                    RequestReceipt(notice);
                    notice = null;
                    card.until = 0;
                }
                if (card.until <= Time.time && (notice == null || !notice.dirty))
                {
                    notice = visibleNotices[i] = queue.First?.Value;
                    if (notice != null)
                    {
                        queue.RemoveFirst();
                        notice.waiting = null;
                        notice.yieldAt = Time.time + 3f;
                    }
                }
                if (notice != null && notice.dirty)
                {
                    ShowReceipt(card, notice.slot, notice.count, notice.viewer, queue.Count >= (side == 1 ? RightRows : LeftRows) ? 1.5f : 3f, notice.started);
                    PreviewCombo(card, notice);
                    notice.dirty = false;
                    notice.pulseAt = Time.time;
                }
                else if (notice != null && notice.slot is 5 or 6 or 11 or 12)
                    PreviewCombo(card, notice);
                if (notice != null)
                {
                    float t = Mathf.Clamp01((Time.time - notice.pulseAt) / .24f);
                    card.icon.rectTransform.localScale = Vector3.one * (1f - .24f * Mathf.Sin(t * Mathf.PI));
                }
                int left = Mathf.CeilToInt(card.until-Time.time);
                card.root.gameObject.SetActive(left>0);
                if(left>0 && left!=card.previous)
                {
                    card.previous = left;
                    card.seconds.text = left+"s";
                }
            }
        }

        private RectTransform BuildReceiptDocks(HunterHudView v)
        {
            likes=v.likes;
            likePanel=v.likePanel;
            likeFill=v.likeFill;
            var rightDock = (RectTransform)v.receipts[0].root.parent;
            var leftDock = v.leftReceipts;
            var guideDock = (RectTransform)likePanel.parent;
            for (int i = 0; i < RightRows; i++)
            {
                var right = receipts[LeftRows + i] = i < v.receipts.Length
                    ? v.receipts[i] : CloneReceipt(v.receipts[0], rightDock);
                if (i >= v.receipts.Length)
                {
                    var origin = v.receipts[0].root.anchoredPosition;
                    right.root.anchoredPosition = origin + i * (v.receipts[1].root.anchoredPosition - origin);
                }
            }
            for (int i = 0; i < LeftRows; i++)
            {
                var left = receipts[i] = CloneReceipt(receipts[LeftRows + i], leftDock);
                var pos=left.root.anchoredPosition;
                left.root.anchoredPosition = new Vector2(44-pos.x, pos.y);
            }
            for (int i = 0; i < receipts.Length; i++)
            {
                var card = receipts[i];
                card.icon = Sticker(card.root,16,-198,2,46,42);
                card.senderFont = card.sender.font;
                var hint = card.nextEffect = Instantiate(card.gift, card.root, false);
                hint.name = "Next combo";
                hint.color = new Color32(132, 255, 233, 255);
                hint.text = "";
                if (!GameLanguage.English) GameLanguage.Fit(hint);
                hint.resizeTextForBestFit = false;
                hint.gameObject.SetActive(false);
                card.root.gameObject.SetActive(false);
            }
            dryerReceipt = CreateVideoReceipt((RectTransform)gameplay.transform);
            broomLoss = BoardLabel(gameplay.transform, "", 0, 0, 240, 120, 88);
            broomLoss.name = "Broom sheep loss";
            broomLoss.rectTransform.anchorMin = broomLoss.rectTransform.anchorMax = new Vector2(.5f, .6f);
            broomLoss.rectTransform.pivot = Vector2.one * .5f;
            var rim = broomLoss.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color32(55, 12, 29, 255);
            rim.effectDistance = new Vector2(6, -6);
            broomLoss.gameObject.SetActive(false);
            var clawDock = new GameObject("Claw overlay", typeof(RectTransform), typeof(Canvas));
            var dock = (RectTransform)clawDock.transform;
            dock.SetParent(gameplay.transform.parent, false);
            dock.anchorMin = dock.offsetMin = dock.offsetMax = Vector2.zero;
            dock.anchorMax = Vector2.one;
            dock.sizeDelta = Vector2.zero;
            dock.anchoredPosition = Vector2.zero;
            clawReceipt = CreateVideoReceipt(dock);
            clawReceipt.root.name = "Claw sender";
            clawReceipt.root.anchorMin = clawReceipt.root.anchorMax = Vector2.zero;
            clawReceipt.root.pivot = Vector2.one * .5f;
            var clawLayer = clawDock.GetComponent<Canvas>();
            clawLayer.overrideSorting = true;
            clawLayer.sortingOrder = 91;
            dryerReceipt.root.name = "Dryer sender";
            dryerReceipt.root.anchorMin = dryerReceipt.root.anchorMax = Vector2.zero;
            dryerReceipt.root.pivot = Vector2.one * .5f;
            dryerReceipt.seconds.gameObject.SetActive(true);
            rocketReceipt = CreateVideoReceipt((RectTransform)gameplay.transform);
            rocketReceipt.root.name = "Rocket sender";
            rocketReceipt.root.anchorMin = rocketReceipt.root.anchorMax = new Vector2(.44f, .29f);
            rocketReceipt.root.pivot = Vector2.one * .5f;
            rocketReceipt.root.anchoredPosition = Vector2.zero;
            rocketReceipt.seconds.gameObject.SetActive(true);
            return guideDock;
        }
    }
}
