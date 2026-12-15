using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        public static bool CinematicPlaying { get; private set; }
        private VideoPlayer giftVideo;
        private RawImage videoFrame, videoImage;
        private string currentVideo;
        private bool endingShown, playingEnding;
        private Text endingCaption;
        private float previousScale, stalledSeconds;
        private long lastVideoFrame;
        private bool videoFinished, previousAudioPause;
        private readonly Queue<(int slot, string name, string avatar)> cinematicGifts = new();

        private static string CinematicFile(int slot) => slot switch
        {
            17 => "ToyTrain.mp4",
            19 => "OwnerFoot.mp4",
            ToyGiftQueue.ClawSlot => "ClawMachine.mp4",
            ToyGiftQueue.WakeSlot => "WakeOwner.mp4",
            _ => null
        };

        private void QueueCinematic(int slot, string name, string avatar)
        {
            cinematicGifts.Enqueue((slot, name, avatar));
        }

        private void BuildVideoOverlay()
        {
            var root = new GameObject("Full screen gift", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            videoFrame = Artwork(root.transform, Texture2D.whiteTexture, "Blackout");
            videoFrame.rectTransform.anchorMin = Vector2.zero;
            videoFrame.rectTransform.anchorMax = Vector2.one;
            videoFrame.rectTransform.sizeDelta = Vector2.zero;
            videoFrame.color = Color.black;
            videoFrame.raycastTarget = true;
            videoImage = Artwork(videoFrame.transform, null, "Movie");
            endingCaption = new GameObject("Ending caption", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            var rect = endingCaption.rectTransform;
            rect.SetParent(videoFrame.transform, false);
            rect.anchorMin = new Vector2(.05f, .07f);
            rect.anchorMax = new Vector2(.95f, .18f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            endingCaption.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 48);
            endingCaption.fontStyle = FontStyle.Bold;
            endingCaption.alignment = TextAnchor.MiddleCenter;
            endingCaption.resizeTextForBestFit = true;
            endingCaption.resizeTextMinSize = 10;
            endingCaption.raycastTarget = false;
            var outline = endingCaption.GetComponent<Outline>();
            outline.effectColor = new Color(.12f, .06f, .1f, 1);
            outline.effectDistance = new Vector2(3, -3);
            giftVideo = videoFrame.gameObject.AddComponent<VideoPlayer>();
            giftVideo.playOnAwake = false;
            giftVideo.isLooping = false;
            giftVideo.renderMode = VideoRenderMode.APIOnly;
            giftVideo.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            giftVideo.audioOutputMode = VideoAudioOutputMode.Direct;
            giftVideo.loopPointReached += _ => videoFinished = true;
            giftVideo.errorReceived += (_, message) =>
            {
                Debug.LogWarning($"Gift video {currentVideo}: {message}");
                videoFinished = true;
            };
        }

        private bool BeginCinematic(SheepRound round)
        {
            bool won = round.Status == RoundStatus.Cleared;
            bool isEnding = won || round.Status == RoundStatus.Failed;
            if (isEnding)
            {
                if (endingShown) return false;
                endingShown = true;
            }
            else if (cinematicGifts.Count == 0 || round.Status != RoundStatus.Playing ||
                Time.timeScale <= 0 || arena.CinematicEffectBusy) return false;

            if (!giftVideo) BuildVideoOverlay();
            videoImage.enabled = false;
            videoFrame.transform.parent.gameObject.SetActive(true);
            playingEnding = isEnding;
            endingCaption.enabled = false;
            if (playingEnding)
            {
                currentVideo = won ? "Victory.mp4" : "Defeat.mp4";
                endingCaption.text = won ? "终于下班了" : $"欠了我{SheepRound.StartingSheep}只羊，你还需要给我打131年的工";
            }
            else currentVideo = CinematicFile(cinematicGifts.Peek().slot);
            previousScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            CinematicPlaying = true;
            Time.timeScale = 0;
            AudioListener.pause = true;
            lastVideoFrame = -1;
            stalledSeconds = 0;
            videoFinished = false;
            giftVideo.url = Application.streamingAssetsPath + "/" + currentVideo;
            // Direct video audio bypasses the paused listener.
            giftVideo.SetDirectAudioVolume(0, AudioListener.volume * HunterOrPrey.HunterSettings.Effects);
            giftVideo.Play();
            return true;
        }

        private void StopGiftVideo()
        {
            if (currentVideo == null) return;
            currentVideo = null;
            Time.timeScale = previousScale;
            AudioListener.pause = previousAudioPause;
            CinematicPlaying = false;
            // A RawImage without a texture renders solid white. Hide it before releasing the frame.
            if (videoImage) videoImage.enabled = false;
            if (videoFrame) videoFrame.transform.parent.gameObject.SetActive(false);
            if (giftVideo) giftVideo.Stop();
            if (videoImage) videoImage.texture = null;
        }

        private void UpdateGiftVideo(SheepRound round)
        {
            if (playingEnding ? !round.IsComplete : round.Status != RoundStatus.Playing)
            {
                StopGiftVideo();
                return;
            }

            // A missing file or stalled decoder must not freeze the round or consume the gift.
            stalledSeconds += Time.unscaledDeltaTime;
            if (giftVideo.texture && giftVideo.frame >= 0)
            {
                if (giftVideo.frame != lastVideoFrame)
                {
                    stalledSeconds = 0;
                    lastVideoFrame = giftVideo.frame;
                }
                videoImage.texture = giftVideo.texture;
                videoImage.enabled = true;
                var viewport = videoFrame.rectTransform.rect;
                if (playingEnding)
                {
                    int size = Mathf.Clamp(Mathf.RoundToInt(viewport.height * .055f), 18, 112);
                    endingCaption.resizeTextMaxSize = size;
                    endingCaption.fontSize = size;
                    endingCaption.enabled = giftVideo.time >= .4;
                }
                float aspect = (float)giftVideo.texture.width / giftVideo.texture.height;
                // Cover the entire viewport, cropping symmetrically instead of stretching.
                float width = Mathf.Max(viewport.width, viewport.height * aspect);
                Place(videoImage.rectTransform, 0, 0, width, width / aspect);
            }
            if (!videoFinished && stalledSeconds < 8f) return;
            if (!videoFinished) Debug.LogWarning($"Gift video stalled: {currentVideo}");
            StopGiftVideo();

            if (playingEnding) return;
            // One introduction per contiguous combo, retaining each credit and sender.
            int slot = cinematicGifts.Peek().slot;
            do
            {
                var gift = cinematicGifts.Dequeue();
                if (slot == ToyGiftQueue.ClawSlot) arena.QueueClaw();
                else if (slot == ToyGiftQueue.WakeSlot)
                {
                    if (arena.DiscoPlaying) continue;
                    arena.WakeOwner(gift.name, gift.avatar);
#if UNITY_EDITOR
                    if (arena.DiscoPlaying) executed[slot]++;
#endif
                }
                else arena.QueueSpectacleGift(slot, gift.name, gift.avatar);
            }
            while (cinematicGifts.Count > 0 && cinematicGifts.Peek().slot == slot);
        }
    }
}
