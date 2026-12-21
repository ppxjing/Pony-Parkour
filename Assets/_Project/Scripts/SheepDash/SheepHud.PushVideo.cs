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
            public int Applied, BasePoints, JoinFrame;
            public float Age;
        }

        private static readonly int[] pushSlots = { 5, 6, 11, 12, 15, 16 };
        private static readonly int[] pushCapacity = { 10, 3, 2 };
        private static readonly int[] pushPoints = { 10, 100, 1000 };
        private static readonly float[] flockEffectSeconds = { 3, 10, 15 };
        private readonly List<TimedPush>[] activePushes = { new(), new(), new(), new(), new(), new() };
        private const float PushNumberInterval = .25f;
        private readonly int[] pendingPushNumbers = new int[2];
        private readonly float[] pushNumberAge = new float[2];

        private bool PushLaneFull(int lane) =>
            lane >= 0 && activePushes[lane].Count >= pushCapacity[lane / 2];

        private void StartTimedPush(int lane, string name, string avatar, int combo)
        {
            LiveMetrics.Current?.Started(pushSlots[lane]);
            int visualLane = combo >= ToyGiftQueue.FlockL ? 4 + lane % 2 :
                combo >= ToyGiftQueue.FlockM ? 2 + lane % 2 : lane;
            // The phase-clock HUD deliberately hides the old PK bar. Its inactive
            // player cannot prepare a clip; the visible flock effect owns the clock.
            if (pkBar.gameObject.activeInHierarchy)
                PlayPushGift(visualLane, name, pushSlots[lane]);
            activePushes[lane].Add(new TimedPush {
                Name = name, Avatar = avatar, JoinFrame = clips[lane % 2].frame
            });
            arena.QueueFlockPose(lane, flockEffectSeconds[lane / 2], combo);
            arena.GiftCue(pushSlots[lane]);
        }

        private void AdvanceTimedPushes(float deltaTime)
        {
            // Normal gameplay draws the phase clock without calling DrawPkBar.
            // Advance the decoder and its failure fallback here; otherwise a
            // prepared clip never starts and its paid pushes block every handoff.
            for (int side = 0; side < clips.Length; side++)
                if (clips[side].lane >= 0)
                    DrawPushGift(side, PkGradient.DividerX(arena.Round), arena.Round);
            foreach (var clip in clips)
                if (clip.lane >= 0 && !clip.waiting && clip.player.isPrepared)
                    clip.frame = Mathf.Max(clip.frame, (int)clip.player.frame);

            for (int lane = 0; lane < activePushes.Length; lane++)
            {
                var active = activePushes[lane];
                int tier = lane / 2;
                var clip = clips[lane % 2];
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var gift = active[i];
                    gift.Age += deltaTime;
                    int total = clip.lane >= 0 ? PushTotal(gift, clip, pushPoints[tier]) :
                        Mathf.FloorToInt(pushPoints[tier] * Mathf.Clamp01(gift.Age / flockEffectSeconds[tier]));
                    // A decoder failure may switch to game time after partial credit.
                    total = Mathf.Max(total, gift.Applied);
                    int delta = (total - gift.Applied) * (lane % 2 == 0 ? -1 : 1);
                    gift.Applied = total;
                    QueuePressure(delta, gift.Name, gift.Avatar);
                    pendingPushNumbers[lane % 2] += delta;
                    if (total < pushPoints[tier]) continue;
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
                pushNumberAge[side] += deltaTime;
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
            internal int lane = -1, frame;
            internal bool waiting;
            internal float started;
        }

        // At most one decoder per side. Stacked gifts still settle independently.
        private readonly PushClip[] clips={new(),new()};
        private static readonly int[] MovieIds={3,4,1,6,0,8};
        // Zero-based frames of the 24 fps clips, in MovieIds order.
        // Hammer impact, fireball, water jet, orb thrust, gold and violet breath.
        private static readonly (int first, int last)[] PushWindow = {
            (43,52), (38,54), (49,93), (55,104), (175,219), (23,64)
        };

        private static int PushTotal(TimedPush gift, PushClip clip, int points)
        {
            var (first,last) = PushWindow[clip.lane];
            if (clip.frame >= last) return points;
            int start = Mathf.Max(first, gift.JoinFrame);
            if (clip.frame < start) return gift.BasePoints;
            // Even a 10-point gift can trigger a 45-frame combo. Credit the
            // first point on contact and reserve the final point for the last frame.
            int remaining = points - gift.BasePoints;
            int earned = remaining * (clip.frame - start + 1) / (last - start + 1);
            return gift.BasePoints + (remaining > 1 ? Mathf.Max(1, earned) : 0);
        }

        private const float RevealEnd = .62f;
        private const float DockTime = .95f; // Violet breath begins on frame 23.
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
                player.timeUpdateMode=VideoTimeUpdateMode.GameTime;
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
            if (clip.lane >= lane && clip.frame < PushWindow[clip.lane].last) return;
            StopPushGift(side);
            // Carry only the remaining points into a higher combo animation.
            for (int i = side; i < activePushes.Length; i += 2)
                foreach (var gift in activePushes[i])
                {
                    gift.BasePoints = gift.Applied;
                    gift.JoinFrame = 0;
                }
            clip.frame = 0;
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
            if (Time.time - clip.started > flockEffectSeconds[clip.lane / 2] + 1f)
            {
                StopPushGift(side);
                return;
            }
            if (clip.waiting)
            {
                // The attack clock waits for the actual decoded frames.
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
            var (first,last) = PushWindow[clip.lane];
            int frame = clip.frame;
            if(frame < first || frame > last) return;
            clip.beam.gameObject.SetActive(true);
            float k=Mathf.Clamp01((frame-first+1)/2f);
            float fade=Mathf.Clamp01((last-frame+1)/3f);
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
