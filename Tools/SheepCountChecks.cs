// Compile alongside GameBalance.cs and SheepRound.cs so gift entry points are exercised directly.
using System;
using ToyDash;

internal static class SheepCountChecks
{
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }

    static void Main()
    {
        const int start = SheepRound.StartingSheep, max = SheepRound.MaxSheep;
        var train = new SheepRound();
        Check(train.TryStart(0) && train.PenalizeTrainHit() == 10 && train.SheepCount == start - 10, "train hit costs 10");
        Check(train.PenalizeTrainHit() == 10 && train.SheepCount == start - 20, "each new train hit costs 10");
        train.ApplyVacuumScore(7 - train.SheepCount);
        Check(train.PenalizeTrainHit() == 7 && train.SettlementRemaining == 10 &&
            train.SheepCount == 0 && train.PenalizeTrainHit() == 0, "train loss capped at remaining flock");
        train.Tick(9);
        train.TryScoreGiftDefeat();
        train.Tick(2);
        Check(!train.IsComplete && train.SettlementRemaining == 0, "saved at zero");
        train.ApplyVacuumScore(max);
        train.Tick(9);
        train.PenalizeGiftHit();
        train.Tick(2);
        Check(!train.IsComplete && train.SettlementRemaining == 0, "saved at full");
        train.TryScoreGiftDefeat();
        train.Tick(9);
        train.ApplyVacuumScore(-max);
        Check(train.SettlementRemaining == 10, "opposite endpoint gets a fresh timer");
        var r = new SheepRound();
        void Start()
        {
            Check(r.TryStart(0) && !r.IsComplete &&
                r.Side == Polarity.Catch && r.FlockText == $"{start} / {max}" &&
                r.CatchTotal == 0 && r.RunTotal == 0 && r.Meter == .5f && r.SwitchRemaining == 0 && r.ImmunityRemaining == 0 && r.Combo == 0, "fresh catch round");
        }
        void Finish(bool win, int rounds, int wins)
        {
            Check(!r.IsComplete && r.SettlementRemaining == 10, "countdown starts");
            r.Tick(9.5f);
            r.ApplyVacuumScore(win ? 10 : -10);
            r.SetPaused(true);
            r.Tick(10);
            r.SetPaused(false);
            Check(!r.IsComplete && r.SettlementRemaining == .5f, "pause and capped hits preserve time");
            r.Tick(.5f);
            Check(r.Status == (win ? RoundStatus.Cleared : RoundStatus.Failed) &&
                r.SheepCount == (win ? max : 0) && r.IsComplete, "endpoint " + r.FlockText);
            r.ApplyVacuumScore(win ? -100 : 100);
            r.PenalizeGiftHit();
            Check(!r.TryScoreGiftDefeat() && !r.TryCatch() && !r.TryTakeHit() && !r.TryEnd() &&
                r.SheepCount == (win ? max : 0) && r.FinishedRounds == rounds && r.Wins == wins,
                "frozen and counted once");
        }
        Start();
        Check(r.TryCatch() && r.SheepCount == start + 1, "ordinary catch");
        r.ApplyGift(Polarity.Chase, 100);
        r.Tick(5);
        Check(r.Darkness == 2100 && r.SheepCount == start + 1 && !r.TryCatch(), "mood independent");
        Check(r.TryTakeHit() && r.SheepCount == start && !r.TryTakeHit(5), "ordinary hit and immunity");
        r.Tick(1.19f);
        Check(!r.TryTakeHit(5), "immune through 1.19 seconds");
        r.Tick(.02f);
        Check(r.TryTakeHit(5) && r.SheepCount == start - 5, "king hit");
        r.PenalizeGiftHit();
        Check(r.SheepCount == start - 6 && r.TryScoreGiftDefeat() && r.SheepCount == start - 5, "gift loss and gain");
        r.ApplyVacuumScore(2 - r.SheepCount);
        r.Tick(1.2f);
        Check(r.SheepCount == 2 && r.TryTakeHit(5), "hit below zero");
        Finish(false, 1, 0);
        Start();
        for (int i = 0; i < SheepRound.TargetScore; i++) if (!r.TryCatch()) throw new Exception("early finish");
        Finish(true, 2, 1);
        Start();
        r.ApplyVacuumScore(SheepRound.TargetScore - 1);
        Check(r.PreviewSheepDelta(25) == 1 && r.SheepCount == max - 1, "clipped gift preview");
        r.ApplyVacuumScore(int.MaxValue);
        Finish(true, 3, 2);
        Start();
        r.ApplyVacuumScore(int.MinValue);
        Finish(false, 4, 2);
        Start();
        r.ApplyVacuumScore(1 - start);
        r.PenalizeGiftHit();
        Finish(false, 5, 2);
        Start();
        r.ApplyVacuumScore(SheepRound.TargetScore - 1);
        r.TryScoreGiftDefeat();
        Finish(true, 6, 3);
        Start();
        r.SetPaused(true);
        r.ApplyVacuumScore(max);
        Check(r.SheepCount == start && r.TryEnd() && r.Status == RoundStatus.Ended, "manual end distinct");
    }
}
