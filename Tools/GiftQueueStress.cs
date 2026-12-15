using System;
using System.Diagnostics;
using ToyDash;

// Compile with ToyGiftQueue.cs and SheepProtectionBubble.cs. No Unity scene needed.
internal static class GiftQueueStress
{
    static readonly int[] Slots = { 1, 2, 3, 4, 7, 8, 9, 13, 14, 20, 21, 22, 23 };
    static readonly string[] Users = new string[37];

    static void Burst(int total)
    {
        var queue = new ToyGiftQueue();
        long heap = GC.GetTotalMemory(true);
        long start = GC.GetAllocatedBytesForCurrentThread();
        long time = Stopwatch.GetTimestamp();
        for (int i = 0; i < total; i++)
        {
            string user = Users[i % Users.Length];
            if (!queue.Enqueue(ToyGiftQueue.Commands[Slots[i % Slots.Length]], 1, user, null, user))
                throw new Exception("Rejected gift");
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        long end = Stopwatch.GetTimestamp();
        long retained = GC.GetTotalMemory(true) - heap;
        int received = 0;
        int drained = queue.DispatchViewer(total, (slot, name, avatar, id) =>
        {
            if (slot != Slots[received % Slots.Length] || id != Users[received % Users.Length] || name != id)
                throw new Exception("Order or viewer changed");
            received++;
        });
        if (received != total || drained != total) throw new Exception("Incomplete drain");
        Console.WriteLine($"gifts={total} bytes={bytes} retained={retained} enqueueMs={(end-time)*1000.0/Stopwatch.Frequency:F2}");
    }

    static void Main()
    {
        for (int i = 0; i < Users.Length; i++) Users[i] = "Lab" + i;
        Burst(6000);
        for (int i = 0; i < 5; i++) Burst(60000);
        var queue = new ToyGiftQueue();
        queue.Enqueue("StarBoost", 3, "A", null, "a");
        queue.Enqueue("StarBoost", 4, "A", null, "a");
        if (queue.DispatchViewer(2, null) != 2 || queue.Pending[1] != 5 ||
            queue.DispatchViewer(10, null) != 5 || queue.Counts[1] != 7)
            throw new Exception("Partial batch lost");

        queue.Enqueue("BananaPeel", 2);
        queue.Enqueue("OwnerFoot", 1);
        queue.Enqueue("WakeOwner", 1);
        queue.Enqueue("ToyTrain", 1);
        string order = "";
        Action<int,string,string,string> receive = (slot, name, url, id) => order += slot + ",";
        queue.DispatchViewer(10, receive, bananaBudget: 1, priorityShow: ToyGiftQueue.WakeSlot);
        if (order != "20,25,19,17," || queue.Pending[20] != 1)
            throw new Exception("Cinema order or banana budget changed");
        queue.DispatchViewer(10, receive, canDispatch: slot => false);
        if (queue.Pending[20] != 1) throw new Exception("Blocked gift was consumed");
        queue.DispatchViewer(10, (slot, name, url, id) =>
        {
            if (slot == 20) queue.Enqueue("StarBoost", 1);
        });
        if (queue.Pending[20] != 0 || queue.Counts[1] != 8)
            throw new Exception("Callback enqueue failed");
        Console.WriteLine("PASS");
    }
}
