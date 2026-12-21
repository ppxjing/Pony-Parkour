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
        Canvas plaqueCanvas;
        readonly Vector3[] plaqueCorners=new Vector3[4];
        Text giftInvitation;
        Font invitationLocaleFont;
        RawImage invitationCrown;
        Image portraitRim;

        void BuildMonument()
        {
            monument=new GameObject("Fountain guardian").AddComponent<RamMonument>();
            monument.transform.SetParent(arena.Fountain,false);
            monument.Build();
            arena.RegisterMonument(monument.gameObject);
            plaque=new GameObject("Gift leader",typeof(RectTransform),typeof(Canvas));
            plaqueCanvas=plaque.GetComponent<Canvas>();
            plaqueCanvas.renderMode=RenderMode.WorldSpace;
            var root=(RectTransform)plaque.transform;
            root.SetParent(monument.transform,false);
            // The engraved field is 2.17 m forward of the plinth origin.
            root.localPosition=new Vector3(0,RamMonument.PlaqueHeight,-2.20f);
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
            invitationCrown=Element<RawImage>("Crown",-308,0,128,108,Color.white);
            invitationCrown.texture=Resources.Load<Texture2D>("HunterHUD/RankCrown");
            giftInvitation=Label("Invitation",69,0,590,100,gold);
            giftInvitation.rectTransform.sizeDelta=new Vector2(590,190);
            giftInvitation.horizontalOverflow=HorizontalWrapMode.Wrap;
            portraitRim=Element<Image>("Portrait rim",-274,0,198,198,gold);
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

        bool PlaqueUnderCountdown(Camera cam)
        {
            if(!phaseReminder || !phaseReminder.isActiveAndEnabled) return false;
            var switchBanner=phaseReminder.rectTransform;
            var canvas=phaseReminder.canvas;
            if(!canvas) return false;
            var root=canvas.rootCanvas;
            Camera ui=root.renderMode==RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            ((RectTransform)plaque.transform).GetWorldCorners(plaqueCorners);
            Vector2 min=Vector2.positiveInfinity, max=Vector2.negativeInfinity;
            foreach(var corner in plaqueCorners)
            {
                var point=cam.WorldToScreenPoint(corner);
                if(point.z<=0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    switchBanner,point,ui,out var local)) return false;
                min=Vector2.Min(min,local);
                max=Vector2.Max(max,local);
            }
            return switchBanner.rect.Overlaps(Rect.MinMaxRect(min.x,min.y,max.x,max.y));
        }

        void UpdateMonument(Camera cam)
        {
            if(!arena.ForestActive || !cam || !GameLanguage.Font) return;
            if(!monument) BuildMonument();
            monument.Orient(cam);
            // Only suppress the world-space lettering while it overlaps the translucent HUD.
            plaqueCanvas.enabled=!PlaqueUnderCountdown(cam);
            var viewer=arena.Gifts.Leader(2,0,out string id);
            if(plaque.activeSelf && patron.Id==id && patron.Amount==(viewer?.Total??0)
                && invitationLocaleFont==GameLanguage.Font) return;
            // SwitchLanguage replaces Text.font before LateUpdate, so track our last translation separately.
            if(invitationLocaleFont!=GameLanguage.Font)
            {
                invitationLocaleFont=GameLanguage.Font;
                string invitation=GameLanguage.T("Send gifts to take the lead");
                // The table has already reordered RTL glyphs. Keep the call to action on the first line.
                if(GameLanguage.RightToLeft)
                {
                    int last=invitation.LastIndexOf(' ');
                    int split=last>0 ? invitation.LastIndexOf(' ',last-1) : -1;
                    if(split>0) invitation=invitation.Substring(split+1)+"\n"+invitation.Substring(0,split);
                }
                if(GameLanguage.Burmese)
                {
                    int split=invitation.IndexOf(' ');
                    if(split>0) invitation=invitation.Remove(split,1).Insert(split,"\n");
                }
                giftInvitation.rectTransform.sizeDelta=new Vector2(590,
                    GameLanguage.RightToLeft ? 158 : GameLanguage.Burmese ? 146 : 190);
                giftInvitation.text=invitation;
                GameLanguage.Fit(giftInvitation);
                patron.Coins.font=GameLanguage.Font;
            }
            if(viewer!=null && patron.Id!=id) monument.Celebrate();
            patron.Id=id;
            patron.Url=viewer?.Avatar;
            patron.Amount=viewer?.Total??0;
            patron.Photo.texture=null;
            patron.Photo.enabled=false;
            patron.Initial.enabled=true;
            plaque.SetActive(true);
            invitationCrown.enabled=giftInvitation.enabled=viewer==null;
            portraitRim.enabled=viewer!=null;
            patron.Initial.gameObject.SetActive(viewer!=null);
            patron.Name.gameObject.SetActive(viewer!=null);
            patron.Coins.gameObject.SetActive(viewer!=null);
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
