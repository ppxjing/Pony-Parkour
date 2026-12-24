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
        if (Score(0) != 3 || Score(1) != 0 || Score(2) != 23)
            throw new Exception("Incorrect carried gift ranks");
        // The live protocol still credits legacy gifts hidden from the lab panel.
        int[] prices = { 0,1,10,10,10,10,10,20,20,30,0,100,100,399,199,1000,1000,500,0,
            3000,1,30,399,500,500,3000,1,100,100,1000,299,299 };
        if (prices.Length != ToyGiftQueue.Commands.Length) throw new Exception("Update live price coverage");
        for (int slot = 0; slot < ToyGiftQueue.Commands.Length; slot++)
        {
            ledger.Reset();
            string command = ToyGiftQueue.Commands[slot];
            int price = prices[slot];
            bool purify = slot is 1 or 3 or 7 or 9 or 22 or 23 or 24 or 25 or 30;
            bool dark = slot is 2 or 4 or 8 or 13 or 17 or 19 or 20 or 21 or 26 or 31;
            bool creatorOnly = slot == 29;
            long before = hud.LabAccepted(slot);
            int copies = 0;
            foreach (int count in new[] { 3, 1, 1, 2 })
            {
                Send(command, count);
                copies += count;
                long expected = (long)price * copies;
                if (ledger.TotalCoins != expected || hud.LabAccepted(slot) - before != copies ||
                    Score(0) != (purify ? expected : 0) || Score(1) != (dark ? expected : 0) ||
                    Score(2) != (creatorOnly ? 0 : expected))
                    throw new Exception($"Incorrect batch for {command} at {copies}");
            }
            log.Write($"{command}\t{price}\t{copies}\t{ledger.TotalCoins}\t{Score(0)}\t{Score(1)}\t{Score(2)}");
            Send("CalmCell10", 1);
            log.Write($"\t{Score(0)}");
            Send("RageCell10", 1);
            log.WriteLine($"\t{Score(1)}");
            long paid = (long)price * copies;
            if (Score(2) != paid + 20 || ledger.TotalCoins != paid + 20 ||
                Score(0) != (purify ? paid : 0) || Score(1) != (dark ? paid : 0))
                throw new Exception("Mixed total " + command);
        }
        UnityEngine.Object.DestroyImmediate(host);
    }
}

