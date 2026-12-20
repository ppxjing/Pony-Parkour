using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        internal Transform Fountain => forestPond;
        internal Camera MonumentView => view;
    }

    public sealed partial class SheepHud
    {
        RamMonument monument;
        RankRow patron;
        GameObject plaque;

        void BuildMonument()
        {
            monument=new GameObject("Fountain guardian").AddComponent<RamMonument>();
            monument.transform.SetParent(arena.Fountain,false);
            monument.Build();
            plaque=new GameObject("Gift leader",typeof(RectTransform),typeof(Canvas));
            var canvas=plaque.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            var root=(RectTransform)plaque.transform;
            root.SetParent(monument.transform,false);
            root.localPosition=new Vector3(0,4.06f,-2.28f);
            root.sizeDelta=new Vector2(800,240);
            root.localScale=Vector3.one*.0075f;

            T Element<T>(string label,float x,float y,float w,float h,Color color) where T:Graphic
            {
                var g=new GameObject(label,typeof(RectTransform),typeof(T)).GetComponent<T>();
                g.rectTransform.SetParent(root,false);
                g.rectTransform.anchoredPosition=new Vector2(x,y);
                g.rectTransform.sizeDelta=new Vector2(w,h);
                g.raycastTarget=false;
                g.color=color;
                return g;
            }
            Text Label(string label,float x,float y,float width,int size,Color color)
            {
                var t=Element<Text>(label,x,y,width,110,color);
                t.font=GameLanguage.Font;
                t.fontStyle=FontStyle.Bold;
                t.fontSize=size;
                t.alignment=TextAnchor.MiddleCenter;
                t.supportRichText=false;
                t.horizontalOverflow=HorizontalWrapMode.Overflow;
                return t;
            }
            Color gold=new Color32(255,219,113,255);
            Element<Image>("Gilt",0,0,800,240,gold);
            Element<Image>("Enamel",0,0,786,226,new Color32(7,35,51,255));
            Element<Image>("Portrait rim",-274,0,198,198,gold);
            patron=new RankRow {
                Initial=Label("Monogram",-274,0,176,86,new Color32(12,53,70,255)),
                Photo=Element<RawImage>("Portrait",-274,0,183,183,Color.white),
                Name=Label("Viewer",103,48,535,76,Color.white),
                Coins=Label("Coins",68,-52,450,80,gold)
            };
            patron.CoinIcon=AddRankCoin(patron.Coins.rectTransform);
            patron.Photo.enabled=false;
            plaque.SetActive(false);
        }

        void UpdateMonument(Camera cam)
        {
            if(!arena.ForestActive || !cam || !GameLanguage.Font) return;
            if(!monument) BuildMonument();
            monument.Orient(cam);
            var viewer=arena.Gifts.Leader(2,0,out string id);
            if(patron.Id==id && patron.Amount==(viewer?.Total??0)) return;
            if(viewer!=null && patron.Id!=id) monument.Celebrate();
            patron.Id=id;
            patron.Url=viewer?.Avatar;
            patron.Amount=viewer?.Total??0;
            patron.Photo.texture=null;
            patron.Photo.enabled=false;
            patron.Initial.enabled=true;
            plaque.SetActive(viewer!=null);
            if(viewer!=null)
            {
                string display=viewer.Name.Replace('\n',' ').Replace('\r',' ');
                SetRankName(patron.Name,display,GameLanguage.Font);
                patron.Initial.font=patron.Name.font;
                patron.Initial.text=StringInfo.GetNextTextElement(display).ToUpperInvariant();
                patron.Coins.text=RankAmount(patron.Coins,viewer.Total);
                patron.CoinIcon.rectTransform.anchoredPosition=new Vector2((patron.Coins.preferredWidth-450)/2+36,0);
            }
            TrimRankAvatars();
            BindRankAvatars();
        }
    }
}
