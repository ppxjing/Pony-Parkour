using System;

namespace ToyDash
{
    public enum Polarity { Catch = 1, Chase = -1 }
    public enum RoundStatus { Setup, Playing, Paused, Cleared, Ended, Failed }

    public sealed partial class SheepRound
    {
        public const int StartingSheep = 1000;
        public const int MaxSheep = 2000;
        public const int TargetScore = MaxSheep - StartingSheep;
        public int SheepCount => StartingSheep + Score;
        public string FlockText => $"{SheepCount} / {MaxSheep}";
        public bool IsComplete => Status == RoundStatus.Cleared || Status == RoundStatus.Failed || Status == RoundStatus.Ended;
        public const int WildSheepCount = 300;
        public const int ChaseSheepCount = 100;
        public int ChaseCapacity { get; private set; } = ChaseSheepCount;
        public int ToyAmmo { get; private set; }
        public double ToyReload { get; private set; }
        public bool UseToyShot()
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || ToyAmmo <= 0) return false;
            if (--ToyAmmo == 0) ToyReload = 600;
            return true;
        }

        public void ClearDarkSheep(int count)
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || count <= 0) return;
            count = Math.Min(count, ChaseCapacity);
            ChaseCapacity -= count;
            ApplyPressure(0, 5L * count);
        }
        public const float WarningSeconds = 2f;
        public float SwitchRemaining { get; private set; }
        public float SwitchFeedback { get; private set; }
        public const float ImmunitySeconds = 1.2f;
        public const float ComboWindowSeconds = 2f;

        public RoundStatus Status { get; private set; }
        public Polarity Side { get; private set; }
        public int Score { get; private set; }
        public long GiftBalance { get; private set; }
        public float ImmunityRemaining { get; private set; }
        public float ComboRemaining { get; private set; }
        public int Combo { get; private set; }
        public int Wins { get; private set; }
        public int FinishedRounds { get; private set; }

        public const int StartingBalanceLimit = 2000;
        public const int MeterMax = 4000;
        public const int CatchThreshold = 1980, RunThreshold = 2020;
        public long Darkness { get; private set; }
        public float Meter => Darkness / (float)MeterMax;
        public long CatchTotal { get; private set; }
        public long RunTotal { get; private set; }
        public const double DriftPerSecond = 3;
        private double fractionalPoints, driftHold;
        private int driftDirection;
        internal bool ShowDrift => Status == RoundStatus.Playing && SwitchRemaining <= 0 && SwitchFeedback <= 0;
        internal double DriftRate => driftHold > 0 ? 0 : driftDirection * DriftPerSecond;

        public void NotifyGift()
        {
            if (Status == RoundStatus.Playing) driftHold = Math.Max(driftHold, 5);
        }

        public bool King { get; private set; }
        public bool Enraged => Side == Polarity.Chase && Darkness >= 3200;
        public int Purifications { get; private set; }
        private int SwitchThreshold => Side == Polarity.Catch ? RunThreshold : CatchThreshold;
        internal long PointsToSwitch => Side == Polarity.Catch ? RunThreshold - Darkness : Darkness - CatchThreshold;

        public void Force(Polarity side) => SetModeMeter(side, true);

        // Start warnings on payout even while other effects are playing.
        public void ApplyModeGift(Polarity side) => SetModeMeter(side, false);

        private void SetModeMeter(Polarity side, bool immediate)
        {
            if (Status != RoundStatus.Playing) return;
            if (!immediate)
            {
                if (side == Polarity.Chase) RunTotal += MeterMax;
                else CatchTotal += MeterMax;
            }
            Darkness = side == Polarity.Chase ? MeterMax : 0;
            fractionalPoints = 0;
            driftHold = immediate ? 0 : 30;
            Resolve(force: immediate);
        }

        private void Resolve(bool force = false, float elapsed = 0)
        {
            GiftBalance = 2000 - Darkness;
            if (Darkness == MeterMax) driftDirection = -1;
            if (Darkness == 0) driftDirection = 1;
            bool flip = force && PointsToSwitch <= 0;
            if (force)
                SwitchRemaining = SwitchFeedback = 0;
            else if (SwitchRemaining > 0)
            {
                // Incoming points still count, but cannot cancel or restart a locked switch.
                SwitchRemaining -= elapsed;
                if (SwitchRemaining < .00001f)
                {
                    SwitchRemaining = 0;
                    SwitchFeedback = .2f;
                    flip = true;
                }
            }
            else if (PointsToSwitch <= 0)
            {
                // Keep the previous zero visible briefly even if the next timer starts immediately.
                SwitchRemaining = WarningSeconds;
            }
            if (flip)
            {
                Side = Side == Polarity.Catch ? Polarity.Chase : Polarity.Catch;
                if (Side == Polarity.Catch)
                {
                    Purifications++;
                    ChaseCapacity = ChaseSheepCount;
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
            ChaseCapacity = ChaseSheepCount;
            ToyAmmo = 5;
            ToyReload = 0;
            Side = startingBalance < 0 ? Polarity.Chase : Polarity.Catch;
            Darkness = 2000L - startingBalance;
            CatchTotal = RunTotal = 0;
            King = false;
            driftDirection = Side == Polarity.Catch ? 1 : -1;
            driftHold = 0;
            fractionalPoints = 0;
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
            NotifyGift();
            ApplyPressure(dark, light);
        }

        // Record both sides before clamping. Comments and player actions do not pause drift.
        internal void ApplyPressure(long dark, long light)
        {
            if (Status != RoundStatus.Playing || dark < 0 || light < 0 || (dark == 0 && light == 0)) return;
            RunTotal += dark;
            CatchTotal += light;
            Darkness = Math.Clamp(Darkness + Math.Clamp(dark - light, -MeterMax, MeterMax), 0, MeterMax);
            Resolve();
        }

        public float Predict(double rate)
        {
            if (SwitchRemaining > 0) return SwitchRemaining;
            if (Side == Polarity.Catch ? rate <= 0 : rate >= 0) return float.PositiveInfinity;
            return (float)((SwitchThreshold - Darkness) / rate) + WarningSeconds;
        }

        public void Tick(float elapsed)
        {
            if (Status != RoundStatus.Playing || elapsed <= 0)
                return;

            if (ToyReload > 0)
            {
                ToyReload = Math.Max(0, ToyReload - elapsed);
                if (ToyReload < .00001) { ToyReload = 0; ToyAmmo = 5; }
            }
            SwitchFeedback = Math.Max(0, SwitchFeedback - elapsed);
            double travelTime = Math.Max(0, elapsed - driftHold);
            driftHold = Math.Max(0, driftHold - elapsed);
            fractionalPoints += travelTime * DriftPerSecond;
            long step = (long)(fractionalPoints + 1e-8);
            fractionalPoints -= step;
            // Only complete points are credited. Reflect any remaining steps at the endpoint.
            while (step > 0)
            {
                long distance = driftDirection > 0 ? MeterMax - Darkness : Darkness;
                long moved = Math.Min(distance, step);
                if (driftDirection > 0) RunTotal += moved;
                else CatchTotal += moved;
                Darkness += driftDirection * moved;
                step -= moved;
                if (moved == distance) driftDirection = -driftDirection;
            }
            Resolve(elapsed: elapsed);
            ImmunityRemaining = Math.Max(0, ImmunityRemaining - elapsed);
            ComboRemaining = Math.Max(0, ComboRemaining - elapsed);
            if (ComboRemaining == 0)
                Combo = 0;
        }

        public bool TryCatch()
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Catch)
                return false;

            return ChangeSheep(1);
        }

        internal void PenalizeGiftHit() => ChangeSheep(-1);
        internal int PenalizeTrainHit()
        {
            int before = SheepCount;
            ChangeSheep(-10);
            return before - SheepCount;
        }
        internal void ApplyVacuumScore(int delta) => ChangeSheep(delta);
        internal bool TryScoreGiftDefeat() => ChangeSheep(1);

        internal int PreviewSheepDelta(long delta) =>
            (int)Math.Max(-SheepCount, Math.Min(MaxSheep - SheepCount, delta));

#if UNITY_EDITOR
        internal void PreviewEnding(bool win) => ChangeSheep((win ? MaxSheep : 0) - SheepCount);
#endif

        private bool ChangeSheep(long delta)
        {
            if (Status != RoundStatus.Playing) return false;

            // Keep signed progress for existing simulations. Clamp before narrowing to int.
            Score += PreviewSheepDelta(delta);
            if (SheepCount == 0 || SheepCount == MaxSheep)
            {
                Status = SheepCount == MaxSheep ? RoundStatus.Cleared : RoundStatus.Failed;
                if (Status == RoundStatus.Cleared) Wins++;
                FinishedRounds++;
                SwitchRemaining = SwitchFeedback = 0;
            }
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
            SwitchRemaining = SwitchFeedback = 0;
            return true;
        }
    }
}
