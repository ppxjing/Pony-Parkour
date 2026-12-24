using System;

namespace ToyDash
{
    public enum GameDifficulty { Easy, Normal, Hard }
    public enum Polarity { Catch = 1, Chase = -1 }
    public enum RoundStatus { Setup, Playing, Paused, Cleared, Ended, Failed }

    public sealed partial class SheepRound
    {
        public const int StartingSheep = GameBalance.StartingSheep;
        public const int MinGoal = GameBalance.MinGoal, MaxGoal = GameBalance.MaxGoal;
        public static int DefaultGoal => GameBalance.Normal.Goal;
        public static int DefaultGoalFor(GameDifficulty mode) => GameBalance.For(mode).Goal;
        public static int MaxSheep { get; private set; } = DefaultGoal;
        public const int FlockLimit = int.MaxValue;
        public static int TargetScore => MaxSheep;
        public static void SetGoal(int value) => MaxSheep = System.Math.Clamp(value,MinGoal,MaxGoal);
        internal event System.Action<SheepRound> SheepCountChanged;
        public int SheepCount => Score;
        // The ball always reflects the current score.
        public int FlockCount => Score;
        public string FlockText => $"{SheepCount} / {MaxSheep}";
        public bool IsComplete => Status == RoundStatus.Cleared || Status == RoundStatus.Failed || Status == RoundStatus.Ended;
        public const int WildSheepCount = 300;
        // Night populations at starting flock, half goal and full goal.
        // Keep reservations independent of the moving target, even if it drops below them.
        private (int whites, int wolves, int close) NightPopulation
        {
            get
            {
                int goal = MaxSheep;
                double progress = Math.Clamp(SheepCount, StartingSheep, goal);
                double t = progress <= goal * .5
                    ? (progress - StartingSheep) / (goal * .5 - StartingSheep)
                    : (progress - goal * .5) / (goal * .5);
                int Scale((int start, int mid, int end) band) => (int)Math.Round(
                    progress <= goal * .5 ? band.start + (band.mid - band.start) * t : band.mid + (band.end - band.mid) * t);
                var mode = Balance;
                return (Scale(mode.Whites), Scale(mode.Wolves), Scale(mode.Close));
            }
        }
        internal int NightWhiteTarget => NightPopulation.whites;
        public int BaseWolfCount => NightPopulation.wolves;
        public int BaseCloseWolfLimit => NightPopulation.close;
        private int unavailableWolves;
        public int ChaseCapacity => Math.Max(0, BaseWolfCount - unavailableWolves);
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
            if (Side == Polarity.Chase && count > 0) unavailableWolves += Math.Min(count, ChaseCapacity);
        }

        // Weapon kills open temporary gaps. Gift reservations last for the whole chase.
        private readonly System.Collections.Generic.Queue<(double time,int count)> respawns = new();
        public const int WolvesPerWave = GameBalance.WolvesPerWave;
        public static float WolfWaveInterval => GameBalance.Hard.Wave;
        private const float BiteWindow = GameBalance.BiteWindow;
        private const int BitesPerLaunch = 10;
        private int waveHits, bitesSinceLaunch;
        private double firstBite;
        internal bool WolfBitesOpen => waveHits == 0 || chaseTime - firstBite >= WaveInterval ||
            (waveHits < WolvesPerWave && chaseTime - firstBite < BiteWindow);
        private double chaseTime;
        // Count contacts once per wave, regardless of how many wolves reach the player.
        private const double RepeatWaveSeconds = GameBalance.RepeatWaveSeconds, RecoverySeconds = GameBalance.RecoverySeconds;
        private int wolfRelief;
        private double recentWolfLoss;
        // Full opening at the second bite relief level, with continuous recovery.
        internal float EscapeLaneRelief => (float)Math.Min(1d, recentWolfLoss / (2d * GameBalance.LossPerBiteRelief));
        // Only daytime pickups fund bites in the immediately following night.
        private int remainingWolfLoss;
        private double lastHitWave, nextRecovery;
        internal int CloseWolfLimit => Math.Max(GameBalance.MinCloseWolves, BaseCloseWolfLimit - GameBalance.FewerWolvesPerLevel * wolfRelief);

        private void ResetWolfRelief()
        {
            wolfRelief = 0;
            recentWolfLoss = 0;
            bitesSinceLaunch = 0;
            lastHitWave = double.NegativeInfinity;
        }

        private void ResetChasePopulation()
        {
            ResetWolfRelief();
            chaseTime=0;
            waveHits = 0;
            respawns.Clear();
            unavailableWolves = 0;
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
            unavailableWolves += count;
            respawns.Enqueue((chaseTime+GameBalance.RespawnSeconds,count));
            ChangeSheep((long)count*sheepPerHit);
        }
        public const float WarningSeconds = GameBalance.WarningSeconds;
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
        public const float SettlementSeconds = GameBalance.SettlementSeconds;
        public float SettlementRemaining { get; private set; }

        public const int StartingBalanceLimit = 2000;
        public const int MeterMax = StartingBalanceLimit * 2;
        public const int CatchThreshold = MeterMax / 2 - 1, RunThreshold = MeterMax / 2 + 1;
        public decimal RunLead => RunTotal - CatchTotal;
        public decimal Darkness => StartingBalanceLimit + Math.Clamp(RunLead, -StartingBalanceLimit, StartingBalanceLimit);
        public const int PointerLimit = 6000;
        public const int PhaseSeconds = GameBalance.PhaseSeconds;
        private double remaining;
        private double resumeTime;
        public bool TimedNight { get; private set; } = true;
        // A gift starts a forced transition and stores the previous clock in resumeTime.
        public bool DayClockStopped => !TimedNight && Side==Polarity.Catch && resumeTime==0;
        public void SetTimedNight(bool enabled)
        {
            TimedNight = !Balance.CanToggleNight || enabled;
            if (DayClockStopped) ResetPhaseClock();
        }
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
        public float FlockGiftAge { get; private set; } = float.PositiveInfinity;
        internal int FlockGiftSequence { get; private set; }

        internal void ApplySkyGift(Polarity target)
        {
            if (Status != RoundStatus.Playing) return;
            if (target == Side) ResetPhaseClock();
            else if (SwitchRemaining <= 0) ReversePhase();

            // Phase gifts affect the clock and presentation only.
            FlockGiftAge = 0;
            FlockGiftSequence++;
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
            if (Side == Polarity.Chase && side == Polarity.Catch)
            {
                Purifications++;
                remainingWolfLoss = 0;
            }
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
            if (DayClockStopped) return;
            remaining -= dt;
            while (remaining <= 0)
            {
                double carry = -remaining;
                SetPhase(Side == Polarity.Catch ? Polarity.Chase : Polarity.Catch);
                if (DayClockStopped) return;
                remaining -= carry;
            }
            SwitchRemaining = remaining <= WarningSeconds ? (float)remaining : 0;
        }

        public GameDifficulty Difficulty { get; private set; } = GameDifficulty.Hard;
        internal GameBalance.Mode Balance => GameBalance.For(Difficulty);
        internal float FleeScale => Balance.Flee;
        internal int LargeWolfTarget
        {
            get
            {
                var mode = Balance;
                if (Side != Polarity.Chase || SheepCount < mode.First) return 0;
                return Math.Min(mode.Cap, 1 + (SheepCount - mode.First) / GameBalance.SheepPerExtraWolf);
            }
        }
        internal float PursuitScale => Balance.Pursuit * Math.Max(0f, 1f - GameBalance.SpeedLossPerLevel * wolfRelief);
        internal float WaveInterval => Balance.Wave;

        public bool TryStart(int startingBalance, GameDifficulty difficulty = GameDifficulty.Hard)
        {
            if (Status == RoundStatus.Playing || Status == RoundStatus.Paused ||
                startingBalance < -StartingBalanceLimit || startingBalance > StartingBalanceLimit)
                return false;

            Difficulty = difficulty;
            TimedNight = Balance.NightEnabled;
            Score = StartingSheep;
            remainingWolfLoss = 0;
            FlockGiftAge = float.PositiveInfinity;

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

        internal event Action<float, int?> SettlementRestarted;
        internal void InterruptSettlement(int? paidSlot = null)
        {
            if (Status == RoundStatus.Playing && SettlementRemaining > 0)
            {
                float previous = SettlementRemaining;
                SettlementRemaining = SettlementSeconds;
                if (previous < SettlementSeconds) SettlementRestarted?.Invoke(previous, paidSlot);
            }
        }

        public void Tick(float elapsed, bool holdSettlement = false, bool holdPhaseClock = false)
        {
            if (Status != RoundStatus.Playing || elapsed <= 0)
                return;

            if (holdSettlement) InterruptSettlement();
            else if (SettlementRemaining > 0)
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
                recentWolfLoss = Math.Max(0, recentWolfLoss - elapsed * GameBalance.LossDecayPerSecond);
                while (wolfRelief > 0 && chaseTime >= nextRecovery)
                {
                    wolfRelief--;
                    nextRecovery += RecoverySeconds;
                }
                while (respawns.Count>0 && respawns.Peek().time<=chaseTime)
                    unavailableWolves -= respawns.Dequeue().count;
            }
            if (ToyReload > 0)
            {
                ToyReload = Math.Max(0, ToyReload - elapsed);
                if (ToyReload < .00001) { ToyReload = 0; ToyAmmo = CannonCapacity; }
            }
            SwitchFeedback = Math.Max(0, SwitchFeedback - elapsed);
            RenewalAge = Math.Min(RenewalDuration, RenewalAge + elapsed);
            FlockGiftAge += elapsed;
            if (!holdPhaseClock) AdvancePhase(elapsed);
            ImmunityRemaining = Math.Max(0, ImmunityRemaining - elapsed);
            ComboRemaining = Math.Max(0, ComboRemaining - elapsed);
            if (ComboRemaining == 0)
                Combo = 0;
        }

        public bool TryCatch() => TryCatch(false);

        internal bool TryCatch(bool allowNightCatch)
        {
            if (Status != RoundStatus.Playing || SwitchRemaining > 0 || (Side != Polarity.Catch && !allowNightCatch))
                return false;

            if (!ChangeSheep(1)) return false;
            if (Side == Polarity.Catch && remainingWolfLoss < FlockLimit) remainingWolfLoss++;
            return true;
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
            (int)Math.Clamp(delta, -(long)SheepCount, (long)FlockLimit - SheepCount);

#if UNITY_EDITOR
        internal void PreviewEnding(bool win) => ChangeSheep((win ? MaxSheep : 0) - SheepCount);
#endif

        private bool ChangeSheep(long delta)
        {
            if (Status != RoundStatus.Playing) return false;

            int change = PreviewSheepDelta(delta);
            // Keep surplus sheep without extending an active countdown.
            if (change == 0) return false;
            Score += change;
            if (Side == Polarity.Chase && change > 0)
                recentWolfLoss = Math.Max(0, recentWolfLoss - change);

            if (SheepCount < MaxSheep) SettlementRemaining = 0;
            else if (SettlementRemaining <= 0) SettlementRemaining = SettlementSeconds;
            SheepCountChanged?.Invoke(this);
            return true;
        }

        public bool TryTakeHit(int damage = GameBalance.WolfDamage)
            => TryTakeHit(damage, out _);

        public bool TryTakeHit(int damage, out bool launch)
        {
            launch = false;
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || SwitchRemaining > 0)
                return false;

            if (!WolfBitesOpen || damage <= 0) return false;
            // An empty-handed hit still consumes a bite in this wave.
            if (SheepCount > 0 && remainingWolfLoss > 0)
            {
                // Match ball growth. Each quarter goal adds one sheep per bite, capped at +3.
                int extra = (int)Math.Min(3L, 4L * SheepCount / MaxSheep);
                int relief = Math.Min(GameBalance.MaxBiteRelief, (int)(recentWolfLoss / GameBalance.LossPerBiteRelief));
                int loss = (int)Math.Min(Math.Min(SheepCount, remainingWolfLoss), Math.Max(1L, (long)damage + extra - relief));
                remainingWolfLoss -= loss;
                // Limit carryover so even a severe streak cannot suppress the rest of the night.
                recentWolfLoss = Math.Min(recentWolfLoss + loss,
                    (GameBalance.MaxBiteRelief + .5) * GameBalance.LossPerBiteRelief);
                ChangeSheep(-loss);
            }
            // Start a wave on actual contact. A missed chase never consumes a window.
            if (waveHits == 0 || chaseTime - firstBite >= WaveInterval)
            {
                firstBite = chaseTime;
                if (chaseTime - lastHitWave <= RepeatWaveSeconds)
                    wolfRelief = Math.Min(GameBalance.ReliefLevels, wolfRelief + 1);
                else
                    bitesSinceLaunch = 0;
                lastHitWave = chaseTime;
                nextRecovery = chaseTime + RecoverySeconds;
                waveHits = 0;
            }
            waveHits++;
            // A streak can span multiple waves, each capped at eight bites.
            bitesSinceLaunch++;
            launch = bitesSinceLaunch >= BitesPerLaunch;
            if (launch) bitesSinceLaunch = 0;
            ImmunityRemaining = ImmunitySeconds;
            Combo++;
            ComboRemaining = ComboWindowSeconds;
            return true;
        }

        internal void ChangeDifficulty(GameDifficulty value)
        {
            if (Status != RoundStatus.Paused || Difficulty == value) return;
            Difficulty = value;
            SetTimedNight(Balance.NightEnabled);
            ResetWolfRelief();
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
