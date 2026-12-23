// Compile with GameBalance.cs, SheepRound.cs and ToyGiftQueue.cs outside the editor.
using System;
using System.Collections.Generic;
using ToyDash;

internal static class SettlementGiftChecks
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }

    static void Main()
    {
        foreach (bool full in new[] { false, true })
        {
            var round = new SheepRound();
            round.TryStart(0);
            round.ApplyGiftSheep(full ? 4000 : -4000);
            round.Tick(25, holdSettlement: true);
            Check(round.SettlementRemaining == 10 && !round.IsComplete, "full window after active gift");
            round.Tick(9.75f);
            round.Tick(15, holdSettlement: true);
            Check(round.SettlementRemaining == .25f && !round.IsComplete, "last-second handoff protected");
            round.ApplyGiftSheep(full ? -1 : 1);
            round.Tick(10);
            Check(round.SettlementRemaining == 0 && !round.IsComplete, "reversed before expiry");

            var queue = new ToyGiftQueue();
            string first = full ? "WakeOwner" : "OwnerFoot";
            string counter = full ? "OwnerFoot" : "WakeOwner";
            queue.Enqueue(first, 15, "first");
            queue.Enqueue(counter, 1, "counter");
            queue.Enqueue(counter, 1, "second");
            queue.Enqueue("ClawMachine", 1);
            queue.Enqueue("ToyTrain", 1);
            int priority = ToyGiftQueue.CounterShow(full, slot => queue.Pending[slot] > 0);
            Check(priority == (full ? 19 : ToyGiftQueue.WakeSlot), "owner counter wins over lower price");
            var names = new List<string>();
            queue.DispatchViewer(1, (slot, name, avatar, id) => names.Add(name), priorityShow: priority);
            queue.DispatchNamed(32, (slot, name, avatar) => names.Add(name));
            Check(names.Count == 19 && names[0] == "counter" && names[1] == "first" &&
                names[15] == "first" && names[16] == "second", "counter jumps, other tickets keep FIFO");
            Check(ToyGiftQueue.CounterShow(full, slot => slot == 17 || slot == ToyGiftQueue.ClawSlot)
                == (full ? 17 : ToyGiftQueue.ClawSlot), "directional fallback");
            Check(ToyGiftQueue.CounterShow(full, slot => slot == (full ? ToyGiftQueue.WakeSlot : 19))
                == -1, "opposite gift gets no priority");
        }
    }
}
