using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private readonly ToyGiftQueue giftQueue = new ToyGiftQueue();
        public bool ReceiveLiveGift(string command,int count,string name,string avatar,string viewerId = null, bool paid = false)
        {
            if (!string.Equals(command, "web_like", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(command, "AudienceLike", System.StringComparison.OrdinalIgnoreCase))
            {
                if (!giftQueue.Enqueue(command, count, name, avatar, viewerId)) return false;
                int slot = giftQueue.LastAcceptedSlot;
                if (paid) LiveMetrics.Current?.Enqueue(slot, count, Time.realtimeSinceStartupAsDouble);
                LiveHitchAnalytics.Mark("gift_queued", paid ? "viewer" : "host", ToyGiftQueue.Commands[slot], count);
                PreloadGift(slot);
                if (paid && arena && arena.Round != null)
                    RecordPaidGift(slot, count, viewerId, name, avatar);
                QueueReceipt(slot, count, name, viewerId);
                return true;
            }
            if (count <= 0) return false;
            long total = (long)likeRemainder + count;
            pendingLikeBoxes += total / LikesPerBox;
            likeRemainder = (int)(total % LikesPerBox);
            return true;
        }
        private const int LikesPerBox = 300;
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
#if UNITY_EDITOR
            if (playing && (previewSpringShoes || previewMagnet) && !arena.LikeChestPlaying && Time.deltaTime > 0f)
            {
                arena.StartLikeChest(previewSpringShoes, previewMagnet);
                previewSpringShoes = false;
                previewMagnet = false;
            }
            if (!playing) previewSpringShoes = previewMagnet = false;
#endif
            likePanel.gameObject.SetActive(playing && !arena.VacuumActive);
            likeBoxLabel.gameObject.SetActive(playing && !arena.VacuumActive && (arena.LikeChestPlaying || pendingLikeBoxes > 0));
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
        private static readonly (string Name, int Price, int Slot, GiftCategory Category)[] panelGifts = {
            ("Banana Peel", 1, ToyGiftQueue.BananaSlot, GiftCategory.Darken),
            ("Star Boost", 1, 1, GiftCategory.Purify),
            ("Pillow Cover", 1, ToyGiftQueue.PillowSlot, GiftCategory.Darken),
            ("Bounce Bubble", 30, ToyGiftQueue.BubbleSlot, GiftCategory.Both),
            ("Name a Sheep", 30, 2, GiftCategory.Both),
            ("Light Dice", 20, 7, GiftCategory.Purify),
            ("Dark Dice", 20, 8, GiftCategory.Darken),
            ("Shadow Clones", 100, 9, GiftCategory.Purify),
            ("Hair Dryer", 100, ToyGiftQueue.HairDryerSlot, GiftCategory.Darken),
            ("Rocket Support", 299, 13, GiftCategory.Purify),
            ("Music Box", 199, 14, GiftCategory.Both),
            ("Robot Vacuum", 299, ToyGiftQueue.VacuumSlot, GiftCategory.Both),
            ("Toy Train", ToyGiftQueue.TrainPrice, 17, GiftCategory.Darken),
            ("Parcel Trap", 500, ToyGiftQueue.ParcelSlot, GiftCategory.Purify),
            ("Black Hole", 1000, -1, GiftCategory.Common),
            ("Claw Machine", ToyGiftQueue.ClawPrice, ToyGiftQueue.ClawSlot, GiftCategory.Purify),
            ("Giant Stomp", OwnerPrice, 19, GiftCategory.Darken),
            ("Wake the Owner", OwnerPrice, ToyGiftQueue.WakeSlot, GiftCategory.Purify),
            ("Giant Palm", 1, ToyGiftQueue.PalmSlot, GiftCategory.Darken),
            ("Purify Flock S", FlockSPrice, 5, GiftCategory.Purify),
            ("Darken Flock S", FlockSPrice, 6, GiftCategory.Darken),
            ("Purify Flock M", FlockMPrice, 11, GiftCategory.Purify),
            ("Darken Flock M", FlockMPrice, 12, GiftCategory.Darken),
            ("Purify Flock L", FlockLPrice, 15, GiftCategory.Purify),
            ("Darken Flock L", FlockLPrice, 16, GiftCategory.Darken),
        };
#if UNITY_EDITOR
        public static bool GiftHidden(int slot) => slot == ToyGiftQueue.PillowSlot;

        public static int? LabGiftPrice(int slot)
        {
            foreach (var gift in panelGifts)
                if (slot >= 0 && gift.Slot == slot && gift.Price > 0) return gift.Price;
            return null;
        }

        private CursorLockMode previousLock;
        private bool previousVisibility;
        private float giftPanelTimeScale;
        public static bool GiftPanelOpen { get; private set; }
        private bool previewSpringShoes;
        private bool previewMagnet;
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
            var panel = (RectTransform)giftPanel.transform;
            panel.SetParent(gameplay.GetComponentInParent<Canvas>(true).rootCanvas.transform, false);
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            var shade = panel.GetComponent<Image>();
            shade.sprite = null;
            shade.color = new Color(.06f, .025f, .045f, .62f);
            shade.raycastTarget = true;
            panel.GetComponentInChildren<Text>(true).gameObject.SetActive(false);

            // The skin uses top-left pixel coordinates. Scale it once with the 1280 x 720 HUD.
            var skin = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Editor/GiftPanel.png");
            var board = Artwork(panel, skin, "Gift board").rectTransform;
            Place(board, 0, 0, 1671, 941);
            board.localScale = Vector3.one * .76f;
            var rounded = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 30);

            Text Caption(Transform parent, string value, float x, float y, int width, int size, Color color, bool left = false)
            {
                var text = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(parent, false);
                Place(text.rectTransform, x, y, width, size + 14);
                text.font = font;
                text.fontStyle = FontStyle.Bold;
                text.fontSize = size;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = size;
                text.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                text.color = color;
                text.raycastTarget = false;
                text.text = GameLanguage.T(value);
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
                button.image.pixelsPerUnitMultiplier = .45f;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var colors = button.colors;
                colors.normalColor = Color.clear;
                colors.highlightedColor = new Color(1, 1, 1, .24f);
                colors.pressedColor = new Color(.3f, .15f, 0, .18f);
                colors.disabledColor = new Color(.3f, .28f, .26f, .32f);
                button.colors = colors;
                return button;
            }

            void Coin(Transform parent, float x, float y, float size)
            {
                var coin = Artwork(parent, skin, "Coin");
                coin.uvRect = new Rect(1216f / 1671, 835f / 941, 46f / 1671, 46f / 941);
                Place(coin.rectTransform, x, y, size, size);
            }

            Control("Close", 1536, 80, 80, 80).onClick.AddListener(() => ShowGiftPanel(false));
            var magnet = Control("Magnet", 836, 259, 286, 59);
            magnet.image.sprite = null;
            magnet.colors = ColorBlock.defaultColorBlock;
            magnet.image.color = GiftMint;
            Caption(magnet.transform, GameLanguage.T("Magnet!")+"  F10", 0, 0, 178, 27, Color.white);
            magnet.onClick.AddListener(PreviewMagnet);
            int[] rows = { 228, 362, 493, 623 };
            for (int i = 0; i < panelGifts.Length; i++)
            {
                int index = i;
                var gift = panelGifts[i];
                // Keep baked icons and shortcuts aligned. Split the two push cells by tier.
                int lane = System.Array.IndexOf(pushSlots, gift.Slot);
                int cell = i < 5 ? i : i + 2;
                if (GiftHidden(gift.Slot))
                {
                    // Keep the baked icon grid and keyboard positions aligned.
                    var cover = Artwork(board, Texture2D.whiteTexture, "Hidden gift");
                    cover.transform.SetSiblingIndex(magnet.transform.GetSiblingIndex());
                    cover.color = new Color32(255, 233, 188, 255);
                    cover.raycastTarget = false;
                    Place(cover.rectTransform, 249 + cell % 5 * 293.5f - 835.5f, 470.5f - rows[cell / 5], 290, 128);
                    continue;
                }
                bool palm = gift.Slot == ToyGiftQueue.PalmSlot;
                var tile = lane >= 0 ? Control(gift.Name, 249 + lane % 2 * 293.5f, 320 + lane / 2 * 42, 286, 41)
                    : palm ? Control("Palm", 836, 197, 286, 59) : Control("Gift " + (i + 1), 249 + cell % 5 * 293.5f, rows[cell / 5], 286, 121);
                tile.interactable = gift.Slot >= 0;
                tile.onClick.AddListener(() => { selectedGift = index; PreparePanelFoot(); RefreshGiftLabels(); });
                var frame = new GameObject("Selected", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                frame.transform.SetParent(tile.transform, false);
                Place(frame.rectTransform, 0, 0, 289, lane >= 0 ? 43 : palm ? 61 : 125);
                frame.sprite = rounded;
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = .46f;
                frame.fillCenter = false;
                frame.color = GiftMint;
                frame.raycastTarget = false;
                giftFrames[i] = frame;
                if (palm || lane >= 0)
                {
                    tile.image.sprite = null;
                    tile.colors = ColorBlock.defaultColorBlock;
                    tile.image.color = palm ? new Color32(255, 233, 188, 255) :
                        lane % 2 == 0 ? new Color32(184, 247, 242, 255) : new Color32(255, 205, 222, 255);
                    Caption(tile.transform, gift.Name, -49, 0, 165, 24, GiftInk);
                    if (lane >= 0)
                    {
                        Caption(tile.transform, pushPoints[lane / 2].ToString(), 83, 0, 105, 22, GiftInk);
                        continue;
                    }
                    Coin(tile.transform, 50, 0, 32);
                    Caption(tile.transform, gift.Price.ToString(), 99, 0, 65, 24, GiftInk);
                    continue;
                }
                Caption(tile.transform, gift.Name, 61, 12, 148, 27, GiftInk, true);
                Coin(tile.transform, 4, -30, 34);
                Caption(tile.transform, gift.Price.ToString(), 75, -30, 99, 30, new Color32(151, 61, 8, 255), true);
                string key = gift.Slot < 0 ? "Soon" : (cell >= 10 ? "Shift+" : "") + ((cell + 1) % 10);
                Caption(tile.transform, key, 91, 43, 84, 19, new Color32(112, 86, 65, 255));
            }

            BindPreview(Control("Likes", 318, 735, 322, 60).gameObject, PreviewLikeBox);
            Control("Spring shoes", 673, 735, 300, 60).onClick.AddListener(() => PreviewLikeBox(1, true));
            Control("Purify", 1010, 735, 288, 60).onClick.AddListener(() => PreviewComment("CATCH"));
            Control("Blacken", 1358, 735, 315, 60).onClick.AddListener(() => PreviewComment("RUN"));

            Caption(board, "Combo", -665, -366, 90, 32, GiftInk);
            for (int i = 0; i < giftMultipliers.Length; i++)
            {
                int index = i;
                var b = multiplierButtons[i] = Control("Count " + giftMultipliers[i], 272 + i * 104, 837, 99, 59);
                b.transition = Selectable.Transition.None;
                Caption(b.transform, "×" + giftMultipliers[i], 0, 0, 94, 29, GiftInk);
                b.onClick.AddListener(() => { selectedMultiplier = index; RefreshGiftLabels(); });
            }
            giftSummary = Caption(board, "", -43, -366, 290, 29, GiftMint);
            Caption(board, "Total", 163, -366, 80, 30, GiftInk);
            Coin(board, 227, -366, 42);
            giftTotal = Caption(board, "", 314, -366, 123, 32, GiftInk, true);
            Control("Send gift", 1387, 837, 342, 84).onClick.AddListener(
                () => PreviewPanelGift(selectedGift, giftMultipliers[selectedMultiplier]));
            giftPanel.SetActive(false);
        }

        private void RefreshGiftLabels()
        {
            var gift = panelGifts[selectedGift];
            bool bubble = gift.Slot == ToyGiftQueue.BubbleSlot;
            while (bubble && giftMultipliers[selectedMultiplier] > SheepArena.MaxBubbleCombo)
                selectedMultiplier--;
            for (int i = 0; i < giftFrames.Length; i++)
                if (giftFrames[i]) giftFrames[i].enabled = i == selectedGift;
            for (int i = 0; i < multiplierButtons.Length; i++)
            {
                var b = multiplierButtons[i];
                b.gameObject.SetActive(!bubble || giftMultipliers[i] <= SheepArena.MaxBubbleCombo);
                bool active = i == selectedMultiplier;
                b.image.color = active ? GiftMint : new Color32(240, 216, 180, 255);
                b.GetComponentInChildren<Text>(true).color = active ? Color.white : b.interactable ? GiftInk : Color.grey;
            }
            int count = giftMultipliers[selectedMultiplier];
            giftSummary.text = $"{GameLanguage.T(gift.Name)} ×{count}";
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
            else if (slot == 19)
            {
                bool first = presentedSlot < 0 && reservedExclusive < 0 && cinematicGifts.Count == 0 &&
                    giftQueue.Pending[19] == 0 && giftQueue.Pending[ToyGiftQueue.WakeSlot] == 0 &&
                    giftQueue.Pending[ToyGiftQueue.ClawSlot] == 0 && giftQueue.Pending[ToyGiftQueue.VacuumSlot] == 0;
                if (ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, "Test viewer", null) && first)
                    panelFootPending = true;
            }
            else
                ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, "Test viewer", null);
        }

        private void PreviewComment(string message)
        {
            ShowGiftPanel(false);
            ReceiveLiveComment(message);
        }

        private void PreviewMagnet()
        {
            ShowGiftPanel(false);
            previewMagnet = true;
        }

        private void PreviewLikeBox(int count, bool springShoes)
        {
            ShowGiftPanel(false);
            if (springShoes) previewSpringShoes = true;
            else ReceiveGift("web_like", count * LikesPerBox);
        }

        private void UpdateGiftInput(Keyboard keyboard, RoundStatus status)
        {
            if (status != RoundStatus.Playing) return;
            if (keyboard.f5Key.wasPressedThisFrame)
            {
                ShowGiftPanel(false);
                ReceiveLiveGift(ToyGiftQueue.Commands[7], 4, "Luna", null);
                ReceiveLiveGift(ToyGiftQueue.Commands[8], 5, "Nova", null);
            }
            if (keyboard.f9Key.wasPressedThisFrame) PreviewLikeBox(PreviewCount(keyboard), keyboard.shiftKey.isPressed);
            if (keyboard.f10Key.wasPressedThisFrame) PreviewMagnet();
            if (keyboard.tKey.wasPressedThisFrame || keyboard.f8Key.wasPressedThisFrame)
                ShowGiftPanel(!giftPanel.activeSelf);
            if (keyboard.f6Key.wasPressedThisFrame) PreviewComment("CATCH");
            if (keyboard.f7Key.wasPressedThisFrame) PreviewComment("RUN");
            for (int i = 0; i < 10; i++)
            {
                Key key = i == 9 ? Key.Digit0 : (Key)((int)Key.Digit1 + i);
                Key pad = i == 9 ? Key.Numpad0 : (Key)((int)Key.Numpad1 + i);
                if (keyboard[key].wasPressedThisFrame || keyboard[pad].wasPressedThisFrame)
                {
                    int cell = i + (keyboard.shiftKey.isPressed ? 10 : 0);
                    int index = cell is 5 or 6 ? System.Array.FindIndex(panelGifts, g => g.Slot == cell)
                        : cell < 5 ? cell : cell - 2;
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
            if (countdownRoot) countdownRoot.gameObject.SetActive(false);
            StopGiftVideo();
#if UNITY_EDITOR
            if (GiftPanelOpen) ShowGiftPanel(false);
#endif
        }
    }
}
