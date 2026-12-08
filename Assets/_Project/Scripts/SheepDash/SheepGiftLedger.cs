using System;
using System.Collections.Generic;
using System.Linq;

namespace ToyDash
{
    public readonly struct GiftRank
    {
        public readonly string Name;
        public readonly long Contribution;
        internal readonly long Sequence;

        internal GiftRank(string name, long contribution, long sequence)
        {
            Name = name;
            Contribution = contribution;
            Sequence = sequence;
        }
    }

    public sealed class SheepGiftLedger
    {
        private readonly HashSet<string> appliedEvents = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, GiftRank> catchRanks = new Dictionary<string, GiftRank>(StringComparer.Ordinal);
        private readonly Dictionary<string, GiftRank> chaseRanks = new Dictionary<string, GiftRank>(StringComparer.Ordinal);
        private long sequence;
        public int Version { get; private set; }

        public bool Apply(SheepRound round, string eventId, string senderId, string displayName,
            Polarity side, int contribution)
        {
            if (string.IsNullOrEmpty(eventId) || string.IsNullOrEmpty(senderId) ||
                appliedEvents.Contains(eventId) || !round.ApplyGift(side, contribution))
                return false;

            appliedEvents.Add(eventId);
            RecordContribution(senderId, displayName, side, contribution);
            return true;
        }

        internal void RecordContribution(string senderId, string displayName, Polarity side, int contribution)
        {
            if (contribution <= 0 || string.IsNullOrWhiteSpace(senderId)) return;
            Version++;
            var ranks = side == Polarity.Catch ? catchRanks : chaseRanks;
            ranks.TryGetValue(senderId, out GiftRank oldRank);
            var name = string.IsNullOrWhiteSpace(displayName) ? senderId : displayName;
            ranks[senderId] = new GiftRank(name, oldRank.Contribution + contribution, ++sequence);
        }

        public GiftRank[] TopThree(Polarity side)
        {
            var ranks = side == Polarity.Catch ? catchRanks : chaseRanks;
            return ranks.Values.OrderByDescending(rank => rank.Contribution)
                .ThenBy(rank => rank.Sequence).Take(3).ToArray();
        }

        public GiftRank[] OverallTopThree()
        {
            return catchRanks.Keys.Union(chaseRanks.Keys, StringComparer.Ordinal)
                .Select(sender =>
                {
                    catchRanks.TryGetValue(sender, out GiftRank positive);
                    chaseRanks.TryGetValue(sender, out GiftRank negative);
                    GiftRank latest = positive.Sequence > negative.Sequence ? positive : negative;
                    return new GiftRank(latest.Name, positive.Contribution + negative.Contribution, latest.Sequence);
                })
                .OrderByDescending(rank => rank.Contribution).ThenBy(rank => rank.Sequence).Take(3).ToArray();
        }

        public void Reset()
        {
            appliedEvents.Clear();
            catchRanks.Clear();
            chaseRanks.Clear();
            sequence = 0;
            Version++;
        }
    }
}


