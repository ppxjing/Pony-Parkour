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
        private string currentVideo, preparingVideo;
        private int presentedSlot = -1;
        private float handoffRetryAt;
        private (int slot, string name, string avatar) presentedGift;
        private bool endingShown, playingEnding;
        private Text endingCaption;
        private float previousScale, stalledSeconds;
        private long lastVideoFrame;
        private bool videoFinished, previousAudioPause;
        private readonly ToyGiftQueue.Lane<(int slot, string name, string avatar)> cinematicGifts = new();

        private void QueueCinematic(int slot, string name, string avatar)
        {
            cinematicGifts.Group(slot).AddLast((slot, name, avatar));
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
            giftVideo = root.AddComponent<VideoPlayer>();
            giftVideo.playOnAwake = false;
            giftVideo.isLooping = false;
            giftVideo.renderMode = VideoRenderMode.APIOnly;
            giftVideo.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            giftVideo.audioOutputMode = VideoAudioOutputMode.Direct;
            giftVideo.loopPointReached += _ => videoFinished = true;
            giftVideo.errorReceived += (_, message) =>
            {
                Debug.LogWarning($"Gift video {currentVideo ?? preparingVideo}: {message}");
                videoFinished = true;
            };
        }

        // Decode ahead while another control owns the camera. Keep the overlay hidden.
        private LinkedListNode<(int slot, string name, string avatar)> selectedShow;
        private float nextIntroAt;

        private LinkedListNode<(int slot, string name, string avatar)> NextPlayableShow()
        {
            // Scan price groups in priority order. Blocked shows retain their place.
            foreach (var group in cinematicGifts.Groups.Values)
                for (var node = group.First; node != null; node = node.Next)
                {
                    int slot = node.Value.slot;
                    if (reservedExclusive >= 0 && slot != reservedExclusive) continue;
                    if (arena.HoldFieldStarts && !Premium(slot)) continue;
                    if (Premium(slot) && (reservedExclusive != slot || HudEffectsBusy())) continue;
                    // Several L gifts may already be queued while the previous pushes are active.
                    if (PushLaneFull(System.Array.IndexOf(pushSlots, slot))) continue;
                    if (!arena.ConflictsWithGift(slot)) return node;
                }
            return null;
        }

        private void PrepareNextVideo(int slot)
        {
            string file = ToyGiftQueue.CinematicFile(slot);
            if (preparingVideo == file) return;
            if (!giftVideo) BuildVideoOverlay();
            videoFrame.gameObject.SetActive(false);
            videoFrame.transform.parent.gameObject.SetActive(true);
            giftVideo.Stop();
            preparingVideo = file;
            giftVideo.url = Application.streamingAssetsPath + "/" + file;
            giftVideo.Prepare();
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
            else
            {
                if (round.Status != RoundStatus.Playing || Time.timeScale <= 0) return false;
                if (presentedSlot >= 0)
                {
                    TryApplyPresentedGift();
                    return false;
                }
                if (cinematicGifts.Count == 0) return false;
                selectedShow = NextPlayableShow();
                if (selectedShow == null || Time.time < nextIntroAt)
                {
                    PrepareNextVideo(selectedShow?.Value.slot ?? cinematicGifts.Peek().slot);
                    return false;
                }
            }

            if (!giftVideo) BuildVideoOverlay();
            // Keep the blackout hidden until the decoder supplies its first frame.
            videoFrame.gameObject.SetActive(false);
            videoImage.enabled = false;
            videoFrame.transform.parent.gameObject.SetActive(true);
            playingEnding = isEnding;
            endingCaption.enabled = false;
            if (playingEnding)
            {
                currentVideo = won ? "Victory.mp4" : "Defeat.mp4";
                endingCaption.text = won ? "Finally off the clock!" : $"You owe me {SheepRound.StartingSheep} sheep. That's another 131 years on the job!";
            }
            else currentVideo = ToyGiftQueue.CinematicFile(selectedShow.Value.slot);
            previousScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            CinematicPlaying = true;
            Time.timeScale = 0;
            AudioListener.pause = true;
            lastVideoFrame = -1;
            stalledSeconds = 0;
            videoFinished = false;
            if (preparingVideo != currentVideo || !giftVideo.isPrepared)
            {
                giftVideo.Stop();
                giftVideo.url = Application.streamingAssetsPath + "/" + currentVideo;
            }
            preparingVideo = null;
            // Direct video audio bypasses the paused listener.
            giftVideo.SetDirectAudioVolume(0, AudioListener.volume * HunterOrPrey.HunterSettings.Effects);
            giftVideo.Play();
            return true;
        }

        private void StopGiftVideo()
        {
            if (currentVideo == null)
            {
                if (preparingVideo != null && giftVideo) giftVideo.Stop();
                preparingVideo = null;
                return;
            }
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

            // A stalled intro falls through to gameplay. The effect owns its own retry state.
            stalledSeconds += Time.unscaledDeltaTime;
            if (giftVideo.texture && giftVideo.frame >= 0)
            {
                if (giftVideo.frame != lastVideoFrame)
                {
                    stalledSeconds = 0;
                    lastVideoFrame = giftVideo.frame;
                }
                videoImage.texture = giftVideo.texture;
                if (!videoFrame.gameObject.activeSelf) videoFrame.gameObject.SetActive(true);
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
            // Pin the exact sender before a newly arrived higher priority show can overtake it.
            presentedGift = selectedShow.Value;
            cinematicGifts.Remove(selectedShow, presentedGift.slot);
            selectedShow = null;
            presentedSlot = presentedGift.slot;
            handoffRetryAt = 0;
            TryApplyPresentedGift();
        }

        private void TryApplyPresentedGift()
        {
            if (Time.unscaledTime < handoffRetryAt) return;
            handoffRetryAt = Time.unscaledTime + .1f;
            if (arena.ConflictsWithGift(presentedSlot)) return;
            int slot = presentedSlot;
            int lane = System.Array.IndexOf(pushSlots, slot);
            if (lane >= 0)
            {
                if (PushLaneFull(lane)) return;
                StartTimedPush(lane, presentedGift.name, presentedGift.avatar);
            }
            else if (slot == ToyGiftQueue.WakeSlot)
            {
                arena.WakeOwner(presentedGift.name, presentedGift.avatar);
                if (!arena.DiscoPlaying) return;
                // The stage distributes the full white-side push across the sheep landings.
#if UNITY_EDITOR
                executed[slot]++;
#endif
            }
            else
            {
                // Limit each train convoy to the arena's simultaneous train capacity.
                int limit = slot == 17 ? arena.FreeTrainLanes : 1;
                for (int i = 0; i < limit; i++)
                {
                    if (slot == ToyGiftQueue.ClawSlot) arena.QueueClaw();
                    else if (!arena.QueueSpectacleGift(slot, presentedGift.name, presentedGift.avatar)) return;
                    if (i + 1 == limit || cinematicGifts.WaitingAtPrice(slot) == 0) break;
                    var next = cinematicGifts.Group(slot).First;
                    presentedGift = next.Value;
                    cinematicGifts.Remove(next, slot);
                }
            }
            if (Premium(slot)) ExclusiveStarted(slot);
            presentedGift = default;
            presentedSlot = -1;
            nextIntroAt = Time.time + 1f;
        }
    }
}
