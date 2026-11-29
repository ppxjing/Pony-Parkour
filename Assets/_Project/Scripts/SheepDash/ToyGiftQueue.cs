using System;
using System.Collections.Generic;

namespace ToyDash
{
    public sealed class ToyGiftQueue
    {
        public static readonly string[] Commands = {
            "StrawSahur", "RapidSweep", "HotPotato", "HayCourier", "BeeSwarm",
            "HayBlower", "HayVacuum", "Yeet", "HayRover", "Jail", "Airdrop",
            "HarvestFlamethrower", "TralaleroTralala", "StreamerClones", "HayRain",
            "HayEngraving", "Tornado", "MeteorLasso", "Airstrike", "StrawAscension"
        };
        private static readonly Dictionary<string, int> routes = BuildRoutes();
        private sealed class Batch { public int Slot, Remaining; }
        private readonly Queue<Batch> pending = new Queue<Batch>();
        public readonly long[] Counts = new long[Commands.Length];

        private static Dictionary<string, int> BuildRoutes()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Commands.Length; i++)
            {
                map.Add(Commands[i], i);
                map.Add("Gift" + (i + 1).ToString("00"), i);
            }
            map["YeetCannon"] = 7;
            map["HayFlamethrower"] = 11;
            map["Clones"] = 13;
            map["MeteorCrash"] = 17;
            map["StrawSpotlight"] = 19;
            return map;
        }

        public bool Enqueue(string instruction, int count)
        {
            if (count < 1 || string.IsNullOrEmpty(instruction)) return false;
            string key = instruction.Replace(" ", "").Replace("_", "");
            if (!routes.TryGetValue(key, out int slot) &&
                !(key.StartsWith("gift", StringComparison.OrdinalIgnoreCase) &&
                  routes.TryGetValue(key.Substring(4), out slot))) return false;
            pending.Enqueue(new Batch { Slot = slot, Remaining = count });
            return true;
        }

        public int Dispatch(int budget, Action<int> onGift)
        {
            int processed = 0;
            while (processed < budget && pending.Count > 0)
            {
                Batch batch = pending.Peek();
                if (--batch.Remaining == 0) pending.Dequeue();
                Counts[batch.Slot]++;
                processed++;
                onGift?.Invoke(batch.Slot);
            }
            return processed;
        }
    }
}
