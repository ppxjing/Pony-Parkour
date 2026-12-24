using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // Serialized references let designers rename or reorder artwork without breaking bindings.
    public sealed class HunterHudView : MonoBehaviour
    {
        RectTransform progress, marker;
        static Texture2D vignette;
        static Texture2D SoftShade()
        {
            if(vignette) return vignette;
            const int n=96;
            vignette=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float r=new Vector2((x+.5f)*2/n-1,(y+.5f)*2/n-1).magnitude;
                vignette.SetPixel(x,y,new Color(.012f,.06f,.052f,.68f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,1,r)))));
            }
            vignette.Apply(false,true);
            return vignette;
        }

        static RawImage Detail(Transform root,string id,float x,float y,float width,float height,Color color)
        {
            var g=new GameObject(id,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            g.transform.SetParent(root,false);
            g.rectTransform.anchoredPosition=new Vector2(x,y);
            g.rectTransform.sizeDelta=new Vector2(width,height);
            g.color=color;
            g.raycastTarget=false;
            return g;
        }

        static Texture2D bubbleIcon,heartIcon;
        static Texture2D LineIcon(bool heart)
        {
            if(heart && heartIcon) return heartIcon;
            if(!heart && bubbleIcon) return bubbleIcon;
            const int n=80;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var points=new Vector2[97];
            for(int i=0;i<points.Length;i++)
            {
                float a=2*Mathf.PI*i/(points.Length-1);
                float u=Mathf.Sin(a),v=Mathf.Cos(a);
                points[i]=heart ? new Vector2(32*u*u*u,2*(13*v-5*Mathf.Cos(2*a)-2*Mathf.Cos(3*a)-Mathf.Cos(4*a))+4)
                                : new Vector2(32*u,28*v+3);
            }
            if(!heart) points[58]=new Vector2(-29,-31);
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                var pixel=new Vector2(x-39.5f,y-39.5f);
                float minimum=16;
                for(int j=1;j<points.Length;j++)
                {
                    var segment=points[j]-points[j-1];
                    var diff=pixel-points[j-1];
                    float t=Mathf.Clamp01(Vector2.Dot(diff,segment)/segment.sqrMagnitude);
                    minimum=Mathf.Min(minimum,(diff-segment*t).sqrMagnitude);
                }
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(3.1f-Mathf.Sqrt(minimum))));
            }
            tex.Apply(false,true);
            if(heart) heartIcon=tex; else bubbleIcon=tex;
            return tex;
        }

        internal void Progress(int value)
        {
            float fraction=Mathf.Clamp01((float)value/SheepRound.MaxSheep);
            progress.localScale=new Vector3(fraction,1,1);
            marker.anchoredPosition=new Vector2(500*fraction-250,-25);
        }

        Material cycleMaterial;
        bool? displayedDay;

        internal void SetDialSide(bool day)
        {
            if(displayedDay==day || !cycleMaterial) return;
            displayedDay=day;
            cycleMaterial.SetFloat("_Night",day?0:1);
            phaseName.rectTransform.anchoredPosition=new Vector2(day?-41:41,-35);
        }

        void OnDestroy()
        {
            if(!cycleMaterial) return;
            if(Application.isPlaying) Destroy(cycleMaterial);
            else DestroyImmediate(cycleMaterial);
        }

        void Forest()
        {
            if(progress) return;
            Color cream=new Color32(255,248,220,255);
            Color gold=new Color32(255,214,112,255);
            foreach(var g in clock.GetComponentsInChildren<Graphic>(true))
                if(g!=phaseName) g.enabled=false;
            var dial=Detail(clock,"Daylight",0,0,clock.rect.width,clock.rect.height,Color.white);
            dial.texture=Resources.Load<Texture2D>("ForestDial");
            dial.transform.SetAsFirstSibling();
            cycleMaterial=new Material(Resources.Load<Shader>("ForestCycle"));
            dial.material=cycleMaterial;
            SetDialSide(true);
            clockHand.gameObject.SetActive(true);
            clockHand.SetAsLastSibling();
            Detail(clockHand,"Hand edge",0,50,5,101,new Color32(77,51,12,205));
            Detail(clockHand,"Gold hand",0,50,3,101,gold);
            Detail(clockHand,"Pin",0,0,10,10,cream).transform.localRotation=Quaternion.Euler(0,0,45);
            Detail(clockHand,"Phase marker",0,100,10,10,cream).transform.localRotation=Quaternion.Euler(0,0,45);
            clockHand.localRotation=Quaternion.Euler(0,0,180);
            phaseName.transform.SetAsLastSibling();
            phaseName.alignment=TextAnchor.MiddleCenter;
            phaseName.rectTransform.sizeDelta=new Vector2(136,73);
            phaseTime.gameObject.SetActive(false);
            plate.enabled=false;
            var group=count.transform.parent;
            void Layout(Text text,float x,float y,float width,float height)
            {
                text.rectTransform.anchoredPosition=new Vector2(x,y);
                text.rectTransform.sizeDelta=new Vector2(width,height);
                text.alignment=TextAnchor.MiddleCenter;
            }
            Layout(countTitle,-149,15,190,95);
            Layout(count,-3,15,306,134);
            Layout(flockTarget,125,15,224,124);
            Layout(phaseReminder,0,12,1100,148);
            // Enlarge the whole guide so the icons and progress track follow the text.
            var commentPanel=(RectTransform)commentCommand.transform.parent;
            commentPanel.localScale=likePanel.localScale=Vector3.one*1.14f;
            commentPanel.anchoredPosition=new Vector2(-564,-201);
            likePanel.anchoredPosition=new Vector2(-564,-278);
            Layout(commentCommand,64,0,708,94);
            commentCommand.alignment=TextAnchor.MiddleLeft;
            Layout(likes,70,11,256,80);
            Detail(commentCommand.transform.parent,"Comment outline",-148,0,43,43,cream).texture=LineIcon(false);
            Detail(likePanel,"Heart outline",-148,11,43,43,cream).texture=LineIcon(true);
            Detail(group,"Sheep",-230,15,54,54,cream).texture=Resources.Load<Texture2D>("ForestSheep");
            Detail(group,"Track",0,-25,500,2,new Color(1,1,1,.55f));
            progress=Detail(group,"Progress",-250,-25,500,3,gold).rectTransform;
            progress.pivot=new Vector2(0,.5f);
            marker=Detail(group,"Goal marker",0,-25,11,11,cream).rectTransform;
            marker.localRotation=Quaternion.Euler(0,0,45);
            Progress(SheepRound.StartingSheep);
            var unit=GameLanguage.Plate(group,"Sheep",222,15,78,62,39,Color.clear);
            unit.color=cream;
            unit.fontStyle=FontStyle.Normal;
            foreach(var t in new[]{countTitle,count,flockTarget,phaseName,phaseReminder,addedTitle,removedTitle,commentCommand,likes,likeTitle})
            {
                t.color=cream;
                t.fontStyle=t==addedTitle || t==removedTitle || t==commentCommand ||
                    t==likes || t==likeTitle ? FontStyle.Bold : FontStyle.Normal;
                t.fontSize=t.resizeTextMaxSize=t==count?94:t==flockTarget?72:t==phaseName?51:t==phaseReminder?58:t==countTitle?60:t==likeTitle?26:53;
                GameLanguage.Fit(t);
                var edge=t.GetComponent<Shadow>();
                if(!edge) edge=t.gameObject.AddComponent<Shadow>();
                edge.effectColor=new Color32(2,19,17,225);
                edge.effectDistance=new Vector2(1.4f,-1.4f);
            }
            foreach(var g in GetComponentsInChildren<Graphic>(true))
            {
                if(g.name=="HintGlass" || g.name=="Layer 26" || g.name=="RankCrown") g.enabled=false;
                if(g.name=="PurifyRow" || g.name=="DarkenRow") g.color=new Color(.01f,.06f,.06f,.16f);
            }
            foreach(var title in new[]{addedTitle,removedTitle})
            {
                var backdrop=Detail(title.transform.parent,"Rank shade",0,5,610,394,new Color(1,1,1,.64f));
                backdrop.texture=SoftShade();
                backdrop.transform.SetAsFirstSibling();
                title.resizeTextMaxSize=title.fontSize=78;

                title.rectTransform.anchoredPosition=new Vector2(20,102);
                title.alignment=TextAnchor.MiddleLeft;
                title.rectTransform.sizeDelta=new Vector2(512,112);
                var sign=Detail(title.transform.parent,"Sign",-149,102,26,5,title==addedTitle?
                    new Color32(104,240,195,255):new Color32(255,161,117,255));
                if(title==addedTitle) Detail(sign.transform,"Plus",0,0,5,26,sign.color);
            }
            likeTitle.rectTransform.localScale=Vector3.one;
            likeTitle.alignment=TextAnchor.MiddleLeft;
            GameLanguage.Bind(likeTitle,"Like to open a mystery box",LayoutLikeProgress);
            if(likeFill.parent.TryGetComponent<Graphic>(out var track) && track.name=="LikeTrack")
                track.color=new Color(1,.96f,.83f,.44f);
            likeFill.GetComponent<Graphic>().color=gold;
        }

        void LayoutLikeProgress()
        {
            // Start beside the heart and reserve the whole counter width even at 299 / 300.
            const float left=-115, gap=10;
            float width=Mathf.Clamp(Mathf.Ceil(likeTitle.preferredWidth)+4,136,310);
            var titleParent=(RectTransform)likeTitle.transform.parent;
            titleParent.anchoredPosition=new Vector2(left+width/2,11);
            likeTitle.rectTransform.anchoredPosition=Vector2.zero;
            likeTitle.rectTransform.sizeDelta=new Vector2(width,38);
            float counterWidth=likes.rectTransform.rect.width*likes.rectTransform.localScale.x;
            likes.rectTransform.anchoredPosition=new Vector2(left+width+gap+counterWidth/2,11);
            float total=width+gap+counterWidth;
            var track=(RectTransform)likePanel.Find("LikeTrack");
            track.anchoredPosition=new Vector2(left+total/2,track.anchoredPosition.y);
            track.sizeDelta=new Vector2(total,track.sizeDelta.y);
            likeFill.anchoredPosition=new Vector2(left+3,likeFill.anchoredPosition.y);
            likeFill.sizeDelta=new Vector2(total-6,likeFill.sizeDelta.y);
        }

        const float OpeningDuration = 3.22f;
        float openingTime = OpeningDuration;
        RectTransform counter;
        Vector2 dockPosition;
        Vector3 dockScale;
        CanvasGroup counterFade, messageFade, reminderFade;
        RawImage openingShade;
        Text openingMessage;
        Font openingFont;
        readonly RectTransform[] glints = new RectTransform[8];

        internal RawImage CreateSettlementShade()
        {
            var shade = Detail(count.transform.parent,"Settlement score shade",0,12,850,137,Color.white);
            shade.texture = SoftShade();
            shade.transform.SetAsFirstSibling();
            return shade;
        }

        internal void StartOpening()
        {
            if (!counter)
            {
                counter = (RectTransform)count.transform.parent;
                dockPosition = counter.anchoredPosition;
                dockScale = counter.localScale;
                counterFade = counter.gameObject.AddComponent<CanvasGroup>();
                reminderFade = phaseReminder.gameObject.AddComponent<CanvasGroup>();
                openingShade = Detail(counter,"Opening glow",0,0,890,185,Color.white);
                openingShade.texture = SoftShade();
                openingShade.transform.SetAsFirstSibling();

                var shade = Detail(transform,"Opening goal",0,0,940,210,Color.white);
                shade.texture = SoftShade();
                messageFade = shade.gameObject.AddComponent<CanvasGroup>();
                messageFade.blocksRaycasts = false;
                openingMessage = GameLanguage.Plate(shade.transform,"",0,0,2400,196,56,Color.clear);
                openingMessage.color = new Color32(255,248,220,255);
                openingMessage.supportRichText = true;
                openingMessage.horizontalOverflow = HorizontalWrapMode.Overflow;
                openingMessage.resizeTextForBestFit = false;
                var outline = openingMessage.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(3,30,25,245);
                outline.effectDistance = new Vector2(2,-2);
                for (int i=0; i<glints.Length; i++)
                {
                    var ray = Detail(shade.transform,"Glint",0,0,8,8,new Color32(255,219,122,255));
                    glints[i] = ray.rectTransform;
                    glints[i].localRotation = Quaternion.Euler(0,0,45);
                }
            }
            flockTarget.text = "/ " + SheepRound.MaxSheep;
            openingShade.enabled = true;
            openingTime = 0;
            FormatOpening();
            AdvanceOpening(0);
        }

        void FormatOpening()
        {
            openingFont = openingMessage.font = GameLanguage.Font;
            openingMessage.resizeTextForBestFit = false;
            openingMessage.text = string.Format(GameLanguage.T("Bring {0} sheep home!"),
                $"<color=#FFDA79><size=84>{SheepRound.MaxSheep}</size></color>");
            float width = openingMessage.preferredWidth;
            // Reserve both rank columns and room for the glints at peak scale.
            float fit = Mathf.Min(1,636f/Mathf.Max(1,width));
            openingMessage.rectTransform.localScale = Vector3.one * fit;
            for (int i=0; i<glints.Length; i++)
            {
                float x = width*fit*.5f + 22 + (i%4)*12;
                glints[i].anchoredPosition = new Vector2(i<4 ? -x : x, i%2==0 ? 8 : -10);
            }
        }

        internal void AdvanceOpening(float delta)
        {
            if (openingTime >= OpeningDuration) return;
            float t = openingTime + delta;
            if (t >= OpeningDuration) { LiveMetrics.Current?.Opening(false, true); FinishOpening(); return; }
            openingTime = t;
            if (openingFont != GameLanguage.Font) FormatOpening();
            float Ease(float start,float duration) => Mathf.SmoothStep(0,1,(t-start)/duration);
            if (openingShade.enabled)
            {
                float pop = Ease(0,.22f), flight = Ease(.68f,.49f);
                // Resolve the safe-area center in the top dock's coordinates, even after resizing.
                counter.anchoredPosition = dockPosition;
                Vector3 center = transform.TransformPoint(((RectTransform)transform).rect.center);
                Vector2 offset = counter.parent.InverseTransformVector(center-counter.position);
                float bounce = 8*(Ease(1.09f,.08f)-Ease(1.17f,.14f));
                counter.anchoredPosition += offset*(1-flight) + Vector2.up*bounce;
                counter.localScale = dockScale * (Mathf.Lerp(1.55f,1,flight)*(.65f+.41f*pop-.06f*Ease(.22f,.15f)));
                counterFade.alpha = pop;
                reminderFade.alpha = Ease(1.15f,.16f);
                openingShade.color = new Color(1,1,1,1-flight);
                if (t>=1.31f) openingShade.enabled = false;
            }

            float show = Ease(1.23f,.24f), fade = Ease(2.88f,.34f);
            messageFade.gameObject.SetActive(show>0);
            if (show<=0) return;
            messageFade.alpha = show*(1-fade);
            var message = (RectTransform)messageFade.transform;
            message.anchoredPosition = Vector2.up*(116-28*(1-show)+24*fade);
            message.localScale = Vector3.one*(.84f+.20f*show-.04f*Ease(1.47f,.18f));
            for (int i=0; i<glints.Length; i++)
            {
                float pulse = Mathf.Sin(Mathf.PI*Ease(1.23f+.05f*(i%4),.72f));
                glints[i].localScale = Vector3.one*(i%4==0 ? 1.2f+pulse : pulse);
            }
        }

        internal void FinishOpening()
        {
            if (openingTime >= OpeningDuration) return;
            LiveMetrics.Current?.Opening(false);
            openingTime = OpeningDuration;
            counter.anchoredPosition = dockPosition;
            counter.localScale = dockScale;
            counterFade.alpha = 1;
            reminderFade.alpha = 1;
            openingShade.enabled = false;
            messageFade.gameObject.SetActive(false);
        }

        public void ConfigureFlockGoal()
        {
            Forest();
            count.text = SheepRound.StartingSheep.ToString();
            flockTarget.text = "/ " + SheepRound.MaxSheep;
            phaseName.text=GameLanguage.T("Day");
            phaseReminder.text=string.Format(GameLanguage.T("Night in {0}s"),SheepRound.PhaseSeconds);
            GameLanguage.Fit(phaseName);
            GameLanguage.Fit(phaseTime);
            GameLanguage.Fit(phaseReminder);
        }

        // Keep the Chinese prefab preview independent of the runtime translation keys.
        internal void PrepareCaptions()
        {
            countTitle.text="CAUGHT";
            addedTitle.text="Sheep Added";
            removedTitle.text="Sheep Removed";
            commentCommand.text="Comment KICK to send the streamer flying";
        }

        public RectTransform clock, clockHand, leftReceipts;
        public Text phaseName, phaseTime, phaseReminder;
        public Text addedTitle, removedTitle, commentCommand, likeTitle;
        public Text count, flockTarget, countTitle, likes;
        public RawImage plate, shepherdess, sheep, pinLight;
        public RectTransform pin, pursuit;
        public RectTransform likePanel, likeFill, bar;
        public PkGradient gradient;
        public Text[] totals, modes;
        public RawImage[] faces;
        public SheepHud.RankRow[] rows;
        public SheepHud.Receipt[] receipts;
    }
}
