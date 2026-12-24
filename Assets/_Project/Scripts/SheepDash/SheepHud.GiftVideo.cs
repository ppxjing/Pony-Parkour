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
        private Receipt movieReceipt;
        private string currentVideo, preparingVideo;
        private int presentedSlot = -1;
        private float handoffRetryAt;
        private sealed class GiftShow
        {
            public int slot, combo;
            public string name, avatar;
            // Only milestone videos repeat. Their gifts settle independently.
            public int videosOnly, sourceSlot;
        }
        private GiftShow presentedGift;
        private bool endingShown, playingEnding, previousSkipOnDrop;
        private RenderTexture endingStill;
        private RawImage endingBackdrop;

        // Stop releases the decoder's texture. Keep a GPU copy for the results screen.
        private void SaveEndingFrame(VideoPlayer player)
        {
            if (!playingEnding || currentVideo == null || endingStill || !player.texture) return;
            var source = player.texture;
            endingStill = new RenderTexture(source.width, source.height, 0);
            var previous = RenderTexture.active;
            Graphics.Blit(source, endingStill);
            RenderTexture.active = previous;
        }

        private void ShowEndingFrame(bool won)
        {
            if (!endingStill) return;
            endingBackdrop = Artwork(results.transform.parent, Texture2D.blackTexture, "Ending backdrop");
            var rect = endingBackdrop.rectTransform;
            rect.SetSiblingIndex(results.transform.GetSiblingIndex());
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var still = Artwork(rect, null, "Final video frame");
            still.texture = endingStill;
            var fit = still.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = (float)endingStill.width / endingStill.height;
            fit.aspectMode = won ? AspectRatioFitter.AspectMode.FitInParent : AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        private void ReleaseEndingFrame()
        {
            if (endingBackdrop)
            {
                endingBackdrop.gameObject.SetActive(false);
                Destroy(endingBackdrop.gameObject);
            }
            if (endingStill) Destroy(endingStill);
            endingBackdrop = null;
            endingStill = null;
        }
        private Text endingCaption;
        private float previousScale, stalledSeconds;
        private long lastVideoFrame;
        private bool videoFinished, previousAudioPause;
        private readonly ToyGiftQueue.Lane<GiftShow> cinematicGifts = new();
        private const int FlockVideoCombo = 100;

        // Use only this TT interaction's quantity, before queue merging or tier conversion.
        // L already owns one intro per copy.
        private void QueueFlockComboVideos(int slot, int count, string name)
        {
            if (count < FlockVideoCombo) return;
            int movieSlot = slot switch
            {
                5 or 11 => 15,
                6 or 12 => 16,
                _ => -1
            };
            if (movieSlot < 0) return;
            giftQueue.EnqueueIntros(movieSlot, slot, count / FlockVideoCombo, name);
        }

        private void StageIntro(int slot, int source, string name) =>
            cinematicGifts.Group(slot).AddLast(new GiftShow {
                slot = slot, sourceSlot = source, name = name, videosOnly = 1
            });

        private void QueueCinematic(int slot, string name, string avatar)
        {
            cinematicGifts.Group(slot).AddLast(new GiftShow { slot = slot, name = name, avatar = avatar, combo = giftQueue.DispatchCombo });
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
            movieReceipt = CreateVideoReceipt(videoFrame.rectTransform);
            movieReceipt.root.anchorMin = movieReceipt.root.anchorMax = new Vector2(.5f, .88f);
            movieReceipt.root.anchoredPosition = Vector2.zero;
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
            giftVideo.loopPointReached += player =>
            {
                SaveEndingFrame(player);
                videoFinished = true;
            };
            giftVideo.errorReceived += (_, message) =>
            {
                LiveMetrics.Current?.VideoError();
                Debug.LogWarning($"Gift video {currentVideo ?? preparingVideo}: {message}");
                videoFinished = true;
            };
        }

        // Decode ahead while another control owns the camera. Keep the overlay hidden.
        private LinkedListNode<GiftShow> selectedShow;
        private float nextLegacyIntroAt;

        private LinkedListNode<GiftShow> NextPlayableShow()
        {
            var node = plannedShow;
            if (node == null || node.List == null) return null;
            int slot = node.Value.slot;
            if (Premium(slot) && (reservedExclusive != slot || HudEffectsBusy(giftsOnly: true))) return null;
            if (node.Value.videosOnly == 0 && PushLaneFull(System.Array.IndexOf(pushSlots, slot))) return null;
            return arena.ConflictsWithGift(slot) ? null : node;
        }

        private void PrepareNextVideo(int slot)
        {
            string file = ToyGiftQueue.CinematicFile(slot);
            if (file == null || preparingVideo == file || MissingMarchIntro(slot)) return;
            if (!giftVideo) BuildVideoOverlay();
            videoFrame.gameObject.SetActive(false);
            videoFrame.transform.parent.gameObject.SetActive(true);
            giftVideo.Stop();
            preparingVideo = file;
            giftVideo.url = Application.streamingAssetsPath + "/" + file;
            giftVideo.Prepare();
        }

        private static bool MissingMarchIntro(int slot) => slot == 19 &&
            !System.IO.File.Exists(System.IO.Path.Combine(Application.streamingAssetsPath,ToyGiftQueue.CinematicFile(slot)));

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
                if (selectedShow == null || (!Premium(selectedShow.Value.slot) && Time.time < nextLegacyIntroAt))
                {
                    PrepareNextVideo(selectedShow?.Value.slot ?? cinematicGifts.Peek().slot);
                    return false;
                }
            }

            if (!isEnding)
            {
                MarkServed(selectedShow.Value.slot);
                if (MissingMarchIntro(selectedShow.Value.slot))
                {
                    FinishGiftShow();
                    return false;
                }
            }
            if (!giftVideo) BuildVideoOverlay();
            // Keep the blackout hidden until the decoder supplies its first frame.
            videoFrame.gameObject.SetActive(false);
            videoImage.enabled = false;
            videoFrame.transform.parent.gameObject.SetActive(true);
            playingEnding = isEnding;
            if (isEnding)
            {
                previousSkipOnDrop = giftVideo.skipOnDrop;
                giftVideo.skipOnDrop = false;
            }
            endingCaption.enabled = false;
            if (playingEnding)
            {
                currentVideo = won ? "Victory.mp4" : "Defeat.mp4";
                endingCaption.text = won ? GameLanguage.T("Finally off the clock!") : string.Empty;
            }
            else
            {
                var show = selectedShow.Value;
                currentVideo = ToyGiftQueue.CinematicFile(show.slot);
                if (show.videosOnly > 0)
                    ShowReceipt(movieReceipt, show.sourceSlot, null, show.name, 0);
                else
                {
                    var notice = playback[show.slot]?.First?.Value;
                    ShowReceipt(movieReceipt, show.slot, notice?.count > 1 ? notice.count : null, show.name, 0, (notice?.started ?? 0) + 1);
                }
            }
            movieReceipt.root.gameObject.SetActive(!playingEnding);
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
            if (giftVideo && playingEnding) giftVideo.skipOnDrop = previousSkipOnDrop;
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
                if (!playingEnding)
                    movieReceipt.root.localScale = Vector3.one * Mathf.Min(viewport.width / 460f, viewport.height / 740f);
                if (playingEnding && endingCaption.text.Length > 0)
                {
                    int size = Mathf.Clamp(Mathf.RoundToInt(viewport.height * .055f), 18, 112);
                    endingCaption.resizeTextMaxSize = size;
                    endingCaption.fontSize = size;
                    endingCaption.enabled = giftVideo.time >= .4;
                }
                float aspect = (float)giftVideo.texture.width / giftVideo.texture.height;
                // Keep the whole victory shot visible even in a portrait stream.
                float width = playingEnding && round.Status == RoundStatus.Cleared
                    ? Mathf.Min(viewport.width, viewport.height * aspect)
                    : Mathf.Max(viewport.width, viewport.height * aspect);
                Place(videoImage.rectTransform, 0, 0, width, width / aspect);
            }
            if (!videoFinished && stalledSeconds < 8f) return;
            if (!videoFinished) LiveMetrics.Current?.VideoError();
            if (!videoFinished) Debug.LogWarning($"Gift video stalled: {currentVideo}");
            if (playingEnding)
            {
                if (videoImage.enabled) SaveEndingFrame(giftVideo);
                ShowEndingFrame(round.Status == RoundStatus.Cleared);
            }
            StopGiftVideo();

            if (playingEnding) return;
            FinishGiftShow();
        }

        private void FinishGiftShow()
        {
            var show = selectedShow.Value;
            if (show.videosOnly > 0)
            {
                if (--show.videosOnly == 0) cinematicGifts.Remove(selectedShow, show.slot);
                selectedShow = null;
                nextLegacyIntroAt = Time.time + 1f;
                return;
            }
            // Pin the exact sender before a newly arrived higher priority show can overtake it.
            presentedGift = selectedShow.Value;
            cinematicGifts.Remove(selectedShow, presentedGift.slot);
            AdvanceReceipt(presentedGift.slot, 1);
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
                StartTimedPush(lane, presentedGift.name, presentedGift.avatar, presentedGift.combo);
            }
            else if (slot == ToyGiftQueue.CreatorSlot)
            {
                arena.BeginCreator(presentedGift.name, presentedGift.avatar);
                LiveMetrics.Current?.Started(slot, 1);
#if UNITY_EDITOR
                executed[slot]++;
#endif
            }
            else if (slot == ToyGiftQueue.WakeSlot)
            {
                arena.WakeOwner(presentedGift.name);
                if (!arena.DiscoPlaying) return;
                LiveMetrics.Current?.Started(ToyGiftQueue.WakeSlot);
                // The stage distributes the full white-side push across the sheep landings.
#if UNITY_EDITOR
                executed[slot]++;
#endif
            }
            else if (slot == ToyGiftQueue.ClawSlot) arena.QueueClaw();
            // Each train ticket owns its own intro and three locomotives.
            else if (!arena.QueueSpectacleGift(slot, presentedGift.name, presentedGift.avatar)) return;
            if (Premium(slot)) ExclusiveStarted(slot);
            presentedGift = default;
            presentedSlot = -1;
            nextLegacyIntroAt = Time.time + 1f;
        }
    }
}
