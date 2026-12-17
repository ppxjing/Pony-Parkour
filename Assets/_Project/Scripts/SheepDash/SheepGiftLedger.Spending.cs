using System;
using System.Collections.Generic;

namespace ToyDash
{
    public enum GiftCategory { Purify, Darken, Common, Both }

    public sealed partial class SheepGiftLedger
    {
        // Apply / TopThree remain the legacy gameplay test API. Only accepted paid events enter here.
        internal sealed class ViewerStats
        {
            public string Name, Avatar;
            public long P, D, Total;
            public readonly long[] Reached = new long[3];
            public long Score(int board) => board == 0 ? P : board == 1 ? D : Total;
        }

        private readonly Dictionary<string, ViewerStats> viewers = new(StringComparer.Ordinal);
        private readonly string[,] leaders = new string[3,3];
        private long order;
        public long Unattributed { get; private set; }
        public long TotalCoins { get; private set; }

        internal ViewerStats Leader(int board, int row, out string id)
        {
            id = leaders[board,row];
            return id == null ? null : viewers[id];
        }

        internal void Credit(string id, string name, string avatar, GiftCategory category, bool push, long coins)
        {
            if (coins <= 0) return;
            TotalCoins = checked(TotalCoins + coins);
            if (string.IsNullOrWhiteSpace(id)) { Unattributed += coins; return; }
            if (!viewers.TryGetValue(id, out var v)) viewers.Add(id, v = new ViewerStats());
            string display = string.IsNullOrWhiteSpace(name) ? v.Name ?? "Viewer" : name;
            bool changed = display != v.Name || (!string.IsNullOrEmpty(avatar) && avatar != v.Avatar);
            v.Name = display;
            if (!string.IsNullOrEmpty(avatar)) v.Avatar = avatar;
            // Side rankings count only push gifts. Overall spending includes every purchase.
            v.Total += coins;
            bool purify = push && (category is GiftCategory.Purify or GiftCategory.Both);
            bool darken = push && (category is GiftCategory.Darken or GiftCategory.Both);
            if (purify) v.P += coins;
            if (darken) v.D += coins;
            // Keep neutral spending for the total, but require a side gift to qualify for MVP.
            if (category == GiftCategory.Common && v.Reached[2] == 0) return;
            order++;
            bool dirty = false;
            for (int b=0; b<3; b++)
            {
                bool affected = b == 0 ? purify : b == 1 ? darken : true;
                if (affected) v.Reached[b] = order;
                // Scores only increase. Remove the previous position before reinserting.
                for (int i=0; i<3; i++)
                {
                    if (leaders[b,i] != id) continue;
                    dirty |= changed && b < 2;
                    if (affected)
                    {
                        for (int j=i; j<2; j++) leaders[b,j] = leaders[b,j+1];
                        leaders[b,2] = null;
                    }
                    break;
                }
                if (!affected) continue;
                for (int i=0; i<3; i++)
                {
                    var other = Leader(b,i,out string key);
                    if (other != null)
                    {
                        int cmp = v.Score(b).CompareTo(other.Score(b));
                        if (cmp == 0) cmp = other.Reached[b].CompareTo(v.Reached[b]);
                        if (cmp == 0) cmp = string.CompareOrdinal(key,id);
                        if (cmp < 0) continue;
                    }
                    for (int j=2; j>i; j--) leaders[b,j] = leaders[b,j-1];
                    leaders[b,i] = id;
                    dirty |= b < 2;
                    break;
                }
            }
            if (dirty) Version++;
        }

        public GiftRank[] OverallTopThree()
        {
            var result = new List<GiftRank>(3);
            for (int i=0; i<3; i++)
            {
                var v = Leader(2,i,out _);
                if (v != null) result.Add(new GiftRank(v.Name,v.Score(2),v.Reached[2]));
            }
            return result.ToArray();
        }

        private void ResetSpending()
        {
            viewers.Clear();
            Array.Clear(leaders,0,leaders.Length);
            order = TotalCoins = Unattributed = 0;
        }
    }
}
