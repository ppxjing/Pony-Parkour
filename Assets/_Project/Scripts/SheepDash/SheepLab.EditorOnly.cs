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
            tenths = value * 10L;
            remainder = 0;
            Resolve(force: true);
        }
    }

    public sealed partial class ToyGiftQueue
    {
        public readonly long[] LabAccepted=new long[ToyGiftQueue.Commands.Length];
        public long LabWaiting
        {
            get { long sum=0; foreach(var batch in pending) sum+=batch.Remaining; return sum; }
        }
        public void LabClear()
        {
            pending.Clear(); Array.Clear(LabAccepted,0,LabAccepted.Length);
            Array.Clear(Counts,0,Counts.Length);
        }
    }

    public sealed partial class SheepHud
    {
        private readonly long[] executed = new long[ToyGiftQueue.Commands.Length], skipped = new long[ToyGiftQueue.Commands.Length];
        public static bool EffectsUnsupported(int slot) => string.IsNullOrEmpty(ToyGiftQueue.Effects[slot]);
        public long LabAccepted(int slot) => giftQueue.LabAccepted[slot];
        public long LabDone(int slot) => arena.IsSpectacleGift(slot) ? arena.SpectacleDone(slot) : slot == 2 ? arena.NamedSheepApplied : arena.IsActionGift(slot) ? arena.ActionGiftDone(slot) : executed[slot];
        public long LabSkipped(int slot) => skipped[slot];
        public long LabWaiting => giftQueue.LabWaiting;
        public int LabBursts => PendingSlotMachines;
        public int LabWings
        {
            get { int total=0; foreach(var stream in streams) total+=stream.Count; foreach(var lane in activeWings) total+=lane.Count; return total; }
        }
        public void LabClear()
        {
            giftQueue.LabClear();
            arena.StopDisco();
            arena.ResetActionGifts();
            arena.ResetProtectionBubble();
            arena.ResetNamedSheep();
            ResetAudienceEffects();
            arena.ResetSpectacleGifts();
            ResetSlotMachines();
            foreach(var stream in streams) stream.Clear();
            foreach (var lane in activeWings) lane.Clear();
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
        public int LabMultiplier { get => chasePercent; set { chasePercent=Mathf.Clamp(value,100,150); Round.ChasePercent=chasePercent; } }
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
            if(Round.Status==RoundStatus.Playing && (Round.SheepCount<=0 || Round.SheepCount>=SheepRound.MaxSheep)) return "达到目标后仍未结算";
            return null;
        }
    }
}
#endif
