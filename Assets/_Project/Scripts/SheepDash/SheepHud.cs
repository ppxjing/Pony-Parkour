using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud : MonoBehaviour
    {
        [SerializeField] private SheepArena arena;
        [SerializeField] private GameObject setup, gameplay, pause, endConfirmation, results;
#if UNITY_EDITOR
        [SerializeField] private GameObject giftPanel;
#endif
        [SerializeField] private InputField firstScore;
        [SerializeField] private Text setupError, score, sideLabel, warning, combo, catchRanks, chaseRanks, result;
        [SerializeField] private Slider polarity, comboTimer;
        [SerializeField] private Text setupSide, pauseScore;
        [SerializeField] private Button catchMode, chaseMode;
        private static readonly Color Plum = new Color32(77, 29, 62, 255);
        private RawImage startArt;
        private RawImage catchSelection, chaseSelection;
        private Text movementHint;
        private RawImage movementPlate;
        private Texture2D chaseTutorial, catchTutorial;
        private bool starting;
        
        private Polarity startSide = Polarity.Catch;
        private bool ending, configuring = true;
        private int displayedGiftVersion = -1;
        private Color scoreColor;
        private Vector3 scoreScale;
        private Slider startPosition;

        private void Awake()
        {
#if UNITY_EDITOR
            BuildGiftPanel();
#endif
            BuildMeter();
            BuildLikeBox();
            BuildBubbleHud();
            BuildAudienceEffects();
            BuildSlotMachines();
            var hudRect = (RectTransform)gameplay.transform;
            var scaler = hudRect.GetComponentInParent<CanvasScaler>(true);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            hudRect.anchorMin = hudRect.anchorMax = new Vector2(.5f, 1f);
            hudRect.anchoredPosition = new Vector2(0f, -hudRect.rect.height * (1f - hudRect.pivot.y));

            scoreColor = score.color;
            scoreScale = score.rectTransform.localScale;
            catchMode ??= (setup.transform.Find("Catch") ?? setup.transform.Find("Catch Sheep"))?.GetComponent<Button>();
            chaseMode ??= (setup.transform.Find("Chase") ?? setup.transform.Find("Run Away"))?.GetComponent<Button>();
            if (catchMode == null || chaseMode == null)
                return;

            BuildRoundBriefing();
            RefreshModeSelection();
        }

        private void BuildRoundBriefing()
        {
            var panel = (RectTransform)setup.transform;
            Place(panel, 0, 0, 1280, 720);
            panel.localScale = Vector3.one * .72f;
            foreach (Transform child in panel)
                child.gameObject.SetActive(false);
            setup.GetComponent<Image>().enabled = false;
            var texture = Resources.Load<Texture2D>("RoundMenu");
            var background = Artwork(panel, texture, "Opening artwork");
            Place(background.rectTransform, 0, 0, 1280, 720);
            background.transform.SetAsFirstSibling();
            ActivateButton(chaseMode, 201, 257, 626, 323);
            ActivateButton(catchMode, 846, 257, 626, 323);
            catchSelection = SelectedCard(catchMode, texture, 846);
            chaseSelection = SelectedCard(chaseMode, texture, 201);
            chaseSelection.material.SetColor("_BorderColor", new Color(.88f,.15f,.19f));
            var startButton = panel.Find("Start Round").GetComponent<Button>();
            ActivateButton(startButton, 526, 790, 619, 113);
            startArt = Artwork(startButton.transform, Resources.Load<Texture2D>("RoundStartButton"), "Start button face");
            startArt.rectTransform.anchorMin = Vector2.zero;
            startArt.rectTransform.anchorMax = Vector2.one;
            startArt.rectTransform.offsetMin = startArt.rectTransform.offsetMax = Vector2.zero;
            startButton.targetGraphic = startArt;
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.67f, .74f, .62f);
            colors.fadeDuration = 0;
            startButton.colors = colors;
            startButton.transition = Selectable.Transition.ColorTint;

            var track = new GameObject("Starting polarity", typeof(RectTransform), typeof(Image), typeof(Slider));
            track.transform.SetParent(panel, false);
            track.GetComponent<Image>().color = Color.clear;
            Place((RectTransform)track.transform, 0, -173, 871, 58);
            startPosition = track.GetComponent<Slider>();
            var thumb = Artwork(track.transform, Resources.Load<Texture2D>("RoundThumb"), "Drag handle");
            thumb.rectTransform.sizeDelta = new Vector2(64, 0);
            startPosition.handleRect = thumb.rectTransform;
            startPosition.targetGraphic = thumb;
            // The opening artwork uses a signed -500 to +500 scale, with green on the right.
            startPosition.minValue = -500;
            startPosition.maxValue = 500;
            startPosition.wholeNumbers = true;
            startPosition.direction = Slider.Direction.LeftToRight;
            setupSide.gameObject.SetActive(true);
            setupSide.transform.SetAsLastSibling();
            Place(setupSide.rectTransform, 0, -231, 220, 32);
            setupSide.fontSize = 24;
            setupSide.color = Plum;
            setupSide.raycastTarget = false;
            chaseTutorial = Resources.Load<Texture2D>("RoundChaseTutorial");
            catchTutorial = Resources.Load<Texture2D>("RoundCatchTutorial");
            movementPlate = Artwork(panel, catchTutorial, "Mode and movement tutorial");
            movementHint = Instantiate(setupSide, movementPlate.transform);
            movementHint.alignment = TextAnchor.MiddleCenter;
            movementHint.horizontalOverflow = HorizontalWrapMode.Overflow;
            movementHint.fontSize = 23;
            movementHint.fontStyle = FontStyle.Bold;
            startPosition.value = 0;
            startPosition.onValueChanged.AddListener(value =>
            {
                startSide = value < 0 ? Polarity.Chase : Polarity.Catch;
                RefreshModeSelection();
            });
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static RawImage Artwork(Transform parent, Texture2D texture, string name)
        {
            var art = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(parent, false);
            art.texture = texture;
            art.raycastTarget = false;
            return art;
        }

        // Pixel bounds in the generated 1672 x 941 opening artwork.
        private static void ActivateButton(Button button, float x, float y, float w, float h)
        {
            button.gameObject.SetActive(true);
            foreach (Transform child in button.transform)
                child.gameObject.SetActive(false);
            button.image.color = Color.clear;
            button.transition = Selectable.Transition.None;
            Place(button.image.rectTransform, ((x + w / 2) / 1672 - .5f) * 1280,
                (.5f - (y + h / 2) / 941) * 720, w / 1672 * 1280, h / 941 * 720);
        }

        private static RawImage SelectedCard(Button card, Texture2D atlas, int x)
        {
            var art = Artwork(card.transform, atlas, "Selected card outline");
            var rect = art.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one * 1.04f;
            art.uvRect = new Rect(x / 1672f, 1f - 580f / 941f, 626f / 1672f, 323f / 941f);
            art.material = new Material(Resources.Load<Shader>("RoundCardOutline"));
            art.material.SetVector("_AtlasRect", new Vector4(art.uvRect.x, art.uvRect.y,
                art.uvRect.width, art.uvRect.height));
            return art;
        }

        private void OnDestroy()
        {
            DestroyCabinet();
            ClearBubbleAvatar();
            DestroyDiceRenderer();
            if (arena)
            {
                arena.GiantGiftLanded -= OnGiantGiftLanded;
                arena.SpectacleStarted -= ShowSpectacleToast;
            }
            if (portrait && portrait.texture) Destroy(portrait.texture);
            if (catchSelection != null) Destroy(catchSelection.material);
            if (chaseSelection != null) Destroy(chaseSelection.material);
        }
        public void ChooseCatch() => SelectMode(Polarity.Catch);
        public void ChooseChase() => SelectMode(Polarity.Chase);

        private void SelectMode(Polarity mode)
        {
            startPosition.value = (int)mode * startPosition.maxValue / 2f;
        }

        private void RefreshModeSelection()
        {
            catchSelection.gameObject.SetActive(startSide == Polarity.Catch);
            chaseSelection.gameObject.SetActive(startSide == Polarity.Chase);
            bool catching = startSide == Polarity.Catch;
            movementPlate.texture = catching ? catchTutorial : chaseTutorial;
            Place(movementPlate.rectTransform, catching ? 678 : -678, 20, 408, 272);
            Place(movementHint.rectTransform, catching ? 8 : -8, 88, 338, 42);
            movementHint.text = catching ? "Catch sheep (+1 per catch)" : "Dodge sheep (-1 per hit)";
            setupSide.text = $"{startPosition.value:+0;-0;0}   ·   {(startSide == Polarity.Catch ? "Catch Sheep" : "Run Away")}";
        }

        public void PressStartRound()
        {
            if (!starting)
                StartCoroutine(ShowStartFeedback());
        }

        private System.Collections.IEnumerator ShowStartFeedback()
        {
            starting = true;
            startArt.color = new Color(.67f, .74f, .62f);
            yield return new WaitForSecondsRealtime(.12f);
            StartRound();
            startArt.color = Color.white;
            starting = false;
        }
        public void StartRound()
        {
            // Convert the displayed polarity only at the round boundary.
            int balance = Mathf.RoundToInt(startPosition.value * SheepRound.StartingBalanceLimit / startPosition.maxValue);
            if (!arena.StartRound(balance))
                return;

            pendingName=pendingAvatar=null;
            CreditKing(!arena.Round.King,arena.Round,null,null);
            flash = 0;
            ResetSlotMachines(keepWaiting: true);
            catchRanks.text = "";
            chaseRanks.text = "";
            configuring = false;
            setup.SetActive(false);
        }

        public void Resume()
        {
            ending = false;
            arena.SetPaused(false);
        }

        public void RequestEnd() => ending = true;
        public void CancelEnd() => ending = false;

        public void ConfirmEnd()
        {
            ending = false;
            arena.EndRound();
        }

        public void NextRound()
        {
            startPosition.value = 0;
            configuring = true;
        }

        private void Update()
        {
            SheepRound round = arena.Round;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
#if UNITY_EDITOR
                    // Leave gift preview without also opening the game's pause menu.
                    if (GiftPanelOpen) ShowGiftPanel(false);
                    else
#endif
                    if (ending)
                        CancelEnd();
                    else if (round.Status == RoundStatus.Playing)
                        arena.SetPaused(true);
                    else if (round.Status == RoundStatus.Paused)
                        Resume();
                }

#if UNITY_EDITOR
                UpdateGiftInput(keyboard, round.Status);
#endif
            }
#if UNITY_EDITOR
            // Keep accepting UI input, but defer queued gifts until preview is closed.
            if (!GiftPanelOpen)
#endif
            {
                if (round.Status == RoundStatus.Playing) AdvanceMeter(round);
                UpdateLikeBox(round.Status == RoundStatus.Playing);
            }
            UpdateBubbleHud(round.Status == RoundStatus.Playing);

            bool paused = round.Status == RoundStatus.Paused;
            bool complete = round.Status == RoundStatus.Cleared || round.Status == RoundStatus.Ended;
            setup.SetActive(configuring);
            gameplay.SetActive(!configuring && !complete);
            if (diceCamera && round.Status != RoundStatus.Playing) diceCamera.enabled = false;
            arena.SetPillowVisible(round.Status == RoundStatus.Playing);
            pause.SetActive(paused && !ending);
            endConfirmation.SetActive(paused && ending);
            results.SetActive(complete && !configuring);
#if UNITY_EDITOR
            if (round.Status != RoundStatus.Playing && giftPanel.activeSelf)
                ShowGiftPanel(false);
#endif

            if (displayedGiftVersion != arena.Gifts.Version)
            {
                displayedGiftVersion = arena.Gifts.Version;
                catchRanks.text = FormatRanks(Polarity.Catch);
                chaseRanks.text = FormatRanks(Polarity.Chase);
            }

            string scoreText = $"{round.Score} / {SheepRound.TargetScore}";
            pauseScore.text = scoreText;
            float pulse = round.Status == RoundStatus.Playing
                ? Mathf.Clamp01(1f - (Time.time - arena.FeedbackTime) / .38f)
                : 0f;
            bool caught = arena.LastContactWasCatch;
            score.text = pulse > .35f ? scoreText + (caught ? "  +1" : $"  −{arena.LastDamage}") : scoreText;
            score.color = Color.Lerp(scoreColor, caught ? new Color(.58f, 1f, .45f) :
                new Color(1f, .39f, .27f), pulse);
            score.rectTransform.localScale = scoreScale * (1f + pulse * .15f);
            DrawMeter(round);
            combo.text = round.Combo > 0 ? $"COMBO ×{round.Combo}" : "";
            comboTimer.gameObject.SetActive(round.Combo > 0);
            comboTimer.value = round.ComboRemaining / SheepRound.ComboWindowSeconds;
            if (complete)
            {
                string title = round.Status == RoundStatus.Cleared ? "Round Cleared" : "Round Ended";
                double rate = 100d * round.Wins / round.FinishedRounds;
                GiftRank[] leaders = arena.Gifts.OverallTopThree();
                string supporters = leaders.Length == 0 ? "" : $"\nMVP: {leaders[0].Name}";
                for (int i = 0; i < leaders.Length; i++)
                    supporters += $"\n{i + 1}. {leaders[i].Name}  {leaders[i].Contribution}";
                result.text = $"{title}\n{round.Score} / {SheepRound.TargetScore}\nSession Win Rate\n{round.Wins} / {round.FinishedRounds}  ({rate:0.#}%){supporters}";
            }
        }

        private string FormatRanks(Polarity side)
        {
            GiftRank[] ranks = arena.Gifts.TopThree(side);
            var lines = new string[ranks.Length];
            for (int i = 0; i < ranks.Length; i++)
                lines[i] = $"{i + 1}. {ranks[i].Name}  {ranks[i].Contribution}";
            return string.Join("\n", lines);
        }
    }
}

