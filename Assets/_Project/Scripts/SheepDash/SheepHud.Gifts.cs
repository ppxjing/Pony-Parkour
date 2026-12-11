using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private readonly ToyGiftQueue giftQueue = new ToyGiftQueue();
        public bool ReceiveLiveGift(string command,int count,string name,string avatar,string viewerId = null)
        {
            if (!string.Equals(command, "web_like", System.StringComparison.OrdinalIgnoreCase))
                return giftQueue.Enqueue(command, count, name, avatar, viewerId);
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
            likeBoxLabel.name = "Like Mystery Box";
            likeBoxLabel.fontSize = 20;
            likeBoxLabel.color = new Color32(255, 230, 166, 255);
            likeBoxLabel.alignment = TextAnchor.MiddleCenter;
            likeBoxLabel.raycastTarget = false;
            var rect = likeBoxLabel.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.localScale = Vector3.one;
            rect.anchoredPosition = new Vector2(0f, 30f);
            rect.sizeDelta = new Vector2(640f, 42f);
        }

        private void UpdateLikeBox(bool playing)
        {
#if UNITY_EDITOR
            var keyboard = Keyboard.current;
            if (playing && keyboard != null && keyboard.f9Key.wasPressedThisFrame)
                ReceiveGift("web_like", keyboard.ctrlKey.isPressed ? 1500 : 150);
#endif
            likeBoxLabel.gameObject.SetActive(playing);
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

#if UNITY_EDITOR
        private readonly Text[] giftLabels = new Text[ToyGiftQueue.Commands.Length];
        private CursorLockMode previousLock;
        private bool previousVisibility;
        private float giftPanelTimeScale;
        public static bool GiftPanelOpen { get; private set; }
        public bool ReceiveGift(string instruction, int count) => ReceiveLiveGift(instruction, count, null, null);

        private void BuildGiftPanel()
        {
            var panel = (RectTransform)giftPanel.transform;
            Place(panel, 0, -25, 780, 500);
            var title = panel.GetComponentInChildren<Text>(true);
            title.text = "PAUSED · T/F8 to play · Ctrl ×10 · Bubble ×20 · F6/F7 Comment";
            title.fontSize = 22;
            Place(title.rectTransform, 0, 215, 760, 44);
            for (int i = 0; i < giftLabels.Length; i++)
            {
                int slot = i;
                var tile = new GameObject("Gift " + (i + 1), typeof(RectTransform), typeof(Image), typeof(Button));
                tile.transform.SetParent(panel, false);
                Place((RectTransform)tile.transform, (i % 5 - 2) * 150, 120 - i / 5 * 68, 142, 60);
                tile.GetComponent<Image>().color = new Color(.25f, .18f, .32f, .95f);
                tile.GetComponent<Button>().onClick.AddListener(() => PreviewGift(slot));
                var label = Instantiate(title, tile.transform);
                label.fontSize = 17;
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                Place(label.rectTransform, 0, 0, 138, 58);
                label.raycastTarget = false;
                giftLabels[i] = label;
            }
            AddAudienceButton("Pillow ×10", 0, title, () => { ShowGiftPanel(false); arena.PreviewPillow(false); }, -152);
            AddAudienceButton("Pillow ×50", 250, title, () => { ShowGiftPanel(false); arena.PreviewPillow(true); }, -152);
            AddAudienceButton("Like Box\n+150 Likes [F9]", -250, title, () =>
                ReceiveGift("web_like", Keyboard.current != null && Keyboard.current.ctrlKey.isPressed ? 1500 : 150));
            AddAudienceButton("Purify Comment\n6 [F6]", 0, title, () => ReceiveLiveComment("6"));
            AddAudienceButton("Blacken Comment\n8 [F7]", 250, title, () => ReceiveLiveComment("8"));
            giftPanel.SetActive(false);
        }

        private void AddAudienceButton(string caption, float x, Text title, UnityEngine.Events.UnityAction onClick, float y = -213)
        {
            var tile = new GameObject(caption.Split('\n')[0], typeof(RectTransform), typeof(Image), typeof(Button));
            tile.transform.SetParent(giftPanel.transform, false);
            Place((RectTransform)tile.transform, x, y, 234, 60);
            tile.GetComponent<Image>().color = new Color(.18f, .26f, .39f, .95f);
            tile.GetComponent<Button>().onClick.AddListener(onClick);
            var label = Instantiate(title, tile.transform);
            label.text = caption;
            label.fontSize = 17;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            Place(label.rectTransform, 0, 0, 228, 58);
        }

        private void RefreshGiftLabels()
        {
            for (int i = 0; i < giftLabels.Length; i++)
            {
                if (i == ToyGiftQueue.BananaSlot) { giftLabels[i].text = $"Banana Peel ×{giftQueue.Counts[i]}"; continue; }
                string shortcut = (i >= 10 ? "Shift+" : "") + ((i + 1) % 10);
                string progress = arena.IsSpectacleGift(i) ? $"{arena.SpectacleDone(i)}/" : i == 2 ? $"{arena.NamedSheepApplied}/" :
                    i == 7 || i == 8 ? $"{executed[i]}/" :
                    arena.IsActionGift(i) ? $"{arena.ActionGiftDone(i)}/" : "";
                giftLabels[i].text = $"{(ToyGiftQueue.Effects[i].Length>0 ? ToyGiftQueue.Effects[i] : $"Gift {i+1:00}")} ×{progress}{giftQueue.Counts[i]}\n[{shortcut}]";
            }
        }

        private long previewShepherdNumber;

        private void PreviewGift(int slot)
        {
            bool batch = Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
            if (slot == ToyGiftQueue.PillowSlot) ShowGiftPanel(false);
            if (slot == 2)
            {
                bool alternate = Keyboard.current != null && Keyboard.current.altKey.isPressed;
                ReceiveLiveGift("named_sheep", batch ? 10 : 1, alternate ? "Test Rancher" : "Test Shepherd", null,
                    alternate ? "test-rancher" : $"preview-shepherd-{++previewShepherdNumber}");
            }
            else if (slot == ToyGiftQueue.BubbleSlot)
                ReceiveLiveGift("safety_bubble", batch ? 20 : 1, "Test viewer", null);
            else
                ReceiveGift(ToyGiftQueue.Commands[slot], batch ? 10 : 1);
        }

        private void UpdateGiftInput(Keyboard keyboard, RoundStatus status)
        {
            if (status != RoundStatus.Playing) return;
            if (keyboard.tKey.wasPressedThisFrame || keyboard.f8Key.wasPressedThisFrame)
                ShowGiftPanel(!giftPanel.activeSelf);
            if (!giftPanel.activeSelf) return;
            RefreshGiftLabels();
            if (keyboard.f6Key.wasPressedThisFrame) ReceiveLiveComment("6");
            if (keyboard.f7Key.wasPressedThisFrame) ReceiveLiveComment("8");
            for (int i = 0; i < 10; i++)
            {
                Key key = i == 9 ? Key.Digit0 : (Key)((int)Key.Digit1 + i);
                Key pad = i == 9 ? Key.Numpad0 : (Key)((int)Key.Numpad1 + i);
                if (keyboard[key].wasPressedThisFrame || keyboard[pad].wasPressedThisFrame)
                    PreviewGift(i + (keyboard.shiftKey.isPressed ? 10 : 0));
            }
        }

        private void ShowGiftPanel(bool open)
        {
            if (GiftPanelOpen == open) return;
            if (giftPanel) giftPanel.SetActive(open);
            GiftPanelOpen = open;
            if (open)
            {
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
