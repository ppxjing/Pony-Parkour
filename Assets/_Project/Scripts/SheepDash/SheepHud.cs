using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud : MonoBehaviour
    {
        [SerializeField] private SheepArena arena;
        internal SheepRound PausedRound => arena ? arena.Round : null;
        [SerializeField] private GameObject gameplay, pause, endConfirmation, results;
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
        [SerializeField] private GameObject giftPanel;
#endif
        [SerializeField] private Text score, sideLabel, warning, catchRanks, chaseRanks, result;
        [SerializeField] private Slider polarity;
        [SerializeField] private Text pauseScore;
        private static readonly Color Plum = new Color32(77, 29, 62, 255);
        private bool ending;
        private int displayedGiftVersion = -1;

        private void TrackEffect(int slot, int count)
        {
            var metrics = LiveMetrics.Current;
            if (metrics == null) return;
            if (slot == ToyGiftQueue.HammerSlot) metrics.Instant(slot, count);
            else metrics.Started(slot, count);
        }

        private void Awake()
        {
            RestoreReplay();
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            BuildGiftPanel();
#endif
            arena.GiftStarted += TrackEffect;
            arena.GiftStarted += AdvanceReceipt;
            giftQueue.Dispatched = (slot, count, wait, elapsed) =>
            {
                LiveMetrics.Current?.Dispatch(slot, count, wait, elapsed);
                DispatchReceipt(slot, count);
                string key = ToyGiftQueue.Commands[slot];
                LiveHitchAnalytics.Mark("gift_dispatch", "game", key, count, wait);
                LiveHitchAnalytics.Mark("gift_handler_completed", "game", key, count, elapsed);
            };
            BuildMeter();
            BuildLikeBox();
            BuildAudienceEffects();
            BuildSlotMachines();
            hudRect = (RectTransform)gameplay.transform;
            var scaler = hudRect.GetComponentInParent<CanvasScaler>(true);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            FitGameplayViewport();

            BuildRoleHud();
            BuildSkyGift();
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

            var surface=Artwork(board,Texture2D.whiteTexture,"Panel");
            surface.color=new Color32(5,28,26,242);
            Place(surface.rectTransform,x,y,660,400);
            HunterOrPrey.HunterStartPageController.Frame(board,660,400,y);
            return board;
        }

        private static RawImage MenuButton(RectTransform board, Button button, Texture2D face, float x, float y)
        {
            foreach (Transform child in button.transform) child.gameObject.SetActive(false);
            button.transform.SetParent(board, false);
            button.image.color = Color.clear;
            Place(button.image.rectTransform, x, y, face.width, face.height);
            var art = Artwork(button.transform,Texture2D.whiteTexture,"Face");
            art.color=new Color32(52,87,69,84);
            Place(art.rectTransform, 0, 0, face.width, face.height);
            HunterOrPrey.HunterStartPageController.MetalRule(button.transform,0,-face.height*.5f,face.width-22);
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
            {
                void Caption(Transform parent,string key,float y,float width,float height,int size,Color ink)
                {
                    var label=GameLanguage.Plate(parent,key,0,y,width,height,size,Color.clear);
                    label.color=ink;
                    label.fontStyle=FontStyle.Normal;
                }
                Color gold=new Color32(241,202,123,255);
                Color cream=new Color32(255,246,218,255);
                Caption(confirm,"End this round?",133,540,65,42,gold);
                Caption(confirm,"This round will count as not cleared.",20,590,96,34,cream);
                Caption(cancel.transform,"Cancel",0,252,56,32,cream);
                Caption(end.transform,"End Round",0,252,56,32,cream);
            }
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
        private string footFaceUrl, footFaceName;
        private Material footOverlay;

        private System.Collections.IEnumerator FetchFootFace(string url,int version)
        {
            using var req=UnityEngine.Networking.UnityWebRequestTexture.GetTexture(url,true);
            req.timeout=5;
            yield return req.SendWebRequest();
            if (version!=footFaceVersion || !footFace || req.result!=UnityEngine.Networking.UnityWebRequest.Result.Success) yield break;
            if (footFace.texture) Destroy(footFace.texture);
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
                    footFaceUrl=footFaceName=null;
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
            if (footFaceUrl!=arena.FootAvatar || footFaceName!=arena.FootSender)
            {
                if (footFace.texture) Destroy(footFace.texture);
                footFaceName=arena.FootSender;
                footFace.texture=SheepArena.ViewerInitial(footFaceName);
                footFace.enabled=footFace.texture;
                footFaceVersion++;
                footFaceUrl=arena.FootAvatar;
                if (System.Uri.TryCreate(footFaceUrl,System.UriKind.Absolute,out var u) && u.Scheme=="https")
                    StartCoroutine(FetchFootFace(footFaceUrl,footFaceVersion));
            }
            bool final=t>=14.24f;
            bool hold=t>12.92f && !final;
            footCredit.text=string.IsNullOrWhiteSpace(arena.FootSender) ? GameLanguage.T("Owner")+" 67" : arena.FootSender;
            footCounter.text=hold ? "?" : final ? "67 "+GameLanguage.T("Hits")+"!" : arena.FootCombo==0 ? GameLanguage.T("Ready") : arena.FootCombo+ " "+GameLanguage.T("Hits");
            footCounter.color=final ? Color.white : Color.Lerp(new Color32(255,173,33,255),new Color32(255,244,133,255),arena.FootPulse);
            footBadge.localScale=Vector3.one*(final ? 1.25f : .88f+.17f*arena.FootPulse);
            footBadge.anchoredPosition=final ? new Vector2(0,-112) : new Vector2(hudRect.rect.width*.30f,-75);
        }
        private void OnDestroy()
        {
            if (monument) Destroy(monument.gameObject);
            ReleaseSkyPhoto();
            if (arena) arena.Round.SheepCountChanged -= DrawFlockCount;
            if (arena) arena.GiftStarted -= TrackEffect;
            if (arena) arena.GiftStarted -= AdvanceReceipt;
            if (countdownInk) Destroy(countdownInk);
            if (countdownSlam) Destroy(countdownSlam);
            if (footOverlay) Destroy(footOverlay);
            if (footFace && footFace.texture) Destroy(footFace.texture);
            DisposePushGifts();
            ReleaseRankAvatars();
            if (countFont) Destroy(countFont);

            StopGiftVideo();
            ReleaseEndingFrame();
            if (videoFrame) Destroy(videoFrame.transform.parent.gameObject);

            DestroyCabinet();
            DestroyDiceRenderer();
            if (arena)
            {
                arena.OwnerFootImpact -= OnOwnerFootImpact;
                arena.OuterFootImpact -= LandOwnerPoints;
                arena.GiantGiftLanded -= OnGiantGiftLanded;
                arena.SpectacleStarted -= ShowSpectacleToast;
            }
            if (portrait && portrait.texture) Destroy(portrait.texture);
        }

        public void StartRound() => BeginRound(0);

        private void BeginRound(int balance, bool replay = false)
        {
            if (!arena.StartRound(balance))
                return;

            shownCount = null;
            DrawFlockCount(arena.Round);
            forestView.StartOpening();
            LiveMetrics.Current?.Round(arena.Round, Time.realtimeSinceStartupAsDouble, startSource: replay ? "next_round" : "start");
            LiveMetrics.Current?.Opening(true);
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
            if (patron!=null) { patron.Id=null; patron.Url=null; patron.Amount=0; plaque.SetActive(false); }
            ReleaseRankAvatars();
            RefreshGiftRanks(true);

        }

        [SerializeField] private HunterOrPrey.HunterStartPageController settingsPrefab;
        private HunterOrPrey.HunterStartPageController pauseSettings;

        internal void ApplyAudioSettings() => arena.ApplyAudioSettings();

        private void OpenPauseSettings()
        {
            if(!pauseSettings)
            {
                // Configure before Awake so opening settings never resets the paused clock.
                var holder=new GameObject("Settings staging");
                holder.SetActive(false);
                pauseSettings=Instantiate(settingsPrefab,holder.transform,false);
                pauseSettings.ConfigurePause(this);
                pauseSettings.transform.SetParent(null,false);
                if(Application.isPlaying) Destroy(holder);
                else DestroyImmediate(holder);
                GameLanguage.ApplySettings(pauseSettings.gameObject);
            }
            pauseSettings.gameObject.SetActive(true);
            pauseSettings.OpenSettings();
            pauseBoard.gameObject.SetActive(false);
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
            LiveMetrics.Current?.Round(arena.Round, Time.realtimeSinceStartupAsDouble);
        }

        private void Update()
        {
            if ((LiveHitchAnalytics.Recording || LiveMetrics.Current != null) && arena && arena.Round != null)
                LiveHitchAnalytics.Snapshot(giftQueue.Pending, arena.FlockCount, arena.Round, currentVideo != null, arena.MiniGame);
            FitGameplayViewport();

            SheepRound round = arena.Round;
            // All Start methods (including the arena and camera) have run by the first Update.
            if (round.Status == RoundStatus.Setup) { BeginRound(0, replayFromSetup); return; }
            if (currentVideo != null)
            {
                forestView.FinishOpening();
                UpdateGiftVideo(round);
                // Show results on the same frame that the ending overlay closes.
                if (currentVideo != null || !playingEnding) return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
                    // Leave gift preview without also opening the game's pause menu.
                    if (GiftPanelOpen) ShowGiftPanel(false);
                    else
#endif
                    if (pauseSettings && pauseSettings.gameObject.activeSelf)
                        pauseSettings.Back();
                    else if (ending)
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
#endif
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
                    UpdateGiftInput(keyboard, round.Status);
#endif
            }
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            // Keep accepting UI input, but defer queued gifts until preview is closed.
            if (!GiftPanelOpen)
#endif
            {
                if (round.Status == RoundStatus.Playing) AdvanceMeter(round);
                UpdateLikeBox(round.Status == RoundStatus.Playing);
            }
            if (BeginCinematic(round))
            {
                forestView.FinishOpening();
                return;
            }

            bool paused = round.Status == RoundStatus.Paused;
            bool complete = round.IsComplete;
            if (complete || arena.ClawActive || round.SettlementRemaining > 0)
                forestView.FinishOpening();
            else if (!paused)
                forestView.AdvanceOpening(Time.deltaTime);
            bool clawGoal = PlaceClawGoal(round.Status);
            gameplay.SetActive(!complete && !arena.ClawActive);
            RefreshClawReceipt(clawGoal);
            if (clawGoal) DrawFlockCount(round);
            if (diceCamera && round.Status != RoundStatus.Playing) diceCamera.enabled = false;
            arena.SetPillowVisible(round.Status == RoundStatus.Playing);
            UpdatePausePanel(paused && !ending, round);
            endConfirmation.SetActive(paused && ending);
            UpdateResults(complete, round);
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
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
            if (skyLayer && skyLayer.gameObject.activeSelf)
                DrawSkyGift(complete ? 2f : skyAge + (paused ? 0 : Time.deltaTime));
        }
    }
}
