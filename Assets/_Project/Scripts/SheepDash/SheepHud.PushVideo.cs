using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class TimedPush
        {
            public string Name, Avatar;
            public float Elapsed;
            public int Applied;
        }

        private static readonly int[] pushSlots = { 5, 6, 11, 12, 15, 16 };
        private static readonly int[] pushCapacity = { 10, 3, 2 };
        private static readonly int[] pushPoints = { 40, 480, 1500 };
        private static readonly float[] pushSeconds = { 3, 10, 15 };
        private readonly List<TimedPush>[] activePushes = { new(), new(), new(), new(), new(), new() };
        private const float PushNumberInterval = .25f;
        private readonly int[] pendingPushNumbers = new int[2];
        private readonly float[] pushNumberAge = new float[2];

        private bool PushLaneFull(int lane) =>
            lane >= 0 && activePushes[lane].Count >= pushCapacity[lane / 2];

        private void StartTimedPush(int lane, string name, string avatar, int combo)
        {
            LiveMetrics.Current?.Started(pushSlots[lane]);
            activePushes[lane].Add(new TimedPush { Name = name, Avatar = avatar });
            int visualLane = combo >= ToyGiftQueue.FlockL ? 4 + lane % 2 :
                combo >= ToyGiftQueue.FlockM ? 2 + lane % 2 : lane;
            PlayPushGift(visualLane, name, pushSlots[lane]);
            arena.QueueFlockPose(lane, pushSeconds[lane / 2], combo);
            arena.GiftCue(pushSlots[lane]);
        }

        private void AdvanceTimedPushes()
        {
            for (int lane = 0; lane < activePushes.Length; lane++)
            {
                var active = activePushes[lane];
                int tier = lane / 2;
                float duration = pushSeconds[tier];
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var gift = active[i];
                    gift.Elapsed = Mathf.Min(duration, gift.Elapsed + Time.deltaTime);
                    int total = gift.Elapsed >= duration ? pushPoints[tier] :
                        Mathf.FloorToInt(pushPoints[tier] * gift.Elapsed / duration);
                    int delta = (total - gift.Applied) * (lane % 2 == 0 ? -1 : 1);
                    gift.Applied = total;
                    QueuePressure(delta, gift.Name, gift.Avatar);
                    pendingPushNumbers[lane % 2] += delta;
                    if (gift.Elapsed < duration) continue;
#if UNITY_EDITOR
                    executed[pushSlots[lane]]++;
#endif
                    LiveMetrics.Current?.Done(pushSlots[lane], points: lane % 2 == 0 ? -total : total);
                    active.RemoveAt(i);
                }
            }

            // Batch each side independently. QueuePressure already credited these points.
            for (int side = 0; side < 2; side++)
            {
                if (pendingPushNumbers[side] == 0) continue;
                pushNumberAge[side] += Time.deltaTime;
                if (pushNumberAge[side] < PushNumberInterval && HasActivePush(side)) continue;
                LaunchPush(pendingPushNumbers[side], null, null, visualOnly: true);
                pendingPushNumbers[side] = 0;
                pushNumberAge[side] = 0;
            }
        }

        private bool HasActivePush(int side)
        {
            for (int lane = side; lane < activePushes.Length; lane += 2)
                if (activePushes[lane].Count > 0) return true;
            return false;
        }

        private void ResetTimedPushes(bool keepWaiting)
        {
            giftQueue.ClearFlockStreaks();
            if (keepWaiting) return;
            System.Array.Clear(pendingPushNumbers, 0, pendingPushNumbers.Length);
            System.Array.Clear(pushNumberAge, 0, pushNumberAge.Length);
            foreach (var lane in activePushes) lane.Clear();
            for (int side = 0; side < clips.Length; side++) StopPushGift(side);
        }

        private sealed class PushClip
        {
            internal VideoPlayer player;
            internal RawImage image, beam, core;
            internal Receipt receipt;
            internal RenderTexture target;
            internal int lane = -1;
            internal bool waiting;
            internal float started;
        }

        // At most one decoder per side. Stacked gifts still settle independently.
        private readonly PushClip[] clips={new(),new()};
        private static readonly int[] MovieIds={3,4,1,6,0,8};
        private static readonly float[] Contact={1.94f,1.38f,1.62f,2.04f,4.55f,1.08f};
        private static readonly float[] Hold={.22f,.36f,1.48f,.91f,2.94f,1.19f};
        private const float RevealEnd = .62f;
        private const float DockTime = 1f; // Earliest contact is at 1.08s.
        private Material whiteKey;

        private void BuildPushGifts()
        {
            whiteKey=new Material(Resources.Load<Shader>("HunterHUD/PK/WhiteKey"));
            for(int i=0;i<2;i++)
            {
                var clip=clips[i];
                var image=clip.image=Artwork(pkBar,null,"Push effect");
                clip.receipt = CreateVideoReceipt(pkBar);
                clip.receipt.root.anchoredPosition = new Vector2(i == 0 ? -285 : 285, -88);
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
                int side = i;
                player.loopPointReached += _ => StopPushGift(side);
                player.errorReceived += (_,message) => { LiveMetrics.Current?.VideoError(); StopPushGift(side); Debug.LogWarning(message); };
            }
        }

        private void PlayPushGift(int lane, string name, int receiptSlot)
        {
            int side = lane % 2;
            var clip = clips[side];
            if (clip.lane >= lane) return;
            StopPushGift(side);
            clip.lane = lane;
            ShowReceipt(clip.receipt, receiptSlot, null, name, 0);
            if(!clip.target)
            {
                clip.target=new RenderTexture(640,360,0);
                clip.image.texture=clip.player.targetTexture=clip.target;
            }
            // Purify fires right from the left half. Only its water clip faces left in the source.
            clip.image.uvRect = lane == 2 ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
            clip.player.url=Application.streamingAssetsPath+"/Push/"+MovieIds[lane]+".mp4";
            clip.waiting = true;
            clip.started = Time.time;
            clip.player.Prepare();
        }

        private void DrawPushGift(int side,float x,SheepRound round)
        {
            var clip=clips[side];
            if (clip.lane < 0) return;
            if (round.IsComplete || !pkBar.gameObject.activeInHierarchy)
            {
                StopPushGift(side);
                return;
            }
            var p=clip.player;
            if (Time.time - clip.started > pushSeconds[clip.lane / 2] + 1f)
            {
                StopPushGift(side);
                return;
            }
            if (clip.waiting)
            {
                // Share the center reveal without delaying either team's points.
                var other = clips[1 - side];
                if (!p.isPrepared || round.Status != RoundStatus.Playing ||
                    (other.lane >= 0 && !other.waiting && other.player.time < DockTime)) return;
                clip.waiting = false;
                clip.started = Time.time;
                clip.receipt.root.gameObject.SetActive(true);
                p.Play();
            }
            if(round.Status==RoundStatus.Paused && p.isPlaying) p.Pause();
            else if(round.Status==RoundStatus.Playing && p.isPaused && p.time<p.length-.08) p.Play();
            clip.image.enabled=p.isPrepared && p.frame>=0 && p.time<p.length-.035;
            clip.beam.gameObject.SetActive(false);
            if(!clip.image.enabled) return;
            // Use decoded time so loading cannot consume the central reveal.
            float age = (float)p.time;
            int originSide = side == 0 ? -1 : 1;
            float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(RevealEnd, DockTime, age));
            float pop = Mathf.SmoothStep(.82f, 1.08f, age / .14f)
                - .08f * Mathf.SmoothStep(0, 1, (age - .14f) / .16f);
            float w = Mathf.Lerp(clip.lane == 5 ? 740 : 580,
                clip.lane < 2 ? 196 : clip.lane == 5 ? 247 : 202, travel) * pop;
            float h = w * (clip.lane == 5 ? 3f/7 : 9f/16);
            Vector2 start = pkBar.InverseTransformPoint(hudRect.TransformPoint(hudRect.rect.center));
            Vector2 target = new Vector2(originSide * 285, 52);
            Vector2 pos = Vector2.Lerp(start, target, travel);
            pos.y += 34 * Mathf.Sin(travel * Mathf.PI);
            Place(clip.image.rectTransform, pos.x, pos.y, w, h);
            clip.image.rectTransform.localRotation = Quaternion.Euler(0, 0, clip.lane == 0 ? 0 : originSide * 8 * travel);
            clip.image.color=new Color(1,1,1,Mathf.Clamp01(Mathf.Min(age,(float)p.length-age)*5));
            float hit=age-Contact[clip.lane];
            if(travel < 1 || hit<-.2f || hit>Hold[clip.lane]+.25f) return;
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
            clip.beam.color=PkColor(1-side);
            clip.core.color=PkColor(side);
            Place(clip.core.rectTransform,0,0,delta.magnitude,9*fade);
        }

        private void StopPushGift(int side)
        {
            var clip=clips[side];
            if (!clip.player) return;
            clip.player.Stop();
            clip.lane=-1;
            clip.receipt.root.gameObject.SetActive(false);
            clip.beam.gameObject.SetActive(false);
            clip.image.enabled=false;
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
