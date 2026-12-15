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
        private HudPose scoreBase;
        private readonly struct HudPose
        {
            public readonly Vector2 position;
            public readonly Vector3 scale;
            public readonly Color color;
            public HudPose(Graphic g)
            {
                position=g.rectTransform.anchoredPosition;
                scale=g.rectTransform.localScale;
                color=g.color;
            }
        }
        private int previousLikes = -1;
        private readonly Texture2D[] stickers = new Texture2D[47];

        [System.Serializable]
        public sealed class Receipt
        {
            public RectTransform root;
            public Text sender, gift, seconds;
            [System.NonSerialized] public RawImage icon;
            [System.NonSerialized] public Font senderFont;
            [System.NonSerialized] public float until;
            [System.NonSerialized] public int previous;
        }
        private readonly Receipt[] receipts = { new(), new(), new(), new() };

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
            var v = Instantiate(Resources.Load<HunterHudView>("HunterHUD/HunterGameplayHUD"),gameplay.transform,false);
            var board=(RectTransform)v.transform;
            board.name="Hunter or Prey";
            board.anchorMin=Vector2.zero;
            board.anchorMax=Vector2.one;
            board.sizeDelta=Vector2.zero;
            board.SetAsFirstSibling();
            score.transform.parent.gameObject.SetActive(false);
            score=v.count;
            countFont=Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" },54);
            var fallback=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(System.Array.IndexOf(Font.GetOSInstalledFontNames(),"Comic Sans MS")>=0)
            {
                var comic=Font.CreateDynamicFontFromOSFont("Comic Sans MS",44);
                foreach(var t in v.GetComponentsInChildren<Text>(true))
                    if(t!=v.countTitle && t.font==fallback) t.font=comic;
            }
            if(v.countTitle.font==fallback) v.countTitle.font=countFont;
            arena.CatchCountTarget=score.rectTransform;
            goalFace=v.plate;
            scoreBase=new HudPose(score);
            likes=v.likes;
            likePanel=v.likePanel;
            likeFill=v.likeFill;
            // Mirror the prefab's right dock without flipping the lettering.
            var rightDock = (RectTransform)v.receipts[0].root.parent;
            var leftDock = Group(rightDock.parent,"Left receipts",0,0,0,0);
            leftDock.anchorMin = leftDock.anchorMax = new Vector2(0,rightDock.anchorMin.y);
            leftDock.pivot = new Vector2(0,rightDock.pivot.y);
            leftDock.sizeDelta = rightDock.sizeDelta;
            leftDock.localScale = rightDock.localScale;
            leftDock.anchoredPosition = Vector2.Scale(rightDock.anchoredPosition,new Vector2(-1,1));
            for (int i=0;i<2;i++)
            {
                var source = receipts[i+2] = v.receipts[i];
                var copy = receipts[i];
                copy.root = Instantiate(source.root,leftDock,false);
                copy.root.anchoredPosition = Vector2.Scale(source.root.anchoredPosition,new Vector2(-1,1));
                Text CopyLabel(Text label) => copy.root.GetChild(label.transform.GetSiblingIndex()).GetComponent<Text>();
                copy.sender = CopyLabel(source.sender);
                copy.gift = CopyLabel(source.gift);
                copy.seconds = CopyLabel(source.seconds);
            }
            foreach(var card in receipts)
            {
                card.icon = Sticker(card.root,16,-190,5,34,30);
                card.senderFont = card.sender.font;
                card.root.gameObject.SetActive(false);
            }
            BindPkBar(v);
            BuildPushButtons(board,v);
            BindRanks(v);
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
            // Keep two rows per side. Other gifts retain their original right-hand stack.
            int lane = System.Array.IndexOf(pushSlots, slot);
            int row = lane >= 0 && lane % 2 == 0 ? 0 : 2;
            var card = receipts[row].until <= receipts[row+1].until ? receipts[row] : receipts[row+1];
            var icon = slot switch {3=>16,4=>20,_=>26};
            card.icon.texture = Resources.Load<Texture2D>("HunterHUD/g"+slot) ?? StickerTexture(icon);
            SetRankName(card.sender, AudienceName(viewer), card.senderFont);
            string title = slot switch {3=>"Bubble",4=>"Pillow",_=>ToyGiftQueue.Effects[slot]};
            card.gift.text = $"sent {title} x{count}";
            // Keep the quantity on the same line even for long gift names.
            var gift = card.gift;
            gift.fontSize = gift.resizeTextMaxSize;
            float available = gift.rectTransform.rect.width;
            if (gift.preferredWidth > available)
                gift.fontSize = Mathf.FloorToInt(gift.fontSize * available / gift.preferredWidth);
            card.until = Time.time+3;
            card.previous = 0;
        }

        private void RefreshHunterBoard(SheepRound round)
        {
            if(previousLikes!=likeRemainder)
            {
                previousLikes = likeRemainder;
                likes.text = $"{likeRemainder} / {LikesPerBox}";
                likeFill.localScale = new Vector3((float)likeRemainder / LikesPerBox, 1, 1);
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
