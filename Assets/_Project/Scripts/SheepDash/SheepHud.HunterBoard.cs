using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly Color BoardInk = new Color32(4,35,40,255);
        private RectTransform marker, likePanel, likeFill;
        private Text likes;
        private Font countFont;
        private const float CountX = -14;
        private int previousLikes = -1;
        private readonly Texture2D[] stickers = new Texture2D[47];

        private sealed class Receipt
        {
            public RectTransform root;
            public Text sender, gift, seconds;
            public RawImage icon;
            public float until;
            public int previous;
        }
        private readonly Receipt[] receipts = { new(), new() };

        private RectTransform Group(Transform parent, string title, float x, float y, float w, float h)
        {
            var r = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            Place(r,x,y,w,h);
            return r;
        }

        // Coordinates use the 1678 x 937 source canvas, centered on the gameplay viewport.
        private Texture2D StickerTexture(int id) => stickers[id] ??= Resources.Load<Texture2D>("HunterHUD/" + id);

        private RawImage Sticker(Transform parent, int id, float x, float y, float w=0, float h=0)
        {
            var tex = StickerTexture(id);
            var art = Artwork(parent,tex,"Layer " + id);
            Place(art.rectTransform,x,y,w>0?w:tex.width,h>0?h:tex.height);
            return art;
        }

        private Text BoardLabel(Transform parent, string caption, float x,float y,float w,float h,int size)
        {
            var t = new GameObject("Caption",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent,false);
            // Render dynamic type at twice the display resolution for fractional canvas scales.
            Place(t.rectTransform,x,y+2,w*2,h*2);
            t.rectTransform.localScale = Vector3.one * .5f;
            t.font = score.font;
            t.color = BoardInk;
            t.fontStyle = FontStyle.BoldAndItalic;
            t.alignment = TextAnchor.MiddleCenter;
            t.supportRichText = t.raycastTarget = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 20;
            t.resizeTextMaxSize = t.fontSize = size*2;
            t.text = caption;
            return t;
        }

        private RectTransform hudRect;
        private Rect lastSafeArea;
        private Vector2Int lastScreen;

        private void FitGameplayViewport()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (screen == lastScreen && safe == lastSafeArea) return;
            if (screen.x <= 0 || screen.y <= 0) return;
            lastScreen = screen;
            lastSafeArea = safe;
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0,0,screen.x,screen.y);

            // Expand already fits the entire window. Only compensate for hardware insets.
            float fit = Mathf.Min(safe.width / 1280f, safe.height / 720f)
                      / Mathf.Min(screen.x / 1280f, screen.y / 720f);
            Vector2 center = safe.center / (Vector2)screen;
            Vector2 half = safe.size / (Vector2)screen * (.5f / fit);
            hudRect.pivot = Vector2.one * .5f;
            hudRect.anchorMin = center - half;
            hudRect.anchorMax = center + half;
            hudRect.sizeDelta = hudRect.anchoredPosition = Vector2.zero;
            hudRect.localScale = Vector3.one * fit;
        }

        // Keep each cluster in artwork coordinates while its pivot follows a viewport edge.
        private RectTransform Dock(Transform parent, string title, float x, float y)
        {
            var dock = Group(parent,title,0,0,1678,937);
            dock.anchorMin = dock.anchorMax = dock.pivot = new Vector2(x,y);
            dock.localScale = Vector3.one * (1280f/1678);
            return dock;
        }

        private static void Pin(RectTransform item, float x, float y)
        {
            item.anchorMin = item.anchorMax = new Vector2(x,y);
            item.anchoredPosition += new Vector2((.5f-x)*1280,(.5f-y)*720);
        }

        private void BuildHunterBoard()
        {
            if (System.Array.IndexOf(Font.GetOSInstalledFontNames(),"Comic Sans MS") >= 0)
                score.font = Font.CreateDynamicFontFromOSFont("Comic Sans MS",44);
            var board = Group(gameplay.transform,"Hunter or Prey",0,0,0,0);
            board.anchorMin = Vector2.zero;
            board.anchorMax = Vector2.one;
            board.SetAsFirstSibling();
            var top = Dock(board,"Top",.5f,1);
            var left = Dock(board,"Bottom left",0,0);
            var right = Dock(board,"Top right",1,1);
            var plate = (RectTransform)score.transform.parent;
            plate.SetParent(top,false);
            plate.GetComponent<Image>().enabled = false;
            Place(plate,0,400,488,153);
            plate.localScale = Vector3.one * .82f;
            goalFace = Sticker(plate,4,0,0);
            var caption = BoardLabel(plate, "抓羊数量", -131, 0, 118, 52, 27);
            countFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" }, 54);
            caption.font = countFont;
            caption.fontStyle = FontStyle.Bold;
            score.transform.SetAsLastSibling();
            BoardLabel(plate, "/ " + SheepRound.MaxSheep, 105, -2, 132, 56, 38);
            Place(score.rectTransform,CountX,0,196,112);
            arena.CatchCountTarget = score.rectTransform;
            score.rectTransform.localScale = Vector3.one*.5f;
            score.alignment = TextAnchor.MiddleCenter;
            score.resizeTextForBestFit = true;
            score.resizeTextMinSize = 18;
            score.resizeTextMaxSize = score.fontSize = 76;
            score.fontStyle = FontStyle.BoldAndItalic;

            likePanel = Group(left,"Like box",-667,-237,286,155);
            Sticker(likePanel,25,0,0);
            Sticker(likePanel,26,-85,4);
            Sticker(likePanel,27,41,32);
            likes = BoardLabel(likePanel,"",31,2,150,32,24);
            // Stretch a clean portion of the empty track, then clip the gold strip to the live count.
            var track = Sticker(likePanel,29,41,-34,126,30);
            Sticker(likePanel,29,-29.5f,-34,15,30).uvRect = new Rect(1,0,-15f/156,1);
            Sticker(likePanel,29,111.5f,-34,15,30).uvRect = new Rect(141f/156,0,15f/156,1);
            track.uvRect = new Rect(.65f,0,.18f,1);
            var fill = Sticker(likePanel,29,-31,-34,144,20);
            fill.uvRect = new Rect(.12f,.18f,.25f,.64f);
            likeFill = fill.rectTransform;
            likeFill.pivot = new Vector2(0,.5f);

            BuildPkBar(top);
            BuildPushButtons(board);
            // Later siblings draw over every flight label, including both avatar masks.
            BuildGiftRanks(board);

            for(int i=0;i<receipts.Length;i++)
            {
                var card = receipts[i];
                card.root = Group(right,"Gift receipt",404,54-110*i,360,114);
                card.root.localScale=Vector3.one*.88f;
                Sticker(card.root,46,0,0);
                Sticker(card.root,43,-127,-4,67,54);
                card.sender = BoardLabel(card.root,"",-16,10,150,29,21);
                card.gift = BoardLabel(card.root,"",-16,-17,151,29,21);
                card.icon = Sticker(card.root,16,82,-3,62,50);
                card.seconds = BoardLabel(card.root,"",132,-6,41,31,21);
                card.root.gameObject.SetActive(false);
            }
            foreach(var label in new[]{sideLabel,warning,meterText,likeBoxLabel,commentNotice})
            {
                label.color = Color.white;
                label.gameObject.AddComponent<Outline>().effectColor = Plum;
            }
            Place(likeBoxLabel.rectTransform,-460,-133,335,36);
            Place(meterText.rectTransform,0,-160,480,32);
            Place(commentNotice.rectTransform,0,-208,550,30);
            Place(sideLabel.rectTransform,-440,-86,228,46);
            Place(portrait.rectTransform,-576,-86,38,38);
            Place(bubbleCard,427,-171,366,100);
            Pin(likeBoxLabel.rectTransform,0,0);
            Pin(commentNotice.rectTransform,.5f,0);
            Pin(sideLabel.rectTransform,.5f,1);
            Pin(portrait.rectTransform,.5f,1);
            Pin(bubbleCard,1,.5f);
            bubbleCard.GetComponent<Image>().enabled = false;
            Sticker(bubbleCard,46,0,0,366,100).transform.SetAsFirstSibling();
            var avatar = (RectTransform)bubbleInitial.transform.parent;
            Place(avatar,-135,-3,44,44);
            avatar.GetComponent<Image>().color = new Color32(255,207,74,255);
            Place(bubbleSenderLabel.rectTransform,25,9,258,24);
            Place(bubbleStatusLabel.rectTransform,25,-14,258,24);
            foreach(var line in new[]{bubbleInitial,bubbleSenderLabel,bubbleStatusLabel})
            {
                line.color = BoardInk;
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = 10;
                line.resizeTextMaxSize = line.fontSize;
            }
            foreach(var ranks in new[]{catchRanks,chaseRanks})
                ranks.transform.parent.gameObject.SetActive(false);
        }

        private void ShowReceipt(int slot,int count,string viewer)
        {
            if (!receipts[0].root) return;
            var card = receipts[0].until <= receipts[1].until ? receipts[0] : receipts[1];
            var icon = slot switch {3=>16,4=>20,_=>26};
            card.icon.texture = Resources.Load<Texture2D>("HunterHUD/g"+slot) ?? StickerTexture(icon);
            card.sender.text = AudienceName(viewer)+" sent";
            string title = slot switch {3=>"Bubble",4=>"Pillow",_=>ToyGiftQueue.Effects[slot]};
            card.gift.text = title+" x"+count;
            card.until = Time.time+3;
            card.previous = 0;
        }

        private void RefreshHunterBoard(SheepRound round)
        {
            if(previousLikes!=likeRemainder)
            {
                previousLikes = likeRemainder;
                likes.text = $"{likeRemainder} / {LikesPerBox}";
                likeFill.sizeDelta = new Vector2(144f*likeRemainder/LikesPerBox,20);
            }
            foreach(var card in receipts)
            {
                int left = Mathf.CeilToInt(card.until-Time.time);
                card.root.gameObject.SetActive(left>0);
                if(left>0 && left!=card.previous)
                {
                    card.previous = left;
                    card.seconds.text = left+"s";
                }
            }
        }
    }
}
