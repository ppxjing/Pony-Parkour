using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private RectTransform countdownRoot;
        private Text digit, verdict, appeal;
        private Canvas settlementCounter;
        private RawImage settlementShade;
        private Text settlementScore;
        private Material countdownInk;
        private AudioSource countdownAudio;
        private AudioClip countdownSlam;
        private int struckSecond, visibleSecond;
        private static string FullCountdownRule => GameLanguage.T("Countdown stops below {0} sheep");
        private bool fullFlock;
        private Vector2? likePositionBeforeCountdown;
        private const float Landing = .13f;

        private void BuildCountdown()
        {
            var layer = Artwork(gameplay.transform.parent, Texture2D.whiteTexture, "Settlement countdown");
            countdownRoot = layer.rectTransform;
            countdownRoot.anchorMin = Vector2.zero;
            countdownRoot.anchorMax = Vector2.one;
            countdownRoot.offsetMin = countdownRoot.offsetMax = Vector2.zero;
            var canvas = layer.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 110;
            countdownInk = new Material(Resources.Load<Shader>("ToyDash/Settlement"));
            layer.material = countdownInk;

            Text Type(string caption, int size, int stroke)
            {
                var text = BoardLabel(countdownRoot, caption, 0, 0, 440, size * 2, size);
                text.resizeTextForBestFit = false;
                text.fontStyle = FontStyle.Bold;
                var edge = text.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color32(4, 26, 26, 255);
                edge.effectDistance = new Vector2(stroke, -stroke);
                return text;
            }
            digit = Type("10", 140, 2);
            digit.alignByGeometry = true;
            digit.gameObject.name = "Countdown digit";
            digit.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -13);
            verdict = Type("", 36, 2);
            appeal = Type("", 30, 2);
            // RTL strings arrive in visual order. Keep them on one line so wrapping cannot reverse the lines.
            appeal.rectTransform.sizeDelta = GameLanguage.RightToLeft
                ? new Vector2(1140, 50) : new Vector2(1000, 90);
            verdict.font = appeal.font = countFont;
            GameLanguage.Fit(verdict);
            GameLanguage.Fit(appeal);
            appeal.color = Color.white;
            // Keep the live counter dock and its safe-area positioning above the dimmer.
            var row = score.transform.parent;
            settlementCounter = row.gameObject.AddComponent<Canvas>();
            settlementShade = clockView.CreateSettlementShade();
            settlementScore = BoardLabel(row, "", -6, 13, 144, 76, 66);
            settlementScore.gameObject.name = "Settlement sheep count";
            settlementScore.alignByGeometry = true;
            settlementScore.fontStyle = FontStyle.Bold;
            var stroke = settlementScore.gameObject.AddComponent<Outline>();
            stroke.effectColor = new Color32(4, 26, 26, 255);
            stroke.effectDistance = new Vector2(3, -3);

            countdownAudio = layer.gameObject.AddComponent<AudioSource>();
            countdownAudio.playOnAwake = false;
            countdownAudio.clip = countdownSlam = MakeCountdownSlam();
        }

        // A descending drum, a short crack and two detuned metallic tails.
        private static AudioClip MakeCountdownSlam()
        {
            const int rate = 32000;
            float[] samples = new float[rate * 4 / 5];
            var noise = new System.Random(184);
            const float tau = 2 * Mathf.PI;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float phase = tau * (53 * t + 3.3f * (1 - Mathf.Exp(-45 * t)));
                float body = (.55f * Mathf.Sin(phase) + .21f * Mathf.Sin(phase * 2)) * Mathf.Exp(-6 * t);
                float ring = .105f * (Mathf.Sin(tau * 220 * t) + Mathf.Sin(tau * 227 * t)
                    + .6f * Mathf.Sin(tau * 447 * t)) * Mathf.Exp(-4.8f * t);
                float crack = ((float)noise.NextDouble() - .5f) * .72f * Mathf.Exp(-33 * t);
                samples[i] = Mathf.Clamp(body + ring + crack, -.98f, .98f) *
                    Mathf.Clamp01(t * 800) * Mathf.Clamp01((.8f - t) * 16);
            }
            var clip = AudioClip.Create("Countdown slam", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void LateUpdate()
        {
            if (!arena) return;
            var round = arena.Round;
            UpdateMonument(arena.MonumentView);
            float remaining = round.SettlementRemaining;
            // Sample again after Update so a live gift received on the last frame
            // can protect the clock before the arena advances it in LateUpdate.
            arena.SettlementHudBusy = remaining > 0 && (CinematicPlaying || presentedSlot >= 0 ||
                cinematicGifts.Count > 0 || giftQueue.HasPending ||
                waitingMachines.Count > 0 || pendingLikeBoxes > 0 || (skyLayer && skyLayer.gameObject.activeSelf) ||
                HudEffectsBusy(giftsOnly: true));
            bool blocked = arena.SettlementBlocked;
            if (blocked) round.InterruptSettlement();
            bool visible = remaining > 0 && round.Status == RoundStatus.Playing &&
                !CinematicPlaying && Time.timeScale > 0 && !blocked;
            LiveMetrics.Current?.CountdownHud(round, visible, Time.realtimeSinceStartupAsDouble);
            if (!visible)
            {
                if (countdownRoot && countdownRoot.gameObject.activeSelf) SetSettlementVisible(false);
                if (remaining <= 0 || blocked) struckSecond = 0;
                return;
            }
            if (!countdownRoot || !countdownRoot.gameObject.activeSelf) SetSettlementVisible(true);
            DrawSettlement(remaining, round.SheepCount >= SheepRound.MaxSheep,
                presentedSlot < 0 && !arena.MiniGame && !arena.PremiumActive);
        }

        private void SetSettlementVisible(bool visible)
        {
            if (!countdownRoot) BuildCountdown();
            if (likePanel)
            {
                if (visible) likePositionBeforeCountdown ??= likePanel.anchoredPosition;
                else if (likePositionBeforeCountdown.HasValue)
                {
                    likePanel.anchoredPosition = likePositionBeforeCountdown.Value;
                    likePositionBeforeCountdown = null;
                }
            }
            countdownRoot.gameObject.SetActive(visible);
            settlementCounter.overrideSorting = visible;
            if (visible) settlementCounter.sortingOrder = countdownRoot.GetComponent<Canvas>().sortingOrder + 1;
            settlementShade.enabled = settlementScore.enabled = visible;
            score.enabled = !visible;
            if (clockView) clockView.commentCommand.transform.parent.gameObject.SetActive(!visible);
        }

        private void DrawSettlement(float remaining, bool full, bool available)
        {
            int seconds = Mathf.CeilToInt(remaining);
            if (fullFlock != full || seconds > visibleSecond || verdict.text.Length == 0)
            {
                fullFlock = full;
                struckSecond = 0;
                verdict.text = full ? GameLanguage.T("Victory countdown") : GameLanguage.T("Defeat countdown");
                verdict.color = full ? new Color32(255,225,95,255) : new Color32(255,109,83,255);
            }
            settlementScore.font = score.font;
            settlementScore.text = score.text;
            settlementScore.color = verdict.color;
            // A counter accepted before expiry gets time to finish even in the final second.
            appeal.text = available
                ? (full ? GameLanguage.T("Send Random Sheep Loss to prevent victory") : GameLanguage.T("Send Party Sheep Overload to add sheep and avoid defeat"))
                : (full ? FullCountdownRule : GameLanguage.T("Catch one sheep to stop the countdown"));
            float age = seconds - remaining;
            float after = Mathf.Max(0, age - Landing);
            bool urgent = seconds <= 3;
            if (age >= Landing && struckSecond != seconds)
            {
                struckSecond = seconds;
                countdownAudio.volume = HunterOrPrey.HunterSettings.Effects * (urgent ? 1f : .82f);
                countdownAudio.pitch = urgent ? .86f + .04f * seconds : 1.04f;
                countdownAudio.Play();
            }
            float fall = Mathf.Clamp01(age / Landing);
            float punch = Mathf.Exp(-after * 11);
            float squash = punch * Mathf.Cos(after * 36) * fall;
            float scale = Mathf.Min(countdownRoot.rect.height / 720, countdownRoot.rect.width / 1280);
            // Keep the like counter clear of the two-line gift appeal on portrait canvases.
            if (likePanel && likePositionBeforeCountdown.HasValue)
                likePanel.anchoredPosition = likePositionBeforeCountdown.Value +
                    (countdownRoot.rect.height > countdownRoot.rect.width ? Vector2.down * 110f : Vector2.zero);
            float settle = Mathf.SmoothStep(0, 1, (after - .16f) / .48f);
            float zoom = (urgent ? .86f : .76f) * (1.27f - .27f * fall) * (1 - .57f * settle);
            if (visibleSecond != seconds) { visibleSecond = seconds; digit.text = seconds.ToString(); }
            digit.color = Color.Lerp(Color.white, verdict.color, 1 - punch);
            digit.rectTransform.localScale = scale * zoom * new Vector3(1 + .16f * squash, 1 - .23f * squash, 1);
            digit.rectTransform.anchoredPosition = scale * new Vector2(
                0, 12 * (1 - fall));
            verdict.rectTransform.anchoredPosition = scale * new Vector2(0, 174);
            appeal.rectTransform.anchoredPosition = scale * new Vector2(0, -229);
            verdict.rectTransform.localScale = appeal.rectTransform.localScale = Vector3.one * (.5f * scale);
            countdownInk.SetVector("_Beat", new Vector4(age, remaining / SheepRound.SettlementSeconds,
                full ? 1 : 0, urgent ? 1 : 0));
        }
    }
}
