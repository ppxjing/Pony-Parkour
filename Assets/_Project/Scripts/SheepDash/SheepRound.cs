using System;

namespace ToyDash
{
    public enum Polarity { Catch = 1, Chase = -1 }
    public enum RoundStatus { Setup, Playing, Paused, Cleared, Ended, Failed }

    public sealed partial class SheepRound
    {
        public const int StartingSheep = 2000;
        public const int MaxSheep = StartingSheep * 2;
        public const int TargetScore = MaxSheep - StartingSheep;
        internal event System.Action<SheepRound> SheepCountChanged;
        public int SheepCount => StartingSheep + Score;
        public string FlockText => $"{SheepCount} / {MaxSheep}";
        public bool IsComplete => Status == RoundStatus.Cleared || Status == RoundStatus.Failed || Status == RoundStatus.Ended;
        public const int WildSheepCount = 100;
        public const int ChaseSheepCount = 100;
        public int ChaseCapacity { get; private set; } = ChaseSheepCount;
        public const decimal WaterGunPoints = 0.1m;
        public const int CannonShotPoints = 10, CannonCapacity = 5, CannonSheepPerHit = 1;
        public int ToyAmmo { get; private set; }
        public double ToyReload { get; private set; }
        public bool UseToyShot()
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || ToyAmmo <= 0) return false;
            if (--ToyAmmo == 0) ToyReload = 600;
            return true;
        }

        internal void ReserveDarkSheep(int count)
        {
            if (Side == Polarity.Chase) ChaseCapacity = Math.Max(0, ChaseCapacity - count);
        }

        // Weapon kills open temporary gaps. Gift reservations last for the whole chase.
        private readonly System.Collections.Generic.Queue<(double time,int count)> respawns = new();
        private double chaseTime;
        private void ResetChasePopulation()
        {
            chaseTime=0;
            respawns.Clear();
            ChaseCapacity=ChaseSheepCount;
        }

        public bool ResolveCannonHit(int hits)
        {
            if (hits<=0 || Status!=RoundStatus.Playing || Side!=Polarity.Chase || ChaseCapacity==0) return false;
            ClearDarkSheep(hits,CannonSheepPerHit);
            ApplyPressure(0,CannonShotPoints);
            return true;
        }

        public void ClearDarkSheep(int count,int sheepPerHit=1)
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || count <= 0) return;
            count = Math.Min(count, ChaseCapacity);
            if (count==0) return;
            ChaseCapacity -= count;
            respawns.Enqueue((chaseTime+1.5,count));
            ChangeSheep((long)count*sheepPerHit);
        }
        public const float WarningSeconds = 3f;
        public float SwitchRemaining { get; private set; }
        public float SwitchFeedback { get; private set; }
        public const float ImmunitySeconds = 1.2f;
        public const float ComboWindowSeconds = 2f;

        public RoundStatus Status { get; private set; }
        public Polarity Side { get; private set; }
        public int Score { get; private set; }
        public decimal GiftBalance => CatchTotal - RunTotal;
        public float ImmunityRemaining { get; private set; }
        public float ComboRemaining { get; private set; }
        public int Combo { get; private set; }
        public int Wins { get; private set; }
        public int FinishedRounds { get; private set; }
        public const float SettlementSeconds = 10f;
        public float SettlementRemaining { get; private set; }

        public const int StartingBalanceLimit = 2000;
        public const int MeterMax = StartingBalanceLimit * 2;
        public const int CatchThreshold = MeterMax / 2 - 1, RunThreshold = MeterMax / 2 + 1;
        // Keep the full lead for scoring. Clamp gameplay mood and HUD travel independently.
        internal const int SlotLead = 1800;
        private bool slotScale;
        public decimal RunLead => RunTotal - CatchTotal;
        public decimal Darkness => StartingBalanceLimit + Math.Clamp(RunLead, -StartingBalanceLimit, StartingBalanceLimit);
        // HUD travel is independent of the gameplay thresholds for rage and king.
        public const int PointerLimit = 6000;
        // CATCH owns the left segment. Its lead pushes the divider to the right.
        public double PointerRatio
        {
            get
            {
                decimal lead = -RunLead;
                if (slotScale) return Math.Clamp((double)lead / PointerLimit, -1, 1);
                if (lead == 0) return 0;
                if (Math.Abs(lead) > PointerLimit) return Math.Sign(lead);
                return (double)lead / (double)(CatchTotal + RunTotal);
            }
        }
        public float Meter => (float)((1 + PointerRatio) * .5);
        public decimal CatchTotal { get; private set; }
        public decimal RunTotal { get; private set; }
        // These scores exclude live comments and player actions.
        public long CatchGiftScore { get; private set; }
        public long RunGiftScore { get; private set; }
        public bool King { get; private set; }
        public bool Enraged => Side == Polarity.Chase && Darkness >= 3200;
        public int Purifications { get; private set; }
        internal decimal PointsToSwitch => 1 + (Side == Polarity.Catch ? -RunLead : RunLead);

        // Seed the requested lead for editor scenarios without awarding gifts.
        private void SetLead(long lead)
        {
            decimal change = lead - RunLead;
            if (change > 0) RunTotal += change;
            else CatchTotal -= change;
            Resolve(force: true);
        }

        public void Force(Polarity side)
        {
            if (Status == RoundStatus.Playing)
                SetLead(side == Polarity.Chase ? StartingBalanceLimit : -StartingBalanceLimit);
        }

        public void ApplyModeGift(Polarity side) => ApplyGift(side, MeterMax);

        private void Resolve(bool force = false, float elapsed = 0)
        {
            bool flip = force && PointsToSwitch <= 0;
            if (force)
                SwitchRemaining = SwitchFeedback = 0;
            else if (PointsToSwitch > 0)
            {
                if (SwitchRemaining > 0) SwitchFeedback = .55f;
                SwitchRemaining = 0;
            }
            else
            {
                SwitchFeedback = 0;
                if (SwitchRemaining <= 0) SwitchRemaining = WarningSeconds;
                else
                {
                    SwitchRemaining -= elapsed;
                    if (SwitchRemaining < .00001f)
                    {
                        SwitchRemaining = 0;
                        flip = true;
                    }
                }
            }
            if (flip)
            {
                Side = Side == Polarity.Catch ? Polarity.Chase : Polarity.Catch;
                if (Side == Polarity.Catch)
                {
                    Purifications++;
                    ResetChasePopulation();
                }
            }
            King = Side == Polarity.Chase && Darkness >= (King ? 3600 : MeterMax);
        }

        public bool TryStart(int startingBalance)
        {
            if (Status == RoundStatus.Playing || Status == RoundStatus.Paused ||
                startingBalance < -StartingBalanceLimit || startingBalance > StartingBalanceLimit)
                return false;

            Score = 0;
            SettlementRemaining = 0;
            ResetChasePopulation();
            ToyAmmo = CannonCapacity;
            ToyReload = 0;
            Side = startingBalance < 0 ? Polarity.Chase : Polarity.Catch;
            slotScale = false;
            CatchGiftScore = RunGiftScore = 0;
            CatchTotal = Math.Max(0, startingBalance);
            RunTotal = Math.Max(0, -startingBalance);
            King = false;
            Purifications = 0;
            Resolve(force: true);
            ImmunityRemaining = 0;
            ComboRemaining = 0;
            Combo = 0;
            Status = RoundStatus.Playing;
            return true;
        }

        public bool ApplyGift(Polarity side, int contribution)
        {
            if (Status != RoundStatus.Playing || contribution <= 0 ||
                (side != Polarity.Catch && side != Polarity.Chase))
                return false;

            Push(side == Polarity.Chase ? contribution : 0, side == Polarity.Catch ? contribution : 0);
            return true;
        }

        // Resolve opposing timed gifts together to avoid a false crossing within one frame.
        public void Push(long dark, long light)
        {
            if (Status != RoundStatus.Playing) return;
            if (dark < 0 || light < 0 || (dark == 0 && light == 0)) return;
            ApplyAudienceFrame(dark, light, 0, 0);
        }

        internal void ApplyAudienceFrame(long darkGifts, long lightGifts, long darkChat, long lightChat, bool slotLanded = false)
        {
            if (Status != RoundStatus.Playing) return;
            RunGiftScore += darkGifts;
            CatchGiftScore += lightGifts;
            // A fixed scale keeps the same lead readable at both low and high totals.
            slotScale |= slotLanded;
            ApplyPressure(darkGifts + darkChat, lightGifts + lightChat);
        }

        public void AwardWaterGunHit() => ApplyPressure(0, WaterGunPoints);

        // Record both sides before clamping.
        internal void ApplyPressure(decimal dark, decimal light)
        {
            if (Status != RoundStatus.Playing || dark < 0 || light < 0 || (dark == 0 && light == 0)) return;
            RunTotal += dark;
            CatchTotal += light;
            Resolve();
        }

        public float Predict(double rate)
        {
            if (SwitchRemaining > 0) return SwitchRemaining;
            if (Side == Polarity.Catch ? rate <= 0 : rate >= 0) return float.PositiveInfinity;
            return (float)((double)PointsToSwitch / Math.Abs(rate)) + WarningSeconds;
        }

        public void Tick(float elapsed, bool holdSettlement = false)
        {
            if (Status != RoundStatus.Playing || elapsed <= 0)
                return;

            if (!holdSettlement && SettlementRemaining > 0)
            {
                SettlementRemaining -= elapsed;
                if (SettlementRemaining <= .00001f)
                {
                    SettlementRemaining = 0;
                    Status = SheepCount == MaxSheep ? RoundStatus.Cleared : RoundStatus.Failed;
                    if (Status == RoundStatus.Cleared) Wins++;
                    FinishedRounds++;
                    SwitchRemaining = SwitchFeedback = 0;
                    return;
                }
            }
            if (Side==Polarity.Chase)
            {
                chaseTime+=elapsed;
                while (respawns.Count>0 && respawns.Peek().time<=chaseTime)
                    ChaseCapacity+=respawns.Dequeue().count;
            }
            if (ToyReload > 0)
            {
                ToyReload = Math.Max(0, ToyReload - elapsed);
                if (ToyReload < .00001) { ToyReload = 0; ToyAmmo = CannonCapacity; }
            }
            SwitchFeedback = Math.Max(0, SwitchFeedback - elapsed);
            // Time advances a pending switch, but never moves the mood pointer.
            Resolve(elapsed: elapsed);
            ImmunityRemaining = Math.Max(0, ImmunityRemaining - elapsed);
            ComboRemaining = Math.Max(0, ComboRemaining - elapsed);
            if (ComboRemaining == 0)
                Combo = 0;
        }

        public bool TryCatch() => TryCatch(false);

        internal bool TryCatch(bool discoEncore)
        {
            if (Status != RoundStatus.Playing || (Side != Polarity.Catch && !discoEncore))
                return false;

            return ChangeSheep(1);
        }

        internal void PenalizeGiftHit(int amount = 1) => ChangeSheep(-amount);
        internal int PenalizeTrainHit(int amount)
        {
            int before = SheepCount;
            ChangeSheep(-amount);
            return before - SheepCount;
        }
        internal void ApplyGiftSheep(int delta) => ChangeSheep(delta);
        internal void ApplyVacuumScore(int delta) => ChangeSheep(delta);
        internal bool TryScoreGiftDefeat(int amount) => ChangeSheep(amount);

        internal int PreviewSheepDelta(long delta) =>
            (int)Math.Max(-SheepCount, Math.Min(MaxSheep - SheepCount, delta));

#if UNITY_EDITOR
        internal void PreviewEnding(bool win) => ChangeSheep((win ? MaxSheep : 0) - SheepCount);
#endif

        private bool ChangeSheep(long delta)
        {
            if (Status != RoundStatus.Playing) return false;

            // Keep signed progress for existing simulations. Clamp before narrowing to int.
            int change = PreviewSheepDelta(delta);
            // Repeated hits at the same cap must never extend the countdown.
            if (change == 0) return false;
            Score += change;
            SheepCountChanged?.Invoke(this);
            SettlementRemaining = SheepCount == 0 || SheepCount == MaxSheep ? SettlementSeconds : 0;
            return true;
        }

        public bool TryTakeHit(int damage = 1)
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || ImmunityRemaining > 0)
                return false;

            if (damage <= 0 || !ChangeSheep(-(long)damage)) return false;
            ImmunityRemaining = ImmunitySeconds;
            Combo++;
            ComboRemaining = ComboWindowSeconds;
            return true;
        }

        public void SetPaused(bool paused)
        {
            if (paused && Status == RoundStatus.Playing)
                Status = RoundStatus.Paused;
            else if (!paused && Status == RoundStatus.Paused)
                Status = RoundStatus.Playing;
        }

        public bool TryEnd()
        {
            if (Status != RoundStatus.Paused)
                return false;

            FinishedRounds++;
            Status = RoundStatus.Ended;
            SettlementRemaining = 0;
            SwitchRemaining = SwitchFeedback = 0;
            return true;
        }
    }
}
