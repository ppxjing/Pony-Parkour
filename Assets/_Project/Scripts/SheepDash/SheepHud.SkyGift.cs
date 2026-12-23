using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        static readonly string[] SkyResults = {
            "Day extended", "Night extended", "Day summoned", "Night summoned",
            "Night blocked", "Day blocked", "Day boosted", "Night boosted"
        };
        static readonly Color SunGold = new Color32(255,198,61,255), MoonBlue = new Color32(155,190,255,255);
        static Texture2D sunArt, moonArt, skyPlate, skyStar;
        RectTransform skyLayer, skyCard;
        CanvasGroup skyFade;
        RawImage skyBadge, skyRival, skyFace, skyFlight, skyBorder;
        readonly RawImage[] skyBits = new RawImage[24];
        readonly RawImage[] skyPieces = new RawImage[10];
        Text skyName, skyAction, skyCount;
        Texture skyPhoto;
        Texture2D skyDefault;
        Coroutine skyDownload;
        string skyViewer, skyUrl, skyPortraitName;
        bool skyDay, skyBlock;
        RawImage skyRipple;
        int skyCombo;
        float skyAge, skyPulse, skySoundAt;
        const float SkyDuration = 1.45f;

        // Shared, supersampled artwork for the medallions, capsule and four-point sparkles.
        static Texture2D SkyArt(int kind)
        {
            int w = kind == 2 ? 860 : 256, h = kind == 2 ? 156 : 256;
            var tex = new Texture2D(w,h,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            var pixels = new Color32[w*h];
            Color ink = new Color32(32,22,75,255), ivory = new Color32(255,252,210,255);
            for (int i=0; i<pixels.Length; i++)
            {
                float x=(i%w+.5f-w*.5f)/(h*.5f), y=(i/w+.5f-h*.5f)/(h*.5f);
                float r=Mathf.Sqrt(x*x+y*y);
                if (kind==2)
                {
                    float dx=Mathf.Max(0,Mathf.Abs(x)-(w-h)/(float)h);
                    if (dx*dx+y*y<1) pixels[i]=Color.white;
                    continue;
                }
                if (kind==3)
                {
                    if (Mathf.Sqrt(Mathf.Abs(x))+Mathf.Sqrt(Mathf.Abs(y))<1) pixels[i]=Color.white;
                    continue;
                }
                if (r>1) continue;
                bool sun=kind==0;
                Color rim=sun ? SunGold : MoonBlue;
                Color bg=sun ? new Color32(208,68,24,255) : new Color32(70,43,157,255);
                Color c=r>.96f ? ink : r>.90f ? rim : r>.87f ? ivory : Color.Lerp(ink,bg,.95f-r*.5f+y*.34f);
                if (sun)
                {
                    float ray=Mathf.Cos(Mathf.Atan2(y,x)*12);
                    if (r<.65f+.16f*ray) c=SunGold;
                    if (r<.5f) c=bg;
                    if (r<.455f) c=Color.Lerp(SunGold,ivory,y+.58f);
                    if ((x+.16f)*(x+.16f)+(y-.2f)*(y-.2f)<.009f) c=Color.white;
                }
                else
                {
                    if ((x+.06f)*(x+.06f)+y*y<.38f && (x-.20f)*(x-.20f)+(y-.21f)*(y-.21f)>.30f)
                        c=Color.Lerp(MoonBlue,ivory,y+.64f);
                    PaintStar(ref c,x-.30f,y-.32f,.24f,ivory);
                    PaintStar(ref c,x-.52f,y+.025f,.12f,Color.white);
                    PaintStar(ref c,x+.49f,y-.53f,.08f,Color.white);
                }
                pixels[i]=c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;

            static void PaintStar(ref Color color,float x,float y,float size,Color fill)
            {
                if (Mathf.Sqrt(Mathf.Abs(x))+Mathf.Sqrt(Mathf.Abs(y))<Mathf.Sqrt(size)) color=fill;
            }
        }

        void BuildSkyGift()
        {
            if (skyLayer) return;
            if (!sunArt) sunArt=SkyArt(0);
            if (!moonArt) moonArt=SkyArt(1);
            if (!skyPlate) skyPlate=SkyArt(2);
            if (!skyStar) skyStar=SkyArt(3);
            skyLayer=Group(gameplay.transform,"Sky gift",0,0,1,1);
            skyFade=skyLayer.gameObject.AddComponent<CanvasGroup>();
            skyFade.blocksRaycasts=false;
            RawImage Art(Transform parent,Texture texture,float x,float y,float w,float h,Color tint)
            {
                var raw=Group(parent,"Sky art",x,y,w,h).gameObject.AddComponent<RawImage>();
                raw.texture=texture;
                raw.color=tint;
                raw.raycastTarget=false;
                return raw;
            }
            skyCard=Group(skyLayer,"Sender",0,185,430,78);
            Art(skyCard,skyPlate,0,-5,434,80,new Color32(18,12,43,160));
            skyBorder=Art(skyCard,skyPlate,0,0,430,78,Color.white);
            Art(skyCard,skyPlate,0,0,424,72,new Color32(30,25,65,251));
            skyBadge=Art(skyCard,sunArt,-173,0,99,99,Color.white);
            skyRival=Art(skyCard,moonArt,0,0,80,80,Color.white);
            var mask=Group(skyCard,"Viewer",-96,0,53,53);
            var disk=mask.gameObject.AddComponent<RawImage>();
            disk.texture=sunArt;
            disk.raycastTarget=false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            skyDefault=Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            skyFace=Art(mask,skyDefault,0,0,53,53,Color.white);
            skyName=BoardLabel(skyCard,"",42,14,210,27,21);
            skyAction=BoardLabel(skyCard,"",42,-15,215,33,25);
            skyName.fontStyle=skyAction.fontStyle=FontStyle.Bold;
            skyName.color=Color.white;
            skyCount=BoardLabel(skyCard,"",177,0,62,40,23);
            for (int i=0;i<skyBits.Length;i++) skyBits[i]=Art(skyLayer,skyStar,0,0,24,24,Color.white);
            skyRipple=Group(skyLayer,"Clock pulse",0,0,0,0).gameObject.AddComponent<RawImage>();
            skyRipple.texture=PkArt("Ring");
            skyRipple.raycastTarget=false;
            skyFlight=Art(skyLayer,sunArt,0,0,68,68,Color.white);
            // Let the flying token emerge from behind the sender and localized action.
            skyCard.SetAsLastSibling();
            for (int i=0;i<skyPieces.Length;i++)
            {
                var piece=skyPieces[i]=Art(skyLayer,moonArt,0,0,32,32,Color.white);
                piece.uvRect=new Rect(.1f+i%5*.16f,.22f+i/5*.26f,.16f,.26f);
            }
            skyLayer.gameObject.SetActive(false);
        }

        void ReleaseSkyPhoto()
        {
            if (!skyPhoto) return;
            if (Application.isPlaying) Destroy(skyPhoto);
            else DestroyImmediate(skyPhoto);
            skyPhoto=null;
        }

        IEnumerator LoadSkyPhoto(string url)
        {
            using var request=UnityWebRequestTexture.GetTexture(url,true);
            request.timeout=4;
            yield return request.SendWebRequest();
            skyDownload=null;
            if (request.result!=UnityWebRequest.Result.Success || skyUrl!=url) yield break;
            ReleaseSkyPhoto();
            skyPhoto=DownloadHandlerTexture.GetContent(request);
            skyFace.texture=skyPhoto;
        }

        void ShowSkyGift(bool day,bool same,bool warning,string viewer,string url,string id)
        {
            BuildSkyGift();
            string sender=string.IsNullOrEmpty(id) ? viewer : id;
            bool repeat=skyLayer.gameObject.activeSelf && skyDay==day && sender==skyViewer && !string.IsNullOrEmpty(sender);
            bool block=same && warning;
            skyCombo=repeat ? skyCombo+1 : 1;
            skyPulse=0;
            skyViewer=sender;
            skyDay=day;
            skyLayer.gameObject.SetActive(true);
            skyLayer.SetAsLastSibling();
            if (!repeat || block)
            {
                skyBlock=block;
                skyAge=0;
            }
            else skyAge=Mathf.Min(skyAge,.87f);
            int result=same ? (skyBlock ? 4 : 0) : (warning ? 6 : 2);
            skyAction.text=GameLanguage.T(SkyResults[result+(day ? 0 : 1)]);
            skyName.text=AudienceName(viewer);
            skyCount.text=skyCombo>1 ? "×"+skyCombo : "";
            skyBorder.color=skyAction.color=skyCount.color=day ? SunGold : MoonBlue;
            skyBadge.texture=skyFlight.texture=day ? sunArt : moonArt;
            skyRival.texture=day ? moonArt : sunArt;
            foreach (var piece in skyPieces) piece.texture=skyRival.texture;
            if (skyUrl!=url || skyPortraitName!=viewer)
            {
                if (skyDownload!=null) StopCoroutine(skyDownload);
                skyDownload=null;
                ReleaseSkyPhoto();
                skyPortraitName=viewer;
                skyPhoto=SheepArena.ViewerInitial(viewer);
                skyFace.texture=skyPhoto ? skyPhoto : skyDefault;
                skyUrl=url;
                if (Application.isPlaying && !string.IsNullOrEmpty(url))
                    skyDownload=StartCoroutine(LoadSkyPhoto(url));
            }
            if (Application.isPlaying && Time.unscaledTime>=skySoundAt)
            {
                arena.GiftCue(block ? (day ? 15 : 16) : (day ? ToyGiftQueue.DaySlot : ToyGiftQueue.NightSlot));
                skySoundAt=Time.unscaledTime+.22f;
            }
            DrawSkyGift(skyAge);
        }

        void DrawSkyGift(float age)
        {
            skyPulse+=Mathf.Max(0,age-skyAge);
            skyAge=age;
            var dial=hand ? (RectTransform)hand.parent : null;
            if (age>=SkyDuration)
            {
                skyLayer.gameObject.SetActive(false);
                if (dial) dial.localScale=dialScale;
                return;
            }
            Color tint=skyBorder.color;
            float pop=Mathf.Sin(Mathf.PI*Mathf.Clamp01(skyPulse/.24f));
            float enter=Mathf.SmoothStep(0,1,age/.16f);
            float exit=Mathf.InverseLerp(1.17f,SkyDuration,age);
            skyFade.alpha=1-exit;
            skyCard.localScale=Vector3.one*(.85f+.15f*enter+.045f*pop);
            // The reminder belongs to the scaled score canvas, not the gameplay canvas.
            float y=phaseReminder ? skyLayer.InverseTransformPoint(phaseReminder.transform.parent.position).y-91 : 110;
            skyCard.anchoredPosition=new Vector2(0,y-14*(1-enter)-8*exit);
            float crash=Mathf.Clamp01(age/.24f);
            // Break apart the losing emblem at the gift card.
            float burst=Mathf.Clamp01(age/.63f);
            for (int i=0;i<skyPieces.Length;i++)
            {
                var piece=skyPieces[i];
                piece.enabled=skyBlock && burst<1;
                if (!piece.enabled) continue;
                float angle=i*2.4f;
                var dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                piece.rectTransform.anchoredPosition=skyCard.anchoredPosition+dir*(18+burst*(72+i*6))-Vector2.up*burst*burst*85;
                piece.rectTransform.localScale=Vector3.one*(1-burst);
                piece.rectTransform.localRotation=Quaternion.Euler(0,0,angle*60+burst*280);
            }
            skyRival.enabled=skyBlock && crash<1;
            skyRival.rectTransform.anchoredPosition=new Vector2(-273+100*crash,0);
            skyBadge.rectTransform.anchoredPosition=new Vector2(-173+(skyBlock ? 38*(1-crash) : 0),0);
            skyBadge.rectTransform.localScale=Vector3.one*(1+.1f*pop+.045f*Mathf.Sin(age*9));
            skyBadge.rectTransform.localRotation=Quaternion.Euler(0,0,skyDay ? 45*age : 9*Mathf.Sin(6*age));
            Vector2 start=new(-173,y);
            Vector2 end=dial ? (Vector2)skyLayer.InverseTransformPoint(dial.position) : start;
            float ripple=Mathf.Repeat(age,.72f)/.72f;
            if (dial) skyRipple.rectTransform.sizeDelta=Vector2.Scale(dial.rect.size,dialScale);
            skyRipple.rectTransform.anchoredPosition=end;
            skyRipple.rectTransform.localScale=Vector3.one*(1+ .83f*ripple);
            skyRipple.color=new Color(tint.r,tint.g,tint.b,.95f*(1-ripple));
            float flight=Mathf.InverseLerp(.38f,.93f,age);
            Vector2 Arc(float t) => Vector2.Lerp(start,end,t)+Vector2.up*(100*4*t*(1-t));
            skyFlight.enabled=flight>0 && flight<1;
            skyFlight.rectTransform.anchoredPosition=Arc(flight);
            skyFlight.rectTransform.localScale=Vector3.one*(1-.52f*flight);
            float impact=Mathf.InverseLerp(.87f,1.22f,age);
            if (dial) dial.localScale=dialScale*(1+.15f*Mathf.Sin(impact*Mathf.PI)+.12f*pop);
            for (int i=0;i<skyBits.Length;i++)
            {
                var bit=skyBits[i];
                float a=2.4f*i+age*.55f;
                Vector2 dir=new(Mathf.Cos(a),Mathf.Sin(a));
                float size;
                Vector2 pos;
                if (i<12)
                {
                    float t=Mathf.Clamp01((age-(skyBlock ? .23f : .02f))/.85f);
                    size=(skyBlock ? 34 : 23)*Mathf.Sin(Mathf.PI*t);
                    pos=start+dir*(43+(60+i%4*13)*t)-Vector2.up*(40*t*t);
                    if (i%3==0) pos.x+=365;
                }
                else if (i<18)
                {
                    float t=flight-(i-11)*.04f;
                    size=t>0 && flight<1 ? (19-i)*4 : 0;
                    pos=Arc(Mathf.Clamp01(t));
                }
                else
                {
                    size=32*Mathf.Sin(impact*Mathf.PI);
                    pos=end+dir*(47+impact*40);
                }
                bit.enabled=size>.1f;
                if (!bit.enabled) continue;
                bit.color=i%3==1 ? Color.white : skyBlock && i%2==0 ? (skyDay ? MoonBlue : SunGold) : tint;
                bit.rectTransform.anchoredPosition=pos;
                bit.rectTransform.localScale=Vector3.one*(size/24);
                bit.rectTransform.localRotation=Quaternion.Euler(0,0,i*47+age*115);
            }
        }
    }
}
