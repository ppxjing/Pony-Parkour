using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class Wing
        {
            public int Points, Applied;
            public float Duration, Elapsed;
            public string Name, Avatar, ViewerId;
        }
        private static readonly int[] WingSlots = { 5, 6, 11, 12, 15, 16 };
        private static readonly int[] WingPoints = { 40, 480, 1500 };
        private static readonly int[] WingCapacity = { 10, 3, 2 };
        private static readonly float[] WingSeconds = { 3f, 10f, 15f };
        private readonly Queue<Wing>[] streams = { new(), new(), new(), new(), new(), new() };
        private readonly List<Wing>[] activeWings = { new(), new(), new(), new(), new(), new() };
        private float flash;
        private string summoner, change, pendingName, pendingAvatar;
        private bool kingDisplayed;
        private int portraitVersion;
        private RawImage portrait;
        private Text meterText;

        private void Schedule(int slot,string name,string avatar,string viewerId)
        {
            if (slot == ToyGiftQueue.WakeSlot && arena.DiscoPlaying) return;
            if (CinematicFile(slot) != null)
            {
                QueueCinematic(slot, name, avatar);
                return;
            }
            if (slot == ToyGiftQueue.ParcelSlot) { arena.QueueParcelGroup(); return; }
            if (slot == ToyGiftQueue.VacuumSlot) { arena.QueueVacuum(name, avatar); return; }
            if (slot == ToyGiftQueue.BananaSlot) { arena.DropBanana(name, avatar); return; }
            if (slot == 2)
            {
                arena.QueueNamedSheep(viewerId, name, avatar);
                return;
            }
            if (slot == 7 || slot == 8)
            {
                pendingDice.Enqueue((slot, name, avatar));
                return;
            }
            if (arena.QueueActionGift(slot) || arena.QueueSpectacleGift(slot, name, avatar)) return;
            if (slot == 14)
            {
                QueueSlotMachine(name, avatar, viewerId);
                return;
            }
#if UNITY_EDITOR
            if (EffectsUnsupported(slot)) skipped[slot]++;
#endif
            int lane = System.Array.IndexOf(WingSlots, slot);
            if (lane < 0) return;
            int tier = lane / 2;
            streams[lane].Enqueue(new Wing
            {
                Points = WingPoints[tier], Duration = WingSeconds[tier], Name = name, Avatar = avatar, ViewerId = viewerId
            });
        }

        private readonly float[] giftPulse = new float[2];

        private void ShowGiftDirection(long delta)
        {
            if (delta == 0) return;
            int i = delta > 0 ? 1 : 0;
            if (giftPulse[i] <= .48f) arena.SignalFlockGift(i == 1);
            giftPulse[i] = .85f;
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
            giftQueue.DispatchViewer(128, Schedule, arena.QueueBounceBubble, arena.QueuePillowBatch);
            bubbleSender = arena.BubbleSender;
            bubbleSenderAvatar = arena.BubbleAvatar;
#if UNITY_EDITOR
            executed[ToyGiftQueue.BubbleSlot] = giftQueue.Counts[ToyGiftQueue.BubbleSlot];
#endif
            UpdateAudienceEffects(round);
            UpdateSlotMachines(round);
            flash -= Time.deltaTime;
            int lightTier = 0, darkTier = 0;
            for (int lane = 0; lane < streams.Length; lane++)
            {
                int tier = lane / 2;
                bool dark = lane % 2 == 1;
                var active = activeWings[lane];
                while (active.Count < WingCapacity[tier] && streams[lane].Count > 0)
                {
                    var next = streams[lane].Dequeue();
                    active.Add(next);
                    PlayPushGift(lane, next);
                    arena.StartFlockCompanion(dark);
                    arena.GiftCue(WingSlots[lane]);
                }
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    Wing wing = active[i];
                    wing.Elapsed = Mathf.Min(wing.Duration, wing.Elapsed + Time.deltaTime);
                    int total = wing.Elapsed >= wing.Duration ? wing.Points :
                        Mathf.FloorToInt(wing.Points * wing.Elapsed / wing.Duration);
                    int delta = total - wing.Applied;
                    if (wing.Applied == 0 && delta > 0) ShowGiftDirection(dark ? delta : -delta);
                    wing.Applied = total;
                    QueuePressure(dark ? delta : -delta, wing.Name, wing.Avatar);
                    if (delta != 0) arena.Gifts.RecordContribution(wing.ViewerId ?? wing.Name, wing.Name,
                        dark ? Polarity.Chase : Polarity.Catch, delta);
                    if (wing.Elapsed < wing.Duration)
                    {
                        if (dark) darkTier = tier + 1;
                        else lightTier = tier + 1;
                        continue;
                    }
#if UNITY_EDITOR
                    executed[WingSlots[lane]]++;
#endif
                    active.RemoveAt(i);
                }
            }
            arena.SetGiftWings(lightTier, darkTier);
            bool wasKing = round.King;
            if (lightTier > 0) giftPulse[0] = .85f;
            if (darkTier > 0) giftPulse[1] = .85f;
            round.ApplyAudienceFrame(frameRun, frameCatch, chatRun, chatCatch);
            CreditKing(wasKing, round, frameName, frameAvatar);
#if UNITY_EDITOR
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
            DrawPkBar(r);
            string state=r.King ? "KING -5  ·  "+arena.KingAction : r.Enraged ? "RAGE II" : "";
            warning.rectTransform.sizeDelta=new Vector2(390,90);
            sideLabel.text=state+(r.King && !string.IsNullOrEmpty(summoner) ? "  ·  "+summoner : "");
            meterText.text = flash > 0 ? change : "";
            warning.text=string.Empty;
        }
    }
}
