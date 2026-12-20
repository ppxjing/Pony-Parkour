using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private float flash;
        private string summoner, change, pendingName, pendingAvatar;
        private bool kingDisplayed;
        private int portraitVersion;
        private RawImage portrait;
        private Text meterText;

        private void Schedule(int slot,string name,string avatar,string viewerId)
        {
            if (slot == ToyGiftQueue.CreatorSlot) { arena.BeginCreator(name, avatar); LiveMetrics.Current?.Instant(slot, 1); return; }
            if (slot is ToyGiftQueue.DaySlot or ToyGiftQueue.NightSlot)
            {
                var target = slot == ToyGiftQueue.DaySlot ? Polarity.Catch : Polarity.Chase;
                var round = arena.Round;
                bool same = round.Side == target, warning = round.SwitchRemaining > 0;
                round.ApplySkyGift(target);
                ShowSkyGift(target == Polarity.Catch, same, warning, name, avatar, viewerId);
                LiveMetrics.Current?.Instant(slot, 1);
                return;
            }
            if (ToyGiftQueue.CinematicFile(slot) != null)
            {
                QueueCinematic(slot, name, avatar);
                return;
            }
            if (slot == ToyGiftQueue.ParcelSlot) { arena.QueueParcelGroup(); return; }
            if (slot == ToyGiftQueue.VacuumSlot) { arena.QueueVacuum(name, avatar); return; }
            if (slot == ToyGiftQueue.PalmSlot) { arena.BeginPalm(avatar); return; }
            if (slot == ToyGiftQueue.BananaSlot) { arena.DropBanana(avatar); return; }
            if (slot == 2)
            {
                arena.QueueNamedSheep(viewerId, name, avatar);
                return;
            }
            if (slot == 7 || slot == 8)
            {
                ThrowTriple(slot,name,avatar);
                return;
            }
            int lane = System.Array.IndexOf(pushSlots, slot);
            if (lane >= 0)
            {
                StartTimedPush(lane, name, avatar, giftQueue.DispatchCombo);
                return;
            }
            if (arena.QueueActionGift(slot, avatar) || arena.QueueSpectacleGift(slot, name, avatar)) return;
            if (slot == 14)
            {
                arena.Round.ReversePhase();
                QueueSlotMachine(name, avatar, viewerId);
                return;
            }
#if UNITY_EDITOR
            if (EffectsUnsupported(slot)) skipped[slot]++;
#endif
        }

        private sealed class PushFlight
        {
            public Text Label;
            public long GiftDelta;
            public int LaunchFrame;
            public decimal Delta;
            public float Age;
            public Vector2? PopupOrigin, SheepOrigin;
            public string Name, Avatar;
        }

        private sealed class PushIndicator
        {
            private readonly Vector3 normalScale;
            private float remaining;
            public RectTransform Root { get; }

            public PushIndicator(HunterHudView v,int side)
            {
                Root = v.buttons[side];
                normalScale = Root.localScale;
            }

            public void Press()
            {
                remaining = .34f;
                SetPressed(true);
            }

            public void Update()
            {
                remaining = Mathf.Max(0, remaining - Time.deltaTime);
                SetPressed(remaining > 0);
            }

            public void Reset()
            {
                remaining = 0;
                SetPressed(false);
            }

            private void SetPressed(bool down)
            {
                Root.localScale = down ? normalScale * .9f : normalScale;
            }
        }

        private readonly PushIndicator[] pushButtons = new PushIndicator[2];
        private const int ButtonFlights = 8, RainFlights = 20;
        // Reserve one flight per concurrent triple, independent of button bursts.
        private const int SlotFlightStart = ButtonFlights + DicePerSide + RainFlights, SlotFlights = 3;
        private readonly PushFlight[,] flights = new PushFlight[2, SlotFlightStart + SlotFlights];

        private void BuildPushButtons(RectTransform board,HunterHudView v)
        {
            for (int side = 0; side < 2; side++)
            {
                pushButtons[side] = new PushIndicator(v,side);
                for (int j = 0; j < ButtonFlights + RainFlights + SlotFlights; j++)
                {
                    var label = BoardLabel(board,"",0,0,235,62,43);
                    label.color = PkColor(side);
                    var outline = label.gameObject.AddComponent<Outline>();
                    outline.effectColor = PkColor(1-side);
                    outline.effectDistance = new Vector2(4,-4);
                    label.gameObject.SetActive(false);
                    flights[side,j < ButtonFlights ? j : j+DicePerSide] = new PushFlight { Label = label };
                }
            }
        }

        private void ResetPushFlights(bool keepWaiting = true)
        {
            ResetTimedPushes(keepWaiting);
            foreach (var f in flights)
            {
                if (keepWaiting && f.Delta != 0) continue;
                f.Delta = f.GiftDelta = 0;
                f.Name = f.Avatar = null;
                f.Label.gameObject.SetActive(false);
            }
            foreach (var button in pushButtons) button.Reset();
        }

        internal void LandDiscoSheep(Vector3 screen, int points, int sheep)
        {
            arena.Round.ApplyGiftSheep(sheep);
            LandOwnerPoints(screen, -points, null, null);
        }

        private PushFlight practiceFlight;

        internal void ShowWeaponPressure(Vector3 screen,decimal points)
        {
            var template=flights[0,ButtonFlights+DicePerSide];
            if (template==null) return;
            if (!introRoot) { FlySheepPoints(screen,-points,null,null,true); return; }
            // The gameplay board is hidden during the call.
            practiceFlight ??= new PushFlight { Label=Instantiate(template.Label,introRoot,false) };
            practiceFlight.Delta=0;
            BeginSheepFlight(practiceFlight,screen,-points,null,null,true);
        }

        private void DrawPracticeFlight()
        {
            if (practiceFlight==null || practiceFlight.Delta==0) return;
            practiceFlight.Age+=Time.deltaTime;
            if (practiceFlight.Age<FlightTime) DrawFlight(practiceFlight,0);
            else
            {
                practiceFlight.Delta=0;
                practiceFlight.Label.gameObject.SetActive(false);
            }
        }

        private void LandOwnerPoints(Vector3 screen, int delta, string sender, string avatar) =>
            FlySheepPoints(screen,delta,sender,avatar,false);

        private void FlySheepPoints(Vector3 screen, decimal delta, string sender, string avatar, bool visualOnly)
        {
            int side = delta > 0 ? 1 : 0;
            // Dedicated pool so ordinary pushes and dice cannot steal a sheep's origin.
            var flight = flights[side,ButtonFlights+DicePerSide];
            for (int i=ButtonFlights+DicePerSide;i<SlotFlightStart;i++)
            {
                var candidate = flights[side,i];
                if (candidate.Delta==0) { flight=candidate; break; }
                if (candidate.Age<flight.Age) flight=candidate;
            }
            BeginSheepFlight(flight,screen,delta,sender,avatar,visualOnly);
        }

        private void BeginSheepFlight(PushFlight flight,Vector3 screen,decimal delta,string sender,string avatar,bool visualOnly)
        {
            int side = delta > 0 ? 1 : 0;
            var board = (RectTransform)flight.Label.transform.parent;
            var canvas = board.GetComponentInParent<Canvas>().rootCanvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(board,screen,
                canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,out var origin);
            flight.SheepOrigin = origin;
            StartFlight(flight,delta,sender,avatar,visualOnly);
            flight.Label.gameObject.SetActive(true);
            DrawFlight(flight,side);
        }

        private const float PressLead = .12f, PopTime = .22f, FlightTime = .7f;

        private PushFlight LaunchPush(long delta, string name, string avatar, bool visualOnly = false)
        {
            // A lone +1 belongs over the defeated sheep. Chat and gifts already credited their pressure.
            if (delta == 0 || (visualOnly && delta == -1)) return null;
            int side = delta > 0 ? 1 : 0;
            // Combine simultaneous bursts on the same side. At capacity use the newest flight.
            PushFlight flight = null;
            for (int j = 0; j < ButtonFlights; j++)
            {
                var candidate = flights[side,j];
                if (candidate.Delta != 0 && candidate.LaunchFrame == Time.frameCount) { flight = candidate; break; }
                if (flight == null || candidate.Delta == 0 ||
                    (flight.Delta != 0 && candidate.Age < flight.Age)) flight = candidate;
            }
            pushButtons[side].Press();
            StartFlight(flight, delta, name, avatar, visualOnly);
            return flight;
        }

        private static void StartFlight(PushFlight flight, decimal delta, string name, string avatar, bool visualOnly)
        {
            if (flight.Delta == 0)
            {
                flight.Age = 0;
                flight.LaunchFrame = Time.frameCount;
            }
            flight.Delta += delta;
            if (!visualOnly)
            {
                flight.GiftDelta += (long)delta;
                flight.Name = name;
                flight.Avatar = avatar;
            }
            flight.Label.text = "+" + System.Math.Abs(flight.Delta).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture);
        }

        private void DrawFlight(PushFlight f, int side)
        {
            var rect = f.Label.rectTransform;
            var parent = rect.parent;
            bool popup = f.PopupOrigin.HasValue;
            Vector2 start = f.PopupOrigin ?? (Vector2)parent.InverseTransformPoint(pushButtons[side].Root.position);
            Vector2 end = parent.InverseTransformPoint(pkScore[side].rectTransform.position);
            if (f.SheepOrigin.HasValue)
            {
                float rise = Mathf.Clamp01(f.Age/.24f);
                float fly = Mathf.InverseLerp(.27f,FlightTime,f.Age);
                float arc = Mathf.Sin(fly*Mathf.PI);
                rect.anchoredPosition = Vector2.Lerp(f.SheepOrigin.Value+Vector2.up*43*rise,end,fly*fly)
                    + new Vector2(45,95)*arc;
                rect.localScale = Vector3.one*(.46f+.19f*Mathf.Sin(rise*Mathf.PI)-.20f*fly);
                f.Label.color = Color.Lerp(Color.gray,PkColor(side),rise);
                return;
            }
            float pop = Mathf.Clamp01((f.Age - (popup ? 0 : PressLead)) / PopTime);
            float travel = Mathf.InverseLerp(PressLead + PopTime, FlightTime, f.Age);
            float inward = side == 0 ? 1 : -1;
            // Dice and slot scores rise in place before joining the same arc as button pushes.
            Vector2 lift = popup
                ? start + Vector2.up * (16 * pop)
                : start + new Vector2(inward * Mathf.SmoothStep(48,205,pop * 1.6f),
                    14 + 68 * pop + 9 * Mathf.Sin(Mathf.PI * pop));
            rect.anchoredPosition = Vector2.Lerp(lift, end, travel * travel)
                + Vector2.right * (inward * 115 * Mathf.Sin(Mathf.PI * travel));
            // Keep small pushes legible at phone scale. Scale the outline with the digits.
            float size = popup ? .9f : Mathf.Lerp(.72f,.8f,Mathf.Log10(1 + (float)System.Math.Abs(f.Delta)) / 3.48f);
            float initial = popup ? .52f : .7f;
            rect.localScale = Vector3.one * size * (Mathf.Lerp(initial,1f,pop) + .45f*Mathf.Sin(Mathf.PI*pop) - .38f*travel);
        }

        private void AdvancePushFlights()
        {
            for (int side = 0; side < 2; side++)
            {
                for (int j = 0; j < flights.GetLength(1); j++)
                {
                    var f = flights[side,j];
                    if (f.Delta == 0 || f.LaunchFrame == Time.frameCount) continue;
                    f.Age += Time.deltaTime;
                    if (j>=ButtonFlights && j<ButtonFlights+DicePerSide && arena &&
                        arena.DiceRunBusy(side,j-ButtonFlights))
                        f.Age = Mathf.Min(f.Age,PopTime);
                    if (!f.SheepOrigin.HasValue && !f.PopupOrigin.HasValue && f.Age < PressLead) continue;
                    if (f.Age < FlightTime)
                    {
                        if (!f.Label.gameObject.activeSelf) f.Label.gameObject.SetActive(true);
                        DrawFlight(f,side);
                        continue;
                    }
                    // Publish the upper receipt only after the number has reached the score.
                    if (f.GiftDelta != 0) arena.SignalFlockGift(f.GiftDelta > 0);
                    QueuePressure(f.GiftDelta,f.Name,f.Avatar);
                    f.Delta = f.GiftDelta = 0;
                    f.Name = f.Avatar = null;
                    f.Label.gameObject.SetActive(false);
                }
            }
        }

        // A single settlement prevents opposing gifts from triggering an intermediate switch.
        private long frameRun, frameCatch, chatRun, chatCatch;
        private string frameName, frameAvatar;

        private void QueuePressure(long delta, string name, string avatar)
        {
            if (delta < 0) frameCatch -= delta;
            if (delta <= 0) return;
            frameRun += delta;
            if (name != null) { frameName = name; frameAvatar = avatar; }
        }

        private void AdvanceMeter(SheepRound round)
        {
            chatRun = chatCatch = frameRun = frameCatch = 0;
            frameName = frameAvatar = null;
            DispatchGifts();
            UpdateAudienceEffects(round);
            AdvancePushFlights();
            AdvanceTimedPushes(Time.deltaTime);
            UpdateSlotMachines(round);
            flash -= Time.deltaTime;
            bool wasKing = round.King;
            // Check each direction independently, even when the contributions cancel.
            // Votes already settle in ApplyAudienceFrame. Never count their animation as a gift.
            if (chatCatch > 0) LaunchPush(-chatCatch, null, null, visualOnly: true);
            if (chatRun > 0) LaunchPush(chatRun, null, null, visualOnly: true);
            pushButtons[0].Update();
            pushButtons[1].Update();
            round.ApplyAudienceFrame(frameRun, frameCatch, chatRun, chatCatch);
            CreditKing(wasKing, round, frameName, frameAvatar);
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            if (giftPanel.activeSelf) RefreshGiftLabels();
#endif
        }

        private void CreditKing(bool old,SheepRound r,string name,string avatar)
        {
            if (r.Darkness < 4000) { pendingName=null; pendingAvatar=null; }
            else if (name!=null) { pendingName=name; pendingAvatar=avatar; }
            if(old==r.King && kingDisplayed==r.King) return;
            kingDisplayed=r.King;
            name ??= pendingName;
            avatar ??= pendingAvatar;
            portraitVersion++;
            if(portrait.texture) Destroy(portrait.texture);
            portrait.texture=null;
            portrait.enabled=false;
            summoner=r.King && !string.IsNullOrWhiteSpace(name) ? name.Replace("<","").Replace(">","") : "";
            if(r.King && System.Uri.TryCreate(avatar,System.UriKind.Absolute,out var uri) && uri.Scheme=="https")
                StartCoroutine(LoadPortrait(avatar,portraitVersion));
        }

        private IEnumerator LoadPortrait(string url,int version)
        {
            using var request=UnityWebRequestTexture.GetTexture(url,true);
            request.timeout=6;
            yield return request.SendWebRequest();
            if(version!=portraitVersion || request.result!=UnityWebRequest.Result.Success) yield break;
            portrait.texture=DownloadHandlerTexture.GetContent(request);
            portrait.enabled=true;
        }

        private void BuildMeter()
        {
            polarity.gameObject.SetActive(false);
            meterText=Instantiate(sideLabel,gameplay.transform);
            Place(meterText.rectTransform,0,255,510,22);
            meterText.fontSize=17;
            meterText.resizeTextForBestFit=true;
            meterText.resizeTextMaxSize=17;
            sideLabel.resizeTextForBestFit=true;
            sideLabel.resizeTextMaxSize=24;
            portrait=new GameObject("King supporter",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            portrait.transform.SetParent(gameplay.transform,false);
            Place(portrait.rectTransform,-220,326,40,40);
            portrait.enabled=false;
        }

        private void DrawMeter(SheepRound r)
        {
            if (kingDisplayed!=r.King) CreditKing(kingDisplayed,r,null,null);
            DrawPhaseClock(r);
            string state=r.King ? "-5  ·  "+GameLanguage.T(arena.KingAction) : "";
            warning.rectTransform.sizeDelta=new Vector2(390,90);
            sideLabel.text=state+(r.King && !string.IsNullOrEmpty(summoner) ? "  ·  "+summoner : "");
            meterText.text = flash > 0 ? change : "";
            warning.text=string.Empty;
        }
    }
}
