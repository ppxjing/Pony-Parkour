using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private VideoPlayer giftVideo;
        private RawImage videoFrame, videoImage;
        private string currentVideo, pendingVideo;
        private float videoAge;
        private bool videoFinished, videoPaused;

        // Two supported clips. Coalesce combos while keeping the other gift in line.
        private void QueueGiftVideo(string file)
        {
            if (currentVideo == file || pendingVideo == file) return;
            if (currentVideo != null) pendingVideo = file;
            else StartGiftVideo(file);
        }

        private void StartGiftVideo(string file)
        {
            if (!giftVideo)
            {
                // Keep the inset visible when the claw camera hides the normal HUD.
                videoFrame = Artwork(gameplay.transform.parent, Texture2D.whiteTexture, "Gift video");
                videoFrame.transform.SetSiblingIndex(gameplay.transform.GetSiblingIndex());
                videoFrame.color = new Color32(255, 211, 100, 255);
                videoImage = Artwork(videoFrame.transform, null, "Picture");
                Place(videoImage.rectTransform, 0, 0, 352, 198);
                giftVideo = videoFrame.gameObject.AddComponent<VideoPlayer>();
                giftVideo.playOnAwake = false;
                giftVideo.renderMode = VideoRenderMode.APIOnly;
                giftVideo.audioOutputMode = VideoAudioOutputMode.None;
                giftVideo.loopPointReached += _ => videoFinished = true;
                giftVideo.errorReceived += (_, message) =>
                {
                    Debug.LogWarning($"Gift video {currentVideo}: {message}");
                    videoFinished = true;
                };
            }
            currentVideo = file;
            videoAge = 0;
            videoFinished = videoPaused = false;
            videoFrame.enabled = videoImage.enabled = false;
            giftVideo.url = Application.streamingAssetsPath + "/" + file;
            giftVideo.Play();
        }

        private void UpdateGiftVideo(SheepRound round)
        {
            if (currentVideo == null) return;
            bool paused = round.Status == RoundStatus.Paused || Time.timeScale == 0;
            if (round.IsComplete || videoFinished || videoAge > 10f)
            {
                giftVideo.Stop();
                videoImage.texture = null;
                videoFrame.enabled = videoImage.enabled = false;
                currentVideo = null;
                if (!round.IsComplete && pendingVideo != null) StartGiftVideo(pendingVideo);
                pendingVideo = null;
                return;
            }
            if (paused != videoPaused)
            {
                if (paused) giftVideo.Pause();
                else giftVideo.Play();
                videoPaused = paused;
            }
            if (paused) return;
            videoAge += Time.unscaledDeltaTime;
            if (!giftVideo.texture || giftVideo.frame < 0) return;
            videoImage.texture = giftVideo.texture;
            videoFrame.enabled = videoImage.enabled = true;
            var rect = videoFrame.rectTransform;
            var viewport = ((RectTransform)rect.parent).rect;
            float scale = Mathf.Min(1f, viewport.width / 1100f);
            float fade = Mathf.Clamp01((float)giftVideo.time * 7f);
            if (giftVideo.length > 0)
                fade = Mathf.Min(fade, Mathf.Clamp01((float)(giftVideo.length - giftVideo.time) * 5f));
            Place(rect, -viewport.width * .5f + 202 * scale, 0, 360, 206);
            rect.localScale = Vector3.one * scale * (.94f + .06f * fade);
            videoFrame.canvasRenderer.SetAlpha(fade);
            videoImage.canvasRenderer.SetAlpha(fade);
        }
    }
}
