using System;

namespace ToyDash
{
    public enum Polarity { Catch = 1, Chase = -1 }
    public enum RoundStatus { Setup, Playing, Paused, Cleared, Ended }

    public sealed class SheepRound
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

        public const int StartingBalanceLimit = 500;

        public bool TryStart(int startingBalance)
        {
            if (Status == RoundStatus.Playing || Status == RoundStatus.Paused ||
                startingBalance < -StartingBalanceLimit || startingBalance > StartingBalanceLimit)
                return false;

            Score = 0;
            Side = startingBalance < 0 ? Polarity.Chase : Polarity.Catch;
            GiftBalance = startingBalance;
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

            GiftBalance += (long)side * contribution;
            if (Math.Sign(GiftBalance) == -(int)Side)
            {
                if (WarningRemaining <= 0)
                    WarningRemaining = WarningSeconds;
            }
            else
            {
                WarningRemaining = 0;
            }

            return true;
        }

        public void Tick(float elapsed)
        {
            if (Status != RoundStatus.Playing || elapsed <= 0)
                return;

            if (WarningRemaining > 0)
            {
                WarningRemaining = Math.Max(0, WarningRemaining - elapsed);
                if (WarningRemaining == 0)
                    Side = (Polarity)(-(int)Side);
            }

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

        private void CompleteIfAtTarget()
        {
            if (Score != TargetScore)
                return;

            Wins++;
            FinishedRounds++;
            WarningRemaining = 0;
            Status = RoundStatus.Cleared;
        }

        public bool TryTakeHit()
        {
            if (Status != RoundStatus.Playing || Side != Polarity.Chase || ImmunityRemaining > 0)
                return false;

            if (Score > int.MinValue)
                Score--;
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
