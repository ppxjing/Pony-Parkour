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
        private void RecordPaidGift(int slot, int count, string id, string name, string avatar)
        {
            // Command suffixes and push points are not verified purchase prices.
            int price = 0;
            foreach (var g in panelGifts)
                if (g.Slot == slot) { price = g.Price; break; }
            if (price <= 0)
            {
                if (missingPrices.Add(slot)) Debug.LogWarning($"No confirmed coin price for gift slot {slot}");
                return;
            }
            var category = slot switch
            {
                5 or 11 or 15 or 7 or ToyGiftQueue.WakeSlot => GiftCategory.Purify,
                6 or 12 or 16 or 8 or 19 => GiftCategory.Darken,
                _ => GiftCategory.Common
            };
            arena.Gifts.Credit(id,name,avatar,category,checked((long)price * count));
        }

        private sealed class RankRow
        {
            public Text Name, Coins, Initial;
            public RawImage Photo;
            public Image Fallback;
            public string Id, Url;
            public long Amount;
            public RectTransform Content, Medal;
            public RawImage Backing;
            public CanvasGroup Opacity;
            public RawImage[] Stars;
            public Vector2 From;
            public float Start, Duration, BumpUntil;
            public bool Rising, New, Crown, Moving, Entering;
        }
        private sealed class AvatarEntry
        {
            public string Url;
            public Texture2D Texture;
            public Coroutine Loading;
        }
        private readonly RankRow[] exits = new RankRow[6];
        private readonly RankRow[] rankRows = new RankRow[6];
        private readonly Dictionary<string,AvatarEntry> rankAvatars = new();
        private readonly List<string> evict = new();

        private void BuildGiftRanks(RectTransform board)
        {
            for (int side=0; side<2; side++)
            {
                bool dark = side == 1;
                string title = dark ? "Darken" : "Purify";
                var dock = Dock(board,title+" rankings",side,1);
                var panel = Group(dock,title+" Top 3",dark ? -142 : 142,-433,240,386);
                panel.anchorMin = panel.anchorMax = new Vector2(side,1);
                Image Art(RectTransform root,string key)
                {
                    var image = root.gameObject.AddComponent<Image>();
                    image.sprite = Resources.Load<Sprite>("UI/"+key);
                    image.raycastTarget = false;
                    return image;
                }
                // The supplied artwork is flattened. Slice its original UVs so each moving
                // card owns its frame and price pill, without leaving a copy behind.
                var texture=Resources.Load<Sprite>("UI/"+title+"-Top3").texture;
                RawImage Slice(RectTransform parent,float left,float top,float width,float height,float centerY)
                {
                    var part=Artwork(parent,texture,"Rank artwork");
                    Place(part.rectTransform,left+width*.5f-120,centerY-top-height*.5f,width,height);
                    part.uvRect=new Rect(left/240,1-(top+height)/386,width/240,height/386);
                    part.raycastTarget=false;
                    return part;
                }
                Slice(panel,0,0,240,80,193);
                Slice(panel,0,80,14,278,193);
                Slice(panel,226,80,14,278,193);
                Slice(panel,0,358,240,28,193);
                for(int j=0;j<2;j++) Slice(panel,14,164+99*j,212,15,193);
                // Keep clipping bounds in scaled artwork units on every canvas size.
                var window=Group(panel,"Rank viewport",0,-24,222,286);
                window.gameObject.AddComponent<RectMask2D>();
                var viewport=Group(window,"Rows",0,24,240,386);
                Color ink = dark ? new Color32(255,249,237,255) : new Color32(8,38,43,255);
                Color digits = new Color32(7,31,37,255);
                Text Label(string str,float x,float y,int w,int h,int size,Color color)
                {
                    var t = BoardLabel(panel,str,x-120,193-y-2,w,h,size);
                    t.resizeTextForBestFit = false;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    t.color = color;
                    return t;
                }
                Label(title.ToUpperInvariant(),144,32,164,54,33,ink);
                for (int k=0;k<6;k++)
                {
                    int i=k%3;
                    int y=123+99*i;
                    bool exit=k>=3;
                    var row=(exit ? exits : rankRows)[side*3+i]=new RankRow();
                    row.Content=Group(viewport,exit ? "Departing viewer" : "Viewer",0,193-y,240,96);
                    int height=i==2 ? 80 : 84;
                    Slice(row.Content,14,y-43,212,height,y);
                    if (!exit)
                    {
                        row.Backing=Slice(panel,14,y-43,212,height,193);
                        row.Backing.uvRect=new Rect(.37f,.73f,.004f,.004f);
                        row.Backing.enabled=false;
                        window.SetAsLastSibling();
                    }
                    row.Opacity=row.Content.gameObject.AddComponent<CanvasGroup>();
                    row.Opacity.blocksRaycasts=false;
                    var mask = Group(panel,"Avatar",-68.5f,193.5f-y,53,53);
                    row.Fallback=Art(Group(panel,"Initial backdrop",-68.5f,193.5f-y,53,53),"AvatarMask");
                    row.Fallback.color=i==1 ? new Color32(48,102,175,255) : i==2 ? new Color32(151,75,34,255) :
                        dark ? new Color32(147,49,111,255) : new Color32(24,103,110,255);
                    Art(mask,"AvatarMask");
                    mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    row.Photo = Group(mask,"Photo",0,0,53,53).gameObject.AddComponent<RawImage>();
                    row.Photo.raycastTarget = row.Photo.enabled = false;
                    row.Initial = Label("",51.5f,y-.5f,53,53,28,Color.white);
                    row.Medal=Group(panel,"Medal",-91,171-y,38,38);
                    Art(row.Medal,"Rank-"+(i+1));
                    var number=Label((i+1).ToString(),29,y+21,34,34,24,digits);
                    AttachToRow(number.rectTransform,row.Medal);
                    row.Name = Label("-",156.5f,y-21,139,44,31,ink);
                    row.Coins = Label("",156.5f,y+19,127,36,27,digits);
                    AttachToRow(row.Fallback.rectTransform,row.Content);
                    AttachToRow(mask,row.Content);
                    AttachToRow(row.Initial.rectTransform,row.Content);
                    AttachToRow(row.Name.rectTransform,row.Content);
                    AttachToRow(row.Coins.rectTransform,row.Content);
                    AttachToRow(row.Medal,row.Content);
                    if(exit)
                    {
                        row.Content.gameObject.SetActive(false);
                        continue;
                    }
                    row.Stars=new RawImage[i==0 ? 8 : 4];
                    for(int j=0;j<row.Stars.Length;j++)
                    {
                        var star=row.Stars[j]=Badge(row.Medal,"Spark",0,0,14,18);
                        star.raycastTarget=star.enabled=false;
                    }
                }
            }
        }

        private static bool FitsRank(Text t,string s) =>
            t.cachedTextGeneratorForLayout.GetPreferredWidth(s,t.GetGenerationSettings(Vector2.zero))
                <= t.rectTransform.rect.width*t.pixelsPerUnit;

        private void SetRankName(Text label,string name)
        {
            label.font = score.font;
            foreach (char c in name)
                if (!label.font.HasCharacter(c) && countFont) { label.font = countFont; break; }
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
                SetRankName(row.Name,name);
                row.Initial.font=row.Name.font;
                row.Initial.text=v==null ? "" : StringInfo.GetNextTextElement(name).ToUpperInvariant();
                row.Coins.text=v==null ? "" : RankAmount(row.Coins,v.Score(i/3));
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