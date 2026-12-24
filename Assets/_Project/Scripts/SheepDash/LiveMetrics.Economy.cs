using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ToyDash
{
    public sealed partial class SheepRound
    {
        // Observe only the direct score mutation, after the game applies floor/cap rules.
        internal bool ApplyGiftDelta(int slot, int delta, object tag = null)
        {
            int before = SheepCount;
            bool changed = ChangeSheep(delta);
            LiveMetrics.Current?.SheepChange(this, slot, SheepCount - before, tag);
            return changed;
        }
    }

    internal sealed partial class LiveMetrics
    {
        // Viewer keys and order references remain in this connection and never reach Row().
        private sealed class BuyerHistory
        {
            internal string viewer;
            internal long units, orders, streakUnits, streakRequests, remaining;
            internal double completed=-1, afterComplete=-1;
            internal double first, repeat = -1, shown = -1, afterShown = -1;
        }

        private sealed class Analysis
        {
            internal readonly Dictionary<string, BuyerHistory> buyers = new(StringComparer.Ordinal);
            internal readonly Dictionary<int,long> sizes = new();
            internal readonly Dictionary<(long units,long requests),long> streaks = new();
            internal long anonymous, received, consumed, gained, lost, hits, noChange;
            internal long responded, unanswered, censored;
            // Only the first copy of an independent order opens a response window.
            internal readonly Queue<(long offset,BuyerHistory buyer,bool first)> orders = new();
        }

        private readonly Dictionary<int,Analysis> analyses = new();
        private readonly Dictionary<string,long> spending = new(StringComparer.Ordinal);
        private readonly LinkedList<(int slot,int direction,BuyerHistory buyer,double at)> windows = new();
        private int outfit;
        private double contextAt;
        private (GameDifficulty difficulty,int outfit,string period,bool countdown,int goal,string stage,int attempt) context;
        private readonly Dictionary<(GameDifficulty difficulty,int outfit,string period,bool countdown,int goal,string stage,int attempt),double> exposure = new();
        private readonly Dictionary<((GameDifficulty difficulty,int outfit,string period,bool countdown,int goal,string stage,int attempt) state,
            int slot,int sheep),(long requests,long units)> receipts = new();

        private void ObserveContext(double now, bool flush = false)
        {
            if (!playing) return;
            var r = currentRound;
            var next = (roundDifficulty, outfit, r.Status == RoundStatus.Paused ? "paused" :
                r.Side == Polarity.Catch ? "day" : "night", r.SettlementRemaining > 0, SheepRound.MaxSheep,
                CountdownStage(r), countdownAttempt);
            if (!flush && next == context) return;
            if (context.period != null && now > contextAt)
            {
                exposure.TryGetValue(context, out double seconds);
                exposure[context] = seconds + now - contextAt;
            }
            contextAt = Math.Max(contextAt, now);
            context = next;
        }

        private void EndContext(double now)
        {
            ObserveContext(now, true);
            ResolveWindows(now, end:true);
        }

        internal void SheepChange(SheepRound round, int slot, int delta, object tag=null)
        {
            if (closed || !playing || round != currentRound || !analyses.TryGetValue(slot, out var a)) return;
            if (delta != 0) MarkChange(slot,tag);
            if (delta > 0) a.gained += delta;
            else if (delta < 0) a.lost -= delta;
            else a.noChange++;
            a.hits++;
        }

        private static void EndStreak(Analysis a, BuyerHistory b)
        {
            if (b.streakRequests == 0) return;
            var key = (b.streakUnits,b.streakRequests);
            a.streaks.TryGetValue(key, out long n);
            a.streaks[key] = n + 1;
            b.streakRequests = b.streakUnits = 0;
        }

        private void AnalyzeArrival(int slot, int count, double now, string viewer, int price, int previousSlot, bool continuation)
        {
            ObserveContext(now);
            var state = context;
            if (!playing) state = (default,-1,"outside",false,0,"outside",0);
            var key = (state,slot,playing ? currentRound.SheepCount : -1);
            receipts.TryGetValue(key, out var old);
            receipts[key] = (old.requests+1,old.units+count);

            if (!analyses.TryGetValue(slot,out var a)) analyses[slot] = a = new Analysis();
            a.sizes.TryGetValue(count,out long requestsOfSize);
            a.sizes[count] = requestsOfSize + 1;
            long offset = a.received;
            a.received += count;
            if (viewer == null) { a.anonymous += count; Paid(slot,count,null,null,false,(long)count*price,now); return; }

            spending.TryGetValue(viewer,out long spent);
            spending[viewer] = spent + (long)count * price;
            if (previousSlot >= 0 && !continuation)
            {
                var previous = analyses[previousSlot];
                EndStreak(previous,previous.buyers[viewer]);
            }
            if (!a.buyers.TryGetValue(viewer,out var b))
            {
                a.buyers[viewer] = b = new BuyerHistory { first = now, viewer = viewer };
            }
            Paid(slot,count,viewer,b,continuation,(long)count*price,now);
            b.units += count;
            b.streakRequests++;
            b.streakUnits += count;
            if (continuation) return;
            if (b.orders == 1) b.repeat = now;
            if (b.shown >= 0 && b.afterShown < 0) b.afterShown = now;
            a.orders.Enqueue((offset,b,b.orders++ == 0));
            if (playing) ResolveWindows(now, SheepHud.GiftDirection(slot), viewer, counter:slot);
        }

        private void ConsumeOrders(int slot, long n, double now, bool started)
        {
            if (n == 0 || !analyses.TryGetValue(slot,out var a)) return;
            a.consumed += n;
            while (a.orders.Count > 0 && a.orders.Peek().offset < a.consumed)
            {
                var order = a.orders.Dequeue();
                if (!started) continue;
                if (order.first) order.buyer.shown = now;
                if (playing) Trigger(slot,order.buyer,now);
                int direction = SheepHud.GiftDirection(slot);
                if (playing && direction != 0)
                    windows.AddLast((slot,direction,order.buyer,now));
            }
        }

        private void ResolveWindows(double now, int direction = 0, string viewer = null, bool end = false, int counter = -1)
        {
            for (var node = windows.First; node != null;)
            {
                var next = node.Next;
                var w = node.Value;
                var a = analyses[w.slot];
                if (now - w.at > 10) a.unanswered++;
                else if (direction == -w.direction && w.buyer.viewer != viewer)
                {
                    a.responded++;
                    var key = (w.slot,counter);
                    counters.TryGetValue(key,out long n);
                    counters[key]=n+1;
                }
                else if (end)
                {
                    if (now - w.at >= 10) a.unanswered++;
                    else a.censored++;
                }
                else if (direction == 0) break;
                else { node = next; continue; }
                windows.Remove(node);
                node = next;
            }
        }

        // Small batches keep the existing live_metrics schema and limit event count at shutdown.
        private readonly List<JRaw> analysisRows = new();
        private int analysisBytes;
        private void AddAnalysis(object value)
        {
            string json = JsonConvert.SerializeObject(value);
            int size = System.Text.Encoding.UTF8.GetByteCount(json) + 1;
            if (analysisBytes + size > 840) SendAnalysis();
            analysisRows.Add(new JRaw(json));
            analysisBytes += size;
        }

        private void SendAnalysis()
        {
            if (analysisRows.Count == 0) return;
            Row("gift_analysis",new { items = analysisRows });
            analysisRows.Clear();
            analysisBytes = 0;
        }

        private static string GiftName(int slot) => SheepHud.CatalogName(slot) ?? ToyGiftQueue.Effects[slot];

        private void FlushAnalysis(double now, bool final)
        {
            ObserveContext(now, true);
            ResolveWindows(now,end:final);
            FlushBehaviour(now,final);
            foreach (var (s,seconds) in exposure)
                AddAnalysis(new { metric="time", difficulty=s.difficulty.ToString(), s.outfit, s.period, s.countdown, s.goal, s.stage, s.attempt, seconds });
            exposure.Clear();
            foreach (var (key,value) in receipts)
            {
                var s = key.state;
                AddAnalysis(new { metric="income", gift_name=GiftName(key.slot),
                    difficulty=s.period == "outside" ? null : s.difficulty.ToString(),
                    s.outfit, s.period, s.countdown, s.goal, s.stage, s.attempt, direction=SheepHud.GiftDirection(key.slot),
                    key.sheep, value.requests, value.units,
                    coins=value.units*SheepHud.GiftPrice(key.slot) });
            }
            receipts.Clear();
            foreach (var (slot,a) in analyses)
            {
                string gift_name = GiftName(slot);
                if (a.hits + a.responded + a.unanswered + a.censored > 0)
                    AddAnalysis(new { metric="effect", gift_name, a.gained, a.lost, a.hits, zero_delta=a.noChange,
                        a.responded, a.unanswered, a.censored });
                a.hits = a.noChange = a.gained = a.lost = a.responded = a.unanswered = a.censored = 0;
                foreach (var (units,requests) in a.sizes)
                    AddAnalysis(new { metric="request", gift_name, units, requests });
                a.sizes.Clear();
                if (final) SummarizeBuyers(slot,a,now);
                foreach (var (size,orders) in a.streaks)
                    AddAnalysis(new { metric="order", gift_name, size.units, size.requests, orders });
                a.streaks.Clear();
            }
            SendAnalysis();
        }

        private static string Tier(long coins) => coins == 0 ? "unpriced" : coins < 10 ? "1-9" : coins < 100 ? "10-99" :
            coins < 500 ? "100-499" : coins < 1000 ? "500-999" : coins < 3000 ? "1000-2999" : "3000+";

        private static string Delay(double seconds) => seconds < 1 ? "0-1" : seconds < 3 ? "1-3" :
            seconds < 10 ? "3-10" : seconds < 30 ? "10-30" : seconds < 60 ? "30-60" :
            seconds < 120 ? "60-120" : seconds < 300 ? "120-300" : "300+";

        private void SummarizeBuyers(int slot, Analysis a, double now)
        {
            string gift_name = GiftName(slot);
            var tiers = new Dictionary<string,(long buyers,long units,long orders,long repeats)>();
            var intervals = new Dictionary<string,(long buyers,double seconds)>();
            var waits = new Dictionary<string,(long buyers,long repeats,long before,long after,long eligible,long within60)>();
            long top1=0, second=0, third=0;
            foreach (var (viewer,b) in a.buyers)
            {
                EndStreak(a,b);
                if (b.units > top1) { third=second; second=top1; top1=b.units; }
                else if (b.units > second) { third=second; second=b.units; }
                else if (b.units > third) third=b.units;
                string tier = Tier(spending[viewer]);
                tiers.TryGetValue(tier,out var t);
                long repeat = b.repeat >= 0 ? 1 : 0;
                tiers[tier] = (t.buyers+1,t.units+b.units,t.orders+b.orders,t.repeats+repeat);
                if (b.repeat >= 0)
                {
                    double dt = b.repeat - b.first;
                    string band = Delay(dt);
                    intervals.TryGetValue(band,out var i);
                    intervals[band] = (i.buyers+1,i.seconds+dt);
                }
                string wait = b.shown < 0 ? "not_started" : Delay(b.shown-b.first);
                waits.TryGetValue(wait,out var w);
                bool eligible = b.shown >= 0 && now-b.shown >= 60;
                waits[wait] = (w.buyers+1,w.repeats+repeat,
                    w.before + (b.repeat >= 0 && (b.shown < 0 || b.repeat < b.shown) ? 1 : 0),
                    w.after + (b.afterShown >= 0 ? 1 : 0),w.eligible+(eligible ? 1 : 0),
                    w.within60 + (eligible && b.afterShown >= 0 && b.afterShown-b.shown <= 60 ? 1 : 0));
            }
            AddAnalysis(new { metric="concentration", gift_name, buyers=a.buyers.Count, units=a.received,
                unknown=a.anonymous, top1, top3=top1+second+third, price=SheepHud.GiftPrice(slot) });
            foreach (var (tier,t) in tiers)
                AddAnalysis(new { metric="tier", gift_name, tier, t.buyers,t.units,t.orders,t.repeats, coins=t.units*SheepHud.GiftPrice(slot) });
            foreach (var (band,i) in intervals)
                AddAnalysis(new { metric="interval", gift_name, band, i.buyers, i.seconds });
            foreach (var (band,w) in waits)
                AddAnalysis(new { metric="wait", gift_name, band, w.buyers,w.repeats, before_start=w.before,
                    after_start=w.after, eligible_60=w.eligible, repeat_60=w.within60 });
        }
    }
}
