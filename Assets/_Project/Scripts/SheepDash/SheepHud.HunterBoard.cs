using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static readonly Color BoardInk = new Color32(4,35,40,255);
        private RectTransform marker, likePanel, likeFill, identity;
        private RawImage identityIcon;
        private Text identityTitle, identityGoal, likes;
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
        private RawImage Sticker(Transform parent, int id, float x, float y, float w=0, float h=0)
        {
            var tex = stickers[id] ??= Resources.Load<Texture2D>("HunterHUD/" + id);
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

        private Text hunterWord, preyWord;
        private CorruptionFill corruptionFill;

        // The 520 x 77 frame has a 504 x 50 opening. Bleed under its ink on all sides.
        private sealed class CorruptionFill : MaskableGraphic
        {
            public override Texture mainTexture => Texture2D.whiteTexture;
            private float split;
            public void SetSplit(float x)
            {
                if (split == x) return;
                split = x;
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper mesh)
            {
                mesh.Clear();
                float radius = rectTransform.rect.height * .5f;
                float half = rectTransform.rect.width * .5f;
                Color32 light = new Color32(247,241,232,255);
                Color32 dark = new Color32(40,29,46,255);
                // Both colours share the same boundary, including inside the round ends.
                const int steps = 16;
                for (int i = 0; i <= steps; i++)
                {
                    float angle = Mathf.PI * i / steps;
                    float y = -radius * Mathf.Cos(angle);
                    float edge = half - radius + radius * Mathf.Sin(angle);
                    float x = Mathf.Clamp(split,-edge,edge);
                    mesh.AddVert(new Vector2(-edge,y),light,Vector2.zero);
                    mesh.AddVert(new Vector2(x,y),light,Vector2.zero);
                    mesh.AddVert(new Vector2(x,y),dark,Vector2.zero);
                    mesh.AddVert(new Vector2(edge,y),dark,Vector2.zero);
                    if (i == 0) continue;
                    for (int j = i*4-4; j <= i*4-2; j += 2)
                    {
                        mesh.AddTriangle(j,j+4,j+1);
                        mesh.AddTriangle(j+1,j+4,j+5);
                    }
                }
            }
        }
        private RawImage hunterFace, preyFace;
        private static readonly Color RoleGold = new Color32(255,212,35,255);

        private Text ModeLabel(Transform bar, string title, float x)
        {
            var label = BoardLabel(bar,title,x,4,190,48,37);
            label.color = RoleGold;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = BoardInk;
            outline.effectDistance = new Vector2(4,-4);
            return label;
        }

        private CanvasGroup switchTicks;
        private static readonly Color SwitchCyan = new Color32(76,229,245,255);

        private sealed class SwitchPointer : MaskableGraphic
        {
            public override Texture mainTexture => Texture2D.whiteTexture;

            protected override void OnPopulateMesh(VertexHelper mesh)
            {
                mesh.Clear();
                void Triangle(float halfWidth, float top, float bottom, Color32 tint)
                {
                    int first = mesh.currentVertCount;
                    mesh.AddVert(new Vector2(-halfWidth,top),tint,Vector2.zero);
                    mesh.AddVert(new Vector2(halfWidth,top),tint,Vector2.zero);
                    mesh.AddVert(new Vector2(0,bottom),tint,Vector2.zero);
                    mesh.AddTriangle(first,first+1,first+2);
                }
                Triangle(15,9,-9,BoardInk);
                Triangle(9,6,-4,SwitchCyan);
            }
        }

        private DriftFlow driftFlow;

        // The growing colour pushes the thumb from behind. The mode name stays on the other side.
        private sealed class DriftFlow : MaskableGraphic
        {
            private float phase, direction, room;
            public override Texture mainTexture => Texture2D.whiteTexture;

            public void Refresh(SheepRound round, float x)
            {
                bool active = round.ShowDrift && round.DriftRate != 0;
                if (gameObject.activeSelf != active) gameObject.SetActive(active);
                if (!active) return;

                direction = round.Side == Polarity.Catch ? -1 : 1;
                rectTransform.anchoredPosition = new Vector2(x,0);
                room = 215 - Mathf.Abs(x); // Leave clearance for both sheep portraits.
                float seconds = round.PointsToSwitch / round.DriftPerSecond;
                float speed = Mathf.Lerp(2.5f, 1.05f, Mathf.Clamp01(seconds / 12f));
                phase = Mathf.Repeat(phase + Time.deltaTime * speed, 1);
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper mesh)
            {
                mesh.Clear();
                bool dark = direction < 0;
                Color edge = dark ? new Color32(160,62,255,255) : new Color32(211,116,4,255);
                Color core = dark ? new Color32(244,200,255,255) : new Color32(255,255,223,255);
                void Chevron(float offset, float width, float height, float stroke, Color tint)
                {
                    int n = mesh.currentVertCount;
                    void Vertex(float x, float y) =>
                        mesh.AddVert(new Vector2(direction * (x-offset),y),tint,Vector2.zero);
                    Vertex(-width,height); Vertex(stroke-width,height);
                    Vertex(0,0); Vertex(stroke,0);
                    Vertex(-width,-height); Vertex(stroke-width,-height);
                    for (int j=n;j<n+4;j+=2)
                    {
                        mesh.AddTriangle(j,j+1,j+2);
                        mesh.AddTriangle(j+2,j+1,j+3);
                    }
                }

                // Near an endpoint the growing segment is narrower than a single arrow.
                if (room < 41)
                {
                    Chevron(3 - 1.5f*Mathf.Sin(phase*2*Mathf.PI),5,10,6,dark ? new Color32(91,34,150,255) : BoardInk);
                    return;
                }
                int count = Mathf.Clamp(1 + (int)((room-41)/24),1,3);
                for (int i=0;i<count;i++)
                {
                    float wave = .5f + .5f*Mathf.Cos(2*Mathf.PI*(phase+i*.25f));
                    float x = 27 + 24*i - 5*wave;
                    float h = 12 + 3*wave;
                    Color glow = dark ? edge : RoleGold;
                    glow.a = .2f + .25f*wave;
                    Chevron(x+4,11,h+4,16,glow);
                    Chevron(x+2,11,h+2,12,edge);
                    Chevron(x,11,h,8,Color.Lerp(dark ? new Color32(198,124,255,255) : RoleGold,core,wave));
                }
            }
        }

        private void BuildSwitchPoint(RectTransform bar)
        {
            var center = Group(bar,"Switch point",0,0,0,0);
            switchTicks = center.gameObject.AddComponent<CanvasGroup>();
            void Tick(float y, float w, float h, Color color)
            {
                var mark = Artwork(center,Texture2D.whiteTexture,"Tick");
                Place(mark.rectTransform,0,y,w,h);
                mark.color = color;
            }
            for (int y = -16; y <= 16; y += 16)
            {
                Tick(y,6,11,BoardInk);
                Tick(y,2,7,SwitchCyan);
            }
            marker = Sticker(bar,42,0,0).rectTransform;
            var tip = Group(bar,"Switch pointer",0,56,30,18).gameObject;
            tip.AddComponent<CanvasRenderer>();
            tip.AddComponent<SwitchPointer>().raycastTarget = false;
            var flow = Group(bar,"Drift arrows",0,0,184,44);
            flow.gameObject.AddComponent<CanvasRenderer>();
            driftFlow = flow.gameObject.AddComponent<DriftFlow>();
            driftFlow.raycastTarget = false;
            flow.gameObject.SetActive(false);
        }

        private void DrawCorruption(float darkness)
        {
            // Corruption is the purple share, filled from the right edge.
            float x = Mathf.Lerp(248,-248,darkness);
            corruptionFill.SetSplit(x);
            switchTicks.alpha = Mathf.InverseLerp(22f,42f,Mathf.Abs(x));
            marker.anchoredPosition = new Vector2(x,0);
        }

        private float guideStart;
        private int guideTurn = -1;
        private readonly Texture2D[] guideIcons = new Texture2D[ToyGiftQueue.Commands.Length];
        private readonly RectTransform[] guidePages = new RectTransform[5];

        private void ShowGuidePage(int index)
        {
            if (index == guideTurn) return;
            if (guideTurn >= 0) guidePages[guideTurn].gameObject.SetActive(false);
            guideTurn = index;
            guidePages[index].gameObject.SetActive(true);
        }

        private void BuildGuide(RectTransform guide)
        {
            var pages = new (bool help, (int slot,string title)[] items)[] {
                (true, new[]{(5,"Purify"),(3,"Bubble"),(1,"Star Boost"),(7,"Light Dice")}),
                (false,new[]{(6,"Darken"),(4,"Pillow"),(20,"Banana"),(8,"Dark Dice")}),
                (true, new[]{(9,"Clones"),(13,"Rocket"),(23,"Parcel"),(24,"Claw")}),
                (false,new[]{(21,"Dryer"),(22,"Vacuum"),(17,"Train"),(19,"Big Foot")}),
                (true, new[]{(2,"Name Sheep"),(14,"Slots"),(25,"Wake Up")})
            };
            var helpTab = Resources.Load<Texture2D>("HunterHUD/HelpActive");
            var trickTab = Resources.Load<Texture2D>("HunterHUD/TrickActive");
            for(int page=0;page<pages.Length;page++)
            {
                var root = guidePages[page] = Group(guide,"Guide page "+(page+1),0,0,288,490);
                var (help, items) = pages[page];
                // Cover the baked-in labels with a wider checked tab and a recessed inactive tab.
                var tabs = Artwork(root,help ? helpTab : trickTab,"Gift category");
                Place(tabs.rectTransform,0,127,250,52);
                BoardLabel(root,help ? "HELP" : "TRICK",help ? -36 : 62,127,99,40,27);
                BoardLabel(root,help ? "TRICK" : "HELP",help ? 72 : -72,127,84,32,17)
                    .color = new Color32(188,199,209,255);
                for (int i=0;i<items.Length;i++)
                {
                    var (slot,title) = items[i];
                    int price = System.Array.Find(panelGifts,g => g.Slot == slot).Price;
                    float y = (items.Length==3 ? 60-100*i : 75-79*i);
                    int layer = slot switch { 5=>8, 6=>12, 3=>16, 4=>20, _=>0 };
                    if (layer!=0)
                    {
                        guideIcons[slot] = Sticker(root,layer,-67,y).texture as Texture2D;
                        Sticker(root,layer+1,63,y+19);
                    }
                    else
                    {
                        guideIcons[slot] = Resources.Load<Texture2D>("HunterHUD/g"+slot);
                        Place(Artwork(root,guideIcons[slot],title).rectTransform,-67,y,87.5f,70);
                        BoardLabel(root,title,61,y+19,139,36,24);
                    }
                    Sticker(root,10+4*i,66,y-17);
                    if (price==10) Sticker(root,11+4*i,66,y-16);
                    else BoardLabel(root,price+(price==1?" coin":" coins"),66,y-16,98,28,18);
                }
                for(int j=0;j<pages.Length;j++)
                {
                    var dot = Sticker(root,24,(j-2)*29,-211,23,25);
                    dot.uvRect = new Rect((j==page?2f:36f)/113,0,23f/113,1);
                }
                root.gameObject.SetActive(false);
            }
            ShowGuidePage(0);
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
            var left = Dock(board,"Left",0,.5f);
            var right = Dock(board,"Top right",1,1);
            var bottomLeft = Dock(board,"Bottom left",0,0);
            var bottomRight = Dock(board,"Bottom right",1,0);
            var bottom = Dock(board,"Bottom",.5f,0);
            var plate = (RectTransform)score.transform.parent;
            plate.SetParent(top,false);
            plate.GetComponent<Image>().enabled = false;
            Place(plate,0,373,488,153);
            goalFace = Sticker(plate,4,0,0);
            Sticker(plate,5,4,25);
            score.transform.SetAsLastSibling();
            Place(score.rectTransform,4,-9,632,112);
            score.rectTransform.localScale = Vector3.one*.5f;
            score.alignment = TextAnchor.MiddleCenter;
            score.resizeTextForBestFit = true;
            score.resizeTextMinSize = 18;
            score.resizeTextMaxSize = score.fontSize = 88;
            score.fontStyle = FontStyle.BoldAndItalic;

            var guide = Group(left,"Gift guide",-672,105,288,490);
            Sticker(guide,7,0,0);
            BuildGuide(guide);
            likePanel = Group(left,"Like box",-672,-228,286,155);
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
            Sticker(bottomLeft,30,-636,-418);
            Sticker(bottomLeft,32,-775,-418);
            BoardLabel(bottomLeft,"Comment CATCH or RUN",-603,-405,268,26,20);
            BoardLabel(bottomLeft,"to push the bar",-603,-429,268,26,20);
            Sticker(bottomRight,30,636,-418);
            Sticker(bottomRight,35,497,-418);
            Sticker(bottomRight,36,672,-400);
            Sticker(bottomRight,37,672,-431);

            var bar = Group(bottom,"Corruption",0,-411,496,48);
            var fillRoot = Group(bar,"Corruption fill",0,0,510,56).gameObject;
            fillRoot.AddComponent<CanvasRenderer>();
            corruptionFill = fillRoot.AddComponent<CorruptionFill>();
            corruptionFill.raycastTarget = false;
            Sticker(bar,39,0,-5);
            BuildSwitchPoint(bar);
            hunterWord = ModeLabel(bar,"CATCH",-120);
            preyWord = ModeLabel(bar,"RUN",116);
            hunterFace = Sticker(bar,43,-290,9);
            preyFace = Sticker(bar,44,285,9);
            foreach(var arrow in giftArrows) arrow.transform.SetParent(bar,false);

            identity = Group(top,"Identity change",0,224,630,106);
            identityIcon = Sticker(identity,43,-228,0,138,110);
            identityTitle = BoardLabel(identity,"",75,20,474,64,49);
            identityGoal = BoardLabel(identity,"",75,-25,460,45,33);
            foreach(var line in new[]{identityTitle,identityGoal})
            {
                line.color = new Color32(197,23,24,255);
                var stroke = line.gameObject.AddComponent<Outline>();
                stroke.effectColor = Color.white;
                stroke.effectDistance = new Vector2(4,-4);
            }
            for(int i=0;i<receipts.Length;i++)
            {
                var card = receipts[i];
                card.root = Group(right,"Gift receipt",644,281-124*i,360,114);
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
            Place(likeBoxLabel.rectTransform,-460,-261,335,36);
            Place(meterText.rectTransform,0,-226,530,24);
            Place(commentNotice.rectTransform,0,-208,550,30);
            Place(sideLabel.rectTransform,-320,309,228,46);
            Place(portrait.rectTransform,-456,309,38,38);
            Place(bubbleCard,427,-166,366,100);
            Pin(likeBoxLabel.rectTransform,0,.5f);
            Pin(meterText.rectTransform,.5f,0);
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

        private const float IdentityDuration = 3f;
        private float identityAge;

        private void SetIdentity(bool hunter)
        {
            identityAge = float.IsNegativeInfinity(roleChanged) ? IdentityDuration : 0f;
            identity.gameObject.SetActive(false);
            // The marker represents the exact value. Identify the player independently of its position.
            var selected = hunter ? hunterFace : preyFace;
            var other = hunter ? preyFace : hunterFace;
            selected.color = Color.white;
            other.color = hunter ? new Color32(71,78,92,255) : new Color32(120,125,140,255);
            selected.rectTransform.localScale = Vector3.one;
            other.rectTransform.localScale = Vector3.one * .72f;
            hunterWord.enabled = hunter;
            preyWord.enabled = !hunter;
            identityTitle.text = hunter ? "CATCH!" : "RUN!";
            identityGoal.text = hunter ? "CATCH THE SHEEP!" : "RUN FROM THE SHEEP!";
            identityIcon.texture = stickers[hunter ? 43 : 44];
            if (gameplay.activeInHierarchy && !float.IsNegativeInfinity(roleChanged))
                giftPulse[hunter ? 0 : 1] = .85f;
        }

        private void ShowReceipt(int slot,int count,string viewer)
        {
            if (!receipts[0].root) return;
            var card = receipts[0].until <= receipts[1].until ? receipts[0] : receipts[1];
            var icon = slot switch {5 or 11 or 15=>8,6 or 12 or 16=>12,3=>16,4=>20,_=>26};
            card.icon.texture = guideIcons[slot] ?? stickers[icon];
            card.sender.text = AudienceName(viewer)+" sent";
            string title = slot switch {5=>"Purify",6=>"Darken",3=>"Bubble",4=>"Pillow",_=>ToyGiftQueue.Effects[slot]};
            card.gift.text = title+" x"+count;
            card.until = Time.time+3;
            card.previous = 0;
        }

        private void RefreshHunterBoard(SheepRound round)
        {
            ShowGuidePage(Mathf.FloorToInt((Time.time-guideStart)/6f) % guidePages.Length);
            // Count only frames where the switch overlay left the identity visible.
            if (identity.gameObject.activeSelf) identityAge += Time.deltaTime;
            identity.gameObject.SetActive(identityAge < IdentityDuration && round.Status == RoundStatus.Playing
                && round.SwitchRemaining <= 0 && round.SwitchFeedback <= 0);
            identity.localScale = Vector3.one * (1+.14f*Mathf.Pow(Mathf.Clamp01(1-identityAge/.3f),2));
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
