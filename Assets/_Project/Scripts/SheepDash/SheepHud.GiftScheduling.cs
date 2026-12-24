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
        private bool BubbleBatchBusy => BubbleCombo > 0 || bubbleQueue.Count > 0;
        private bool OwnerBusy => giantGifts.Count > 0 || spectacle.Exists(g => g.Slot >= 18);
        internal bool PremiumActive => creatorActive || usingClaw || autoEnterClaw || DiscoPlaying ||
            (giantGifts.Count > 0 && giantGifts.Peek().Slot == 19) || spectacle.Exists(g => g.Slot == 19);
        internal bool HoldFieldStarts { get; set; }
        internal bool SettlementHudBusy { get; set; }
        // Wait for queued work without closing the lanes that must dispatch it.
        internal bool SettlementBlocked => Round.SettlementRemaining > 0 &&
            (SettlementHudBusy || MiniGame || PremiumActive || FieldBusy || oceanPulls.Count > 0 ||
             pendingParcelGroups > 0 || pendingPillowCombos.Count > 0 || pendingPalms.Count > 0 ||
             cloneGifts.Count > 0 || blasterGifts.Count > 0 || namingQueue.Count > 0 || namedSheep.Count > 0 ||
             rideRemaining > 0 || dropRemaining > 0 || (poseSheep && poseSheep.activeSelf) ||
             actionTime < lastHammerEnd ||
             bananaRoots.Count > 0 || slotWaves.Count > 0 || Array.Exists(actionWaiting, count => count > 0));

        // Exclusive shows need only the running effects to clear before taking the field.
        private bool FieldBusy => Time.time < bananaLandingUntil || Drying || BubbleBatchBusy || flockFlight > 0 ||
            palmStrikes.Count > 0 || OwnerBusy || trainGifts.Count > 0 || spectacle.Count > 0 || parcels.Count > 0 ||
            shieldSeconds > 0 || previewPillows || Array.Exists(pillowStarted, t => t > 0) ||
            tornadoes.Count > 0 || fallingGifts.Count > 0 || (player && (player.BananaAirborne || player.IsSlipping)) ||
            diceRuns.Count > 0 || couriers.Count > 0 || LikeChestPlaying || equippedPrizes[0] || equippedPrizes[1];

        internal bool TrainsBusy => trainGifts.Count > 0 || spectacle.Exists(g => g.Slot == 17);

        internal bool ConflictsWithGift(int slot)
        {
            if (!view || !player || MiniGame) return true;
            if (MarchAllows(slot)) return slot == PalmSlot && pendingPalms.Count >= 4;
            if (PremiumActive) return true;
            return slot switch
            {
                17 or ClawSlot or WakeSlot or 19 or CreatorSlot => FieldBusy,
                VacuumSlot => trailRoot || Drying || BubbleBatchBusy || palmStrikes.Count > 0 || DiscoPlaying ||
                    OwnerBusy || TrainsBusy,
                HairDryerSlot => Drying,
                BubbleSlot => BubbleBatchBusy || DiscoPlaying,
                PalmSlot => pendingPalms.Count >= 4 || OwnerBusy || DiscoPlaying,
                _ => false
            };
        }

        internal const string FieldOccupied = "Field busy", ControlOccupied = "Another control effect is active",
            AwaitPlayer = "Waiting for the shepherdess to return", AwaitOwner = "Waiting for the owner to finish";
        internal string GiftBlock(int slot)
        {
            if (creatorActive || (slot == CreatorSlot && (MiniGame || PremiumActive || FieldBusy))) return FieldOccupied;
            if (ChannelOf(slot) == Channel.Control)
            {
                if (ConflictsWithGift(slot)) return ControlOccupied;
                if (!view || !player || !roomFloorY.HasValue) return "Arena not ready";
            }
            return slot switch
            {

                BananaSlot when MiniGame => AwaitPlayer,
                BananaSlot when !player || !CanReservePeels(actionTime) || !TryBananaLanding(out _) => "Waiting for a banana peel landing spot",
                18 when DiscoPlaying || palmStrikes.Count > 0 || giantGifts.Count >= 4 => AwaitOwner,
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
        public bool LabPalmInFlight => palmStrikes.Exists(s => !s.Hit);
        public bool LabFieldBusy => dryerModel || parcels.Count > 0 || TrainsBusy;
        public bool LabFieldOverlap => DryerStriking && parcels.Count > 0 && spectacle.Exists(g => g.Slot == 17);
        public float LabPlayerX => player.FootPosition.x;
        public bool LabConcurrentControls { get; private set; }
        public bool LabTrainFoot { get; private set; }
        public int LabMaxParcels { get; private set; }
        internal void SampleConcurrency()
        {
            LabConcurrentControls |= dryerModel && BubbleCombo > 0;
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
        private const int StageCapacity = 12;
        private const float FairWait = 30f, ReservationTimeout = 45f;
        private readonly float[] waitingSince = new float[Commands.Length];
        private System.Collections.Generic.LinkedListNode<GiftShow> plannedShow;
        private float reservedAt, retryReservationAt, vacuumUntil;
        private int timedOutSlot = -1;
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
                ? CounterShow(round.SheepCount >= SheepRound.MaxSheep, CounterWaiting) : -1;
        }

        private static bool Premium(int slot) => slot is 17 or ClawSlot or WakeSlot or 19 or CreatorSlot;

        private bool HudEffectsBusy(bool giftsOnly = false)
        {
            foreach (var lane in activePushes) if (lane.Count > 0) return true;
            foreach (var machine in machines) if (machine != null) return true;
            if (diceCount > 0) return true;
            foreach (var flight in flights)
                if (flight != null && (giftsOnly ? flight.GiftDelta : flight.Delta) != 0) return true;
            return false;
        }

        // Age price queues, not individual copies. After one grant, other overdue
        // queues get a turn even when the same viewer has an enormous batch.
        private static int FairLane(int slot) => slot switch
        {
            WakeSlot => 19, ClawSlot => 17, 16 or CreatorSlot => 15, _ => slot
        };

        private void MarkServed(int slot) => waitingSince[FairLane(slot)] = 0;

        private void ReserveExclusive()
        {
            float now = Time.time;
            plannedShow = null;
            int previous = reservedExclusive;
            reservedExclusive = -1;
            if (arena.MiniGame || arena.PremiumActive || arena.TrainsBusy || presentedSlot >= 0) return;
            if (leavingExclusive)
            {
                // Wait for the last gift's score flights, even during settlement.
                if (lastExclusive != VacuumSlot && HudEffectsBusy(giftsOnly: true)) return;
                vacuumUntil = now + 8f;
                leavingExclusive = false;
            }

            // Only a staged ticket may close the field. An intake request may
            // itself be waiting for the current head to free a staging slot.
            if (counterShow >= 0)
            {
                if (!Staged(counterShow)) return;
                var node = cinematicGifts.Group(counterShow).First;
                while (node.Value.slot != counterShow) node = node.Next;
                plannedShow = node;
                if (Premium(counterShow)) reservedExclusive = counterShow;
                reservedAt = now;
                return;
            }

            if (previous >= 0 && now - reservedAt >= ReservationTimeout)
            {
                // Release the reservation only. Never cancel a show, dequeue its
                // ticket, or restart an effect that has already been handed off.
                timedOutSlot = previous;
                retryReservationAt = now + 1f;
            }
            int choice = -1;
            float bestWait = -1;
            void Consider(int slot, System.Collections.Generic.LinkedListNode<GiftShow> node)
            {
                int lane = FairLane(slot);
                if (waitingSince[lane] == 0) waitingSince[lane] = Math.Max(.0001f, now);
                if (slot == timedOutSlot && now < retryReservationAt) return;
                if (slot == VacuumSlot)
                {
                    if (now < vacuumUntil) return;
                }
                else if (!Premium(slot) && (arena.ConflictsWithGift(slot) ||
                    (node.Value.videosOnly == 0 && PushLaneFull(Array.IndexOf(pushSlots, slot))))) return;
                float age = now - waitingSince[lane];
                if (choice >= 0 && (age < FairWait || age <= bestWait)) return;
                bestWait = age;
                choice = slot;
                plannedShow = node;
            }

            // Sorted from highest price to lowest. Only settlement can bypass
            // the head of a price group, including the shared train/claw FIFO.
            foreach (var group in cinematicGifts.Groups.Values)
                Consider(group.First.Value.slot, group.First);
            if (giftQueue.Pending[VacuumSlot] > 0) Consider(VacuumSlot, null);
            if (!Premium(choice) && choice != VacuumSlot) return;
            reservedExclusive = choice;
            if (choice != previous) reservedAt = now;
        }

        private int lastExclusive = -1;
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
                17 => Resources.LoadAsync<GameObject>("ToyDash/Steam/Locomotive"),
                19 => Resources.LoadAsync<GameObject>(RumblingConfig.Model),
                _ => null
            };
            if (slot == 17)
            {
                Resources.LoadAsync<GameObject>("ToyDash/Steam/Passenger");
                Resources.LoadAsync<GameObject>("ToyDash/Steam/Wagon");
                Resources.LoadAsync<AudioClip>("ToyDash/ExpressWhistle");
                Resources.LoadAsync<Shader>("ToyDash/MidnightTrack");
            }
        }

        private const string AwaitDice = "Waiting for dice", AwaitPremium = "Waiting for the premium gift to finish",
            AwaitEvent = "Waiting for the current event to end";

        private void RecordGiftWait(int slot, string reason)
        {
            if (giftQueue.Pending[slot] <= 0) return;
            if (reason is AwaitDice or AwaitPremium or AwaitEvent or SheepArena.FieldOccupied
                or SheepArena.ControlOccupied or SheepArena.AwaitPlayer or SheepArena.AwaitOwner)
                LiveMetrics.Current?.Blocked(slot, Time.frameCount, Time.unscaledDeltaTime, reason == AwaitDice);
        }

        private string BlockReason(int slot)
        {
            if (ChannelOf(slot) != Channel.Cinema && arena.HoldFieldStarts && !arena.MarchAllows(slot))
                return AwaitPremium;
            int lane = Array.IndexOf(pushSlots, slot);
            if (ChannelOf(slot) != Channel.Cinema && PushLaneFull(lane)) return "Waiting for a push slot";
            var request = warmup[slot];
            if (request != null)
            {
                if (!request.isDone) return "Loading gift assets";
                if (!request.asset)
                {
                    if (Time.unscaledTime >= reloadAt[slot])
                    {
                        LiveMetrics.Current?.AssetError(slot);
                        reloadAt[slot] = Time.unscaledTime + 2f;
                        warmup[slot] = null;
                        PreloadGift(slot);
                    }
                    return "Assets not ready. Retrying soon.";
                }
            }
            if (slot == VacuumSlot && reservedExclusive != slot) return AwaitEvent;
            if (ChannelOf(slot) == Channel.Control || slot == 18)
            {
                if ((presentedSlot >= 0 && presentedSlot != 17) || (presentedSlot == 17 && slot == VacuumSlot) ||
                    (reservedExclusive >= 0 && reservedExclusive != slot))
                    return AwaitEvent;
            }
            if (ChannelOf(slot) == Channel.Cinema)
            {
                int count = cinematicGifts.WaitingAtPrice(slot);
                if (count >= StageCapacity && (count > StageCapacity || slot != counterShow || Staged(slot)))
                    return "Waiting for playback";
                return null; // Scene conflicts are checked at handoff, never while staging.
            }
            if (ChannelOf(slot) == Channel.Random && waitingMachines.Count >= 16) return AwaitDice;
            if (slot is 7 or 8 && FreeDiceRow(slot - 7) < 0) return AwaitDice;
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
            if (channelUsed[(int)channel] >= limit) return false;
            if (retryAt[slot] > Time.unscaledTime)
            {
                RecordGiftWait(slot, blockedBy[slot]);
                return false;
            }
            if (blockedBy[slot] != null) retryCount++;
            string reason = blockedBy[slot] = BlockReason(slot);
            if (reason != null)
            {
                retryAt[slot] = Time.unscaledTime + .1f;
                RecordGiftWait(slot, reason);
                return false;
            }
            if (slot == VacuumSlot) { MarkServed(slot); ExclusiveStarted(slot); }
            channelUsed[(int)channel]++;
            return true;
        }

        private void DispatchGifts()
        {
#if UNITY_EDITOR
            arena.SampleConcurrency();
#endif
            counterShow = FindCounterShow();
            Array.Clear(channelUsed, 0, channelUsed.Length);
            int staged = giftQueue.HasCinema ? giftQueue.DispatchViewer(8, Schedule,
                canDispatch: CanDispatchGift, priorityShow: counterShow >= 0 && !Staged(counterShow) ? counterShow : -1,
                pass: Pass.Cinema, onIntro: StageIntro) : 0;
            ReserveExclusive();
            arena.HoldFieldStarts = arena.PremiumActive || arena.TrainsBusy || Premium(reservedExclusive) ||
                Premium(presentedSlot) || (leavingExclusive && Premium(lastExclusive)) ||
                (counterShow >= 0 && plannedShow != null);
            giftQueue.DispatchViewer(128 - staged, Schedule, arena.QueueBounceBubble, arena.QueuePillowBatch,
                bananaBudget: 1, canDispatch: CanDispatchGift, pass: Pass.Ordinary);
        }

#if UNITY_EDITOR
        private void ResetGiftScheduling()
        {
            counterShow = -1;
            Array.Clear(retryAt, 0, retryAt.Length);
            Array.Clear(blockedBy, 0, blockedBy.Length);
            retryCount = 0;
            leavingExclusive = false;
            arena.HoldFieldStarts = false;
            selectedShow = null;
            lastExclusive = timedOutSlot = -1;
            plannedShow = null;
            vacuumUntil = nextLegacyIntroAt = reservedAt = retryReservationAt = 0;
            Array.Clear(waitingSince, 0, waitingSince.Length);
            reservedExclusive = -1;
            presentedGift = default;
            presentedSlot = -1;
        }
#endif
    }
}
