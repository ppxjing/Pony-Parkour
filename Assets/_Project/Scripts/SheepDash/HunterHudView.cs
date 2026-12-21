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
            Layout(commentCommand,-56,0,212,85);
            Layout(commentEffect,99,0,360,85);
            commentCommand.alignment=TextAnchor.MiddleRight;
            commentEffect.alignment=TextAnchor.MiddleLeft;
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
            foreach(var t in new[]{countTitle,count,flockTarget,phaseName,phaseReminder,addedTitle,removedTitle,commentCommand,commentEffect,likes,likeTitle})
            {
                t.color=cream;
                t.fontStyle=FontStyle.Normal;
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
                title.resizeTextMaxSize=title.fontSize=54;

                title.rectTransform.anchoredPosition=new Vector2(8,102);
                title.alignment=TextAnchor.MiddleLeft;
                title.rectTransform.sizeDelta=new Vector2(464,78);
                var sign=Detail(title.transform.parent,"Sign",-149,102,20,4,title==addedTitle?
                    new Color32(104,240,195,255):new Color32(255,161,117,255));
                if(title==addedTitle) Detail(sign.transform,"Plus",0,0,4,20,sign.color);
            }
            likeTitle.rectTransform.localScale=Vector3.one;
            likeTitle.rectTransform.anchoredPosition=new Vector2(-30,0);
            likeTitle.rectTransform.sizeDelta=new Vector2(96,46);
            if(likeFill.parent.TryGetComponent<Graphic>(out var track) && track.name=="LikeTrack")
                track.color=new Color(1,.96f,.83f,.44f);
            likeFill.GetComponent<Graphic>().color=gold;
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
            commentCommand.text="Comment add";
            commentEffect.text="to add sheep or wolves";
            likeTitle.text="Likes";
        }

        public RectTransform clock, clockHand, leftReceipts;
        public Text phaseName, phaseTime, phaseReminder;
        public Text addedTitle, removedTitle, commentCommand, commentEffect, likeTitle;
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
