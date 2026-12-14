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
        public const float WarningSeconds = 5f;
        public float SwitchRemaining { get; private set; }
        public float SwitchFeedback { get; private set; }
        public bool SwitchSaved { get; private set; }
        public long PointsToSave => SwitchRemaining > 0 ? 1 - PointsToSwitch : 0;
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
        // Keep the existing signed setup API. One tenth of a point is retained across gifts.
        private long tenths;
        public long Darkness => tenths / 10;
        public float Meter => tenths / 40000f;
        public int ChasePercent = 110;
        public float DriftDelay = 30f;
        public float DriftPerSecond = 6f;
        private double sideSeconds, fractionalTenths;
        private bool opening;
        // Preserve slow pacing near center without delaying audience gifts.
        private double NaturalDeadline => DriftPerSecond > 0
            ? DriftDelay + (opening ? 200d : 400d) / DriftPerSecond : double.PositiveInfinity;
        private bool WaitingAtCenter => sideSeconds < NaturalDeadline && DistanceToSwitch <= 10;
        internal bool ShowDrift => Status == RoundStatus.Playing && DriftPerSecond > 0 &&
            !Pending && SwitchRemaining <= 0 && SwitchFeedback <= 0;
        internal double DriftRate => Pending || sideSeconds < DriftDelay || WaitingAtCenter ? 0 :
            (Side == Polarity.Catch ? DriftPerSecond : -DriftPerSecond);
        private int remainder;
        public bool King { get; private set; }
        public bool Enraged => Side == Polarity.Chase && tenths >= 32000;
        public int Purifications { get; private set; }
        // Darkness displays whole points. 2000.9 still displays 2000.
        private long SwitchThreshold => Side == Polarity.Catch ? 20010 : 20009;
        private long DistanceToSwitch => Side == Polarity.Catch ? SwitchThreshold - tenths : tenths - SwitchThreshold;
        private bool Pending => DistanceToSwitch <= 0;
        internal long PointsToSwitch => (long)Math.Ceiling(DistanceToSwitch / 10m);

        public void Force(Polarity side) => SetModeMeter(side, true);

        // Start warnings on payout even while other effects are playing.
        public void ApplyModeGift(Polarity side) => SetModeMeter(side, false);

        private void SetModeMeter(Polarity side, bool immediate)
        {
            if (Status != RoundStatus.Playing) return;
            tenths = side == Polarity.Chase ? 40000 : 0;
            remainder = 0;
            Resolve(force: immediate);
        }

        private void Resolve(bool force = false, float elapsed = 0)
        {
            GiftBalance = 2000 - Darkness;
            bool crossing = Pending;
            bool flip = force && crossing;
            if (force)
                SwitchRemaining = SwitchFeedback = 0;
            else if (crossing && SwitchRemaining <= 0)
            {
                SwitchRemaining = WarningSeconds;
                SwitchFeedback = 0;
            }
            else if (SwitchRemaining > 0)
            {
                SwitchRemaining = crossing ? Math.Max(0, SwitchRemaining - elapsed) : 0;
                if (SwitchRemaining == 0)
                {
                    SwitchFeedback = 1.15f;
                    SwitchSaved = !crossing;
                    flip = crossing;
                }
            }
            if (flip)
            {
                Side = Side == Polarity.Catch ? Polarity.Chase : Polarity.Catch;
                if (Side == Polarity.Catch) Purifications++;
                opening = false;
                sideSeconds = fractionalTenths = 0;
            }
            King = Side == Polarity.Chase && tenths >= (King ? 36000 : 40000);
        }

        public bool TryStart(int startingBalance)
        {
            if (Status == RoundStatus.Playing || Status == RoundStatus.Paused ||
                startingBalance < -StartingBalanceLimit || startingBalance > StartingBalanceLimit)
                return false;

            Score = 0;
            Side = startingBalance < 0 ? Polarity.Chase : Polarity.Catch;
            tenths = (2000L - startingBalance) * 10;
            King = false;
            opening = true;
            sideSeconds = fractionalTenths = 0;
            remainder = Purifications = 0;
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
            long scaled = dark * ChasePercent + remainder;
            remainder = (int)(scaled % 10);
            tenths += scaled / 10 - light * 10;
            Resolve();
        }

        internal void ApplyExactAudiencePoints(long points)
        {
            if (Status != RoundStatus.Playing || points == 0) return;
            tenths += points * 10;
            Resolve();
        }

        public float Predict(double rate)
        {
            if (Pending) return SwitchRemaining;
            if (rate == 0 && WaitingAtCenter) return (float)(NaturalDeadline - sideSeconds) + WarningSeconds;
            if (Side == Polarity.Catch ? rate <= 0 : rate >= 0) return float.PositiveInfinity;
            return (float)((SwitchThreshold - tenths) / (10 * rate)) + WarningSeconds;
        }

        public void Tick(float elapsed)
        {
            if (Status != RoundStatus.Playing || elapsed <= 0)
                return;

            double waiting = Math.Max(0, DriftDelay - sideSeconds);
            sideSeconds += elapsed;
            SwitchFeedback = Math.Max(0, SwitchFeedback - elapsed);
            if (!Pending && elapsed > waiting && DriftPerSecond > 0)
            {
                // Keep sub-frame fractions separate from the audience gift multiplier.
                fractionalTenths += (elapsed - waiting) * DriftPerSecond * 10;
                long step = (long)fractionalTenths;
                fractionalTenths -= step;
                long target = Side == Polarity.Catch ? 20010 : 20000;
                long distance = Math.Abs(target - tenths);
                if (sideSeconds < NaturalDeadline) distance = Math.Max(0L, distance - 10);
                step = sideSeconds >= NaturalDeadline && sideSeconds - elapsed < NaturalDeadline && distance <= 10 ? distance : Math.Min(step, distance);
                tenths += Side == Polarity.Catch ? step : -step;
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
