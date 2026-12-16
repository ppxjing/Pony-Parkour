#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepRound
    {
        public void LabSetSheep(int count) => ChangeSheep((long)count - SheepCount);

        public void LabSetDarkness(int value)
        {
            SetLead(Math.Clamp(value, 0, MeterMax) - StartingBalanceLimit);
        }
    }

    public sealed partial class ToyGiftQueue
    {
        public readonly long[] LabAccepted=new long[ToyGiftQueue.Commands.Length];
        public int LabDispatchAvailable(int budget, Func<int,bool> available) =>
            DispatchViewer(budget, null, canDispatch: available);
        public int LabPendingBatches
        {
            get
            {
                int count = 0;
                foreach (var lane in ready)
                {
                    if (lane.Cinema == null) count += lane.Queued;
                    else foreach (var group in lane.Cinema.Groups.Values) count += group.Count;
                }
                return count;
            }
        }
        public long LabWaiting
        {
            get
            {
                long sum = 0;
                foreach (long count in Pending) sum += count;
                return sum;
            }
        }
        public void LabClear()
        {
            LongestWait = 0;
            Array.Clear(Pending,0,Pending.Length);
            while (ready.Count > 0) ready.Dequeue().Clear();
            Array.Clear(LabAccepted,0,LabAccepted.Length);
            Array.Clear(Counts,0,Counts.Length);
        }
    }

    public sealed partial class SheepHud
    {
        private readonly long[] executed = new long[ToyGiftQueue.Commands.Length], skipped = new long[ToyGiftQueue.Commands.Length];
        public static bool EffectsUnsupported(int slot) => string.IsNullOrEmpty(ToyGiftQueue.Effects[slot]);
        public long LabAccepted(int slot) => giftQueue.LabAccepted[slot];
        public int LabLikeRemainder => likeRemainder;
        public long LabLikeBoxes => pendingLikeBoxes + (arena.LikeChestPlaying ? 1 : 0);
        public long LabDone(int slot) => slot is ToyGiftQueue.PalmSlot or 3 or 20 or 22 or 23 or 24 ? arena.LabApplied[slot] : arena.IsSpectacleGift(slot) ? arena.SpectacleDone(slot) : slot == 2 ? arena.NamedSheepApplied : arena.IsActionGift(slot) ? arena.ActionGiftDone(slot) : executed[slot];
        public long LabSkipped(int slot) => skipped[slot];
        public long LabWaiting => giftQueue.LabWaiting;
        public long LabDispatched(int slot) => giftQueue.Counts[slot];
        public string LabBlocked(int slot) => blockedBy[slot];
        public int LabRetries => retryCount;
        public double LabDispatchSeconds => giftQueue.LongestWait;
        public bool LabPreparedVideo => giftVideo && giftVideo.isPrepared && preparingVideo != null;
        public int LabBursts => PendingSlotMachines;
        public void LabClear()
        {
            StopGiftVideo();
            cinematicGifts.Clear();
            giftQueue.LabClear();
            ClearReceipts();
            nextRoundCredits.Clear();
            arena.ClearGiftControls();
            arena.StopDisco();
            ResetGiftScheduling();
            ResetPushFlights(false);
            arena.ResetActionGifts();
            arena.ResetProtectionBubble();
            arena.ResetNamedSheep();
            ResetAudienceEffects();
            arena.ResetSpectacleGifts();
            ResetSlotMachines();
            flash=0;

            Array.Clear(executed,0,executed.Length);
            Array.Clear(skipped,0,skipped.Length);
            RefreshGiftLabels();
        }
        public void LabRestart()
        {
            LabClear();
            if (arena.Round.Status == RoundStatus.Playing) arena.SetPaused(true);
            if (arena.Round.Status == RoundStatus.Paused) arena.EndRound();
            ending=false;
            BeginRound(0); // Keep lab scenarios at the neutral threshold.
        }
    }

    public sealed partial class SheepArena
    {
        public int LabFootScoreDelta { get; private set; }
        public int LabFollowers => followers;
        public int LabTotal => flock.Count;
        public int LabAttackers => flock.FindAll(s => s.CloseAttacker).Count;
        public bool LabApproach(bool royal)
        {
            if (royal && king==null) return false;
            foreach(var sheep in flock)
            {
                if (royal ? sheep!=king : sheep.Follows || sheep.MustSeparate) continue;
                if (sheep.JumpDuration>0 || !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink) continue;
                Vector3 pos=sheep.Agent.transform.position;
                if(royal) pos+=sheep.Visual.forward*3;
                player.TeleportAndReset(pos,player.transform.rotation);
                previousPlayerFeet=pos;
                return true;
            }
            return false;
        }

        public bool LabTrainHit => trainHasHit;
        public bool LabCoatedTrain => trainCoatings.Count > 0 && sightlineShader && sightlineShader.isSupported;
        public float LabCameraDistance => Vector3.Distance(view.transform.position, playerCapsule.bounds.center);
        public bool LabRocketView => orbit && orbit.RocketView;
        public bool LabBlockedView
        {
            get
            {
                var delta = playerCapsule.bounds.center - view.transform.position;
                foreach (var hit in Physics.RaycastAll(view.transform.position, delta.normalized, delta.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(player.transform) &&
                        !hit.collider.GetComponentInParent<Adventure.Player.CameraObstructionIgnore>()) return true;
                return false;
            }
        }
        public bool LabDuel => vacuumRoot;
        public int LabBoxesSent { get; private set; }
        public int LabPacked { get; private set; }
        public int LabEmptyBoxes { get; private set; }
        public int LabTrainGroupsDeparted => spectacle.FindAll(g => g.Slot == 17 &&
            g.Trains[2].TargetLocked && g.Age >= 2 * TrainStagger + TrainWarning).Count;
        public int LabTrainCount
        {
            get
            {
                int count = 0;
                foreach (var gift in spectacle) if (gift.Slot == 17) count++;
                return count;
            }
        }
        public int LabMixMask =>
            (WindStrength > 0 ? 1 : 0) | (spectacle.Exists(g => g.Slot == 17) ? 2 : 0) |
            (parcels.Count > 0 ? 4 : 0) | (ProtectionSeconds > 0 ? 8 : 0) |
            (spectacle.Exists(g => g.Slot == 9) ? 16 : 0) | (spectacle.Exists(g => g.Slot == 13) ? 32 : 0) |
            (player.StarBoostActive ? 64 : 0) | (PalmsBusy ? 128 : 0) |
            ((previewPillows || Array.Exists(pillowStarted, t => t > 0)) ? 256 : 0) | (bananaRoots.Count > 0 ? 512 : 0);
        public string LabMixIssue()
        {
            if (!view || !player || !float.IsFinite(view.transform.position.sqrMagnitude) ||
                !float.IsFinite(player.FootPosition.sqrMagnitude) || !(view.fieldOfView > 0 && view.fieldOfView < 180))
                return "Invalid camera or player";
            if (!vacuumRoot && !usingClaw && (!player.enabled || !playerCapsule.enabled))
                return "Player control disabled";
            if (vacuumRoot && (dryerModel || TrainsBusy)) return "Duel overlap";
            if (parcels.Count > 3) return "Parcel capacity";
            foreach (var sheep in flock)
                if (sheep.Trap != null && (!parcels.Contains(sheep.Trap) || sheep.Follows || driftingFlock.ContainsKey(sheep)))
                    return "Orphaned or already credited parcel sheep";
            return LabIssue();
        }

        public string LabIssue()
        {
            int line=0, giants=0;
            foreach(var s in flock)
            {
                if (!s.Agent) return "羊对象已丢失";
                if (s.Follows) line++;
                if (s.Size==3) giants++;
                if (!(s.Agent.transform.position.sqrMagnitude < float.PositiveInfinity)) return "羊的位置异常";
            }
            if(line!=followers) return "跟随数量与队伍记录不一致";
            if(giants>1) return "场上出现多只羊王";
            if(Round.Status==RoundStatus.Playing && (Round.SheepCount==0 || Round.SheepCount==SheepRound.MaxSheep) != (Round.SettlementRemaining>0)) return "结算倒计时与抓羊数量不符";
            return null;
        }
    }
}
#endif
