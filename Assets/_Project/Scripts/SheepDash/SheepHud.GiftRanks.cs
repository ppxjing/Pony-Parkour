using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private readonly HashSet<int> missingPrices = new();
        // The old round's leaderboard is frozen while its results are visible.
        private readonly Queue<(string Id, string Name, string Avatar, GiftCategory Category, long Coins)> nextRoundCredits = new();

        private void ApplyNextRoundCredits()
        {
            while (nextRoundCredits.Count > 0)
            {
                var gift = nextRoundCredits.Dequeue();
                arena.Gifts.Credit(gift.Id, gift.Name, gift.Avatar, gift.Category, gift.Coins);
            }
        }

        private void RecordPaidGift(int slot, int count, string id, string name, string avatar)
        {
            // Command suffixes and push points are not verified purchase prices.
            int price = 0;
            GiftCategory category = default;
            foreach (var g in panelGifts)
                if (g.Slot == slot) { price = g.Price; category = g.Category; break; }
            if (price <= 0)
            {
                if (missingPrices.Add(slot)) Debug.LogWarning($"No confirmed coin price for gift slot {slot}");
                return;
            }
            long coins = checked((long)price * count);
            if (arena.Round.Status is RoundStatus.Playing or RoundStatus.Paused)
                arena.Gifts.Credit(id, name, avatar, category, coins);
            else
                nextRoundCredits.Enqueue((id, name, avatar, category, coins));
        }

        [Serializable]
        public sealed class RankRow
        {
            public Text Name, Coins, Initial;
            [NonSerialized] public RawImage CoinIcon;
            [NonSerialized] public Vector3 baseScale, medalScale, coinScale;
            [NonSerialized] public Quaternion medalRotation;
            [NonSerialized] public Font nameFont;
            public RawImage Photo;
            public Image Fallback;
            [NonSerialized] public string Id, Url;
            [NonSerialized] public long Amount;
            public RectTransform Content, Medal;
            public CanvasGroup Opacity;
            public RawImage[] Stars;
            [NonSerialized] public Vector2 From;
            [NonSerialized] public float Start, Duration, BumpUntil;
            [NonSerialized] public bool Rising, New, Crown, Moving, Entering;
        }
        private sealed class AvatarEntry
        {
            public string Url;
            public Texture2D Texture;
            public Coroutine Loading;
        }
        private readonly RankRow[] exits = new RankRow[6];
        private RankRow[] rankRows = new RankRow[6];
        private readonly Dictionary<string,AvatarEntry> rankAvatars = new();
        private readonly List<string> evict = new();

        private readonly Vector2[] rowHomes=new Vector2[6];
        private static Texture2D rankCoin;

        private static RawImage AddRankCoin(RectTransform amount)
        {
            if (!rankCoin)
            {
                // A dark rim keeps the gold visible against both card colours.
                rankCoin=new Texture2D(64,64,TextureFormat.RGBA32,true)
                    { name="Rank coin", wrapMode=TextureWrapMode.Clamp };
                for (int y=0;y<64;y++)
                for (int x=0;x<64;x++)
                {
                    float u=x-31.5f, v=y-31.5f;
                    float radius=Mathf.Sqrt(u*u+v*v);
                    Color32 pixel=radius>31 ? new Color32(0,0,0,0) :
                        radius>26 ? new Color32(77,37,9,255) :
                        radius>21 ? (v>u ? new Color32(255,249,156,255) : new Color32(255,179,24,255)) :
                        radius>17 ? new Color32(209,107,4,255) :
                        Mathf.Abs(u)<5 && Mathf.Abs(v)<13 ? new Color32(255,251,174,255) :
                        new Color32(255,188,12,255);
                    rankCoin.SetPixel(x,y,pixel);
                }
                rankCoin.Apply(true,true);
            }
            var icon=new GameObject("Rank coin",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            icon.texture=rankCoin;
            icon.raycastTarget=false;
            var rect=icon.rectTransform;
            rect.SetParent(amount,false);
            rect.anchorMin=rect.anchorMax=new Vector2(1,.5f);
            rect.sizeDelta=Vector2.one*52;
            rect.anchoredPosition=new Vector2(34,0);
            return icon;
        }

        private void BindRanks(HunterHudView v)
        {
            rankRows=v.rows;
            for(int i=0;i<rankRows.Length;i++)
            {
                var row=rankRows[i];
                rowHomes[i]=row.Content.anchoredPosition;
                row.baseScale=row.Content.localScale;
                row.medalScale=row.Medal.localScale;
                row.medalRotation=row.Medal.localRotation;
                row.coinScale=row.Coins.rectTransform.localScale;
                row.nameFont=row.Name.font;
                LayoutRankName(row,i<3);
                row.Coins.text="";
                row.CoinIcon=AddRankCoin(row.Coins.rectTransform);
                // Exit copies only play for occupied rows, so keep their coin visible.
                var copy=Instantiate(row.Content,row.Content.parent,false);
                row.CoinIcon.enabled=false;
                copy.name="Departing viewer";
                copy.gameObject.SetActive(false);
                T Match<T>(T source) where T:Component
                {
                    var all=row.Content.GetComponentsInChildren<T>(true);
                    return copy.GetComponentsInChildren<T>(true)[Array.IndexOf(all,source)];
                }
                exits[i]=new RankRow { Content=copy,Photo=Match(row.Photo),Name=Match(row.Name),
                    Initial=Match(row.Initial),Coins=Match(row.Coins),Fallback=Match(row.Fallback),
                    Opacity=Match(row.Opacity) };
            }
        }

        // Extend the card toward the play area, keeping the outside edge and score column clear.
        // Configure before cloning so departing viewers retain the same layout.
        private static void LayoutRankName(RankRow row,bool left)
        {
            const float extra=156f;
            var viewport=row.Content.GetComponentInParent<RectMask2D>(true);
            if(viewport) viewport.padding=left ? new Vector4(0,0,-extra,0) : new Vector4(-extra,0,0,0);
            var background=(RectTransform)row.Content.GetChild(0);
            var name=row.Name.rectTransform;
            var coins=row.Coins.rectTransform;
            float shift=left ? 0 : -extra;
            foreach(RectTransform child in row.Content)
            {
                if(child==background)
                {
                    child.sizeDelta+=Vector2.right*extra;
                    child.anchoredPosition+=Vector2.right*(shift+extra/2);
                }
                else if(child==coins) child.anchoredPosition+=Vector2.right*(shift+extra-32);
                else child.anchoredPosition+=Vector2.right*shift;
            }
            float start=name.anchoredPosition.x-name.rect.width*name.localScale.x/2;
            float end=coins.anchoredPosition.x-coins.rect.width*coins.localScale.x/2-8;
            name.anchoredPosition=new Vector2((start+end)/2,1);
            name.sizeDelta=new Vector2((end-start)/name.localScale.x,80);
            row.Name.supportRichText=false;
            row.Name.horizontalOverflow=HorizontalWrapMode.Wrap;
            row.Name.verticalOverflow=VerticalWrapMode.Truncate;
            row.Name.resizeTextForBestFit=true;
            row.Name.resizeTextMinSize=1;
        }

        private static string WrapRankName(Text label,string name)
        {
            // Best Fit shrinks unbroken handles to one line. Break at a text element boundary.
            if(label.preferredWidth<=label.rectTransform.rect.width*1.6f) return name;
            var offsets=StringInfo.ParseCombiningCharacters(name);
            return offsets.Length<2 ? name : name.Insert(offsets[offsets.Length/2],"\n");
        }

        private static bool FitsRank(Text t,string s) =>
            t.cachedTextGeneratorForLayout.GetPreferredWidth(s,t.GetGenerationSettings(Vector2.zero))
                <= t.rectTransform.rect.width*t.pixelsPerUnit;

        private void SetViewerFont(Text label,string name,Font font)
        {
            label.font = font;
            foreach (char c in name)
                if (!label.font.HasCharacter(c) && countFont) { label.font = countFont; break; }
        }

        private void SetRankName(Text label,string name,Font font)
        {
            SetViewerFont(label,name,font);
            if (FitsRank(label,name)) { label.text=name; return; }
            var chars = StringInfo.GetTextElementEnumerator(name);
            string part="";
            while (chars.MoveNext())
            {
                var next = part+chars.GetTextElement();
                if (!FitsRank(label,next+"…")) break;
                part=next;
            }
            label.text=part+"…";
        }

        private static string RankAmount(Text label,long amount)
        {
            var culture=CultureInfo.InvariantCulture;
            string full=amount.ToString("N0",culture);
            if (FitsRank(label,full)) return full;
            int power=amount>=1000000000 ? 3 : amount>=1000000 ? 2 : 1;
            double n=amount/Math.Pow(1000,power);
            string shortForm=n.ToString("0.#",culture)+" KMB"[power];
            if (FitsRank(label,shortForm)) return shortForm;
            shortForm=n.ToString("0",culture)+" KMB"[power];
            return FitsRank(label,shortForm) ? shortForm : amount.ToString("0.#E0",culture);
        }

        private void RefreshGiftRanks(bool reset=false)
        {
            PrepareRankMoves(reset);
            for (int i=0;i<6;i++)
            {
                var row=rankRows[i];
                var v=arena.Gifts.Leader(i/3,i%3,out row.Id);
                row.Url=v?.Avatar;
                string name=v?.Name.Replace('\n',' ').Replace('\r',' ') ?? "-";
                SetViewerFont(row.Name,name,row.nameFont);
                row.Name.text=name;
                row.Name.text=WrapRankName(row.Name,name);
                row.Initial.font=row.Name.font;
                row.Initial.text=v==null ? "" : StringInfo.GetNextTextElement(name).ToUpperInvariant();
                row.Coins.text=v==null ? "" : RankAmount(row.Coins,v.Score(i/3));
                row.CoinIcon.enabled=v!=null;
                row.Photo.enabled=false;
                row.Photo.texture=null;
                row.Fallback.enabled=v!=null;
                row.Initial.enabled=true;
            }
            TrimRankAvatars();
            BindRankAvatars();
        }

        private void TrimRankAvatars()
        {
            evict.Clear();
            foreach (var pair in rankAvatars)
            {
                bool keep=false;
                foreach (var row in rankRows)
                    if (row.Id==pair.Key && row.Url==pair.Value.Url) { keep=true; break; }
                if (!keep)
                    foreach(var row in exits)
                        if(row.Moving && row.Photo.texture && row.Photo.texture==pair.Value.Texture) {keep=true;break;}
                if (!keep) evict.Add(pair.Key);
            }
            foreach (string id in evict) RemoveAvatar(id);
        }

        private void BindRankAvatars()
        {
            foreach (var row in rankRows)
            {
                if (string.IsNullOrEmpty(row.Url)) continue;
                if (!rankAvatars.TryGetValue(row.Id,out var entry))
                {
                    if (!Uri.TryCreate(row.Url,UriKind.Absolute,out var url) ||
                        (url.Scheme!="https" && url.Scheme!="http")) continue;
                    rankAvatars[row.Id]=entry=new AvatarEntry {Url=row.Url};
                    entry.Loading=StartCoroutine(FetchRankAvatar(row.Id,entry));
                }
                if (entry.Texture) ShowRankPhoto(row,entry.Texture);
            }
        }

        private static void ShowRankPhoto(RankRow row,Texture2D photo)
        {
            row.Photo.texture=photo;
            row.Photo.enabled=true;
            row.Initial.enabled=false;
        }

        private IEnumerator FetchRankAvatar(string id,AvatarEntry entry)
        {
            using var request=UnityWebRequestTexture.GetTexture(entry.Url,true);
            request.timeout=6;
            yield return request.SendWebRequest();
            entry.Loading=null;
            if (request.result!=UnityWebRequest.Result.Success ||
                !rankAvatars.TryGetValue(id,out var current) || current!=entry) yield break;
            entry.Texture=DownloadHandlerTexture.GetContent(request);
            foreach (var row in rankRows)
                if (row.Id==id && row.Url==entry.Url) ShowRankPhoto(row,entry.Texture);
        }

        private void RemoveAvatar(string id)
        {
            var entry=rankAvatars[id];
            if (entry.Loading!=null) StopCoroutine(entry.Loading);
            if (entry.Texture) Destroy(entry.Texture);
            rankAvatars.Remove(id);
        }

        private void ReleaseRankAvatars()
        {
            evict.Clear();
            evict.AddRange(rankAvatars.Keys);
            foreach (string id in evict) RemoveAvatar(id);
        }
    }
}
