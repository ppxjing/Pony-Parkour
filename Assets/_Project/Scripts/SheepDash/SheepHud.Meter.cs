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
        private double rate;

        private void Schedule(int slot,string name,string avatar,string viewerId)
        {
            if (slot == 2)
            {
                arena.QueueNamedSheep(viewerId, name);
                return;
            }
            if (slot == 7 || slot == 8)
            {
                pendingDice.Enqueue((slot, name, avatar));
                return;
            }
            if (slot == ToyGiftQueue.BubbleSlot)
            {
                arena.ReceiveProtectionBubble();
                bubbleSender = name;
                bubbleSenderAvatar = avatar;
#if UNITY_EDITOR
                executed[slot]++;
#endif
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

        private void AdvanceMeter(SheepRound round)
        {
            giftQueue.DispatchViewer(128, Schedule);
            UpdateAudienceEffects(round);
            UpdateSlotMachines(round);
            flash -= Time.deltaTime;
            long points = 0;
            rate = 0;
            int lightTier = 0, darkTier = 0;
            string name = null, avatar = null;
            for (int lane = 0; lane < streams.Length; lane++)
            {
                int tier = lane / 2;
                bool dark = lane % 2 == 1;
                var active = activeWings[lane];
                while (active.Count < WingCapacity[tier] && streams[lane].Count > 0)
                    active.Add(streams[lane].Dequeue());
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    Wing wing = active[i];
                    wing.Elapsed = Mathf.Min(wing.Duration, wing.Elapsed + Time.deltaTime);
                    int total = wing.Elapsed >= wing.Duration ? wing.Points :
                        Mathf.FloorToInt(wing.Points * wing.Elapsed / wing.Duration);
                    int delta = total - wing.Applied;
                    wing.Applied = total;
                    points += dark ? delta : -delta;
                    if (delta != 0) arena.Gifts.RecordContribution(wing.ViewerId ?? wing.Name, wing.Name,
                        dark ? Polarity.Chase : Polarity.Catch, delta);
                    if (dark && delta > 0) { name = wing.Name; avatar = wing.Avatar; }
                    if (wing.Elapsed < wing.Duration)
                    {
                        rate += (dark ? 1 : -1) * wing.Points / wing.Duration;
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
            round.ApplyExactAudiencePoints(points);
            CreditKing(wasKing, round, name, avatar);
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
            // Use the scene's original green fill and red track, aligned with the two leaderboards.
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
            polarity.normalizedValue = 1f - Mathf.Clamp01(r.Meter);
            long extra=System.Math.Max(-r.Darkness,r.Darkness-4000);
            string state=r.Side==Polarity.Catch ? "Catch Sheep" : r.King ? "Super Rage  "+arena.KingAction :
                r.Enraged ? "Run Away  ·  Rage II" : "Run Away";
            warning.rectTransform.sizeDelta=new Vector2(390,90);
            sideLabel.text=state+(r.King && !string.IsNullOrEmpty(summoner) ? "  ·  "+summoner : "");
            string value=extra>0 ? (r.Darkness<0 ? "PURIFY +" : "BLACKOUT +")+extra.ToString("N0") : "";
            meterText.text=value+(r.LockSeconds>0 ? $"   LOCK {r.LockSeconds:0.0}s" : "")+
                (rate!=0 ? "   "+rate.ToString("+0.#;-0.#")+"/s" : "")+(flash>0 ? "   "+change : "");
            float eta=r.Predict(rate);
            warning.text=eta<=1 || r.Pending ? (r.Side==Polarity.Catch ? "RUN IN " : "CATCH IN ")+eta.ToString("0.0") : arena.KingAction=="DODGE!" ? "DODGE!" : "";
        }
    }
}
