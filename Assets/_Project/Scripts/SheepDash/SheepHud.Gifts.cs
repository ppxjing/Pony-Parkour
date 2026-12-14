using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private readonly ToyGiftQueue giftQueue = new ToyGiftQueue();
        public bool ReceiveLiveGift(string command,int count,string name,string avatar,string viewerId = null)
        {
            if (!string.Equals(command, "web_like", System.StringComparison.OrdinalIgnoreCase))
            {
                if (!giftQueue.Enqueue(command, count, name, avatar, viewerId)) return false;
                ShowReceipt(giftQueue.LastAcceptedSlot, count, name);
                return true;
            }
            if (count <= 0) return false;
            long total = (long)likeRemainder + count;
            pendingLikeBoxes += total / LikesPerBox;
            likeRemainder = (int)(total % LikesPerBox);
            return true;
        }
        private const int LikesPerBox = 150;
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

            if (Time.deltaTime > 0f && !arena.LikeChestPlaying && pendingLikeBoxes > 0)
            {
                arena.StartLikeChest();
                pendingLikeBoxes--;
            }

            arena.TickLikeChest();
            string progress = $"Likes {likeRemainder}/{LikesPerBox}";
            string message = arena.LikeChestPlaying ? arena.LikeChestMessage : progress;
            if (pendingLikeBoxes > 0) message += $"  ·  Queued ×{pendingLikeBoxes}";
            if (likeBoxLabel.text != message) likeBoxLabel.text = message;
                    }

        private static readonly (string Name, int Price, int Slot)[] panelGifts = {
            ("香蕉皮", 1, ToyGiftQueue.BananaSlot), ("星星加速", 1, 1), ("枕头遮挡", 1, ToyGiftQueue.PillowSlot),
            ("弹飞泡泡", 10, ToyGiftQueue.BubbleSlot), ("冠名大羊", 10, 2), ("净化羊群", 10, 5), ("黑化羊群", 10, 6),
            ("净化骰子", 20, 7), ("黑化骰子", 20, 8), ("影分身", 30, 9),
            ("电吹风", 100, ToyGiftQueue.HairDryerSlot), ("火箭炮支援", 100, 13), ("牧场音乐盒", 199, 14),
            ("扫地机器人", 299, ToyGiftQueue.VacuumSlot), ("玩具火车过境", 500, 17), ("快递盒捕捉", 500, ToyGiftQueue.ParcelSlot),
            ("黑洞穿越", 1000, -1), ("娃娃机", 1000, ToyGiftQueue.ClawSlot), ("主人的大脚", 1000, 19), ("唤醒主人(单次)", 3000, ToyGiftQueue.WakeSlot)
        };
#if UNITY_EDITOR
        public static int? LabGiftPrice(int slot)
        {
            foreach (var gift in panelGifts)
                if (slot >= 0 && gift.Slot == slot) return gift.Price;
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
                text.resizeTextMinSize = 16;
                text.resizeTextMaxSize = size;
                text.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                text.color = color;
                text.raycastTarget = false;
                text.text = value;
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
            var magnet = Control("Magnet", 1020, 80, 188, 52);
            magnet.colors = ColorBlock.defaultColorBlock;
            magnet.image.color = GiftMint;
            Caption(magnet.transform, "磁铁  F10", 0, 0, 178, 27, Color.white);
            magnet.onClick.AddListener(PreviewMagnet);
            int[] rows = { 228, 362, 493, 623 };
            for (int i = 0; i < panelGifts.Length; i++)
            {
                int index = i;
                var gift = panelGifts[i];
                var tile = Control("Gift " + (i + 1), 249 + i % 5 * 293.5f, rows[i / 5], 286, 121);
                tile.interactable = gift.Slot >= 0;
                tile.onClick.AddListener(() => { selectedGift = index; RefreshGiftLabels(); });
                var frame = new GameObject("Selected", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                frame.transform.SetParent(tile.transform, false);
                Place(frame.rectTransform, 0, 0, 289, 125);
                frame.sprite = rounded;
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = .46f;
                frame.fillCenter = false;
                frame.color = GiftMint;
                frame.raycastTarget = false;
                giftFrames[i] = frame;
                string name = gift.Slot == ToyGiftQueue.WakeSlot ? "唤醒主人" : gift.Name;
                Caption(tile.transform, name, 61, 12, 148, 27, GiftInk, true);
                Coin(tile.transform, 4, -30, 34);
                Caption(tile.transform, gift.Price.ToString(), 75, -30, 99, 30, new Color32(151, 61, 8, 255), true);
                string key = gift.Slot < 0 ? "待接入" : (i >= 10 ? "Shift+" : "") + ((i + 1) % 10);
                Caption(tile.transform, key, 91, 43, 84, 19, new Color32(112, 86, 65, 255));
            }

            BindPreview(Control("Likes", 318, 735, 322, 60).gameObject, PreviewLikeBox);
            Control("Spring shoes", 673, 735, 300, 60).onClick.AddListener(() => PreviewLikeBox(1, true));
            Control("Purify", 1010, 735, 288, 60).onClick.AddListener(() => PreviewComment("6"));
            Control("Blacken", 1358, 735, 315, 60).onClick.AddListener(() => PreviewComment("8"));

            Caption(board, "连送", -665, -366, 90, 32, GiftInk);
            for (int i = 0; i < giftMultipliers.Length; i++)
            {
                int index = i;
                var b = multiplierButtons[i] = Control("Count " + giftMultipliers[i], 272 + i * 104, 837, 99, 59);
                b.transition = Selectable.Transition.None;
                Caption(b.transform, "×" + giftMultipliers[i], 0, 0, 94, 29, GiftInk);
                b.onClick.AddListener(() => { selectedMultiplier = index; RefreshGiftLabels(); });
            }
            giftSummary = Caption(board, "", -43, -366, 290, 29, GiftMint);
            Caption(board, "合计", 163, -366, 80, 30, GiftInk);
            Coin(board, 227, -366, 42);
            giftTotal = Caption(board, "", 314, -366, 123, 32, GiftInk, true);
            Control("Send gift", 1387, 837, 342, 84).onClick.AddListener(
                () => PreviewPanelGift(selectedGift, giftMultipliers[selectedMultiplier]));
            giftPanel.SetActive(false);
        }

        private void RefreshGiftLabels()
        {
            var gift = panelGifts[selectedGift];
            bool single = gift.Slot == ToyGiftQueue.WakeSlot;
            bool bubble = gift.Slot == ToyGiftQueue.BubbleSlot;
            if (single) selectedMultiplier = 0;
            while (bubble && giftMultipliers[selectedMultiplier] > SheepArena.MaxBubbleCombo)
                selectedMultiplier--;
            for (int i = 0; i < giftFrames.Length; i++)
                giftFrames[i].enabled = i == selectedGift;
            for (int i = 0; i < multiplierButtons.Length; i++)
            {
                var b = multiplierButtons[i];
                b.gameObject.SetActive(!bubble || giftMultipliers[i] <= SheepArena.MaxBubbleCombo);
                b.interactable = !single || i == 0;
                bool active = i == selectedMultiplier;
                b.image.color = active ? GiftMint : new Color32(240, 216, 180, 255);
                b.GetComponentInChildren<Text>(true).color = active ? Color.white : b.interactable ? GiftInk : Color.grey;
            }
            int count = giftMultipliers[selectedMultiplier];
            giftSummary.text = single ? gift.Name : $"{gift.Name} ×{count}";
            giftTotal.text = (gift.Price * count).ToString();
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

        private void PreviewPanelGift(int index, int count)
        {
            int slot = panelGifts[index].Slot;
            if (slot < 0) return;
            if (slot == ToyGiftQueue.BubbleSlot) count = Mathf.Min(count, SheepArena.MaxBubbleCombo);
            ShowGiftPanel(false);
            if (slot == ToyGiftQueue.WakeSlot)
                ReceiveGift("WakeOwner", 1);
            else if (slot == ToyGiftQueue.ClawSlot)
            {
                if (ReceiveGift(ToyGiftQueue.Commands[slot], count))
                    arena.RequestClawPreview();
            }
            else if (slot == 2)
            {
                bool repeat = count >= 50;
                ReceiveLiveGift("named_sheep", count, repeat ? "Test Rancher" : "Test Shepherd", null,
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
            if (keyboard.f6Key.wasPressedThisFrame) PreviewComment("6");
            if (keyboard.f7Key.wasPressedThisFrame) PreviewComment("8");
            for (int i = 0; i < 10; i++)
            {
                Key key = i == 9 ? Key.Digit0 : (Key)((int)Key.Digit1 + i);
                Key pad = i == 9 ? Key.Numpad0 : (Key)((int)Key.Numpad1 + i);
                if (keyboard[key].wasPressedThisFrame || keyboard[pad].wasPressedThisFrame)
                    PreviewPanelGift(i + (keyboard.shiftKey.isPressed ? 10 : 0), PreviewCount(keyboard));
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

        private void OnDisable()
        {
            if (GiftPanelOpen) ShowGiftPanel(false);
        }
#endif
    }
}
