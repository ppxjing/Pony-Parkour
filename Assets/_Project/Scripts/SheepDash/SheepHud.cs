using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud : MonoBehaviour
    {
        [SerializeField] private SheepArena arena;
        [SerializeField] private GameObject gameplay, pause, endConfirmation, results;
#if UNITY_EDITOR
        [SerializeField] private GameObject giftPanel;
#endif
        [SerializeField] private Text score, sideLabel, warning, catchRanks, chaseRanks, result;
        [SerializeField] private Slider polarity;
        [SerializeField] private Text pauseScore;
        private static readonly Color Plum = new Color32(77, 29, 62, 255);
        private bool ending;
        private int displayedGiftVersion = -1;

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
            BuildEndConfirmation();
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

        private void BuildEndConfirmation()
        {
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

        private RawImage footLines, footFace;
        private Text footCounter, footCredit;
        private RectTransform footBadge;
        private int footFaceVersion;
        private int lastFootCombo;
        private string footFaceUrl;
        private Material footOverlay;

        private System.Collections.IEnumerator FetchFootFace(string url,int version)
        {
            using var req=UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url,true);
            req.timeout=5;
            yield return req.SendWebRequest();
            if (version!=footFaceVersion || !footFace || req.result!=UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            footFace.texture=UnityEngine.Networking.DownloadHandlerTexture.GetContent(req);
            footFace.enabled=true;
        }

        private void DrawFootStorm()
        {
            float t=arena.FootClock;
            // The combo includes both direct hits and the surrounding storm.
            // Only the final gift payout changes the RUN score.
            int combo = t > 0 ? arena.FootCombo : 0;
            if (combo > lastFootCombo)
                impact.Hit(1, combo - lastFootCombo);
            lastFootCombo = combo;
            if (t<=0)
            {
                if (footLines && footLines.gameObject.activeSelf)
                {
                    footLines.gameObject.SetActive(false);
                    footBadge.gameObject.SetActive(false);
                    footFaceVersion++;
                    footFaceUrl=null;
                    if (footFace.texture) Destroy(footFace.texture);
                    footFace.texture=null;
                    footFace.enabled=false;
                }
                return;
            }
            if (!footLines)
            {
                footLines=Artwork(gameplay.transform,Texture2D.whiteTexture,"67 radial rush");
                footOverlay=new Material(Resources.Load<Shader>("ToyDash/FootStorm"));
                footOverlay.SetFloat("_ScreenFX",1);
                footLines.material=footOverlay;
                footLines.rectTransform.anchorMin=Vector2.zero;
                footLines.rectTransform.anchorMax=Vector2.one;
                footLines.rectTransform.offsetMin=footLines.rectTransform.offsetMax=Vector2.zero;
                footLines.transform.SetAsFirstSibling();
                footBadge=new GameObject("67 combo",typeof(RectTransform)).GetComponent<RectTransform>();
                footBadge.SetParent(gameplay.transform,false);
                Place(footBadge,0,0,260,118);
                footBadge.localRotation=Quaternion.Euler(0,0,7);
                footCounter=BoardLabel(footBadge,"",0,12,288,84,63);
                footCredit=BoardLabel(footBadge,"",0,-36,210,36,25);
                foreach(var label in new[]{footCounter,footCredit})
                {
                    var ink=label.gameObject.AddComponent<Outline>();
                    ink.effectDistance=new Vector2(5,-5);
                    ink.effectColor=new Color32(40,14,52,255);
                    label.color=Color.white;
                }
                footFace=Artwork(footBadge,null,"Stomp sender");
                Place(footFace.rectTransform,-124,-34,38,38);
                footFace.enabled=false;
            }
            footLines.gameObject.SetActive(true);
            footBadge.gameObject.SetActive(true);
            footOverlay.SetFloat("_Beat",t);
            footOverlay.SetFloat("_Pulse",arena.FootPulse);
            if (footFaceUrl!=arena.FootAvatar)
            {
                if (footFace.texture) Destroy(footFace.texture);
                footFace.texture=null;
                footFace.enabled=false;
                footFaceVersion++;
                footFaceUrl=arena.FootAvatar;
                if (System.Uri.TryCreate(footFaceUrl,System.UriKind.Absolute,out var u) && u.Scheme=="https")
                    StartCoroutine(FetchFootFace(footFaceUrl,footFaceVersion));
            }
            bool final=t>=14.24f;
            bool hold=t>12.92f && !final;
            footCredit.text=string.IsNullOrWhiteSpace(arena.FootSender) ? "OWNER 67" : arena.FootSender;
            footCounter.text=hold ? "?" : final ? "67 HIT!" : arena.FootCombo==0 ? "READY" : arena.FootCombo+" HIT";
            footCounter.color=final ? Color.white : Color.Lerp(new Color32(255,173,33,255),new Color32(255,244,133,255),arena.FootPulse);
            footBadge.localScale=Vector3.one*(final ? 1.25f : .88f+.17f*arena.FootPulse);
            footBadge.anchoredPosition=final ? new Vector2(0,-112) : new Vector2(hudRect.rect.width*.30f,-75);
        }
        private void OnDestroy()
        {
            if (countdownInk) Destroy(countdownInk);
            if (countdownSlam) Destroy(countdownSlam);
            if (footOverlay) Destroy(footOverlay);
            if (footFace && footFace.texture) Destroy(footFace.texture);
            DisposePushGifts();
            ReleaseRankAvatars();
            if (countFont) Destroy(countFont);
            ReleaseCallSlices();
            StopGiftVideo();
            ReleaseEndingFrame();
            if (videoFrame) Destroy(videoFrame.transform.parent.gameObject);
            if (ringSprite) Destroy(ringSprite);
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

        public void StartRound() => BeginRound(0);

        private void BeginRound(int balance)
        {
            bool fromIntro = introRoot != null;
            if (fromIntro) CloseIntroOverlay();
            if (!arena.StartRound(balance))
                return;

            ApplyNextRoundCredits();
            ReleaseEndingFrame();
            endingShown = false;
            shownRole = null;
            foreach (var card in receipts) card.until = 0;
            pendingName=pendingAvatar=null;
            CreditKing(!arena.Round.King,arena.Round,null,null);
            flash = 0;
            ResetPushFlights();
            ResetPkBar();
            ResetSlotMachines(keepWaiting: true);
            ReleaseRankAvatars();
            RefreshGiftRanks(true);
            if (fromIntro) arena.RestoreIntroCamera();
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

        public void NextRound() => StartRound();

        private void Update()
        {
            FitGameplayViewport();
            if (introRoot) { TickIntro(); return; }
            SheepRound round = arena.Round;
            // All Start methods (including the arena and camera) have run by the first Update.
            if (round.Status == RoundStatus.Setup) { OpenIntro(); return; }
            if (round.IsComplete)
                foreach (var button in pushButtons) button.Reset();
            if (currentVideo != null)
            {
                UpdateGiftVideo(round);
                // Show results on the same frame that the ending overlay closes.
                if (currentVideo != null || !playingEnding) return;
            }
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
                if (round.Status == RoundStatus.Playing && !GiftPanelOpen &&
                    (keyboard.f2Key.wasPressedThisFrame || keyboard.f3Key.wasPressedThisFrame))
                    arena.PreviewEnding(keyboard.f2Key.wasPressedThisFrame);
                else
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
            if (BeginCinematic(round)) return;

            bool paused = round.Status == RoundStatus.Paused;
            bool complete = round.IsComplete;
            bool clawGoal = arena.ClawActive && round.Status == RoundStatus.Playing;
            var countParent = clawGoal ? clawCountDock : countHome;
            if (score.transform.parent.parent != countParent)
                score.transform.parent.SetParent(countParent, false);
            gameplay.SetActive(!complete && !arena.ClawActive && !arena.VacuumActive);
            if (clawGoal) DrawFlockCount(round);
            if (diceCamera && round.Status != RoundStatus.Playing) diceCamera.enabled = false;
            arena.SetPillowVisible(round.Status == RoundStatus.Playing);
            UpdatePausePanel(paused && !ending, round);
            endConfirmation.SetActive(paused && ending);
            UpdateResults(complete, round);
#if UNITY_EDITOR
            if (round.Status != RoundStatus.Playing && giftPanel.activeSelf)
                ShowGiftPanel(false);
#endif

            if (displayedGiftVersion != arena.Gifts.Version)
            {
                displayedGiftVersion = arena.Gifts.Version;
                RefreshGiftRanks();
            }

            if (gameplay.activeSelf)
            {
                AnimateRanks();
                DrawRoleHud(round);
            }
            DrawFootStorm();
            DrawMeter(round);
            DrawSwitchHud(round);
        }
    }
}
