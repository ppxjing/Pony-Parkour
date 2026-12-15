using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private string bubbleSender, bubbleSenderAvatar, loadedBubbleAvatar;
        private RectTransform bubbleCard;
        private Text bubbleSenderLabel, bubbleStatusLabel, bubbleInitial;
        private RawImage bubblePortrait;
        private UnityWebRequest bubbleAvatarRequest;
        private bool bubbleHudWasActive;

        private void BuildBubbleHud()
        {
            var card = new GameObject("Protection Bubble Sender", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(gameplay.transform, false);
            bubbleCard = (RectTransform)card.transform;
            Place(bubbleCard, -414, -182, 366, 74);
            var background = card.GetComponent<Image>();
            background.color = new Color(.12f, .09f, .26f, .9f);
            background.raycastTarget = false;

            var avatarPlate = new GameObject("Avatar Placeholder", typeof(RectTransform), typeof(Image));
            avatarPlate.transform.SetParent(bubbleCard, false);
            Place((RectTransform)avatarPlate.transform, -148, 0, 44, 44);
            avatarPlate.GetComponent<Image>().color = new Color(.38f, .49f, .8f, 1f);
            avatarPlate.GetComponent<Image>().raycastTarget = false;
            bubbleInitial = Instantiate(sideLabel, avatarPlate.transform);
            Place(bubbleInitial.rectTransform, 0, 0, 44, 44);
            bubbleInitial.fontSize = 24;
            bubbleInitial.alignment = TextAnchor.MiddleCenter;
            bubbleInitial.supportRichText = false;
            bubbleInitial.raycastTarget = false;
            bubblePortrait = Artwork(avatarPlate.transform, null, "Gift Sender Avatar");
            Place(bubblePortrait.rectTransform, 0, 0, 44, 44);
            bubblePortrait.enabled = false;

            bubbleSenderLabel = Instantiate(sideLabel, bubbleCard);
            bubbleStatusLabel = Instantiate(sideLabel, bubbleCard);
            Place(bubbleSenderLabel.rectTransform, 24, 13, 276, 24);
            Place(bubbleStatusLabel.rectTransform, 24, -12, 276, 24);
            foreach (var label in new[] { bubbleSenderLabel, bubbleStatusLabel })
            {
                label.alignment = TextAnchor.MiddleLeft;
                label.supportRichText = false;
                label.raycastTarget = false;
                label.fontSize = 16;
                label.resizeTextForBestFit = false;
                label.color = Color.white;
            }
            card.SetActive(false);
        }

        private void UpdateBubbleHud(bool playing)
        {
            bool active = arena.ProtectionSeconds > 0f || arena.BubbleFlightSeconds > 0f;
            bubbleCard.gameObject.SetActive(playing && active);
            if (!active)
            {
                if (bubbleHudWasActive) ClearBubbleAvatar();
                bubbleHudWasActive = false;
                return;
            }
            if (!playing) return;
            bubbleHudWasActive = true;

            string displayName = string.IsNullOrWhiteSpace(bubbleSender) ? "Viewer" :
                bubbleSender.Replace("\r", " ").Replace("\n", " ").Trim();
            if (displayName.Length > 22) displayName = displayName.Substring(0, 22) + "…";
            bubbleInitial.text = System.Globalization.StringInfo.GetNextTextElement(displayName).ToUpperInvariant();
            bubbleSenderLabel.text = displayName + "·  Bounce Bubble";
            bubbleStatusLabel.text = arena.TenBubbleFlight
                ? $"Fly {arena.BubbleFlightSeconds:0.0}s  Space/Q Up  Ctrl/E Down"
                : arena.BubbleFlightSeconds > 0f
                ? $"Bubble {arena.ProtectionSeconds:0.0}s · Zero G {arena.BubbleFlightSeconds:0.0}s · Swim where you look"
                : $"Bubble {arena.ProtectionSeconds:0.0}s  ·  Combo {arena.BubbleCombo}";

            if (loadedBubbleAvatar == bubbleSenderAvatar) return;
            ClearBubbleAvatar();
            loadedBubbleAvatar = bubbleSenderAvatar;
            if (System.Uri.TryCreate(loadedBubbleAvatar, System.UriKind.Absolute, out var uri) &&
                uri.Scheme == System.Uri.UriSchemeHttps)
                StartCoroutine(LoadBubbleAvatar(loadedBubbleAvatar));
        }

        private IEnumerator LoadBubbleAvatar(string url)
        {
            using var request = UnityWebRequestTexture.GetTexture(url, true);
            bubbleAvatarRequest = request;
            request.timeout = 6;
            yield return request.SendWebRequest();
            if (bubbleAvatarRequest != request) yield break;
            bubbleAvatarRequest = null;
            if (request.result != UnityWebRequest.Result.Success) yield break;
            bubblePortrait.texture = DownloadHandlerTexture.GetContent(request);
            bubblePortrait.enabled = true;
        }

        private void ClearBubbleAvatar()
        {
            bubbleAvatarRequest?.Abort();
            bubbleAvatarRequest = null;
            loadedBubbleAvatar = null;
            if (!bubblePortrait) return;
            if (bubblePortrait.texture) Destroy(bubblePortrait.texture);
            bubblePortrait.texture = null;
            bubblePortrait.enabled = false;
        }
    }
}

