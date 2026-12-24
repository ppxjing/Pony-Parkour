using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private ToyGiftQueue giftQueue = new ToyGiftQueue();
        public bool ReceiveLiveGift(string command,int count,string name,string avatar,string viewerId = null, bool paid = false)
        {
            if (!string.Equals(command, "web_like", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(command, "AudienceLike", System.StringComparison.OrdinalIgnoreCase))
            {
                // LIVE may omit the URL on a later gift. Only reuse the same account's
                // current-round photo, never match viewers by display name.
                if (paid && arena && string.IsNullOrWhiteSpace(avatar) &&
                    arena.Round?.Status is RoundStatus.Playing or RoundStatus.Paused)
                    avatar = arena.Gifts.KnownAvatar(viewerId);
                if (!giftQueue.Enqueue(command, count, name, avatar, viewerId)) return false;
                // Instant effects can finish before the next LateUpdate.
                int slot = giftQueue.LastAcceptedSlot;
                if (arena) arena.Round?.InterruptSettlement(paid ? slot : (int?)null);
                if (paid && arena && (slot is ToyGiftQueue.StarSlot or ToyGiftQueue.BubbleSlot or ToyGiftQueue.VacuumSlot))
                    arena.RequestViewerPhoto(avatar);
                QueueFlockComboVideos(slot, count, name);
                if (paid) LiveMetrics.Current?.Enqueue(slot, count, Time.realtimeSinceStartupAsDouble, viewerId);
                LiveHitchAnalytics.Mark("gift_queued", paid ? "viewer" : "host", ToyGiftQueue.Commands[slot], count);
                PreloadGift(slot);
                if (paid && arena && arena.Round != null)
                    RecordPaidGift(slot, count, viewerId, name, avatar);
                QueueReceipt(slot, count, name, viewerId);
                return true;
            }
            if (count <= 0) return false;
            AccumulateLikes(count);
            return true;
        }

        private static int LikesPerBox => HunterOrPrey.HunterSettings.LikesPerBox;
        private void AccumulateLikes(int count)
        {
            long total = (long)likeRemainder + count;
            pendingLikeBoxes += total / LikesPerBox;
            likeRemainder = (int)(total % LikesPerBox);
        }
        private int likeRemainder;
        private long pendingLikeBoxes;
        private Text likeBoxLabel;

        private void BuildLikeBox()
        {
            likeBoxLabel = Instantiate(score, gameplay.transform);
            likeBoxLabel.name = "Like reward";
            likeBoxLabel.raycastTarget = false;
        }

        private void UpdateLikeBox(bool playing)
        {
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            if (playing && (previewChestStar || previewChestBanana) && !arena.LikeChestPlaying && Time.deltaTime > 0f)
            {
                arena.StartLikeChest(previewChestStar, previewChestBanana);
                previewChestStar = false;
                previewChestBanana = false;
            }
            if (!playing) previewChestStar = previewChestBanana = false;
#endif
            likePanel.gameObject.SetActive(playing);
            if (likeRemainder >= LikesPerBox) AccumulateLikes(0);
            likeBoxLabel.gameObject.SetActive(playing && (arena.LikeChestPlaying || pendingLikeBoxes > 0));
            if (!playing) return;

            if (Time.deltaTime > 0f && !arena.LikeChestPlaying && !arena.HoldFieldStarts && pendingLikeBoxes > 0)
            {
                LiveHitchAnalytics.Mark("like_reward", "viewer", null, LikesPerBox);
                arena.StartLikeChest();
                pendingLikeBoxes--;
            }

            arena.TickLikeChest();
            string progress = $"{GameLanguage.T("Likes")} {likeRemainder}/{LikesPerBox}";
            string message = arena.LikeChestPlaying ? GameLanguage.T(arena.LikeChestMessage) : progress;
            if (pendingLikeBoxes > 0) message += $"  ·  {GameLanguage.T("Queued")} ×{pendingLikeBoxes}";
            if (likeBoxLabel.text != message) likeBoxLabel.text = message;
                    }

        private const int OwnerPrice = ToyGiftQueue.OwnerPrice;
        private const int FlockSPrice = ToyGiftQueue.FlockS * ToyGiftQueue.FlockUnitPrice;
        private const int FlockMPrice = ToyGiftQueue.FlockM * ToyGiftQueue.FlockUnitPrice;
        private const int FlockLPrice = ToyGiftQueue.FlockL * ToyGiftQueue.FlockUnitPrice;
        // Credit the configured side at receipt, independent of random gameplay outcomes.
        internal static int GiftDirection(int slot)
        {
            if (slot == ToyGiftQueue.DaySlot) return 2;
            if (slot == ToyGiftQueue.NightSlot) return -2;
            foreach (var gift in panelGifts)
                if (gift.Slot == slot) return gift.Category switch {
                    GiftCategory.AddSheep => 1, GiftCategory.RemoveSheep => -1, _ => 0 };
            return 0;
        }

        internal static int GiftPrice(int slot)
        {
            foreach (var gift in panelGifts)
                if (gift.Slot == slot) return gift.Price;
            return 0;
        }

        private static readonly (int Price, int Slot, GiftCategory Category)[] panelGifts = {
            (1, ToyGiftQueue.BananaSlot, GiftCategory.RemoveSheep),
            (1, 1, GiftCategory.AddSheep),
            (ToyGiftQueue.PillowPrice, ToyGiftQueue.PillowSlot, GiftCategory.RemoveSheep),
            (ToyGiftQueue.BubblePrice, ToyGiftQueue.BubbleSlot, GiftCategory.AddSheep),
            (ToyGiftQueue.WolfPrice, 2, GiftCategory.RemoveSheep),
            (ToyGiftQueue.DicePrice, 7, GiftCategory.AddSheep),
            (ToyGiftQueue.DicePrice, 8, GiftCategory.RemoveSheep),
            (ToyGiftQueue.ClonePrice, 9, GiftCategory.AddSheep),
            (ToyGiftQueue.DryerPrice, ToyGiftQueue.HairDryerSlot, GiftCategory.RemoveSheep),
            (ToyGiftQueue.RainPrice, 13, GiftCategory.RemoveSheep),
            (199, 14, GiftCategory.OverallOnly),
            (ToyGiftQueue.SpinPrice, ToyGiftQueue.GainSpin, GiftCategory.AddSheep),
            (ToyGiftQueue.SpinPrice, ToyGiftQueue.LossSpin, GiftCategory.RemoveSheep),
            (ToyGiftQueue.VacuumPrice, ToyGiftQueue.VacuumSlot, GiftCategory.AddSheep),
            (ToyGiftQueue.TrainPrice, 17, GiftCategory.RemoveSheep),
            (ToyGiftQueue.ParcelPrice, ToyGiftQueue.ParcelSlot, GiftCategory.AddSheep),
            (1000, ToyGiftQueue.CreatorSlot, GiftCategory.Common),
            (ToyGiftQueue.ClawPrice, ToyGiftQueue.ClawSlot, GiftCategory.AddSheep),
            (OwnerPrice, 19, GiftCategory.RemoveSheep),
            (OwnerPrice, ToyGiftQueue.WakeSlot, GiftCategory.AddSheep),
            (1, ToyGiftQueue.PalmSlot, GiftCategory.RemoveSheep),
            (FlockSPrice, 5, GiftCategory.OverallOnly),
            (FlockSPrice, 6, GiftCategory.OverallOnly),
            (FlockMPrice, 11, GiftCategory.OverallOnly),
            (FlockMPrice, 12, GiftCategory.OverallOnly),
            (FlockLPrice, 15, GiftCategory.OverallOnly),
            (FlockLPrice, 16, GiftCategory.OverallOnly),
            (100, ToyGiftQueue.DaySlot, GiftCategory.OverallOnly),
            (100, ToyGiftQueue.NightSlot, GiftCategory.OverallOnly),
        };
        // Shared by the test panel and production analytics. Wire commands remain unchanged.
        private static readonly (int Slot, string Name)[] panelOrder = {
            (20, "Blue Lightning"), (1, "Yellow Lightning"), (26, "Red Lightning"),
            (3, "Banana Peel"), (2, "Magic Feather"), (7, "Traffic Cone"), (8, "Mushroom"),
            (9, "Energy Capsule"), (21, "Energy Drop"), (27, "Power Chip"), (28, "Wooden Box"),
            (ToyGiftQueue.GainSpin, "Scroll"), (ToyGiftQueue.LossSpin, "Bell"),
            (ToyGiftQueue.VacuumSlot, "Health Potion"), (13, "Pull Rod"), (17, "Mystery Box"), (24, "Iron Anchor"),
            (29, "Magic Potion"), (25, "Summoning Horn"), (19, "Rotary Backpack")
        };

        internal static string CatalogName(int slot)
        {
            foreach (var item in panelOrder)
                if (item.Slot == slot) return item.Name;
            return null;
        }

#if UNITY_EDITOR || TOYDASH_GIFT_TEST
        private static string GiftTitle(int slot) => slot < 0 ? "Black Hole" : ToyGiftQueue.Effects[slot];

        public static bool GiftHidden(int slot) => !System.Array.Exists(panelOrder, item => item.Slot == slot);

        public static int? LabGiftPrice(int slot)
        {
            foreach (var gift in panelGifts)
                if (!GiftHidden(slot) && gift.Slot == slot && gift.Price > 0) return gift.Price;
            return null;
        }

        private CursorLockMode previousLock;
        private bool previousVisibility;
        private float giftPanelTimeScale;
        public static bool GiftPanelOpen { get; private set; }
        private bool previewChestStar;
        private bool previewChestBanana;
        public bool ReceiveGift(string instruction, int count) => ReceiveLiveGift(instruction, count, null, null);

        private static readonly int[] giftMultipliers = { 1, 10, 50, 100 };
        private readonly Button[] multiplierButtons = new Button[4];
        private readonly Image[] giftFrames = new Image[panelGifts.Length];
        private Text giftSummary, giftTotal;
        private int selectedGift = 3, selectedMultiplier;
        private static readonly Color GiftInk = new Color32(83, 42, 22, 255);
        private static readonly Color GiftMint = new Color32(0, 139, 117, 255);

        private void BuildGiftPanel()
        {
            // Unity strips the EditorOnly placeholder from the player scene.
            if (!giftPanel)
                giftPanel = new GameObject("Gift Test", typeof(RectTransform), typeof(Image));
            var panel = (RectTransform)giftPanel.transform;
            panel.SetParent(gameplay.GetComponentInParent<Canvas>(true).rootCanvas.transform, false);
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            var shade = panel.GetComponent<Image>();
            shade.sprite = null;
            shade.color = new Color(.06f, .025f, .045f, .62f);
            shade.raycastTarget = true;
            var placeholder = panel.GetComponentInChildren<Text>(true);
            if (placeholder) placeholder.gameObject.SetActive(false);

            var surface = Artwork(panel, Texture2D.whiteTexture, "Gift board");
            surface.color = new Color32(255,244,222,255);
            var board = surface.rectTransform;
            Place(board, 0, 0, 1671, 941);
            board.localScale = Vector3.one * .74f;
            var rounded = GameLanguage.ButtonShape();
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 30);

            Text Caption(Transform parent, string value, float x, float y, int width, int size, Color color, bool left = false, bool catalog = false)
            {
                var text = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(parent, false);
                Place(text.rectTransform, x, y, width, size + 14);
                text.font = GameLanguage.Font ? GameLanguage.Font : font;
                text.fontStyle = FontStyle.Bold;
                text.fontSize = size;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = size;
                text.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                text.color = color;
                text.raycastTarget = false;
                text.text = catalog ? value : GameLanguage.T(value);
                return text;
            }

            Button Control(string name, float x, float y, int w, int h)
            {
                var button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
                button.transform.SetParent(board, false);
                Place((RectTransform)button.transform, x - 835.5f, 470.5f - y, w, h);
                button.targetGraphic = button.GetComponent<Image>();
                button.image.sprite = rounded;
                button.image.type = Image.Type.Sliced;
                button.image.pixelsPerUnitMultiplier = 1.65f;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var colors = button.colors;
                colors.normalColor = Color.clear;
                colors.highlightedColor = new Color(1, 1, 1, .24f);
                colors.pressedColor = new Color(.3f, .15f, 0, .18f);
                colors.disabledColor = new Color(.3f, .28f, .26f, .32f);
                button.colors = colors;
                return button;
            }
            Button ActionButton(string label, int x, int y, int width)
            {
                var b = Control(label, x, y, width, 62);
                b.colors = ColorBlock.defaultColorBlock;
                b.image.color = GiftMint;
                Caption(b.transform, label, 0, 0, width - 16, 26, Color.white);
                return b;
            }
            Caption(board, "HUNTER OR PREY   /   GIFT LAB", -433, 420, 720, 34, GiftInk, true);
            var closeLab=Control("Close gift lab",1590,53,104,92);
            closeLab.image.color=Color.clear;
            HunterOrPrey.HunterStartPageController.CornerIcon(closeLab,false);
            closeLab.onClick.AddListener(() => ShowGiftPanel(false));
            // Display order is independent of keyboard and gameplay slots.
            (string Name, int Price)[] pending = { ("Beacon", 2999) };
            int cells = panelOrder.Length + pending.Length;
            const int columns = 5;
            for (int cell = 0; cell < cells; cell++)
            {
                bool ready = cell < panelOrder.Length;
                int slot = ready ? panelOrder[cell].Slot : -1;
                int index = System.Array.FindIndex(panelGifts, item => item.Slot == slot);
                int price = ready ? panelGifts[index].Price : pending[cell - panelOrder.Length].Price;
                string name = ready ? panelOrder[cell].Name ?? ToyGiftQueue.Commands[slot] : pending[cell - panelOrder.Length].Name;
                string title = ready ? GiftTitle(slot) : "待配置";
                int row = cell / columns;
                int rowSize = Mathf.Min(columns, cells - row * columns);
                int x = 835 + (cell % columns * 2 - rowSize + 1) * 156;
                var tile = Control(title, x, 128 + row * 121, 300, 106);
                tile.colors = ColorBlock.defaultColorBlock;
                tile.image.color = ready ? Color.white : Color.gray;
                tile.interactable = ready;
                Caption(tile.transform, title, 0, 22, 238, 27, GiftInk);
                Caption(tile.transform, name, -37, -19, 206, 19, GiftInk, catalog: true);
                Caption(tile.transform, price.ToString(), 105, -19, 68, 23, GiftMint);
                if (!ready) continue;
                tile.onClick.AddListener(() => { selectedGift = index; PreparePanelFoot(); RefreshGiftLabels(); });
                var frame = new GameObject("Selected", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                frame.transform.SetParent(tile.transform, false);
                Place(frame.rectTransform, 0, 0, 301, 107);
                frame.sprite = rounded;
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = 5f;
                frame.fillCenter = false;
                frame.color = GiftMint;
                frame.raycastTarget = false;
                giftFrames[index] = frame;
            }
            BindPreview(ActionButton("F9  点赞盲盒", 186, 721, 288).gameObject, PreviewLikeBox);
            ActionButton("Shift F9  星星小人", 508, 721, 310).onClick.AddListener(() => PreviewLikeBox(1, true));
            ActionButton("F10  香蕉皮", 830, 721, 290).onClick.AddListener(PreviewChestBanana);
            ActionButton("F6  ADD", 1150, 721, 300).onClick.AddListener(() => PreviewComment("ADD"));
            ActionButton("F7  RUN", 1475, 721, 300).onClick.AddListener(() => PreviewComment("RUN"));
            Caption(board, "Combo", -665, -366, 90, 32, GiftInk);
            for (int i = 0; i < giftMultipliers.Length; i++)
            {
                int index = i;
                var b = multiplierButtons[i] = Control("Count " + giftMultipliers[i], 272 + i * 104, 837, 99, 59);
                b.colors = ColorBlock.defaultColorBlock;
                b.transition = Selectable.Transition.None;
                Caption(b.transform, "×" + giftMultipliers[i], 0, 0, 94, 29, GiftInk);
                b.onClick.AddListener(() => { selectedMultiplier = index; RefreshGiftLabels(); });
            }
            giftSummary = Caption(board, "", -43, -366, 290, 29, GiftMint);
            Caption(board, "Total", 163, -366, 80, 30, GiftInk);
            
            giftTotal = Caption(board, "", 314, -366, 123, 32, GiftInk, true);
            ActionButton("Send gift", 1387, 837, 342).onClick.AddListener(
                () => PreviewPanelGift(selectedGift, PanelMultiplier(selectedMultiplier)));
            giftPanel.SetActive(false);
        }

        private int PanelMultiplier(int index) =>
            panelGifts[selectedGift].Slot == ToyGiftQueue.BubbleSlot && index == 2
                ? SheepArena.MaxBubbleCombo : giftMultipliers[index];

        private void RefreshGiftLabels()
        {
            var gift = panelGifts[selectedGift];
            bool bubble = gift.Slot == ToyGiftQueue.BubbleSlot;
            while (bubble && PanelMultiplier(selectedMultiplier) > SheepArena.MaxBubbleCombo)
                selectedMultiplier--;
            for (int i = 0; i < giftFrames.Length; i++)
                if (giftFrames[i]) giftFrames[i].enabled = i == selectedGift;
            for (int i = 0; i < multiplierButtons.Length; i++)
            {
                var b = multiplierButtons[i];
                b.gameObject.SetActive(!bubble || PanelMultiplier(i) <= SheepArena.MaxBubbleCombo);
                bool active = i == selectedMultiplier;
                b.image.color = active ? GiftMint : new Color32(240, 216, 180, 255);
                var label = b.GetComponentInChildren<Text>(true);
                label.text = "×" + PanelMultiplier(i);
                label.color = active ? Color.white : b.interactable ? GiftInk : Color.grey;
            }
            int count = PanelMultiplier(selectedMultiplier);
            giftSummary.text = $"{GameLanguage.T(GiftTitle(gift.Slot))} ×{count}";
            giftTotal.text = gift.Price > 0 ? (gift.Price * count).ToString() : "—";
        }

        private static int PreviewCount(Keyboard keyboard)
        {
            if (keyboard == null) return 1;
            if (keyboard.xKey.isPressed) return 100;
            if (keyboard.altKey.isPressed) return 50;
            return keyboard.ctrlKey.isPressed ? 10 : 1;
        }

        // Button.onClick fires on release. Remember modifiers even if released first.
        private static void BindPreview(GameObject tile, System.Action<int, bool> preview)
        {
            int pressedCount = 1;
            bool pressedShift = false;
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(data =>
            {
                if (((PointerEventData)data).button != PointerEventData.InputButton.Left) return;
                var keyboard = Keyboard.current;
                pressedCount = PreviewCount(keyboard);
                pressedShift = keyboard != null && keyboard.shiftKey.isPressed;
            });
            tile.AddComponent<EventTrigger>().triggers.Add(down);
            tile.GetComponent<Button>().onClick.AddListener(() =>
            {
                var keyboard = Keyboard.current;
                preview(Mathf.Max(pressedCount, PreviewCount(keyboard)),
                    pressedShift || (keyboard != null && keyboard.shiftKey.isPressed));
                pressedCount = 1;
                pressedShift = false;
            });
        }

        private long previewShepherdNumber;

        private void PreparePanelFoot()
        {
            if (panelGifts[selectedGift].Slot != 19) return;
            PreloadGift(19);
            if (currentVideo == null && presentedSlot < 0 && cinematicGifts.Count == 0)
                PrepareNextVideo(19);
        }

        private void PreviewPanelGift(int index, int count)
        {
            int slot = panelGifts[index].Slot;
            if (slot < 0 || GiftHidden(slot)) return;
            if (slot == ToyGiftQueue.BubbleSlot) count = Mathf.Min(count, SheepArena.MaxBubbleCombo);
            ShowGiftPanel(false);
            if (slot == 2)
            {
                bool repeat = count >= 50;
                ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, repeat ? "Test Rancher" : "Test Shepherd", null,
                    repeat ? "test-rancher" : $"preview-shepherd-{++previewShepherdNumber}");
            }
            else
                ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, "Test viewer", null);
        }

        private void PreviewComment(string message)
        {
            ShowGiftPanel(false);
            ReceiveLiveComment(message);
        }

        private void PreviewChestBanana()
        {
            ShowGiftPanel(false);
            previewChestBanana = true;
        }

        private void PreviewLikeBox(int count, bool forceStar)
        {
            ShowGiftPanel(false);
            if (forceStar) previewChestStar = true;
            else ReceiveGift("web_like", count * LikesPerBox);
        }

        private void UpdateGiftInput(Keyboard keyboard, RoundStatus status)
        {
            if (status != RoundStatus.Playing) return;
            if (keyboard.f9Key.wasPressedThisFrame) PreviewLikeBox(PreviewCount(keyboard), keyboard.shiftKey.isPressed);
            if (keyboard.f10Key.wasPressedThisFrame) PreviewChestBanana();
            if (keyboard.tKey.wasPressedThisFrame || keyboard.f8Key.wasPressedThisFrame)
                ShowGiftPanel(!giftPanel.activeSelf);
            if (keyboard.f6Key.wasPressedThisFrame) PreviewComment("ADD");
            if (keyboard.f7Key.wasPressedThisFrame) PreviewComment("RUN");
            for (int i = 0; i < 10; i++)
            {
                Key key = i == 9 ? Key.Digit0 : (Key)((int)Key.Digit1 + i);
                Key pad = i == 9 ? Key.Numpad0 : (Key)((int)Key.Numpad1 + i);
                if (keyboard[key].wasPressedThisFrame || keyboard[pad].wasPressedThisFrame)
                {
                    int cell = i + (keyboard.shiftKey.isPressed ? 10 : 0);
                    if (cell >= 5 && cell <= 8) continue; // Retired shortcuts stay unassigned.
                    int index = cell < 5 ? cell : cell - 2;
                    PreviewPanelGift(index, PreviewCount(keyboard));
                }
            }
        }

        private void ShowGiftPanel(bool open)
        {
            if (GiftPanelOpen == open) return;
            if (giftPanel) giftPanel.SetActive(open);
            GiftPanelOpen = open;
            if (arena) arena.PauseDryer(open);
            if (open)
            {
                giftPanel.transform.SetAsLastSibling();
                PreparePanelFoot();
                selectedMultiplier = 0;
                giftPanelTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                previousLock = Cursor.lockState;
                previousVisibility = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RefreshGiftLabels();
            }
            else
            {
                Time.timeScale = giftPanelTimeScale;
                Cursor.lockState = previousLock;
                Cursor.visible = previousVisibility;
            }
        }

#endif
        private void OnDisable()
        {
            if (countdownRoot) SetSettlementVisible(false);
            StopGiftVideo();
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            if (GiftPanelOpen) ShowGiftPanel(false);
#endif
        }
    }
}
