using System;
using System.Collections.Generic;

namespace ToyDash
{
    public sealed partial class ToyGiftQueue
    {
        // Slot order is shared with gameplay and existing live integrations.
        public static readonly string[] Effects = {
            "Hammer", "Star Boost", "Name a Sheep", "Bounce Bubble", "Pillow Cover", "Purify Flock S", "Blacken Flock S", "Light Dice", "Dark Dice", "Shadow Clones", "Tornado",
            "Purify Flock M", "Blacken Flock M", "Rocket Support", "Meadow Music Box", "Purify Flock L", "Blacken Flock L", "Toy Train", "Owner Hand", "Giant Stomp", "Banana Peel", "Hair Dryer", "Robot Vacuum", "Parcel Trap", "Claw Machine", "Wake the Owner"
        };
        public static readonly string[] Commands = Array.ConvertAll(Effects, name => name.Replace(" ", ""));
        private static readonly string[] LegacyCommands = {
            "StrawSahur", "RapidSweep", "HotPotato", "HayCourier", "BeeSwarm",
            "HayBlower", "HayVacuum", "Yeet", "HayRover", "Jail", "Tornado",
            "HarvestFlamethrower", "TralaleroTralala", "StreamerClones", "HayRain",
            "HayEngraving", "BlackenFlockL", "MeteorLasso", "Airstrike", "StrawAscension", "BananaPeel", "HairDryer", "RobotVacuum", "ParcelTrap", "ClawMachine", "WakeOwner"
        };
        internal const int WakeSlot = 25, ClawSlot = 24, ParcelSlot = 23, VacuumSlot = 22, HairDryerSlot = 21, BananaSlot = 20, HammerSlot = 0, StarSlot = 1, BubbleSlot = 3, PillowSlot = 4, TornadoSlot = 10;
        private static readonly Dictionary<string, int> routes = BuildRoutes();
        private sealed class Batch { public int Slot, Remaining; public string Name, Avatar, ViewerId; }
        private readonly Queue<Batch> pending = new Queue<Batch>();
        public readonly long[] Counts = new long[Commands.Length];

        private static Dictionary<string, int> BuildRoutes()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Commands.Length; i++)
            {
                map.Add(LegacyCommands[i], i);
                map.Add("Gift" + (i + 1).ToString("00"), i);
            }
            map["ToySlots"] = 14;
            map["牧场音乐盒"] = 14;
            map["快递盒捕捉"] = ParcelSlot;
            map["唤醒主人"] = WakeSlot;
            map["主人的大脚"] = 19;
            map["娃娃机"] = ClawSlot;
            map["扫地机器人"] = VacuumSlot;
            map["电吹风"] = HairDryerSlot;
            map["香蕉皮"] = BananaSlot;
            map["SheepSlow"] = HammerSlot;
            map["StarBoost"] = StarSlot;
            map["NamedSheep"] = 2;
            map["RedLightning"] = 2;
            map["HunterDice"] = 7;
            map["PreyDice"] = 8;
            map["SafetyBubble"] = BubbleSlot;
            map["弹飞泡泡"] = BubbleSlot;
            map["MagicFeather"] = BubbleSlot;
            map["PillowCover"] = PillowSlot;
            map["OwnerSneeze"] = TornadoSlot;
            map["Airdrop"] = TornadoSlot;
            map["ToyBlaster"] = 13;
            map["火箭炮支援"] = 13;
            map["WeaponDrop"] = 13;
            map["EnergyCapsule"] = 9;
            map["WoodenRod"] = 13;
            map["PullPod"] = 17;
            map["CalmCell10"] = 5;
            map["RageCell10"] = 6;
            map["CalmCell100"] = 11;
            map["RageCell100"] = 12;
            map["CalmCell299"] = 15;
            map["RageCell299"] = 16;
            map["YeetCannon"] = 7;
            map["HayFlamethrower"] = 11;
            map["Clones"] = 13;
            map["MeteorCrash"] = 17;
            map["StrawSpotlight"] = 19;
            map["OwnerFoot"] = 19;
            for (int i = 0; i < Commands.Length; i++)
            {
                if (map.TryGetValue(Commands[i], out int existing) && existing != i)
                    throw new InvalidOperationException("Gift command conflicts with an existing slot: " + Commands[i]);
                map[Commands[i]] = i;
            }
            return map;
        }

        internal int LastAcceptedSlot { get; private set; }
        public bool Enqueue(string instruction, int count, string name = null, string avatar = null, string viewerId = null)
        {
            if (count < 1 || string.IsNullOrEmpty(instruction)) return false;
            string key = instruction.Replace(" ", "").Replace("_", "");
            if (!routes.TryGetValue(key, out int slot) &&
                !(key.StartsWith("gift", StringComparison.OrdinalIgnoreCase) &&
                  routes.TryGetValue(key.Substring(4), out slot))) return false;
            // One owner-foot notification runs one ten-second sequence, regardless of combo size.
            if (slot == 19) count = 1;
#if UNITY_EDITOR
            LabAccepted[slot]+=count;
#endif
            LastAcceptedSlot = slot;
            pending.Enqueue(new Batch { Slot = slot, Remaining = count, Name = name, Avatar = avatar, ViewerId = viewerId });
            return true;
        }

        public int Dispatch(int budget, Action<int> onGift)
        {
            return DispatchNamed(budget,(slot,name,url)=>onGift?.Invoke(slot));
        }

        public int DispatchNamed(int budget, Action<int,string,string> onGift) =>
            DispatchViewer(budget, (slot, name, avatar, _) => onGift?.Invoke(slot, name, avatar));

        internal int DispatchViewer(int budget, Action<int,string,string,string> onGift, Action<int,string,string> bubble = null,
            Action<int> pillow = null)
        {
            int processed = 0;
            while (processed < budget && pending.Count > 0)
            {
                Batch batch = pending.Peek();
                if (batch.Slot == PillowSlot && pillow != null && batch.Remaining >= 10 &&
                    (!string.IsNullOrEmpty(batch.ViewerId) || !string.IsNullOrEmpty(batch.Name)))
                {
                    pending.Dequeue();
                    Counts[PillowSlot] += batch.Remaining;
                    pillow(batch.Remaining);
                    processed++;
                    continue;
                }
                if (batch.Slot == BubbleSlot && bubble != null)
                {
                    pending.Dequeue();
                    Counts[BubbleSlot] += batch.Remaining;
                    bubble(batch.Remaining, batch.Name, batch.Avatar);
                    processed++;
                    continue;
                }
                if (--batch.Remaining == 0) pending.Dequeue();
                Counts[batch.Slot]++;
                processed++;
                onGift?.Invoke(batch.Slot, batch.Name, batch.Avatar, batch.ViewerId);
            }
            return processed;
        }
    }
}
