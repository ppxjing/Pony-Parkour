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
            BuildPolarityTrack();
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

        private void BuildPolarityTrack()
        {
            // Fixed role regions; only the gold indicator moves as darkness increases.
            if (polarity.fillRect)
            {
                var oldFill = polarity.fillRect.GetComponent<Image>();
                if (oldFill) oldFill.enabled = false;
                polarity.fillRect = null;
            }
            var track = polarity.transform;
            PolarityRegion(track, "Hunter region", 0f, .5f, new Color32(28, 104, 78, 255));
            PolarityRegion(track, "Prey region", .5f, 1f, new Color32(125, 35, 57, 255));
            PolarityLabel(track, "HUNTER", -125f);
            PolarityLabel(track, "PREY", 125f);

            var divider = PolarityRegion(track, "Center divider border", .5f, .5f, Plum);
            divider.sizeDelta = new Vector2(10f, 16f);
            var core = PolarityRegion(track, "Center divider", .5f, .5f, Color.white);
            core.sizeDelta = new Vector2(4f, 12f);

            var handle = PolarityRegion(track, "Darkness indicator", 0f, 0f, new Color32(255, 213, 65, 255));
            handle.anchorMin = handle.anchorMax = new Vector2(0f, .5f);
            handle.sizeDelta = new Vector2(6f, 31f);
            var outline = handle.gameObject.AddComponent<Outline>();
            outline.effectColor = Plum;
            outline.effectDistance = new Vector2(2f, 2f);
            var tip = Instantiate(sideLabel, handle);
            tip.name = "Darkness pointer";
            Place(tip.rectTransform, 0f, 23f, 24f, 22f);
            tip.text = "▼";
            tip.fontSize = 20;
            tip.color = new Color32(255, 213, 65, 255);
            tip.alignment = TextAnchor.MiddleCenter;
            tip.raycastTarget = false;
            polarity.handleRect = handle;
            polarity.direction = Slider.Direction.LeftToRight;
            polarity.minValue = 0f;
            polarity.maxValue = 1f;
            polarity.interactable = false;
        }

        private static RectTransform PolarityRegion(Transform parent, string name, float left, float right, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void PolarityLabel(Transform parent, string caption, float x)
        {
            var label = Instantiate(sideLabel, parent);
            label.name = caption + " label";
            Place(label.rectTransform, x, 0f, 210f, 25f);
            label.text = caption;
            label.fontSize = 16;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
        }

        private void DrawMeter(SheepRound r)
        {
            if (kingDisplayed!=r.King) CreditKing(kingDisplayed,r,null,null);
            polarity.normalizedValue = Mathf.Clamp01(r.Meter);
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
