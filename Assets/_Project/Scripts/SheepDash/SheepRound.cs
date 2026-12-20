using System;

namespace ToyDash
{
    public enum Polarity { Catch = 1, Chase = -1 }
    public enum RoundStatus { Setup, Playing, Paused, Cleared, Ended, Failed }

    public sealed partial class SheepRound
    {
        public const int StartingSheep = 10;
        public const int MaxSheep = 5000;
        public const int TargetScore = MaxSheep;
        internal event System.Action<SheepRound> SheepCountChanged;
        public int SheepCount => Score;
        // The ball always reflects the current score.
        public int FlockCount => Score;
        public string FlockText => $"{SheepCount} / {MaxSheep}";
        public bool IsComplete => Status == RoundStatus.Cleared || Status == RoundStatus.Failed || Status == RoundStatus.Ended;
        public const int WildSheepCount = SheepArena.FieldSheepCount > 0 ? SheepArena.FieldSheepCount : 1;
        public const int ChaseSheepCount = 100;
        public int ChaseCapacity { get; private set; } = ChaseSheepCount;
        internal void AddCommentWolf() => ChaseCapacity++;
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
        public const int MaxWolfHitsPerSecond = 3;
        // Sliding window on gameplay time, including hits from different frames.
        private readonly System.Collections.Generic.Queue<double> wolfHits = new(MaxWolfHitsPerSecond);
        private double chaseTime;
        private void ResetChasePopulation()
        {
            chaseTime=0;
            wolfHits.Clear();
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
        public const float ImmunitySeconds = 0f;
        public const float ComboWindowSeconds = 2f;

        public RoundStatus Status { get; private set; }
        public Polarity Side { get; private set; }
        public int Score { get; private set; } = StartingSheep;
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
        public decimal RunLead => RunTotal - CatchTotal;
        public decimal Darkness => StartingBalanceLimit + Math.Clamp(RunLead, -StartingBalanceLimit, StartingBalanceLimit);
        public const int PointerLimit = 6000;
        public const int PhaseSeconds = 300;
        private double remaining;
        private double resumeTime;
        public float PhaseRemaining => (float)remaining;
        // Presentation follows the warning. Gameplay continues to use Side until the clock expires.
        public float NightProgress
        {
            get
            {
                float t = SwitchRemaining > 0 ? 1 - SwitchRemaining / WarningSeconds : 0;
                return Side == Polarity.Chase ? 1 - t : t;
            }
        }
        public const float RenewalDuration = 1.6f;
        public float RenewalAge { get; private set; } = RenewalDuration;
        public Polarity RenewalSide { get; private set; }
        private int sunGifts;
        internal int TakeSunGifts()
        {
            int count = sunGifts;
            sunGifts = 0;
            return count;
        }
        internal bool TryCollectSunSheep() => ChangeSheep(1);
        public const int SkySheepLimit = 100;
        private int nightDrops;
        internal int TakeNightDrops()
        {
            int count = nightDrops;
            nightDrops = 0;
            return count;
        }
        public float FlockGiftAge { get; private set; } = float.PositiveInfinity;
        internal int FlockGiftSequence { get; private set; }

        internal void ApplySkyGift(Polarity target)
        {
            if (Status != RoundStatus.Playing) return;
            if (target == Side) ResetPhaseClock();
            else if (SwitchRemaining <= 0) ReversePhase();

            // Each receipt moves sheep independently of the phase clock.
            FlockGiftAge = 0;
            FlockGiftSequence++;
            if (target == Polarity.Catch) sunGifts++;
            else
            {
                int before = FlockCount;
                ChangeSheep(-SkySheepLimit);
                nightDrops += before - FlockCount;
            }
            // The sweep belongs to the gift even while gameplay is still on the old side.
            if (RenewalSide != target || RenewalAge >= RenewalDuration) RenewalAge = 0;
            RenewalSide = target;
        }
        public double PointerRatio => Side == Polarity.Catch ? 1 : -1;
        public float Meter => (float)((1 + PointerRatio) * .5);
        public decimal CatchTotal { get; private set; }
        public decimal RunTotal { get; private set; }
        // These scores exclude live comments and player actions.
        public long CatchGiftScore { get; private set; }
        public long RunGiftScore { get; private set; }
        public bool King { get; private set; }
        public bool Enraged => false;
        public int Purifications { get; private set; }
        internal decimal PointsToSwitch => (decimal)remaining;

        private void SetPhase(Polarity side)
        {
            RenewalAge = RenewalDuration;
            if (Side == Polarity.Chase && side == Polarity.Catch) Purifications++;
            Side = side;
            ResetChasePopulation();
            ResetPhaseClock();
        }

        public void EnterPhase(Polarity side)
        {
            if (Status != RoundStatus.Playing) return;
            if (Side == side) ResetPhaseClock();
            else SetPhase(side);
        }

        private void ResetPhaseClock()
        {
            remaining = PhaseSeconds;
            resumeTime = 0;
            SwitchRemaining = SwitchFeedback = 0;
        }

        public void Force(Polarity side)
        {
            if (Status == RoundStatus.Playing) SetPhase(side);
        }

        public void ApplyModeGift(Polarity side)
        {
            if (side != Side) ReversePhase();
        }

        public void ReversePhase()
        {
            if (Status != RoundStatus.Playing) return;
            if (SwitchRemaining > 0)
            {
                remaining = resumeTime > WarningSeconds ? resumeTime : PhaseSeconds;
                resumeTime = 0;
                SwitchRemaining = 0;
                SwitchFeedback = .55f;
                return;
            }
            resumeTime = remaining;
            RenewalAge = RenewalDuration;
            remaining = SwitchRemaining = WarningSeconds;
            SwitchFeedback = 0;
        }

        private void AdvancePhase(float dt)
        {
            remaining -= dt;
            while (remaining <= 0)
            {
                double carry = -remaining;
                SetPhase(Side == Polarity.Catch ? Polarity.Chase : Polarity.Catch);
                remaining -= carry;
            }
            SwitchRemaining = remaining <= WarningSeconds ? (float)remaining : 0;
        }

        public bool TryStart(int startingBalance)
        {
            if (Status == RoundStatus.Playing || Status == RoundStatus.Paused ||
                startingBalance < -StartingBalanceLimit || startingBalance > StartingBalanceLimit)
                return false;

            Score = StartingSheep;
            sunGifts = 0;
            FlockGiftAge = float.PositiveInfinity;
            nightDrops = 0;

            SettlementRemaining = 0;
            ResetChasePopulation();
            ToyAmmo = CannonCapacity;
            ToyReload = 0;
            Side = Polarity.Catch;
            SetPhase(Side);
            CatchGiftScore = RunGiftScore = 0;
            CatchTotal = Math.Max(0, startingBalance);
            RunTotal = Math.Max(0, -startingBalance);
            King = false;
            Purifications = 0;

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

        internal void ApplyAudienceFrame(long darkGifts, long lightGifts, long darkChat, long lightChat)
        {
            if (Status != RoundStatus.Playing) return;
            RunGiftScore += darkGifts;
            CatchGiftScore += lightGifts;
            ApplyPressure(darkGifts + darkChat, lightGifts + lightChat);
        }

        public void AwardWaterGunHit() => ApplyPressure(0, WaterGunPoints);

        // Record both sides before clamping.
        internal void ApplyPressure(decimal dark, decimal light)
        {
            if (Status != RoundStatus.Playing || dark < 0 || light < 0 || (dark == 0 && light == 0)) return;
            RunTotal += dark;
            CatchTotal += light;

        }

        public float Predict(double rate) => PhaseRemaining;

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
                    Status = RoundStatus.Cleared;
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
            RenewalAge = Math.Min(RenewalDuration, RenewalAge + elapsed);
            FlockGiftAge += elapsed;
            AdvancePhase(elapsed);
            ImmunityRemaining = Math.Max(0, ImmunityRemaining - elapsed);
            ComboRemaining = Math.Max(0, ComboRemaining - elapsed);
            if (ComboRemaining == 0)
                Combo = 0;
        }

        public bool TryCatch() => TryCatch(false);

        internal bool TryCatch(bool discoEncore)
        {
            if (Status != RoundStatus.Playing || SwitchRemaining > 0 || (Side != Polarity.Catch && !discoEncore))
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
            (int)Math.Clamp(delta, -(long)SheepCount, (long)int.MaxValue - SheepCount);

#if UNITY_EDITOR
        internal void PreviewEnding(bool win) => ChangeSheep((win ? MaxSheep : 0) - SheepCount);
#endif

        private bool ChangeSheep(long delta)
        {
            if (Status != RoundStatus.Playing) return false;

            // Surplus sheep still protect the countdown. The target controls victory, not capacity.
            int change = PreviewSheepDelta(delta);
            // Repeated hits at the same cap must never extend the countdown.
            if (change == 0) return false;
            Score += change;

            if (SheepCount < MaxSheep) SettlementRemaining = 0;
            else if (SettlementRemaining <= 0) SettlementRemaining = SettlementSeconds;
            SheepCountChanged?.Invoke(this);
            return true;
        }

        public bool TryTakeHit(int damage = 1)
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || SwitchRemaining > 0)
                return false;

            while (wolfHits.Count > 0 && chaseTime-wolfHits.Peek() >= 1.0)
                wolfHits.Dequeue();
            if (wolfHits.Count >= MaxWolfHitsPerSecond || damage <= 0 || !ChangeSheep(-(long)damage))
                return false;
            wolfHits.Enqueue(chaseTime);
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
