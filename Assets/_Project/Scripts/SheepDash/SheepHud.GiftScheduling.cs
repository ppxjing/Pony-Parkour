using System;
using UnityEngine;
using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Reservations include gifts accepted by the HUD but not yet started by LateUpdate.
        internal bool MiniGame => usingClaw || autoEnterClaw || vacuumRoot || vacuumQueue.Count > 0;
        private bool Drying => dryerModel || actionWaiting[HairDryerSlot] > 0;
        private bool ShieldedByBubble => ProtectionSeconds > 0 || bubbleQueue.Count > 0;
        private bool OwnerBusy => giantGifts.Count > 0 || spectacle.Exists(g => g.Slot >= 18);
        internal bool PremiumActive => usingClaw || autoEnterClaw || DiscoPlaying ||
            (giantGifts.Count > 0 && giantGifts.Peek().Slot == 19) || spectacle.Exists(g => g.Slot == 19);
        internal bool HoldFieldStarts { get; set; }
        // Only running effects must finish. Queued boxes can wait indefinitely for a valid floor.
        private bool FieldBusy => Drying || ShieldedByBubble || BubbleFlightSeconds > 0 || flockFlight > 0 ||
            PalmsBusy || OwnerBusy || FreeTrainLanes < 3 || spectacle.Count > 0 || parcels.Count > 0 ||
            shieldSeconds > 0 || previewPillows || Array.Exists(pillowStarted, t => t > 0) ||
            tornadoes.Count > 0 || fallingGifts.Count > 0 || player.BananaAirborne || player.IsSlipping ||
            playerStar || LikeChestPlaying || equippedPrizes[0] || equippedPrizes[1];

        internal int FreeTrainLanes
        {
            get
            {
                int free = 3 - trainGifts.Count;
                foreach (var gift in spectacle) if (gift.Slot == 17) free--;
                return Mathf.Max(0, free);
            }
        }

        internal bool ConflictsWithGift(int slot)
        {
            if (!view || !player || MiniGame || PremiumActive) return true;
            return slot switch
            {
                ClawSlot or WakeSlot or 19 => FieldBusy,
                VacuumSlot => Drying || ShieldedByBubble || PalmsBusy || DiscoPlaying ||
                    OwnerBusy || FreeTrainLanes < 3,
                HairDryerSlot => Drying,
                BubbleSlot => ShieldedByBubble || DiscoPlaying,
                PalmSlot => pendingPalms >= 4 || OwnerBusy || DiscoPlaying,
                17 => FreeTrainLanes == 0,
                _ => false
            };
        }

        internal string GiftBlock(int slot)
        {
            if (ChannelOf(slot) == Channel.Control)
            {
                if (ConflictsWithGift(slot)) return "控制效果占用";
                if (!view || !player || !roomFloorY.HasValue) return "场地未就绪";
            }
            return slot switch
            {
                PalmSlot when player.BananaAirborne || !player.CanReceiveRacerImpact => "等待牧羊女恢复",
                BananaSlot when bananaRoots.Count >= 32 => "等待香蕉皮被踩中",
                BananaSlot when MiniGame => "等待牧羊女返回场地",
                BananaSlot when !player || !TryBananaLanding(out _) => "等待香蕉皮落点",
                18 when DiscoPlaying || PalmsBusy || giantGifts.Count >= 4 => "等待主人动作",
                ParcelSlot when pendingParcelGroups >= ParcelCapacityInScene => "等待投递位置",
                9 when cloneGifts.Count >= 30 => "分身待执行",
                13 when blasterGifts.Count > 0 => "支援待执行",
                2 when namingQueue.Count >= 64 => "等待可冠名的羊",
                PillowSlot when pendingPillowCombos.Count >= 8 => "枕头组合待执行",
                _ when IsActionGift(slot) && actionWaiting[slot] >= 64 => "道具待执行",
                _ => null
            };
        }

#if UNITY_EDITOR
        public bool LabPremium => PremiumActive;
        public bool LabFieldBusy => dryerModel || parcels.Count > 0 || FreeTrainLanes < 3;
        public bool LabFieldOverlap => WindStrength > 0 && parcels.Count > 0 && spectacle.Exists(g => g.Slot == 17);
        public float LabPlayerX => player.FootPosition.x;
        public bool LabConcurrentControls { get; private set; }
        public bool LabTrainFoot { get; private set; }
        public int LabMaxParcels { get; private set; }
        internal void SampleConcurrency()
        {
            LabConcurrentControls |= dryerModel && ProtectionSeconds > 0;
            LabTrainFoot |= spectacle.Exists(g => g.Slot == 17) && spectacle.Exists(g => g.Slot == 19);
            LabMaxParcels = Math.Max(LabMaxParcels, parcels.Count);
        }

        internal readonly long[] LabApplied = new long[Commands.Length];
        internal void ClearGiftControls()
        {
            LabConcurrentControls = LabTrainFoot = false;
            LabMaxParcels = 0;
            LabBoxesSent = LabPacked = LabEmptyBoxes = 0;
            ResetVacuum();
            ClearParcels();
            ExitClaw();
            autoEnterClaw = false;
            credits = 0;
            Array.Clear(LabApplied, 0, LabApplied.Length);
        }
#endif
    }

    public sealed partial class SheepHud
    {
        private readonly float[] retryAt = new float[Commands.Length];
        private readonly string[] blockedBy = new string[Commands.Length];
        private readonly int[] channelUsed = new int[6];
        private readonly ResourceRequest[] warmup = new ResourceRequest[Commands.Length];
        private readonly float[] reloadAt = new float[Commands.Length];
        private int retryCount;
        // Give an exclusive mini-game a turn even under a continuous stream of short effects.
        private float nextExclusive;
        private bool leavingExclusive;
        private int reservedExclusive = -1;

        private static bool Premium(int slot) => slot is ClawSlot or WakeSlot or 19;

        private bool HudEffectsBusy()
        {
            foreach (var lane in activePushes) if (lane.Count > 0) return true;
            foreach (var machine in machines) if (machine != null) return true;
            foreach (var hand in diceHands) if (hand.Count > 0 && hand.Peek().shown > 0) return true;
            foreach (var flight in flights) if (flight != null && flight.Delta != 0) return true;
            return false;
        }

        private void ReserveExclusive()
        {
            if (arena.MiniGame || arena.PremiumActive) return;
            // The foot and the last disco landing still have to reach the meter.
            if (leavingExclusive && Premium(lastExclusive) && HudEffectsBusy()) return;
            if (leavingExclusive)
            {
                // Give the field a turn after a duel, rather than timing the gap during it.
                leavingExclusive = false;
                nextExclusive = Time.time + 8f;
            }
            if (presentedSlot >= 0 || reservedExclusive >= 0 || Time.time < nextExclusive) return;
            bool vacuum = giftQueue.Pending[VacuumSlot] > 0;
            bool claw = cinematicGifts.WaitingAtPrice(ClawSlot) > 0;
            bool owner = cinematicGifts.WaitingAtPrice(19) > 0;
            // Rotate under sustained traffic. Both owner gifts share the same FIFO price group.
            if (lastExclusive == VacuumSlot && claw) reservedExclusive = ClawSlot;
            else if (owner && (lastExclusive == ClawSlot || lastExclusive == VacuumSlot || (!vacuum && !claw)))
                reservedExclusive = cinematicGifts.Group(19).First.Value.slot;
            else if (vacuum) reservedExclusive = VacuumSlot;
            else if (claw) reservedExclusive = ClawSlot;
        }

        private int lastExclusive = ClawSlot;
        private void ExclusiveStarted(int slot)
        {
            leavingExclusive = true;
            lastExclusive = slot;
            reservedExclusive = -1;
            arena.HoldFieldStarts = Premium(slot);
        }

        private void PreloadGift(int slot)
        {
            if (warmup[slot] != null) return;
            warmup[slot] = slot switch
            {
                BananaSlot => Resources.LoadAsync<GameObject>("ToyDash/BananaPeel"),
                HairDryerSlot => Resources.LoadAsync<GameObject>("ToyDash/SalonDryer"),
                17 => Resources.LoadAsync<GameObject>("ToyDash/MidnightExpress"),
                19 => Resources.LoadAsync<Shader>("ToyDash/FootStorm"),
                _ => null
            };
            if (slot == 17)
            {
                Resources.LoadAsync<AudioClip>("ToyDash/ExpressWhistle");
                Resources.LoadAsync<Shader>("ToyDash/MidnightTrack");
            }
        }

        private string BlockReason(int slot)
        {
            if (ChannelOf(slot) != Channel.Cinema && arena.HoldFieldStarts)
                return "等待高价礼物演出结束";
            int lane = Array.IndexOf(pushSlots, slot);
            if (lane >= 0 && activePushes[lane].Count >= pushCapacity[lane / 2]) return "等待推力空位";
            var request = warmup[slot];
            if (request != null)
            {
                if (!request.isDone) return "加载礼物资源";
                if (!request.asset)
                {
                    if (Time.unscaledTime >= reloadAt[slot])
                    {
                        reloadAt[slot] = Time.unscaledTime + 2f;
                        warmup[slot] = null;
                        PreloadGift(slot);
                    }
                    return "资源未就绪，等待重试";
                }
            }
            if (ChannelOf(slot) == Channel.Control || slot == 18)
            {
                if ((presentedSlot >= 0 && presentedSlot != 17) || (presentedSlot == 17 && slot == VacuumSlot) ||
                    (reservedExclusive >= 0 && reservedExclusive != slot))
                    return "等待独占玩法交接";
                if (slot == VacuumSlot && Time.time < nextExclusive) return "等待场地玩法轮转";
            }
            if (ChannelOf(slot) == Channel.Cinema && cinematicGifts.WaitingAtPrice(slot) >= 12)
                return "等待剧场播放";
            if (slot == 14 && waitingMachines.Count >= 16) return "等待音乐盒";
            if (slot is 7 or 8 && diceHands[slot - 7].Count >= 8) return "等待骰子";
            return arena.GiftBlock(slot);
        }

        private bool CanDispatchGift(int slot)
        {
            Channel channel = ChannelOf(slot);
            // Keep repeated requests compact at intake instead of allocating thousands
            // of scene objects, dice hands or cinematic tickets in one frame.
            int limit = channel switch
            {
                Channel.Control => 4, Channel.Cinema => 8, Channel.Random => 4,
                Channel.Scene => 24, Channel.Boost => 8, _ => 64
            };
            if (channelUsed[(int)channel] >= limit || retryAt[slot] > Time.unscaledTime) return false;
            if (blockedBy[slot] != null) retryCount++;
            string reason = blockedBy[slot] = BlockReason(slot);
            if (reason != null)
            {
                retryAt[slot] = Time.unscaledTime + .1f;
                return false;
            }
            if (slot == VacuumSlot) ExclusiveStarted(slot);
            channelUsed[(int)channel]++;
            return true;
        }

        private void DispatchGifts()
        {
#if UNITY_EDITOR
            arena.SampleConcurrency();
#endif
            ReserveExclusive();
            // Reserve the arrival frame too, before the cinema lane has staged its first ticket.
            bool incoming = reservedExclusive < 0 && presentedSlot < 0 && !arena.MiniGame &&
                Time.time >= nextExclusive && (giftQueue.Pending[ClawSlot] > 0 ||
                giftQueue.Pending[WakeSlot] > 0 || (giftQueue.Pending[19] > 0 && warmup[19] != null && warmup[19].isDone && warmup[19].asset));
            arena.HoldFieldStarts = incoming || arena.PremiumActive || Premium(reservedExclusive) ||
                Premium(presentedSlot) || (leavingExclusive && Premium(lastExclusive));
            Array.Clear(channelUsed, 0, channelUsed.Length);
            giftQueue.DispatchViewer(128, Schedule, arena.QueueBounceBubble, arena.QueuePillowBatch,
                bananaBudget: 1, canDispatch: CanDispatchGift);
        }

#if UNITY_EDITOR
        private void ResetGiftScheduling()
        {
            Array.Clear(retryAt, 0, retryAt.Length);
            Array.Clear(blockedBy, 0, blockedBy.Length);
            retryCount = 0;
            nextExclusive = nextIntroAt = 0;
            leavingExclusive = false;
            arena.HoldFieldStarts = false;
            selectedShow = null;
            lastExclusive = ClawSlot;
            reservedExclusive = -1;
            presentedGift = default;
            presentedSlot = -1;
        }
#endif
    }
}
