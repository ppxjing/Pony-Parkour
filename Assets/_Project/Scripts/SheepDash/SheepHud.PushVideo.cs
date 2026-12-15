using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class PushClip
        {
            internal VideoPlayer player;
            internal RawImage image, beam, core;
            internal RenderTexture target;
            internal int lane, amount;
            internal Wing wing;
            internal Text receipt;
        }

        // At most one decoder per side. Stacked gifts still settle independently.
        private readonly PushClip[] clips={new(),new()};
        private static readonly int[] MovieIds={3,4,1,6,0,8};
        private static readonly float[] Contact={1.94f,1.38f,1.62f,2.04f,4.55f,1.08f};
        private static readonly float[] Hold={.22f,.36f,1.48f,.91f,2.94f,1.19f};
        private Material whiteKey;

        private void BuildPushGifts()
        {
            whiteKey=new Material(Resources.Load<Shader>("HunterHUD/PK/WhiteKey"));
            for(int i=0;i<2;i++)
            {
                var clip=clips[i];
                var image=clip.image=Artwork(pkBar,null,"Push effect");
                image.enabled=false;
                clip.beam=Badge(pkBar,"Disc",0,0,1,1);
                clip.core=Badge(clip.beam.transform,"Disc",0,0,1,1);
                clip.beam.gameObject.SetActive(false);
                image.material=whiteKey;
                var player=clip.player=image.gameObject.AddComponent<VideoPlayer>();
                player.playOnAwake=false;
                player.audioOutputMode=VideoAudioOutputMode.None;
                player.renderMode=VideoRenderMode.RenderTexture;
                player.source=VideoSource.Url;
                player.aspectRatio=VideoAspectRatio.Stretch;
                player.loopPointReached+=_=>image.enabled=false;
                player.errorReceived+=(_,message)=>{ image.enabled=false; Debug.LogWarning(message); };
                var card=Badge(pkBar,i==0?"Catch":"Run",0,0,245,55);
                clip.receipt=BoardLabel(card.transform,"",0,0,218,40,24);
                card.gameObject.SetActive(false);
            }
        }

        private void PlayPushGift(int lane,Wing gift)
        {
            int side=lane%2;
            var clip=clips[side];
            if(clip.wing!=null && clip.wing.Elapsed<clip.wing.Duration && clip.lane>=lane)
            {
                clip.amount+=gift.Points;
                clip.receipt.text="+"+clip.amount;
                return;
            }
            StopPushGift(side);
            clip.wing=gift;
            clip.lane=lane;
            clip.amount=gift.Points;
            clip.receipt.text=AudienceName(gift.Name)+"  +"+gift.Points;
            if(!clip.target)
            {
                clip.target=new RenderTexture(640,360,0);
                clip.image.texture=clip.player.targetTexture=clip.target;
            }
            // Water already faces left. Mirror the other sources to fire in the push direction.
            clip.image.uvRect=lane==2?new Rect(0,0,1,1):new Rect(1,0,-1,1);
            clip.player.url=Application.streamingAssetsPath+"/Push/"+MovieIds[lane]+".mp4";
            clip.player.Play();
        }

        private void DrawPushGift(int side,float x,SheepRound round)
        {
            var clip=clips[side];
            if(clip.wing==null) return;
            if(round.IsComplete || clip.wing.Elapsed>=clip.wing.Duration)
            {
                StopPushGift(side);
                return;
            }
            int direction=side==0?-1:1;
            var card=(RectTransform)clip.receipt.transform.parent;
            bool crowded=Mathf.Abs(x-direction*452)<320 && round.SwitchRemaining<=0;
            card.gameObject.SetActive(true);
            card.anchoredPosition=new Vector2(direction*452,crowded?-193:-112);
            var p=clip.player;
            if(round.Status==RoundStatus.Paused && p.isPlaying) p.Pause();
            else if(round.Status==RoundStatus.Playing && p.isPaused && p.time<p.length-.08) p.Play();
            clip.image.enabled=p.isPrepared && p.frame>=0 && p.time<p.length-.035;
            clip.beam.gameObject.SetActive(false);
            if(!clip.image.enabled) return;
            // Receipts stay on their team side. Projectiles originate behind the moving pin.
            int originSide=-direction;
            float space=640-originSide*x;
            // Leave room above the bar for the rotated wings of the dragons.
            float w=Mathf.Min(space,clip.lane<2?196:clip.lane==5?247:202);
            float h=w*(clip.lane==5?3f/7:9f/16);
            Place(clip.image.rectTransform,x+originSide*Mathf.Min(clip.lane<2?150:190,space*.55f),h*.438f+4,w,h);
            clip.image.rectTransform.localRotation=Quaternion.Euler(0,0,clip.lane==0?0:originSide*8);
            float age=(float)p.time;
            clip.image.color=new Color(1,1,1,Mathf.Clamp01(Mathf.Min(age,(float)p.length-age)*5));
            float hit=age-Contact[clip.lane];
            if(hit<-.2f || hit>Hold[clip.lane]+.25f) return;
            clip.beam.gameObject.SetActive(true);
            float k=Mathf.Clamp01(1+hit*5);
            float fade=Mathf.Clamp01(1+(Hold[clip.lane]-hit)*4);
            Vector2 origin=clip.image.rectTransform.anchoredPosition;
            origin.x-=originSide*w*(clip.lane==0?.19f:.09f);
            origin.y-=h*(clip.lane==0?.31f:.08f);
            Vector2 delta=(new Vector2(x+originSide*6,0)-origin)*k;
            Vector2 center=origin+delta*.5f;
            Place(clip.beam.rectTransform,center.x,center.y,delta.magnitude,13*fade);
            clip.beam.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            clip.beam.color=side==1?new Color(1,.28f,.58f):new Color(1,.79f,.18f);
            Place(clip.core.rectTransform,0,0,delta.magnitude,5*fade);
        }

        private void StopPushGift(int side)
        {
            var clip=clips[side];
            clip.player.Stop();
            clip.wing=null;
            clip.beam.gameObject.SetActive(false);
            clip.image.enabled=false;
            clip.receipt.transform.parent.gameObject.SetActive(false);
        }

        private void DisposePushGifts()
        {
            if(whiteKey) Destroy(whiteKey);
            foreach(var clip in clips)
            {
                if(clip.player) clip.player.Stop();
                if(clip.target) Destroy(clip.target);
            }
        }
    }
}
