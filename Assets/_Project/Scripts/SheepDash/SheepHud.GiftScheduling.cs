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
        private bool ShieldedByBubble => ProtectionSeconds > 0 || BubbleFlightSeconds > 0 || bubbleQueue.Count > 0;
        private bool OwnerBusy => giantGifts.Count > 0 || spectacle.Exists(g => g.Slot >= 18);
        internal bool PremiumActive => usingClaw || autoEnterClaw || DiscoPlaying ||
            (giantGifts.Count > 0 && giantGifts.Peek().Slot == 19) || spectacle.Exists(g => g.Slot == 19);
        internal bool HoldFieldStarts { get; set; }
        internal bool SettlementHudBusy { get; set; }
        internal bool SettlementBlocked => Round.SettlementRemaining > 0 &&
            (SettlementHudBusy || MiniGame || PremiumActive || TrainsBusy ||
             (Round.SettlementRemaining == SheepRound.SettlementSeconds && FieldBusy));
        // Only running effects must finish. Queued boxes can wait indefinitely for a valid floor.
        private bool FieldBusy => Drying || ShieldedByBubble || flockFlight > 0 ||
            PalmsBusy || OwnerBusy || trainGifts.Count > 0 || spectacle.Count > 0 || parcels.Count > 0 ||
            shieldSeconds > 0 || previewPillows || Array.Exists(pillowStarted, t => t > 0) ||
            tornadoes.Count > 0 || fallingGifts.Count > 0 || player.BananaAirborne || player.IsSlipping ||
            playerStar || LikeChestPlaying || equippedPrizes[0] || equippedPrizes[1];

        internal bool TrainsBusy => trainGifts.Count > 0 || spectacle.Exists(g => g.Slot == 17);

        // The next intro pauses gameplay, so wait until all three engines have departed.
        private bool TrainIntroBlocked()
        {
            if (trainGifts.Count > 0) return true;
            int active = 0;
            foreach (var gift in spectacle)
            {
                if (gift.Slot != 17) continue;
                if (gift.Age < TrainWarning + (gift.Trains.Length - 1) * TrainStagger) return true;
                active++;
            }
            return active >= MaxTrainGroups;
        }

        internal bool ConflictsWithGift(int slot)
        {
            if (!view || !player || MiniGame || PremiumActive) return true;
            return slot switch
            {
                ClawSlot or WakeSlot or 19 => FieldBusy,
                VacuumSlot => Drying || ShieldedByBubble || PalmsBusy || DiscoPlaying ||
                    OwnerBusy || TrainsBusy,
                HairDryerSlot => Drying,
                BubbleSlot => ShieldedByBubble || DiscoPlaying,
                PalmSlot => pendingPalms >= 4 || OwnerBusy || DiscoPlaying,
                17 => TrainIntroBlocked(),
                _ => false
            };
        }

        internal string GiftBlock(int slot)
        {
            if (ChannelOf(slot) == Channel.Control)
            {
                if (ConflictsWithGift(slot)) return "Another control effect is active";
                if (!view || !player || !roomFloorY.HasValue) return "Arena not ready";
            }
            return slot switch
            {
                PalmSlot when player.BananaAirborne || !player.CanReceiveRacerImpact => "Waiting for the shepherdess to recover",
                BananaSlot when bananaRoots.Count >= 32 => "Waiting for a banana peel to be stepped on",
                BananaSlot when MiniGame => "Waiting for the shepherdess to return",
                BananaSlot when !player || !TryBananaLanding(out _) => "Waiting for a banana peel landing spot",
                18 when DiscoPlaying || PalmsBusy || giantGifts.Count >= 4 => "Waiting for the owner to finish",
                ParcelSlot when pendingParcelGroups >= ParcelCapacityInScene => "Waiting for a delivery spot",
                9 when cloneGifts.Count >= 30 => "Clones queued",
                13 when blasterGifts.Count > 0 => "Support queued",
                2 when namingQueue.Count >= 64 => "Waiting for a sheep to name",
                PillowSlot when pendingPillowCombos.Count >= 8 => "Pillow combo queued",
                _ when IsActionGift(slot) && actionWaiting[slot] >= 64 => "Item queued",
                _ => null
            };
        }

#if UNITY_EDITOR
        public bool LabPremium => PremiumActive;
        public bool LabFieldBusy => dryerModel || parcels.Count > 0 || TrainsBusy;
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
        private int counterShow = -1;

        private bool Staged(int slot)
        {
            if (cinematicGifts.WaitingAtPrice(slot) == 0) return false;
            foreach (var show in cinematicGifts.Group(slot))
                if (show.slot == slot) return true;
            return false;
        }

        private bool CounterWaiting(int slot)
        {
            if (Staged(slot)) return true;
            var request = warmup[slot];
            return giftQueue.Pending[slot] > 0 && (request == null || !request.isDone || request.asset);
        }

        private int FindCounterShow()
        {
            var round = arena.Round;
            return round.SettlementRemaining > 0
                ? CounterShow(round.SheepCount == SheepRound.MaxSheep, CounterWaiting) : -1;
        }
#if UNITY_EDITOR
        private bool panelFootPending;
#endif

        private static bool Premium(int slot) => slot is ClawSlot or WakeSlot or 19;

        private bool HudEffectsBusy(bool giftsOnly = false)
        {
            foreach (var lane in activePushes) if (lane.Count > 0) return true;
            foreach (var machine in machines) if (machine != null) return true;
            foreach (var hand in diceHands) if (hand.Count > 0 && hand.Peek().shown > 0) return true;
            foreach (var flight in flights)
                if (flight != null && (giftsOnly ? flight.GiftDelta : flight.Delta) != 0) return true;
            return false;
        }

        private void ReserveExclusive()
        {
            if (arena.MiniGame || arena.PremiumActive) return;
            if (counterShow >= 0 && presentedSlot < 0)
            {
                // Only replace a reservation. Its ticket remains in the original queue.
                reservedExclusive = Premium(counterShow) ? counterShow : -1;
                return;
            }
            // The foot and the last disco landing still have to reach the meter.
            if (leavingExclusive && Premium(lastExclusive) && HudEffectsBusy()) return;
            if (leavingExclusive)
            {
                // Give the field a turn after a duel, rather than timing the gap during it.
                leavingExclusive = false;
                nextExclusive = Time.time + 8f;
            }
#if UNITY_EDITOR
            // Skip only the idle rotation gap for an explicit preview. Keep field and HUD locks.
            if (panelFootPending && presentedSlot < 0 && reservedExclusive < 0 &&
                cinematicGifts.WaitingAtPrice(19) > 0 && cinematicGifts.Group(19).First.Value.slot == 19)
            {
                panelFootPending = false;
                reservedExclusive = 19;
                nextIntroAt = 0;
                return;
            }
#endif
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
                return "Waiting for the premium gift to finish";
            int lane = Array.IndexOf(pushSlots, slot);
            if (PushLaneFull(lane)) return "Waiting for a push slot";
            var request = warmup[slot];
            if (request != null)
            {
                if (!request.isDone) return "Loading gift assets";
                if (!request.asset)
                {
                    if (Time.unscaledTime >= reloadAt[slot])
                    {
                        reloadAt[slot] = Time.unscaledTime + 2f;
                        warmup[slot] = null;
                        PreloadGift(slot);
                    }
                    return "Assets not ready. Retrying soon.";
                }
            }
            if (ChannelOf(slot) == Channel.Control || slot == 18)
            {
                if ((presentedSlot >= 0 && presentedSlot != 17) || (presentedSlot == 17 && slot == VacuumSlot) ||
                    (reservedExclusive >= 0 && reservedExclusive != slot))
                    return "Waiting for the current event to end";
                if (slot == VacuumSlot && Time.time < nextExclusive) return "Waiting for the next arena event";
            }
            if (ChannelOf(slot) == Channel.Cinema && cinematicGifts.WaitingAtPrice(slot) >= 12 &&
                (slot != counterShow || Staged(slot)))
                return "Waiting for playback";
            if (slot == 14 && waitingMachines.Count >= 16) return "Waiting for the music box";
            if (slot is 7 or 8 && diceHands[slot - 7].Count >= 8) return "Waiting for dice";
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
            counterShow = FindCounterShow();
            ReserveExclusive();
            // Reserve the arrival frame too, before the cinema lane has staged its first ticket.
            bool incoming = reservedExclusive < 0 && presentedSlot < 0 && !arena.MiniGame &&
                Time.time >= nextExclusive && (giftQueue.Pending[ClawSlot] > 0 ||
                giftQueue.Pending[WakeSlot] > 0 || (giftQueue.Pending[19] > 0 && warmup[19] != null && warmup[19].isDone && warmup[19].asset));
            arena.HoldFieldStarts = counterShow >= 0 || incoming || arena.PremiumActive || Premium(reservedExclusive) ||
                Premium(presentedSlot) || (leavingExclusive && Premium(lastExclusive));
            Array.Clear(channelUsed, 0, channelUsed.Length);
            giftQueue.DispatchViewer(128, Schedule, arena.QueueBounceBubble, arena.QueuePillowBatch,
                bananaBudget: 1, canDispatch: CanDispatchGift,
                priorityShow: counterShow >= 0 && !Staged(counterShow) ? counterShow : -1);
#if UNITY_EDITOR
            if (panelFootPending) ReserveExclusive();
#endif
        }

#if UNITY_EDITOR
        private void ResetGiftScheduling()
        {
            panelFootPending = false;
            counterShow = -1;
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
