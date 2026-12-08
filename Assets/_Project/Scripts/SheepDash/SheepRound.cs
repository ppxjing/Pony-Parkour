using System;

namespace ToyDash
{
    public enum Polarity { Catch = 1, Chase = -1 }
    public enum RoundStatus { Setup, Playing, Paused, Cleared, Ended }

    public sealed partial class SheepRound
    {
        public const int TargetScore = 500;
        public const int WildSheepCount = 100;
        public const float WarningSeconds = 1f;
        public const float ImmunitySeconds = .5f;
        public const float ComboWindowSeconds = 2f;

        public RoundStatus Status { get; private set; }
        public Polarity Side { get; private set; }
        public int Score { get; private set; }
        public long GiftBalance { get; private set; }
        public float WarningRemaining { get; private set; }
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
        private int remainder;
        public float LockSeconds { get; private set; }
        public bool King { get; private set; }
        public bool Enraged => Side == Polarity.Chase && tenths >= 32000;
        public int Purifications { get; private set; }
        public bool Pending => Side == Polarity.Catch ? tenths >= 22000 : tenths <= 18000;

        public void Force(Polarity side)
        {
            if (Status != RoundStatus.Playing) return;
            tenths = side == Polarity.Chase ? 40000 : 0;
            remainder = 0;
            Resolve(true);
        }

        private void Resolve(bool force)
        {
            GiftBalance = 2000 - Darkness;
            if (Pending && (force || LockSeconds <= 0))
            {
                Side = Side == Polarity.Catch ? Polarity.Chase : Polarity.Catch;
                if (Side == Polarity.Catch) Purifications++;
                LockSeconds = 5;
            }
            King = Side == Polarity.Chase && tenths >= (King ? 36000 : 40000);
            WarningRemaining = Pending ? Math.Min(1, LockSeconds) : 0;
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
            LockSeconds = 0;
            remainder = Purifications = 0;
            Resolve(false);
            WarningRemaining = 0;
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
            Resolve(false);
        }

        internal void ApplyExactAudiencePoints(long points)
        {
            if (Status != RoundStatus.Playing || points == 0) return;
            tenths += points * 10;
            Resolve(false);
        }

        public float Predict(double rate)
        {
            if (Pending) return LockSeconds;
            if (Side == Polarity.Catch ? rate <= 0 : rate >= 0) return float.PositiveInfinity;
            return Math.Max(LockSeconds, (float)(((Side == Polarity.Catch ? 22000 : 18000) - tenths) / (10 * rate)));
        }

        public void Tick(float elapsed)
        {
            if (Status != RoundStatus.Playing || elapsed <= 0)
                return;

            LockSeconds = Math.Max(0, LockSeconds - elapsed);
            Resolve(false);
            ImmunityRemaining = Math.Max(0, ImmunityRemaining - elapsed);
            ComboRemaining = Math.Max(0, ComboRemaining - elapsed);
            if (ComboRemaining == 0)
                Combo = 0;
        }

        public bool TryCatch()
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Catch)
                return false;

            Score++;
            CompleteIfAtTarget();
            return true;
        }

        internal bool TryScoreGiftDefeat()
        {
            if (Status != RoundStatus.Playing) return false;
            Score++;
            CompleteIfAtTarget();
            return true;
        }

        private void CompleteIfAtTarget()
        {
            if (Score != TargetScore)
                return;

            Wins++;
            FinishedRounds++;
            WarningRemaining = 0;
            Status = RoundStatus.Cleared;
        }

        public bool TryTakeHit(int damage = 1)
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || ImmunityRemaining > 0)
                return false;

            Score = (int)Math.Max(int.MinValue, (long)Score - damage);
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
            WarningRemaining = 0;
            Status = RoundStatus.Ended;
            return true;
        }
    }
}
