using System;
using System.Collections.Generic;

namespace ToyDash
{
    public sealed partial class ToyGiftQueue
    {
        // Display keys and wire commands share slot IDs. Renaming a gift must never change its command.
        public static readonly string[] Effects = {
            "Hammer", "Sheep Delivery", "Summon a Wolf", "Bubble Blast", "Pillow Cover", "Purify Flock", "Darken Flock", "Random Sheep Gain", "Random Sheep Loss", "Clone Catchers", "Tornado",
            "Purify Flock M", "Darken Flock M", "Lava Inferno", "Lucky Giant Dice", "Purify Flock L", "Darken Flock L", "Train Crash", "Owner Hand", "Titan Trample", "Banana Slip", "Sweep Sheep Away", "Deep Sea Sheep Catch", "Parcel Trap", "Sheep Grabber", "Party Sheep Overload", "Giant Slap", "Summon Daytime", "Summon Night", "Be Their God", "Sheep Gain Pro Max", "Sheep Loss Pro Max"
        };
        public static readonly string[] Commands = {
            "Hammer", "StarBoost", "NameaSheep", "BounceBubble", "PillowCover", "PurifyFlockS", "BlackenFlockS", "LightDice", "DarkDice", "ShadowClones", "Tornado",
            "PurifyFlockM", "BlackenFlockM", "RocketSupport", "MeadowMusicBox", "PurifyFlockL", "BlackenFlockL", "ToyTrain", "OwnerHand", "GiantStomp", "BananaPeel", "HairDryer", "RobotVacuum", "ParcelTrap", "ClawMachine", "WaketheOwner", "Palm", "EnterDay", "EnterNight", "CreatorDescends", "HealthPotion", "PullRod"
        };
        private static readonly string[] LegacyCommands = {
            "StrawSahur", "RapidSweep", "HotPotato", "HayCourier", "BeeSwarm",
            "HayBlower", "HayVacuum", "Yeet", "HayRover", "Jail", "Tornado",
            "HarvestFlamethrower", "TralaleroTralala", "StreamerClones", "HayRain",
            "HayEngraving", "BlackenFlockL", "MeteorLasso", "Airstrike", "StrawAscension", "BananaPeel", "HairDryer", "RobotVacuum", "ParcelTrap", "ClawMachine", "WakeOwner", "Palm"
        };
        internal const int DaySlot = 27, NightSlot = 28, CreatorSlot = 29;
        public const int GainSpin = 30, LossSpin = 31;
        internal const int SpinPrice = 299;
        internal const int PalmSlot = 26, WakeSlot = 25, ClawSlot = 24, ParcelSlot = 23, VacuumSlot = 22, HairDryerSlot = 21, BananaSlot = 20, HammerSlot = 0, StarSlot = 1, BubbleSlot = 3, PillowSlot = 4, TornadoSlot = 10;
        private static readonly Dictionary<string, int> routes = BuildRoutes();
        private sealed class Batch
        {
            public Batch Next;
            public int Slot, Remaining, Combo;
            public int VideoSource = -1;
            public double Arrived;
            public string Name, Avatar, ViewerId;
        }
        internal const int DryerPrice = 30, DryerLoss = DryerPrice;
        internal const int DicePrice = 20, ClonePrice = 30;
        internal const int FlockS = 1, FlockM = 10, FlockIntermediate = 50, FlockL = 100, FlockUnitPrice = 10;
        internal int LastBatchSize { get; private set; }
        private const double StreakSeconds = 2;
        internal int FlockProgress(int side, string viewerId)
        {
            if (!streaks.TryGetValue((side, viewerId), out var streak)) return 0;
            return Now - streak.At <= StreakSeconds ? streak.Count : 0;
        }
        private readonly Dictionary<(int Side, string Viewer), (double At, int Count)> streaks = new();
        private readonly List<(int Side, string Viewer)> expired = new();
        private double nextCleanup;
        internal int DispatchCombo { get; private set; }
        internal void ClearFlockStreaks() => streaks.Clear();

        // Count each viewer independently before capacity splits a batch across waves.
        private int FlockCombo(int slot, int count, double now, string viewerId)
        {
            int units = slot switch { 5 or 6 => FlockS, 11 or 12 => FlockM, 15 or 16 => FlockL, _ => 0 };
            if (units == 0) return 0;
            int side = slot is 5 or 11 or 15 ? 0 : 1;
            if (string.IsNullOrWhiteSpace(viewerId)) return (int)Math.Min(FlockL, (long)units * count);
            if (now >= nextCleanup)
            {
                foreach (var pair in streaks)
                    if (now - pair.Value.At > StreakSeconds) expired.Add(pair.Key);
                foreach (var key in expired) streaks.Remove(key);
                expired.Clear();
                nextCleanup = now + StreakSeconds;
            }
            streaks.TryGetValue((side, viewerId), out var prev);
            int carried = now - prev.At <= StreakSeconds ? prev.Count : 0;
            long total = carried + (long)units * count;
            streaks[(side, viewerId)] = (now, (int)(total % FlockL));
            return (int)Math.Min(FlockL, total);
        }
        internal static string CinematicFile(int slot) => slot switch
        {
            15 => "PurifyL.mp4",
            16 => "DarkenL.mp4",
            17 => "ToyTrain.mp4",
            19 => "Earthshaker.mp4",
            ToyGiftQueue.ClawSlot => "ClawMachine.mp4",
            ToyGiftQueue.WakeSlot => "WakeOwner.mp4",
            CreatorSlot => "Creator.mp4",
            _ => null
        };

        internal const int TrainPrice = 500, ClawPrice = 500, OwnerPrice = 3000, OwnerSheep = OwnerPrice;
        internal const int PillowPrice = 10, BubblePrice = 10, WolfPrice = 10, ParcelPrice = 500;
        internal const int RainPrice = 399, VacuumPrice = 399, SkillSpread = 50;

        internal static int Share(int total, int index, int steps) =>
            total * (index + 1) / steps - total * index / steps;
        internal const int MaxBubbleCombo = 20;

        // One FIFO per price, shared by the intake and the playback backlog.
        // Only cinematics compete for the same exclusive resource.
        internal sealed class Lane<T>
        {
            internal readonly SortedList<int, LinkedList<T>> Groups = new();
            internal int Count => Groups.Count;
            private static int Price(int slot) => slot switch
            {
                15 or 16 or CreatorSlot => FlockL * FlockUnitPrice, 17 => TrainPrice, ClawSlot => ClawPrice, WakeSlot or 19 => OwnerPrice, _ => 0
            };
            internal int WaitingAtPrice(int slot) =>
                Groups.TryGetValue(-Price(slot), out var group) ? group.Count : 0;
            internal LinkedList<T> Group(int slot)
            {
                int price = Price(slot);
                if (!Groups.TryGetValue(-price, out var group))
                    Groups.Add(-price, group = new LinkedList<T>());
                return group;
            }
            internal void Remove(LinkedListNode<T> node, int slot)
            {
                var group = node.List;
                group.Remove(node);
                if (group.Count == 0) Groups.Remove(-Price(slot));
            }
            internal T Peek() => Groups.Values[0].First.Value;
            internal void Clear() => Groups.Clear();
        }

        // Only cinema tickets need price ordering and removal from the middle.
        // Ordinary lanes keep a FIFO and a tail reference for consecutive combos.
        private sealed class IntakeLane
        {
            internal readonly Lane<Batch> Cinema;
            internal Batch Head, Tail;
            internal int Queued { get; private set; }
            internal IntakeLane(bool cinema)
            {
                if (cinema) Cinema = new Lane<Batch>();
            }
            internal void Append(Batch ticket)
            {
                if (Tail == null) Head = ticket;
                else Tail.Next = ticket;
                Tail = ticket;
                Queued++;
            }
            internal void RemoveHead()
            {
                Head = Head.Next;
                if (Head == null) Tail = null;
                Queued--;
            }
            internal bool Empty => Cinema == null ? Head == null : Cinema.Count == 0;
            internal void Clear()
            {
                Cinema?.Clear();
                Head = Tail = null;
                Queued = 0;
            }
        }

        private readonly IntakeLane[] lanes = new IntakeLane[Commands.Length];
        private readonly Queue<IntakeLane> ready = new Queue<IntakeLane>(Commands.Length);
        internal readonly long[] Pending = new long[Commands.Length];
        public readonly long[] Counts = new long[Commands.Length];

        private static Dictionary<string, int> BuildRoutes()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Commands.Length; i++)
            {
                if (Commands[i].Length == 0) continue;
                if (i < LegacyCommands.Length) map.Add(LegacyCommands[i], i);
                map.Add("Gift" + (i + 1).ToString("00"), i);
            }
            map["进入白天"] = DaySlot;
            map["造物主降临"] = CreatorSlot;
            map["进入黑夜"] = NightSlot;
            map["Health Potion"] = GainSpin;
            map["Pull Rod"] = LossSpin;
            map["ToySlots"] = 14;
            // HUNTER or PREY instruction titles alongside their TT command keys.
            map["LuckySheepSpin"] = 14;
            map["StarAccelerator"] = StarSlot;
            map["PurifyFlock"] = 5;
            map["DarkenFlock"] = 6;
            map["VolcanoWorld"] = map["火山世界"] = 13;
            map["MegaSheepdozer"] = map["OceanWorld"] = map["海洋世界"] = VacuumSlot;
            map["BumperVacuum"] = VacuumSlot;
            map["Owner'sFoot"] = 19;
            map["Owner’sFoot"] = 19;
            map["牧场音乐盒"] = 14;
            map["快递盒捕捉"] = ParcelSlot;
            map["唤醒巨人"] = map["唤醒主人"] = WakeSlot;
            map["巨人的大脚"] = map["主人的大脚"] = 19;
            map["娃娃机"] = ClawSlot;
            map["扫地机器人"] = VacuumSlot;
            map["扫帚"] = map["掃帚"] = map["Broom"] = map["Hair Dryer"] = map["电吹风"] = HairDryerSlot;
            map["香蕉皮"] = BananaSlot;
            map["SheepSlow"] = HammerSlot;
            map["StarBoost"] = StarSlot;
            map["NamedWolf"] = 2;
            map["NamedSheep"] = 2;
            map["FreshGrass"] = 7;
            map["SheepClippers"] = 8;
            map["RedLightning"] = PalmSlot;
            map["巨掌拍飞"] = PalmSlot;
            map["HunterDice"] = 7;
            map["PreyDice"] = 8;
            map["SafetyBubble"] = BubbleSlot;
            map["弹飞泡泡"] = BubbleSlot;
            map["MagicFeather"] = BubbleSlot;
            map["PillowCover"] = PillowSlot;
            map["OwnerSneeze"] = TornadoSlot;
            map["Airdrop"] = TornadoSlot;
            map["ToyBlaster"] = 13;
            map["Rocket Support"] = 13;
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
            map["DarkenFlockL"] = 16;
            map["DarkenL"] = 16;
            map["PurifyL"] = 15;
            map["YeetCannon"] = 7;
            map["HayFlamethrower"] = 11;
            map["Clones"] = 13;
            map["MeteorCrash"] = 17;
            map["StrawSpotlight"] = 19;
            // Resolve the renamed catalog entries alongside previous titles and stable commands.
            map["EnterDaytime"] = DaySlot;
            map["GiantDice+Sheep"] = GainSpin;
            map["GiantDice-Sheep"] = LossSpin;
            map["PartyOverload"] = WakeSlot;
            foreach (int slot in new[] { DaySlot, NightSlot, VacuumSlot, 13, GainSpin, LossSpin, WakeSlot, 19 })
                map[Effects[slot].Replace(" ", "")] = slot;
            map["Earthshaker"] = 19; map["OwnerFoot"] = 19;
            for (int i = 0; i < Commands.Length; i++)
            {
                if (Commands[i].Length == 0) continue;
                if (map.TryGetValue(Commands[i], out int existing) && existing != i)
                    throw new InvalidOperationException("Gift command conflicts with an existing slot: " + Commands[i]);
                map[Commands[i]] = i;
            }
            return map;
        }

        public enum Channel { Score, Scene, Boost, Control, Cinema, Random }
        public static Channel ChannelOf(int slot) => slot switch
        {
            5 or 6 or 7 or 8 or 11 or 12 => Channel.Score,
            StarSlot or 13 => Channel.Boost,
            PalmSlot or BubbleSlot or HairDryerSlot or VacuumSlot => Channel.Control,
            15 or 16 or 17 or 19 or ClawSlot or WakeSlot or CreatorSlot => Channel.Cinema,
            14 or GainSpin or LossSpin => Channel.Random,
            _ => Channel.Scene
        };

        private static double Now => (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
        internal Action<int,int,float,float> Dispatched;
        public double LongestWait { get; private set; }
        internal int LastAcceptedSlot { get; private set; }
        internal static int ResolveSlot(string instruction)
        {
            if (string.IsNullOrEmpty(instruction)) return -1;
            string key = instruction.Trim().Replace(" ", "").Replace("_", "");
            if (!routes.TryGetValue(key, out int slot) &&
                !(key.StartsWith("gift", StringComparison.OrdinalIgnoreCase) &&
                  routes.TryGetValue(key.Substring(4), out slot))) return -1;
            return slot;
        }

        public bool Enqueue(string instruction, int count, string name = null, string avatar = null, string viewerId = null)
        {
            int slot = ResolveSlot(instruction);
            if (count < 1 || slot < 0) return false;
            // Each copy gets its own cinematic ticket when dispatched.

#if UNITY_EDITOR
            LabAccepted[slot]+=count;
#endif
            Pending[slot] += count;
            LastAcceptedSlot = slot;
            int lane = ChannelOf(slot) == Channel.Cinema ? WakeSlot : slot == NightSlot ? DaySlot : slot;
            var pending = lanes[lane] ??= new IntakeLane(lane == WakeSlot);
            if (pending.Empty) ready.Enqueue(pending);
            var group = pending.Cinema?.Group(slot);
            var tail = group == null ? pending.Tail : group.Last?.Value;
            double arrived = Now;
            int combo = FlockCombo(slot, count, arrived, viewerId);
            // Merge only outstanding copies from an identified viewer.
            // Bubbles have a size cap.
            int cap = slot == BubbleSlot ? MaxBubbleCombo : int.MaxValue;
            if (!string.IsNullOrWhiteSpace(viewerId) && tail != null &&
                tail.VideoSource < 0 && tail.Slot == slot && tail.ViewerId == viewerId && tail.Name == name &&
                tail.Avatar == avatar && tail.Remaining <= cap - count && tail.Combo == combo)
            {
                tail.Remaining += count;
                LastBatchSize = tail.Remaining;
                return true;
            }
            LastBatchSize = count;
            var ticket = new Batch { Arrived = arrived, Slot = slot, Remaining = count, Combo = combo, Name = name, Avatar = avatar, ViewerId = viewerId };
            if (group != null) group.AddLast(ticket);
            else pending.Append(ticket);
            return true;
        }

        // An intro has a place in the same FIFO as L gifts but no additional score,
        // receipt or payment. A burst stays in one batch until there is staging space.
        internal void EnqueueIntros(int slot, int source, int copies, string name)
        {
            var pending = lanes[WakeSlot] ??= new IntakeLane(true);
            if (pending.Empty) ready.Enqueue(pending);
            pending.Cinema.Group(slot).AddLast(new Batch {
                Slot = slot, VideoSource = source, Remaining = copies, Name = name, Arrived = Now
            });
        }

        internal enum Pass { All, Cinema, Ordinary }
        internal bool HasPending => ready.Count > 0;
        internal bool HasCinema => lanes[WakeSlot] != null && !lanes[WakeSlot].Empty;

        public int Dispatch(int budget, Action<int> onGift)
        {
            return DispatchNamed(budget,(slot,name,url)=>onGift?.Invoke(slot));
        }

        public int DispatchNamed(int budget, Action<int,string,string> onGift) =>
            DispatchViewer(budget, (slot, name, avatar, _) => onGift?.Invoke(slot, name, avatar));

        // These shows can change the flock in the required direction. Keep the usual
        // price order within that subset, including conditional hits and catches.
        internal static int CounterShow(bool full, Func<int,bool> waiting)
        {
            int owner = full ? 19 : WakeSlot;
            int alternate = full ? 17 : ClawSlot;
            return waiting(owner) ? owner : waiting(alternate) ? alternate : -1;
        }

        internal int DispatchViewer(int budget, Action<int,string,string,string> onGift, Action<int,string,string> bubble = null,
            Action<int> pillow = null, int bananaBudget = int.MaxValue, Func<int,bool> canDispatch = null,
            int priorityShow = -1, Pass pass = Pass.All, Action<int,int,string> onIntro = null)
        {
            int processed = 0, blocked = 0;
            while (processed < budget && ready.Count > 0)
            {
                var pending = ready.Dequeue();
                // A full high-price staging buffer must not hide runnable lower-price shows.
                LinkedListNode<Batch> selected = null;
                Batch batch = null;
                if (pass != Pass.All && (pass == Pass.Cinema) != (pending.Cinema != null))
                {
                    ready.Enqueue(pending);
                    if (++blocked >= ready.Count) break;
                    continue;
                }
                if (pending.Cinema == null)
                {
                    int candidate = pending.Head.Slot;
                    if ((candidate != BananaSlot || bananaBudget > 0) && (canDispatch == null || canDispatch(candidate)))
                        batch = pending.Head;
                }
                else if (priorityShow >= 0 && Pending[priorityShow] > 0)
                {
                    // Owner shows share one price group. Take just the first matching
                    // ticket without reordering the other viewers or splitting batches.
                    var node = pending.Cinema.Group(priorityShow).First;
                    while (node != null && node.Value.Slot != priorityShow) node = node.Next;
                    if (node != null && (canDispatch == null || canDispatch(priorityShow))) selected = node;
                    priorityShow = -1;
                }
                for (int i = 0; pending.Cinema != null && selected == null && i < pending.Cinema.Groups.Count; i++)
                {
                    var head = pending.Cinema.Groups.Values[i].First;
                    if (head.Value.VideoSource >= 0 && onIntro == null) continue;
                    int candidate = head.Value.Slot;
                    if (canDispatch != null && !canDispatch(candidate)) continue;
                    selected = head;
                    break;
                }
                if (selected != null) batch = selected.Value;
                if (batch == null)
                {
                    ready.Enqueue(pending);
                    // A full rotation without progress must yield, even with several blocked lanes.
                    if (++blocked >= ready.Count) break;
                    continue;
                }
                int slot = batch.Slot;
                blocked = 0;
                if (slot == BananaSlot) bananaBudget--;
                double started = Now;
                LongestWait = Math.Max(LongestWait, started - batch.Arrived);

                bool groupPillows = slot == PillowSlot && pillow != null && batch.Remaining >= 10 &&
                    (!string.IsNullOrEmpty(batch.ViewerId) || !string.IsNullOrEmpty(batch.Name));
                bool groupBubbles = slot == BubbleSlot && bubble != null;
                int count = groupBubbles ? Math.Min(MaxBubbleCombo, batch.Remaining) : groupPillows ? batch.Remaining : 1;
                batch.Remaining -= count;
                if (batch.Remaining == 0)
                {
                    if (selected != null) pending.Cinema.Remove(selected, slot);
                    else pending.RemoveHead();
                }
                // Restore the rotation before callbacks, which can enqueue more gifts.
                if (!pending.Empty) ready.Enqueue(pending);
                if (batch.VideoSource >= 0)
                {
                    processed++;
                    onIntro(slot, batch.VideoSource, batch.Name);
                    continue;
                }
                Pending[slot] -= count;
                Counts[slot] += count;
                processed++;
                DispatchCombo = batch.Combo;
                if (groupPillows) pillow(count);
                else if (groupBubbles) bubble(count, batch.Name, batch.Avatar);
                else onGift?.Invoke(slot, batch.Name, batch.Avatar, batch.ViewerId);
                Dispatched?.Invoke(slot, count, (float)((started - batch.Arrived) * 1000), (float)((Now - started) * 1000));
            }
            return processed;
        }
    }
}
