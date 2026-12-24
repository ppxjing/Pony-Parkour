using System;
using System.Collections.Generic;

namespace ToyDash
{
    internal sealed partial class LiveMetrics
    {
        // A single visual can serve several copies. Correlate out-of-order callbacks by
        // the actual effect object, never by a viewer's nickname or a global time guess.
        private sealed class Delivery
        {
            internal object tag;
            internal BuyerHistory first;
            internal long count;
            internal bool changed, grouped;
        }
        private sealed class Outcomes
        {
            internal readonly Queue<(long end,BuyerHistory first)> pending = new();
            internal readonly List<Delivery> live = new();
            internal long finished, cancelled, overwritten, failed, changed, unchanged, grouped, other;
        }
        private readonly Dictionary<int,Outcomes> outcomes = new();
        private readonly Dictionary<(int source,int counter),long> counters = new();
        private readonly Dictionary<string,(int side,double time)> commenters = new(StringComparer.Ordinal);
        private readonly Dictionary<(int side,int slot),(int users,double seconds)> conversions = new();
        private readonly Dictionary<(int board,string viewer),(int source,double time)> challenges = new();
        private readonly Dictionary<(int board,int source,int reply),int> ranks = new();
        private readonly Queue<(double time,string viewer,long coins)> recentPaid = new();
        private readonly Dictionary<string,long> rolling = new(StringComparer.Ordinal);
        private long rollingCoins;
        private sealed class Follow
        {
            internal double at;
            internal string viewer;
            internal int slot;
            internal long before, after;
        }
        private Follow follow;
        private readonly Dictionary<int,(long windows,long before,long after,long positive,long partial)> follows = new();

        private void MatchCopies(int slot, long count, object tag, bool started)
        {
            if (count == 0) return;
            var o = outcomes[slot];
            long offset = analyses[slot].consumed;
            if (!started) o.failed += count;
            bool grouped=count>1;
            while (count > 0)
            {
                var batch = o.pending.Peek();
                long n = Math.Min(count,batch.end-offset);
                if (started) o.live.Add(new Delivery { tag=tag, first=batch.first, count=n,
                    grouped = grouped });
                offset += n;
                count -= n;
                if (offset == batch.end) o.pending.Dequeue();
            }
        }

        private void MarkChange(int slot, object tag)
        {
            if (!outcomes.TryGetValue(slot,out var o)) return;
            foreach (var d in o.live)
                if (ReferenceEquals(d.tag,tag)) d.changed = true;
        }

        private long FinishCopies(int slot,long count,object tag,bool interrupted,bool replaced,double now)
        {
            if (!outcomes.TryGetValue(slot,out var o)) return 0;
            long used=0;
            for (int i=0; i<o.live.Count && used<count;)
            {
                var d=o.live[i];
                if (tag != null && !ReferenceEquals(tag,d.tag)) { i++; continue; }
                long n=Math.Min(count-used,d.count);
                if (replaced) o.overwritten+=n;
                else if (interrupted) o.cancelled+=n;
                else
                {
                    o.finished+=n;
                    if (Math.Abs(SheepHud.GiftDirection(slot))!=1) o.other+=n;
                    else if (!d.changed) o.unchanged+=n;
                    else if (d.grouped) o.grouped+=n;
                    else o.changed+=n;
                    if (d.first!=null && (d.first.remaining-=n)==0) d.first.completed=now;
                }
                used+=n;
                d.count-=n;
                if (d.count==0) o.live.RemoveAt(i); else i++;
            }
            return used;
        }

        // Rank data is sampled from the same two top-three boards visible in gameplay.
        internal void RankCredit(SheepGiftLedger ledger,int slot,string id,GiftCategory category,long amount,double now)
        {
            if (!playing || string.IsNullOrWhiteSpace(id)) return;
            int board=category==GiftCategory.AddSheep ? 0 : category==GiftCategory.RemoveSheep ? 1 : -1;
            if (board<0) return;
            long before=ledger.ViewerScore(id,board);
            for (int row=0;row<3;row++)
            {
                var other=ledger.Leader(board,row,out var displaced);
                if (other==null || displaced==id || other.Score(board)<before || other.Score(board)>=before+amount) continue;
                // A tie belongs to the earlier arrival. Only viewers ahead of the sender drop.
                if (other.Score(board)==before && ledger.ViewerAhead(id,board,row)) continue;
                var key=(board,displaced);
                if (challenges.TryGetValue(key,out var prior))
                    RecordRank(board,prior.source,now-prior.time>30 ? -1 : -2);
                challenges[key]=(slot,now);
            }
        }
        private void RecordRank(int board,int source,int reply)
        {
            var key=(board,source,reply);
            ranks.TryGetValue(key,out int n);
            ranks[key]=n+1;
        }

        private void PruneBaseline(double now)
        {
            while (recentPaid.Count>0 && recentPaid.Peek().time<now-10)
            {
                var p=recentPaid.Dequeue();
                rollingCoins-=p.coins;
                if ((rolling[p.viewer]-=p.coins)==0) rolling.Remove(p.viewer);
            }
        }
        private void ResolveFollow(double now,bool end=false)
        {
            if (follow==null || (!end && now-follow.at<=10)) return;
            follows.TryGetValue(follow.slot,out var f);
            if (now-follow.at<10) f.partial++;
            else
            {
                f.windows++;
                f.before+=follow.before;
                f.after+=follow.after;
                if (follow.after>0) f.positive++;
            }
            follows[follow.slot]=f;
            follow=null;
        }
        private void Trigger(int slot,BuyerHistory buyer,double now)
        {
            ResolveFollow(now);
            if (follow!=null || now-roundStart<10) return;
            PruneBaseline(now);
            rolling.TryGetValue(buyer.viewer,out long own);
            follow=new Follow { at=now, slot=slot, viewer=buyer.viewer, before=rollingCoins-own };
        }

        private void Paid(int slot,int count,string viewer,BuyerHistory b,bool continuation,long amount,double now)
        {
            if (!outcomes.TryGetValue(slot,out var o)) outcomes[slot]=o=new Outcomes();
            bool first=b!=null && (b.orders==0 || (continuation && b.orders==1));
            if (first) { b.remaining+=count; b.completed=-1; }
            else if (b!=null && !continuation && b.completed>=0 && b.afterComplete<0) b.afterComplete=now;
            o.pending.Enqueue((analyses[slot].received,first ? b : null));
            if (viewer!=null && !lastGift.ContainsKey(viewer) && commenters.TryGetValue(viewer,out var c))
            {
                var key=(c.side,slot);
                conversions.TryGetValue(key,out var stat);
                conversions[key]=(stat.users+1,stat.seconds+Math.Max(0,now-c.time));
            }
            ConnectionGap(now,false);
            lastConnectionGift=now;
            if (!playing) return;
            Pace(now);
            Gap(false);
            lastPaid=activeSeconds;
            roundPaid+=amount;
            var segment=Segment(slot);
            segment.coins+=amount;
            segment.units+=count;
            if (viewer==null) return;
            segment.viewers.Add(viewer);
            if (!continuation && b.orders>0) segment.repeat.Add(viewer);
            ResolveFollow(now);
            if (follow!=null && follow.viewer!=viewer) follow.after+=amount;
            PruneBaseline(now);
            rolling.TryGetValue(viewer,out long prev);
            rolling[viewer]=prev+amount;
            recentPaid.Enqueue((now,viewer,amount));
            rollingCoins+=amount;
            if (continuation) return;
            for (int board=0;board<2;board++)
                if (challenges.Remove((board,viewer),out var ch))
                    RecordRank(board,ch.source,now-ch.time<=30 ? slot : -1);
        }

        private sealed class Period
        {
            internal long units, coins;
            internal readonly HashSet<string> viewers=new(), repeat=new();
        }
        private readonly Dictionary<(int minute,int breaks,int slot),Period> periods=new();
        private readonly Dictionary<(int minute,int breaks),double> elapsedByBand=new();
        private readonly Dictionary<int,(long gaps,long paid,long ended)> silence=new();
        private double activeSeconds,lastPaid,paceAt,previousCountdown,firstBreak=-1;
        private long roundPaid,coinsBeforeBreak;
        private int breaks;
        private bool pacePaused;
        private static readonly int[] cuts={0,5,10,20,30,45,60,90};
        private int MinuteBand()
        {
            int i=0;
            while(i+1<cuts.Length && activeSeconds>=60*cuts[i+1]) i++;
            return i;
        }
        private Period Segment(int slot)
        {
            var key=(cuts[MinuteBand()],Math.Min(3,breaks),slot);
            if (!periods.TryGetValue(key,out var p)) periods[key]=p=new Period();
            return p;
        }
        private void Pace(double now)
        {
            if (!playing) return;
            double dt=pacePaused ? 0 : Math.Max(0,now-paceAt);
            paceAt=Math.Max(now,paceAt);
            pacePaused=currentRound.Status==RoundStatus.Paused;
            while(dt>0)
            {
                int i=MinuteBand();
                double step=i+1==cuts.Length ? dt : Math.Min(dt,60*cuts[i+1]-activeSeconds);
                var key=(cuts[i],Math.Min(breaks,3));
                elapsedByBand.TryGetValue(key,out double sec);
                elapsedByBand[key]=sec+step;
                activeSeconds+=step;
                dt-=step;
            }
            double left=currentRound.SettlementRemaining;
            if (previousCountdown>0 && (left==0 && !currentRound.IsComplete || left>previousCountdown+.0001))
            {
                if (breaks++==0) { firstBreak=activeSeconds; coinsBeforeBreak=roundPaid; }
            }
            previousCountdown=left;
        }
        private static int QuietBand(double dt) =>
            dt>=600 ? 600 : dt>=300 ? 300 : dt>=120 ? 120 : dt>=60 ? 60 : dt>=30 ? 30 : 0;
        private double lastConnectionGift=-1;
        private readonly Dictionary<int,(long gifts,long exits)> connectionGaps=new();
        private void ConnectionGap(double now,bool end)
        {
            int band=QuietBand(now-(lastConnectionGift<0?connectedAt:lastConnectionGift));
            connectionGaps.TryGetValue(band,out var g);
            connectionGaps[band]=(g.gifts+(end?0:1),g.exits+(end?1:0));
        }
        private void Gap(bool end)
        {
            int band=QuietBand(activeSeconds-lastPaid);
            silence.TryGetValue(band,out var g);
            silence[band]=(g.gaps+1,g.paid+(end?0:1),g.ended+(end?1:0));
        }
        private void EndBehaviour(double now,string result)
        {
            Pace(now);
            Gap(true);
            foreach(var (key,p) in periods)
                AddAnalysis(new {metric="pace",gift_name=GiftName(key.slot),key.minute,key.breaks,p.units,p.coins,
                    buyers=p.viewers.Count,repeat=p.repeat.Count});
            foreach(var (key,seconds) in elapsedByBand)
                AddAnalysis(new {metric="pace_time",key.minute,key.breaks,seconds});
            foreach(var (band,g) in silence)
                AddAnalysis(new {metric="silence",band,g.gaps,g.paid,g.ended});
            AddAnalysis(new {metric="round_exit",result,breaks,active_s=activeSeconds,minute=cuts[MinuteBand()],
                quiet_s=activeSeconds-lastPaid,after_break_s=firstBreak<0?0:activeSeconds-firstBreak,
                after_break_coins=firstBreak<0?0:roundPaid-coinsBeforeBreak,round_coins=roundPaid});
            periods.Clear(); elapsedByBand.Clear(); silence.Clear();
            activeSeconds=lastPaid=previousCountdown=0;
            breaks=0; firstBreak=-1; roundPaid=coinsBeforeBreak=0; pacePaused=false;
            ResolveFollow(now,true);
            rolling.Clear(); rollingCoins=0; recentPaid.Clear();
            foreach(var (key,ch) in challenges) RecordRank(key.board,ch.source,now-ch.time>=30?-1:-2);
            challenges.Clear();
        }

        private double clicked=-1,loading=-1,pageAt;
        private int attempts,loadFailures;
        internal void Funnel(string stage,double now)
        {
            if (!connected || closed) return;
            if (stage=="start_failed" && loadFailures>0 && loading<0 && clicked<0) return;
            if (stage=="start_click") clicked=now;
            if (stage is "map_confirm" or "load_start") { loading=now; attempts++; }
            if (stage=="missing_scene" || stage=="start_failed" || stage=="abandoned") loadFailures++;
            Row("funnel",new {stage,screen,connected_s=now-connectedAt,
                click_s=clicked<0?(double?)null:now-clicked, load_s=loading<0?(double?)null:now-loading});
            if (stage is "started" or "missing_scene" or "start_failed" or "abandoned" or "map_back") clicked=loading=-1;
        }
        private void FlushBehaviour(double now,bool final)
        {
            ResolveFollow(now);
            foreach(var (k,n) in counters)
                AddAnalysis(new {metric="counter",gift_name=GiftName(k.source),reply=GiftName(k.counter),n});
            counters.Clear();
            foreach(var (k,n) in ranks)
                AddAnalysis(new {metric="rank",gift_name=GiftName(k.source),k.board,
                    reply=k.reply>=0?GiftName(k.reply):null,outcome=k.reply>=0?"replied":k.reply==-1?"silent":"censored",n});
            ranks.Clear();
            foreach(var (slot,f) in follows)
                AddAnalysis(new {metric="follow",gift_name=GiftName(slot),f.windows,f.before,f.after,f.positive,censored=f.partial});
            follows.Clear();
            if (!final) return;
            if (connected) ConnectionGap(now,true);
            foreach(var (band,g) in connectionGaps)
                AddAnalysis(new { metric="connection_gap",band,g.gifts,g.exits });
            foreach(var (k,c) in conversions)
                AddAnalysis(new {metric="conversion",gift_name=GiftName(k.slot),k.side,c.users,c.seconds});
            int catchEligible=0,runEligible=0,addEligible=0;
            foreach (var c in commenters.Values)
                if(c.side>0) catchEligible++; else if(c.side<0) runEligible++; else addEligible++;
            AddAnalysis(new {metric="commenters",catchEligible,runEligible,addEligible});
            long checkUnits=0,checkCoins=0,unbalanced=0;
            foreach(var (slot,o) in outcomes)
            {
                var a=analyses[slot];
                var g=gifts[slot];
                checkUnits+=a.received;
                checkCoins+=a.received*SheepHud.GiftPrice(slot);
                long doneBuyers=0,repurchased=0,observed=0,repeat60=0;
                foreach(var b in a.buyers.Values)
                {
                    if(b.completed<0) continue;
                    doneBuyers++;
                    if(b.afterComplete>=0) repurchased++;
                    if(now-b.completed<60) continue;
                    observed++;
                    if(b.afterComplete>=0 && b.afterComplete-b.completed<=60) repeat60++;
                }
                long diff=a.received-(g.pending+g.active+o.finished+o.failed+o.cancelled+o.overwritten);
                if(diff!=0 || o.finished!=o.changed+o.unchanged+o.grouped+o.other) unbalanced++;
                AddAnalysis(new {metric="delivery",gift_name=GiftName(slot),units=a.received,g.pending,g.active,
                    o.finished,o.cancelled,o.overwritten,o.failed,o.changed,o.unchanged,o.grouped,o.other,
                    doneBuyers,repurchased,observed,repeat60,diff});
            }
            AddAnalysis(new {metric="audit",copies,coins,checkUnits,checkCoins,unbalanced,attempts,loadFailures,
                dropped=lostRows,serialization_errors=emitErrors,duplicate_requests=repeatRequests,
                rejected_units=rejectedUnits,request_units=requestUnits,unpriced,missingSender});
        }
        private long lostRows,emitErrors,repeatRequests,requestUnits,rejectedUnits;
        internal void LostRow() => lostRows++;
    }
}
