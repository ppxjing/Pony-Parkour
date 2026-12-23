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
        static readonly Color SunGold = new Color32(255,219,142,255), MoonBlue = new Color32(190,227,255,255);
        static Texture2D skyOrbs, skyPlate, skyEdge, skyMask, skyMote;
        static Rect SkyDisc(bool day) => new Rect(day ? 0 : .5f,0,.5f,1);
        RectTransform skyLayer, skyCard;
        CanvasGroup skyFade;
        RawImage skyBadge, skyRival, skyFace, skyFlight, skyBorder, skyWash, skyFrame;
        readonly RawImage[] skyBits = new RawImage[24];
        readonly RawImage[] skyPieces = new RawImage[10];
        Text skyName, skyAction, skyCount;
        Texture2D skyPhoto, skyDefault;
        Coroutine skyDownload;
        string skyViewer, skyUrl;
        bool skyDay, skyBlock;
        RawImage skyRipple;
        int skyCombo;
        float skyAge, skyPulse, skySoundAt;
        const float SkyDuration = 1.45f;

        // A feathered ink wash keeps the dynamic labels legible on either sky.
        static Texture2D SkySurface(int width,int height,System.Func<float,float,float> alpha)
        {
            var tex=new Texture2D(width,height,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            var pixels=new Color32[width*height];
            for(int i=0;i<pixels.Length;i++)
            {
                float u=(i%width+.5f)/width, v=(i/width+.5f)/height;
                pixels[i]=new Color(1,1,1,Mathf.Clamp01(alpha(u,v)));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        void BuildSkyGift()
        {
            if (skyLayer) return;
            if (!skyOrbs) skyOrbs=Resources.Load<Texture2D>("ToyDash/SkyOrbs");
            if (!skyPlate) skyPlate=SkySurface(960,160,(u,v) =>
            {
                float edge=Mathf.Min(v,1-v);
                float fade=Mathf.SmoothStep(0,1,u*7)*Mathf.SmoothStep(0,1,(1-u)*5);
                return fade*(.92f+.08f*v)*Mathf.SmoothStep(0,1,edge*30);
            });
            if (!skyEdge) skyEdge=SkySurface(960,160,(u,v) =>
            {
                float edge=Mathf.Min(v,1-v);
                float fade=Mathf.SmoothStep(0,1,u*7)*Mathf.SmoothStep(0,1,(1-u)*6);
                float rule=Mathf.Clamp01(2.1f-Mathf.Abs(edge-.032f)*160);
                float gem=Mathf.Clamp01(8.5f-Mathf.Abs(u-.902f)*960-Mathf.Abs(edge-.032f)*160);
                return fade*Mathf.Max(rule*.78f,gem);
            });
            if (!skyMask) skyMask=SkySurface(128,128,(u,v) =>
                (u-.5f)*(u-.5f)+(v-.5f)*(v-.5f)<.245f ? 1 : 0);
            if (!skyMote) skyMote=SkySurface(32,32,(u,v) =>
                Mathf.Exp(-24*((u-.5f)*(u-.5f)+(v-.5f)*(v-.5f))));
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
            skyCard=Group(skyLayer,"Sender",0,185,480,80);
            skyWash=Art(skyCard,skyPlate,23,0,474,80,Color.white);
            skyBorder=Art(skyCard,skyEdge,23,0,474,80,Color.white);
            skyBadge=Art(skyCard,skyOrbs,-178,0,150,150,Color.white);
            skyRival=Art(skyCard,skyOrbs,0,0,96,96,Color.white);
            skyFrame=Art(skyCard,skyMask,-89,0,51,51,Color.white);
            var mask=Group(skyCard,"Viewer",-89,0,48,48);
            var disk=mask.gameObject.AddComponent<RawImage>();
            disk.texture=skyMask;
            disk.raycastTarget=false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            skyDefault=Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            skyFace=Art(mask,skyDefault,0,0,48,48,Color.white);
            skyName=BoardLabel(skyCard,"",61,15,232,26,19);
            skyAction=BoardLabel(skyCard,"",61,-15,232,33,25);
            skyName.fontStyle=skyAction.fontStyle=FontStyle.Bold;
            skyName.color=Color.white;
            skyCount=BoardLabel(skyCard,"",198,0,56,40,22);
            for (int i=0;i<skyBits.Length;i++) skyBits[i]=Art(skyLayer,skyMote,0,0,12,12,Color.white);
            skyRipple=Group(skyLayer,"Clock pulse",0,0,0,0).gameObject.AddComponent<RawImage>();
            skyRipple.texture=PkArt("Ring");
            skyRipple.raycastTarget=false;
            skyFlight=Art(skyLayer,skyOrbs,0,0,60,60,Color.white);
            // Let the flying token emerge from behind the sender and localized action.
            skyCard.SetAsLastSibling();
            for (int i=0;i<skyPieces.Length;i++)
            {
                skyPieces[i]=Art(skyLayer,skyOrbs,0,0,30,30,Color.white);
            }
            skyLayer.gameObject.SetActive(false);
        }

        IEnumerator LoadSkyPhoto(string url)
        {
            using var request=UnityWebRequestTexture.GetTexture(url,true);
            request.timeout=4;
            yield return request.SendWebRequest();
            skyDownload=null;
            if (request.result!=UnityWebRequest.Result.Success || skyUrl!=url) yield break;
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
            skyWash.color=day ? new Color32(12,35,30,244) : new Color32(8,22,42,245);
            skyBorder.color=skyFrame.color=skyAction.color=skyCount.color=day ? SunGold : MoonBlue;
            skyBadge.uvRect=skyFlight.uvRect=SkyDisc(day);
            skyRival.uvRect=SkyDisc(!day);
            for (int i=0;i<skyPieces.Length;i++)
                skyPieces[i].uvRect=new Rect(skyRival.uvRect.x+.05f+i%5*.08f,.22f+i/5*.26f,.08f,.26f);
            if (skyUrl!=url)
            {
                if (skyDownload!=null) StopCoroutine(skyDownload);
                skyDownload=null;
                if (skyPhoto) Destroy(skyPhoto);
                skyFace.texture=skyDefault;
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
            float y=phaseReminder ? skyLayer.InverseTransformPoint(phaseReminder.transform.parent.position).y-122 : 110;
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
            skyRival.rectTransform.anchoredPosition=new Vector2(-278+100*crash,0);
            skyBadge.rectTransform.anchoredPosition=new Vector2(-178+(skyBlock ? 38*(1-crash) : 0),0);
            skyBadge.rectTransform.localScale=Vector3.one*(1+.1f*pop+.045f*Mathf.Sin(age*9));
            skyBadge.rectTransform.localRotation=Quaternion.Euler(0,0,skyDay ? 5*age : 0);
            Vector2 start=new(-178,y);
            Vector2 end=dial ? (Vector2)skyLayer.InverseTransformPoint(dial.position) : start;
            float ripple=Mathf.Repeat(age,.72f)/.72f;
            if (dial) skyRipple.rectTransform.sizeDelta=Vector2.Scale(dial.rect.size,dialScale);
            skyRipple.rectTransform.anchoredPosition=end;
            skyRipple.rectTransform.localScale=Vector3.one*(1+ .83f*ripple);
            skyRipple.color=new Color(tint.r,tint.g,tint.b,.48f*(1-ripple));
            float flight=Mathf.InverseLerp(.38f,.93f,age);
            Vector2 Arc(float t) => Vector2.Lerp(start,end,t)+Vector2.up*(42*4*t*(1-t));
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
                    pos=start+dir*(54+(35+i%4*10)*t)-Vector2.up*(40*t*t);
                    if (i%3==0) pos.x+=370;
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
                bit.color=(i%3==1 ? Color.white : skyBlock && i%2==0 ? (skyDay ? MoonBlue : SunGold) : tint)*new Color(1,1,1,.78f);
                bit.rectTransform.anchoredPosition=pos;
                bit.rectTransform.localScale=Vector3.one*(size/24);
                bit.rectTransform.localRotation=Quaternion.Euler(0,0,i*47+age*115);
            }
        }
    }
}
