using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private RectTransform switchRoot;
        private RawImage transformPanel, saved;
        private Texture2D toRun, toCatch;
        private Text switchNumber;
        private Image ring;
        private Sprite ringSprite;
        private readonly RawImage[] shards=new RawImage[10], cues=new RawImage[6];

        private static Rect SwitchCell(float x, float y, float w, float h) =>
            new Rect(x / 1254f, 1f - (y+h) / 1254f, w / 1254f, h / 1254f);

        private void BuildSwitchHud()
        {
            // Leave room below the CAUGHT plate for both switch banners.
            switchRoot=Group(pkBar,"Continuous lead",0,-170,480,150);
            switchRoot.localScale=Vector3.one*.84f;
            switchRoot.gameObject.SetActive(false);
            toRun=PkArt("ToRun");
            toCatch=PkArt("ToCatch");
            transformPanel=Badge(switchRoot,"ToRun",12,0,480,150);
            for(int i=0;i<6;i++)
                cues[i]=Badge(transformPanel.transform,"Arrow",(i<3?-110:59)+i%3*16-12,0,21,36);
            var tex=PkArt("Ring");
            ringSprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            ring=Group(switchRoot,"Seconds",0,0,104,104).gameObject.AddComponent<Image>();
            ring.sprite=ringSprite;
            ring.type=Image.Type.Filled;
            ring.fillMethod=Image.FillMethod.Radial360;
            ring.fillOrigin=(int)Image.Origin360.Top;
            ring.raycastTarget=false;
            switchNumber=BoardLabel(switchRoot,"3",0,0,64,75,60);
            switchNumber.color=Color.white;
            saved=Badge(switchRoot,"Saved",0,0,90,90);
            for(int i=0;i<shards.Length;i++) shards[i]=Badge(switchRoot,"Spark",0,0,15,23);
        }

        private void DrawSwitchHud(SheepRound round)
        {
            bool lead=round.SwitchRemaining>0;
            bool rescue=round.SwitchFeedback>0 && !lead;
            switchRoot.gameObject.SetActive(lead || rescue);
            if(!lead && !rescue) return;
            bool hunt=round.Side==Polarity.Catch;
            transformPanel.gameObject.SetActive(lead);
            ring.enabled=switchNumber.enabled=lead;
            saved.enabled=rescue;
            Color accent=hunt?new Color32(255,98,129,255):new Color32(120,255,244,255);
            if(lead)
            {
                transformPanel.texture=hunt?toRun:toCatch;
                float left=round.SwitchRemaining;
                ring.color=accent;
                ring.fillAmount=left/SheepRound.WarningSeconds;
                switchNumber.text=left>2.00001f?"3":left>1.00001f?"2":"1";
                switchNumber.rectTransform.localScale=Vector3.one*(.5f+.065f*Mathf.Pow(1-Mathf.Repeat(3-left,1),4));
                for(int i=0;i<cues.Length;i++)
                {
                    Color c=i<3?Color.white:accent;
                    c.a=.65f+.35f*Mathf.Cos(Time.time*9-i%3*1.4f);
                    cues[i].color=c;
                }
            }
            float v=1-round.SwitchFeedback/.55f;
            saved.rectTransform.localScale=Vector3.one*Mathf.Min(1,(1-v)*5);
            for(int i=0;i<shards.Length;i++)
            {
                var shard=shards[i];
                shard.enabled=rescue;
                if(!rescue) continue;
                float angle=i*2*Mathf.PI/shards.Length;
                shard.rectTransform.anchoredPosition=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(43+57*v);
                shard.rectTransform.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg+90+v*95);
                accent.a=1-v;
                shard.color=accent;
            }
        }
    }
}
