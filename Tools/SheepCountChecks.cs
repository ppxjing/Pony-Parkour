// Compile alongside SheepRound.cs so gift entry points are exercised directly.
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
        var train = new SheepRound();
        Check(train.TryStart(0) && train.PenalizeTrainHit() == 10 && train.SheepCount == 990, "train hit costs 10");
        train.ApplyVacuumScore(-983);
        Check(train.PenalizeTrainHit() == 7 && train.Status == RoundStatus.Failed &&
            train.SheepCount == 0 && train.PenalizeTrainHit() == 0, "train loss capped at remaining flock");
        var r = new SheepRound();
        void Start()
        {
            Check(r.TryStart(SheepRound.StartingBalanceLimit / 2) && !r.IsComplete &&
                r.Side == Polarity.Catch && r.FlockText == "1000 / 2000" &&
                r.Darkness == 1000 && r.ImmunityRemaining == 0 && r.Combo == 0, "fresh catch round");
        }
        void Finish(bool win, int rounds, int wins)
        {
            Check(r.Status == (win ? RoundStatus.Cleared : RoundStatus.Failed) &&
                r.SheepCount == (win ? 2000 : 0) && r.IsComplete, "endpoint " + r.FlockText);
            r.ApplyVacuumScore(win ? -100 : 100);
            r.PenalizeGiftHit();
            Check(!r.TryScoreGiftDefeat() && !r.TryCatch() && !r.TryTakeHit() && !r.TryEnd() &&
                r.SheepCount == (win ? 2000 : 0) && r.FinishedRounds == rounds && r.Wins == wins,
                "frozen and counted once");
        }
        Start();
        Check(r.TryCatch() && r.SheepCount == 1001, "ordinary catch");
        r.ApplyGift(Polarity.Chase, 1000);
        r.Tick(5);
        Check(r.Darkness == 2100 && r.SheepCount == 1001 && !r.TryCatch(), "mood independent");
        Check(r.TryTakeHit() && r.SheepCount == 1000 && !r.TryTakeHit(5), "ordinary hit and immunity");
        r.Tick(1.19f);
        Check(!r.TryTakeHit(5), "immune through 1.19 seconds");
        r.Tick(.02f);
        Check(r.TryTakeHit(5) && r.SheepCount == 995, "king hit");
        r.PenalizeGiftHit();
        Check(r.SheepCount == 994 && r.TryScoreGiftDefeat() && r.SheepCount == 995, "gift loss and gain");
        r.ApplyVacuumScore(-993);
        r.Tick(1.2f);
        Check(r.SheepCount == 2 && r.TryTakeHit(5), "hit below zero");
        Finish(false, 1, 0);
        Start();
        for (int i = 0; i < 1000; i++) if (!r.TryCatch()) throw new Exception("early finish");
        Finish(true, 2, 1);
        Start();
        r.ApplyVacuumScore(999);
        Check(r.PreviewSheepDelta(25) == 1 && r.SheepCount == 1999, "clipped gift preview");
        r.ApplyVacuumScore(int.MaxValue);
        Finish(true, 3, 2);
        Start();
        r.ApplyVacuumScore(int.MinValue);
        Finish(false, 4, 2);
        Start();
        r.ApplyVacuumScore(-999);
        r.PenalizeGiftHit();
        Finish(false, 5, 2);
        Start();
        r.ApplyVacuumScore(999);
        r.TryScoreGiftDefeat();
        Finish(true, 6, 3);
        Start();
        r.SetPaused(true);
        r.ApplyVacuumScore(2000);
        Check(r.SheepCount == 1000 && r.TryEnd() && r.Status == RoundStatus.Ended, "manual end distinct");
    }
}
