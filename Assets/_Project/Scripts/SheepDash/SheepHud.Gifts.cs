using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private readonly ToyGiftQueue giftQueue = new ToyGiftQueue();
        private readonly Text[] giftLabels = new Text[ToyGiftQueue.Commands.Length];
        private CursorLockMode previousLock;
        private bool previousVisibility;
        public static bool GiftPanelOpen { get; private set; }
        public bool ReceiveGift(string instruction, int count) => giftQueue.Enqueue(instruction, count);

        private void BuildGiftPanel()
        {
            var panel = (RectTransform)giftPanel.transform;
            Place(panel, 0, -25, 780, 350);
            var title = panel.GetComponentInChildren<Text>(true);
            title.text = "Gifts     ·     F8 / T to close     ·     Ctrl for ×10";
            title.fontSize = 22;
            Place(title.rectTransform, 0, 145, 760, 44);
            for (int i = 0; i < giftLabels.Length; i++)
            {
                int slot = i;
                var tile = new GameObject("Gift " + (i + 1), typeof(RectTransform), typeof(Image), typeof(Button));
                tile.transform.SetParent(panel, false);
                Place((RectTransform)tile.transform, (i % 5 - 2) * 150, 86 - i / 5 * 68, 142, 60);
                tile.GetComponent<Image>().color = new Color(.25f, .18f, .32f, .95f);
                tile.GetComponent<Button>().onClick.AddListener(() => PreviewGift(slot));
                var label = Instantiate(title, tile.transform);
                label.fontSize = 17;
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                Place(label.rectTransform, 0, 0, 138, 58);
                giftLabels[i] = label;
            }
            giftPanel.SetActive(false);
        }

        private void RefreshGiftLabels()
        {
            for (int i = 0; i < giftLabels.Length; i++)
            {
                string shortcut = (i >= 10 ? "Shift+" : "") + ((i + 1) % 10);
                giftLabels[i].text = $"Gift {i + 1:00}   ×{giftQueue.Counts[i]}\n[{shortcut}]";
            }
        }

        private void PreviewGift(int slot) => ReceiveGift(ToyGiftQueue.Commands[slot],
            Keyboard.current != null && Keyboard.current.ctrlKey.isPressed ? 10 : 1);

        private void UpdateGiftInput(Keyboard keyboard, RoundStatus status)
        {
            if (status != RoundStatus.Playing) return;
            if (keyboard.tKey.wasPressedThisFrame || keyboard.f8Key.wasPressedThisFrame)
                ShowGiftPanel(!giftPanel.activeSelf);
            if (!giftPanel.activeSelf) return;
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
            giftPanel.SetActive(open);
            GiftPanelOpen = open;
            if (open)
            {
                previousLock = Cursor.lockState;
                previousVisibility = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RefreshGiftLabels();
            }
            else
            {
                Cursor.lockState = previousLock;
                Cursor.visible = previousVisibility;
            }
        }

        private void OnDisable()
        {
            if (GiftPanelOpen && giftPanel && giftPanel.activeSelf) ShowGiftPanel(false);
        }
    }
}
