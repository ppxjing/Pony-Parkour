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
        [SerializeField] private Text setupError, score, sideLabel, warning, catchRanks, chaseRanks, result;
        [SerializeField] private Slider polarity;
        [SerializeField] private Text setupSide, pauseScore;
        [SerializeField] private Button catchMode, chaseMode;
        private static readonly Color Plum = new Color32(77, 29, 62, 255);
        private RawImage startArt;
        private RawImage catchSelection, chaseSelection;
        private Texture2D catchActive, catchIdle, runActive, runIdle;
        private bool starting;
        
        private bool ending, configuring = true;
        private int displayedGiftVersion = -1;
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
            hudRect = (RectTransform)gameplay.transform;
            var scaler = hudRect.GetComponentInParent<CanvasScaler>(true);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            FitGameplayViewport();

            BuildRoleHud();
            BuildSwitchHud();
            catchMode ??= (setup.transform.Find("Catch") ?? setup.transform.Find("Catch Sheep"))?.GetComponent<Button>();
            chaseMode ??= (setup.transform.Find("Chase") ?? setup.transform.Find("Run Away"))?.GetComponent<Button>();
            if (catchMode == null || chaseMode == null)
                return;

            BuildRoundBriefing();
            RefreshModeSelection();
        }

        private static Texture2D RoundTexture(string id) => Resources.Load<Texture2D>("RoundResults/" + id);

        // Coordinates are in the same 1672 x 941 artboard as the results screen.
        private static RectTransform MenuBoard(GameObject panel, string background, float x, float y)
        {
            var root = (RectTransform)panel.transform;
            foreach (Transform child in root) child.gameObject.SetActive(false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.localScale = Vector3.one;
            var shade = panel.GetComponent<Image>();
            shade.enabled = true;
            shade.sprite = null;
            shade.color = new Color32(19, 13, 29, 105);
            shade.raycastTarget = true;
            var board = new GameObject(background, typeof(RectTransform)).GetComponent<RectTransform>();
            board.SetParent(root, false);
            Place(board, 0, 0, 1672, 941);
            board.localScale = Vector3.one * .765f;
            var texture = RoundTexture(background);
            Place(Artwork(board, texture, "Panel").rectTransform, x, y, texture.width, texture.height);
            return board;
        }

        private static RawImage MenuButton(RectTransform board, Button button, Texture2D face, float x, float y)
        {
            foreach (Transform child in button.transform) child.gameObject.SetActive(false);
            button.transform.SetParent(board, false);
            button.image.color = Color.clear;
            Place(button.image.rectTransform, x, y, face.width, face.height);
            var art = Artwork(button.transform, face, "Face");
            Place(art.rectTransform, 0, 0, face.width, face.height);
            button.targetGraphic = art;
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.78f, .78f, .78f);
            button.colors = colors;
            button.transition = Selectable.Transition.ColorTint;
            button.gameObject.SetActive(true);
            return art;
        }

        private void BuildRoundBriefing()
        {
            var start = setup.transform.Find("Start Round").GetComponent<Button>();
            var board = MenuBoard(setup, "Mode_panel", 0, 9.5f);
            catchActive = RoundTexture("Catch_active");
            catchIdle = RoundTexture("Catch_idle");
            runActive = RoundTexture("Run_active");
            runIdle = RoundTexture("Run_idle");
            chaseSelection = MenuButton(board, chaseMode, runIdle, -239, 115.5f);
            catchSelection = MenuButton(board, catchMode, catchActive, 239, 115.5f);
            startArt = MenuButton(board, start, RoundTexture("Start_face"), .5f, -220);

            var track = new GameObject("Starting balance", typeof(RectTransform), typeof(Image), typeof(Slider));
            track.transform.SetParent(board, false);
            track.GetComponent<Image>().color = Color.clear;
            Place((RectTransform)track.transform, 0, -86.5f, 840, 66);
            startPosition = track.GetComponent<Slider>();
            var thumb = Artwork(track.transform, RoundTexture("Balance_thumb"), "Drag handle");
            thumb.raycastTarget = true;
            thumb.rectTransform.sizeDelta = new Vector2(66, 0);
            startPosition.handleRect = thumb.rectTransform;
            startPosition.targetGraphic = thumb;
            startPosition.minValue = -500;
            startPosition.maxValue = 500;
            startPosition.wholeNumbers = true;
            startPosition.value = 0;
            setupSide.transform.SetParent(board, false);
            setupSide.gameObject.SetActive(true);
            Place(setupSide.rectTransform, 0, -136, 120, 40);
            setupSide.alignment = TextAnchor.MiddleCenter;
            setupSide.fontStyle = FontStyle.BoldAndItalic;
            setupSide.resizeTextForBestFit = false;
            setupSide.fontSize = 28;
            setupSide.color = new Color32(4, 35, 40, 255);
            setupSide.raycastTarget = false;
            startPosition.onValueChanged.AddListener(_ => RefreshModeSelection());

            var cancel = endConfirmation.transform.Find("Cancel").GetComponent<Button>();
            var end = endConfirmation.transform.Find("End Round").GetComponent<Button>();
            var confirm = MenuBoard(endConfirmation, "End_panel", 0, 20.5f);
            MenuButton(confirm, cancel, RoundTexture("Cancel_face"), -149, -110.5f);
            MenuButton(confirm, end, RoundTexture("End_face"), 149, -110.5f);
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

        private void OnDestroy()
        {
            if (switchPanels) Destroy(switchPanels);
            if (progressSprite) Destroy(progressSprite);
            DestroyCabinet();
            ClearBubbleAvatar();
            DestroyDiceRenderer();
            if (arena)
            {
                arena.OwnerFootImpact -= OnOwnerFootImpact;
                arena.GiantGiftLanded -= OnGiantGiftLanded;
                arena.SpectacleStarted -= ShowSpectacleToast;
            }
            if (portrait && portrait.texture) Destroy(portrait.texture);
        }
        public void ChooseCatch() => SelectMode(Polarity.Catch);
        public void ChooseChase() => SelectMode(Polarity.Chase);

        private void SelectMode(Polarity mode)
        {
            startPosition.value = (int)mode * startPosition.maxValue / 2f;
        }

        private void RefreshModeSelection()
        {
            float value = startPosition.value;
            catchSelection.texture = value >= 0 ? catchActive : catchIdle;
            chaseSelection.texture = value < 0 ? runActive : runIdle;
            setupSide.text = value.ToString("+0;-0;0");
            // Leave room for the fixed endpoint labels.
            setupSide.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(value * .84f, -327, 327), -136);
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

            shownRole = null;
            foreach (var card in receipts) card.until = 0;
            pendingName=pendingAvatar=null;
            CreditKing(!arena.Round.King,arena.Round,null,null);
            flash = 0;
            System.Array.Clear(giftPulse, 0, giftPulse.Length);
            foreach (var arrow in giftArrows) arrow.enabled = false;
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
            FitGameplayViewport();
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
            gameplay.SetActive(!configuring && !complete && !arena.ClawActive && !arena.VacuumActive);
            if (diceCamera && round.Status != RoundStatus.Playing) diceCamera.enabled = false;
            arena.SetPillowVisible(round.Status == RoundStatus.Playing);
            UpdatePausePanel(paused && !ending, round);
            endConfirmation.SetActive(paused && ending);
            UpdateResults(complete && !configuring, round);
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

            if (gameplay.activeSelf) DrawRoleHud(round);
            DrawMeter(round);
            DrawSwitchHud(round);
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

