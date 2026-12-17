using System;
using System.IO;
using System.Reflection;
using ToyDash;
using UnityEngine;

public static class GiftRankChecks
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
        using var log = new StreamWriter("Logs/GiftRankChecks.tsv");
        log.WriteLine("gift\tprice\taccepted\ttotal\tpurify\tdarken\toverall\tafterPurify\tafterDarken");
        var host = new GameObject("Gift rank checks");
        host.SetActive(false);
        var hud = host.AddComponent<SheepHud>();
        var arena = host.AddComponent<SheepArena>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(SheepHud).GetField("arena", flags).SetValue(hud, arena);
        var ledger = arena.Gifts;
        var leader = typeof(SheepGiftLedger).GetMethod("Leader", flags);
        long Score(int board)
        {
            var viewer = leader.Invoke(ledger, new object[] { board, 0, null });
            return viewer == null ? 0 : (long)viewer.GetType().GetMethod("Score").Invoke(viewer, new object[] { board });
        }
        void Send(string command, int count)
        {
            if (!hud.ReceiveLiveGift(command, count, "A", null, "a", paid:true))
                throw new Exception("Rejected " + command);
        }
        Send("StarBoost", 3);
        Send("RageCell10", 2);
        if (ledger.TotalCoins != 0) throw new Exception("Premature credit");
        arena.Round.TryStart(0);
        typeof(SheepHud).GetMethod("ApplyNextRoundCredits", flags).Invoke(hud, null);
        if (Score(0) != 0 || Score(1) != 20 || Score(2) != 23)
            throw new Exception("Incorrect carried gift ranks");
        for (int slot = 0; slot < ToyGiftQueue.Commands.Length; slot++)
        {
            ledger.Reset();
            string command = ToyGiftQueue.Commands[slot];
            int price = SheepHud.LabGiftPrice(slot) ?? 0;
            bool purify = slot is 5 or 7 or 11 or 14 or 15 or 25;
            bool dark = slot is 6 or 8 or 12 or 14 or 16 or 19;
            if ((price == 0) != (slot is 0 or 10 or 18)) throw new Exception("Check pricing " + command);
            long before = hud.LabAccepted(slot);
            int copies = 0;
            foreach (int count in new[] { 3, 1, 1, 2 })
            {
                Send(command, count);
                copies += count;
                long expected = (long)price * copies;
                if (ledger.TotalCoins != expected || hud.LabAccepted(slot) - before != copies ||
                    Score(0) != (purify ? expected : 0) || Score(1) != (dark ? expected : 0) ||
                    Score(2) != expected)
                    throw new Exception($"Incorrect batch for {command} at {copies}");
            }
            log.Write($"{command}\t{price}\t{copies}\t{ledger.TotalCoins}\t{Score(0)}\t{Score(1)}\t{Score(2)}");
            Send("CalmCell10", 1);
            log.Write($"\t{Score(0)}");
            Send("RageCell10", 1);
            log.WriteLine($"\t{Score(1)}");
            long paid = (long)price * copies;
            if (Score(2) != paid + 20 || ledger.TotalCoins != paid + 20 ||
                Score(0) != (purify ? paid : 0) + 10 || Score(1) != (dark ? paid : 0) + 10)
                throw new Exception("Mixed total " + command);
        }
        UnityEngine.Object.DestroyImmediate(host);
    }
}

