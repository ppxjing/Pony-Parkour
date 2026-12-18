using System;
using System.Collections.Generic;
using System.Linq;
using ToyDash;
using UnityEngine;

internal static class SheepLabChecks
{
    internal static IEnumerator<string> GiftMix(SheepArena a, SheepHud h)
    {
        int total = 0, failures = 0;
        foreach (var test in new (string name, int mask, int bubbles, int[] slots)[] {
            ("stationaryParcels", 4, 0, new[]{23,23,23}),
            ("field", 7, 0, new[]{17,21,23}),
            ("deep", 12, 50, new[]{3,23}),
            ("deepField", 15, 50, new[]{17,21,23,3}),
            ("flight", 15, 10, new[]{17,21,23,3}),
            ("team", 895, 1, new[]{17,21,23,9,13,3,20,1,4}),
            ("palm", 135, 0, new[]{17,21,23,26}),
            ("palmBubble", 136, 10, new[]{3,26,26,26,26,26,26,26,26}),
            ("score", 7, 0, new[]{17,21,23,2,7,8,14}),
            ("burst", 7, 0, new[]{17,17,17,21,21,23,23,23,9,13}),
            ("duel", 7, 0, new[]{22,17,21,23})
        })
        {
            h.LabRestart();
            while (a.WildCount < 10) yield return "Starting " + test.name;
            var expected = new int[ToyGiftQueue.Commands.Length];
            void Give(int slot)
            {
                int n = slot == 3 ? test.bubbles : 1;
                if (!h.ReceiveLiveGift(ToyGiftQueue.Commands[slot], n, "QA " + slot, null, "mix" + slot))
                    throw new Exception("Rejected " + slot);
                expected[slot] += n;
                total += n;
            }
            // Short effects must join a running train, including on a cold resource cache.
            foreach (int slot in test.slots) if (slot == 17 || slot == 22) Give(slot);
            float start = Time.time, x = a.LabPlayerX;
            bool injected = false, hit = false, overlap = false, duel = false;
            int peak = 0, seen = 0, trains = 0;
            float moved = 0;
            string problem = null;
            while (true)
            {
                if (a.Round.IsComplete) { problem = "round ended"; break; }
                int mask = a.LabMixMask;
                duel |= a.LabDuel;
                if (!injected && (expected[17] == 0 || (mask & 2) != 0))
                {
                    foreach (int slot in test.slots) if (slot != 17 && slot != 22) Give(slot);
                    injected = true;
                }
                if (!SheepHud.CinematicPlaying)
                {
                    problem ??= a.LabMixIssue();
                    trains = Math.Max(trains, a.LabTrainCount);
                    moved = Mathf.Max(moved, Mathf.Abs(a.LabPlayerX - x));
                    hit |= a.LabTrainHit;
                    seen |= mask;
                    if ((mask & 7) == 7) peak |= mask;
                    overlap |= (mask & test.mask) == test.mask;
                }
                bool done = injected && !a.LabFieldBusy && !a.LabDuel && (mask & 248) == 0;
                foreach (int slot in test.slots) done &= h.LabDone(slot) == expected[slot];
                if (done || Time.time - start > 48) break;
                yield return "Mix " + test.name;
            }
            foreach (int slot in test.slots)
                if (h.LabDone(slot) != expected[slot] || h.LabAccepted(slot) != expected[slot])
                    problem += $" slot={slot} done={h.LabDone(slot)}/{expected[slot]} blocked={h.LabBlocked(slot)}";
            if (!injected || h.LabWaiting != 0 || a.LabFieldBusy || !overlap || (expected[22] > 0 && !duel))
                problem += " incomplete/overlap";
            if (a.LabBoxesSent != expected[23] || a.LabEmptyBoxes != 0) problem += " missing or empty box";
            if (test.name == "stationaryParcels" && a.LabMaxParcels != 3)
                problem += " three parcels did not overlap";
            if (problem != null) failures++;
            Debug.Log($"MIX {test.name} elapsed={Time.time-start:F1} overlap={overlap} seen={seen} withField={peak} packed={a.LabPacked} sent={a.LabBoxesSent} empty={a.LabEmptyBoxes} maxTrains={trains} maxBoxes={a.LabMaxParcels} trainHit={hit} dx={moved:F1} waiting={h.LabWaiting} issue={problem ?? "none"}");
        }
        Debug.Log($"MIX total={total} failures={failures}");
        if (failures > 0) throw new Exception("Gift mix failed");
    }

    internal static IEnumerator<string> FieldParallel(SheepArena arena, SheepHud hud)
    {
        hud.LabRestart();
        while (arena.WildCount < 10) yield return "Waiting for flock";
        const int burst = 2;
        void Give(int slot, int count = 1)
        {
            if (!hud.ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, "Field QA", null))
                throw new Exception("Rejected gift " + slot);
        }
        void Field() { Give(17); Give(21); Give(23); }
        Field();
        while (!arena.LabFieldOverlap) yield return "Waiting for train + dryer + parcel";
        float x = arena.LabPlayerX;
        Give(19);
        while (!arena.LabPremium) yield return "Waiting for field to clear before foot";
        Debug.Log($"FIELD overlap=true playerDeltaX={arena.LabPlayerX-x:F2}");
        if (hud.LabDone(21) != 1) throw new Exception("Dryer interrupted");
        int batches = 1;
        foreach (int premium in new[] { 19, 24, 25 })
        {
            if (premium != 19) Give(premium);
            while (!arena.LabPremium) yield return "Waiting for exclusive " + premium;
            Field();
            Give(7, burst);
            Give(8, burst);
            while (arena.LabPremium)
            {
                if (arena.LabFieldBusy || hud.LabDispatched(7) > burst * (batches - 1) ||
                    hud.LabDispatched(8) > burst * (batches - 1) ||
                    hud.LabDone(17) != batches || hud.LabDone(23) != batches)
                    throw new Exception("Field gift interrupted " + premium);
                yield return "Protected " + premium;
            }
            if (hud.LabDone(premium) != 1) throw new Exception("Missing settlement " + premium);
            batches++;
            while (arena.LabFieldBusy || hud.LabDone(7) < burst * (batches - 1) ||
                hud.LabDone(8) < burst * (batches - 1) ||
                hud.LabDone(17) < batches || hud.LabDone(21) < batches || hud.LabDone(23) < batches)
                yield return "Resuming after " + premium;
            Debug.Log($"FIELD protected={premium} train={hud.LabDone(17)} dryer={hud.LabDone(21)} parcel={hud.LabDone(23)} light={hud.LabDone(7)} dark={hud.LabDone(8)} waiting={hud.LabWaiting}");
        }
        foreach (int slot in new[] { 17, 21, 23, 19, 24, 25, 7, 8 })
            if (hud.LabDone(slot) != hud.LabAccepted(slot)) throw new Exception("Count mismatch " + slot);
    }

    internal static IEnumerator<string> Stress(SheepArena arena, SheepHud hud, int mode, Action<string> log, int comparisonSlots = 0)
    {
        hud.LabRestart();
        int seconds = mode == 5 ? 300 : mode == 3 ? 1 : 30;
        int rate = mode switch { 0 => 5, 1 => 50, 2 => 200, 3 => 1000, 4 => 100, _ => 10 };
        var available = new List<int>();
        for (int i=0; i<ToyGiftQueue.Commands.Length && (comparisonSlots<=0 || i<comparisonSlots); i++)
            if (!SheepHud.EffectsUnsupported(i)) available.Add(i);
        int[] common = { 1, 2, 3, 4, 7, 8, 9, 13, 14, 20, 21, 22, 23 };
        int sent = 0, frames = 0, lastReport = -1;
        double start = Time.realtimeSinceStartupAsDouble;
        string report = "开始发礼";
        while (true)
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - start;
            if (arena.Round.IsComplete && !SheepHud.CinematicPlaying) hud.NextRound();
            int target = mode == 3 ? 1000 : Math.Min(rate * seconds, (int)(elapsed * rate));
            for (int budget = 256; sent < target && budget-- > 0;)
            {
                int slot = mode switch
                {
                    3 => 1, 4 => 7 + sent % 2,
                    5 => available[sent % available.Count],
                    _ => common[sent % common.Length]
                };
                int count = mode == 3 ? 1000 : 1;
                string user = "Lab" + (sent % 37);
                if (!hud.ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, user, null, user, paid:true))
                    throw new InvalidOperationException("压测指令被拒绝 " + slot);
                sent += count;
            }
            frames++;
            bool finished = elapsed >= seconds && sent == rate * seconds;
            if ((int)elapsed != lastReport || finished)
            {
                long accepted=0, dispatched=0, done=0, skipped=0;
                for (int i=0; i<ToyGiftQueue.Commands.Length; i++)
                {
                    accepted+=hud.LabAccepted(i);
                    dispatched+=hud.LabDispatched(i);
                    done+=hud.LabDone(i);
                    skipped+=hud.LabSkipped(i);
                }
                if (accepted != sent || accepted != dispatched + hud.LabWaiting || skipped != 0)
                    throw new InvalidOperationException($"数量不一致 发送 {sent} 接收 {accepted} 分发 {dispatched} 跳过 {skipped}");
                report=$"{elapsed:F0}s 接收 {accepted} 分发 {dispatched} 生效 {done} 待生效 {accepted-done} 重试 {hud.LabRetries} 最长分发等待 {hud.LabDispatchSeconds:F2}s 平均 {frames/Math.Max(.1,elapsed):F1} FPS";
                lastReport=(int)elapsed;
                if(finished)
                {
                    log("压测发礼结束 "+report);
                    for(int i=0;i<ToyGiftQueue.Commands.Length;i++)
                    {
                        long count=hud.LabAccepted(i);
                        if(count==0) continue;
                        long applied=hud.LabDone(i);
                        if(applied>count || hud.LabDispatched(i)>count) throw new InvalidOperationException("重复执行 "+i);
                        log($"GIFTSTAT {i} {ToyGiftQueue.Commands[i]} received={count} dispatched={hud.LabDispatched(i)} applied={applied} pending={count-applied} {hud.LabBlocked(i)}");
                    }
                    log($"OVERLAP controls={arena.LabConcurrentControls} trainFoot={arena.LabTrainFoot} parcels={arena.LabMaxParcels}");
                    yield break;
                }
            }
            yield return report;
        }
    }

    internal static int Rules(Action<string> log)
    {
        int failed=0, total=0;
        void Check(bool ok,string name)
        {
            total++;
            if (!ok) failed++;
            log((ok?"通过  ":"失败  ")+name);
        }
        var r=new SheepRound();
        r.TryStart(0);
        r.TryCatch();
        r.Push(40,40);
        Check(r.Darkness==2000 && r.SwitchRemaining==0 && r.RunGiftScore==40 && r.CatchGiftScore==40,"平线双方全额累计");
        r.Push(20,0);
        Check(r.Side==Polarity.Catch && r.SwitchRemaining==3,"越线开始三秒预警");
        r.Tick(1);
        r.SetPaused(true);
        r.Tick(10);
        r.SetPaused(false);
        r.Push(0,19);
        Check(r.SwitchRemaining==2 && r.Darkness==2001,"暂停冻结，仍领先继续倒计时");
        r.Tick(2);
        Check(r.Side==Polarity.Chase && r.SwitchRemaining==0,"连续领先三秒切换逃跑");
        r.Push(0,21);
        Check(r.Side==Polarity.Chase && r.SwitchRemaining==3,"反向预警");
        r.Tick(3);
        Check(r.Side==Polarity.Catch && r.Score==1 && r.Purifications==1,"净化保留羊数");

        r.ApplyModeGift(Polarity.Chase);
        Check(r.Side==Polarity.Catch && !r.King && r.SwitchRemaining==3 && r.Darkness==4000,"大脚结算立即预警");
        r.Tick(3);
        Check(r.Side==Polarity.Chase && r.King && r.SwitchRemaining==0,"大脚预警结束召唤羊王");
        Check(r.TryTakeHit(5) && !r.TryTakeHit() && r.Score==-4,"羊王撞掉五只羊且立即免疫");
        r.Tick(SheepRound.ImmunitySeconds);
        Check(r.TryTakeHit() && r.Combo==2,"无敌结束后再次命中");
        r.Push(0,2380);
        Check(r.King,"3600 保留羊王");
        r.Push(0,1);
        Check(!r.King && r.Enraged,"3599 解除羊王");
        r.Push(0,399);
        Check(r.Enraged,"3200 强化");
        r.Push(0,1);
        Check(!r.Enraged,"3199 解除强化");
        r.Push(10000,0);
        Check(r.King && r.Darkness==4000 && r.RunTotal==14060,"端点只限制位置");
        r.ApplyModeGift(Polarity.Catch);
        Check(r.Side==Polarity.Chase && r.SwitchRemaining==0 && r.RunLead==7199 && r.Darkness==4000,"大比分领先时单次净化不会覆盖比分");
        r.Push(0,7200);
        Check(r.SwitchRemaining==3 && r.Darkness==1999,"反超一分后才开始倒计时");
        r.Tick(3);
        Check(r.Side==Polarity.Catch && !r.King,"净化反超后预警结束进入抓羊模式");
        r.ApplyModeGift(Polarity.Catch);
        Check(r.SwitchRemaining==0,"抓羊模式不重复预警");
        r.Push(0,10000);
        Check(r.Darkness==0 && r.CatchTotal==28061,"净化贡献保留溢出");
        for(int i=0;i<10;i++) r.Push(1,0);
        Check(r.Darkness==0 && r.RunLead==-13991,"超过量程时仍保留分差");
        var hold = new SheepRound();
        hold.TryStart(1000);
        hold.Tick(600);
        Check(hold.Darkness==1000 && hold.RunTotal==0,"无人互动不向右推进");
        hold.ApplyModeGift(Polarity.Chase);
        hold.Tick(3);
        Check(hold.Side==Polarity.Chase && hold.Darkness==4000,"模式礼物仍能切换");
        hold.Tick(600);
        Check(hold.Darkness==4000 && hold.CatchTotal==1000,"满条不自动回推");
        hold.Push(0,1);
        hold.Tick(600);
        Check(hold.Darkness==4000 && hold.RunLead==2999 && hold.CatchGiftScore==1,"反推后停在新的位置");
        var locked = new SheepRound();
        locked.TryStart(0);
        locked.Push(20,0);
        locked.Tick(2.99f);
        locked.Push(0,20);
        Check(locked.Side==Polarity.Catch && locked.SwitchRemaining==0 && locked.SwitchFeedback>0,"最后一刻平线打断");
        locked.Push(1,0);
        Check(locked.SwitchRemaining==3 && locked.SwitchFeedback==0,"重新领先从三秒开始");
        locked.Push(0,2);
        Check(locked.SwitchRemaining==0 && locked.Side==Polarity.Catch,"反超取消");
        Check(hold.RunGiftScore==4000 && hold.CatchTotal==1001,"空闲时间不增加双方累计分");
        Check(r.CatchGiftScore==28061 && r.RunGiftScore==14070,"满条保留全部礼物分");
        var pk=new SheepRound();
        pk.TryStart(0);
        foreach (var (left,right,position) in new (int,int,int)[]{
            (0,0,2000),(0,80,2080),(80,80,2000),(1080,80,1000),(1080,2080,3000),
            (1080,4080,4000),(2080,4080,4000),(2081,4080,3999),(4080,4080,2000),
            (9000,4080,0),(9000,7001,1),(9000,9000,2000),(9000,9001,2001)})
        {
            pk.Push(right-(long)pk.RunTotal,left-(long)pk.CatchTotal);
            double share=left+right==0 ? .5 : left/(double)(left+right);
            Check(pk.Darkness==position && pk.RunLead==right-left && Math.Abs(pk.Meter-share)<1e-7,$"分差定位 {left} 对 {right}");
        }
        foreach(int sign in new[]{-1,1})
        {
            var limit=new SheepRound();
            limit.TryStart(0);
            // Keep adding votes in the same round, crossing the cap in both directions.
            foreach(var (high,low,ratio) in new (int,int,double)[]{
                (0,0,0),(1,0,1),(2,1,1d/3),(101,100,1d/201),(10001,10000,1d/20001),
                (15999,10000,5999d/25999),(16000,10000,6000d/26000),
                (16001,10000,1),(17000,10000,1),(17000,11000,6000d/28000),
                (17000,11001,5999d/28001),(17000,17000,0)})
            {
                int catchVotes=sign>0 ? high : low, runVotes=sign>0 ? low : high;
                limit.Push(runVotes-(long)limit.RunTotal,catchVotes-(long)limit.CatchTotal);
                double expectedX=sign*Math.Min(PkGradient.Travel,ratio*PkGradient.HalfWidth);
                Check(limit.RunLead==runVotes-catchVotes && Math.Abs(limit.Meter-(1+sign*ratio)/2)<1e-7
                    && Math.Abs(PkGradient.DividerX(limit)-expectedX)<.00002,
                    $"PK 票数比例 {catchVotes} 对 {runVotes}");
            }
        }
        r.LabSetSheep(SheepRound.MaxSheep - 1);
        Check(r.TryCatch() && r.SettlementRemaining==10 && !r.IsComplete,"满羊进入结算倒计时");
        r.Tick(10);
        Check(r.Status==RoundStatus.Cleared && !r.TryCatch() && r.Wins==1,$"{SheepRound.MaxSheep} 只羊只结算一次");
        var station = new SheepRound();
        station.TryStart(1000);
        Check(!station.UseToyShot(), "善良阶段不可使用玩具炮");
        station.Force(Polarity.Chase);
        var catchBefore = station.CatchTotal;
        var runBefore = station.RunTotal;
        station.ClearDarkSheep(3);
        Check(station.ChaseCapacity == SheepRound.ChaseSheepCount - 3 && station.SheepCount == SheepRound.StartingSheep + 3
            && station.CatchTotal == catchBefore && station.RunTotal == runBefore, "玩具炮每只羊计数加一，不改变双方推力");
        for (int i=0; i<5; i++) station.UseToyShot();
        Check(!station.UseToyShot() && station.ToyReload == 600, "五次后弹药用尽");
        station.Force(Polarity.Chase);
        Check(station.ChaseCapacity == SheepRound.ChaseSheepCount - 3, "重复黑化不提前补羊");
        station.Force(Polarity.Catch);
        station.Force(Polarity.Chase);
        Check(station.ChaseCapacity == SheepRound.ChaseSheepCount && station.ToyAmmo == 0, "重新黑化补羊不补弹");
        station.Tick(599);
        Check(station.ToyAmmo == 0, "补弹前仍然不可用");
        station.Tick(1);
        Check(station.ToyAmmo == 5, "十分钟补满五发");
        var idle=new SheepRound();
        idle.TryStart(0);
        for(int i=0;i<3600;i++) idle.Tick(1f/60);
        Check(idle.Darkness==2000 && idle.Side==Polarity.Catch && idle.SwitchRemaining==0,"中线静置一分钟保持抓羊");
        Check(idle.CatchTotal==0 && idle.RunTotal==0 && idle.CatchGiftScore==0 && idle.RunGiftScore==0,"无人参与不计分");
        idle.Push(1,0);
        idle.Tick(2);
        Check(idle.Darkness==2001 && idle.SwitchRemaining==1,"实际推力越线才倒计时");
        idle.Tick(1);
        Check(idle.Side==Polarity.Chase && idle.Darkness==2001,"切换后情绪不变");
        idle.Push(0,2);
        idle.Force(Polarity.Catch);
        Check(idle.SwitchRemaining==0 && idle.SwitchFeedback==0 && idle.Darkness==0,"主人之手取消预警");
        idle.Push(2200,0);
        idle.SetPaused(true);
        idle.TryEnd();
        Check(idle.TryStart(-1) && idle.RunTotal==1 && idle.CatchTotal==0 && idle.SwitchRemaining==0 && idle.Side==Polarity.Chase,"结束后重开清除预警");
        var gifts = new SheepRound();
        gifts.TryStart(-1);
        gifts.Push(0, 604);
        Check(gifts.Darkness == 1397 && gifts.Side == Polarity.Chase && gifts.Predict(0) == 3,
            "1397 立即预警，仍保持逃跑");
        gifts.Tick(1);
        gifts.Push(0, 20);
        Check(gifts.SwitchRemaining == 2, "追加净化不重置倒计时");
        gifts.Tick(2);
        Check(gifts.Side == Polarity.Catch && gifts.Purifications == 1, "满三秒切换抓羊");
        gifts.Push(643, 0);
        gifts.Tick(1.5f);
        gifts.Push(0, 1);
        Check(gifts.SwitchRemaining == 1.5f, "反向礼物不打断倒计时");
        gifts.Push(1, 0);
        gifts.Force(Polarity.Catch);
        Check(gifts.Side == Polarity.Catch && gifts.SwitchFeedback == 0, "强制换边仍立即生效");
        foreach (var (slot, command, legacy) in new[] {
            (2, "NameaSheep", "NamedSheep"), (7, "LightDice", "HunterDice"),
            (8, "DarkDice", "PreyDice"), (19, "GiantStomp", "OwnerFoot"),
            (25, "WaketheOwner", "WakeOwner"), (26, "Palm", "Red Lightning")
        })
        {
            var queue = new ToyGiftQueue();
            Check(ToyGiftQueue.Commands[slot] == command && queue.Enqueue(command, 1) &&
                queue.Enqueue(legacy, 1) && queue.Dispatch(2, null) == 2 && queue.Counts[slot] == 2,
                $"新旧礼物指令一致 {command} / {legacy}");
        }
        var q=new ToyGiftQueue();
        foreach (string old in new[]{"Gift06","Gift07","Gift12","Gift13","Gift16","Gift17","PurifyFlockS","BlackenFlockM","BlackenFlockL","RageCell10","CalmCell100","RageCell299","HayFlamethrower"})
            Check(q.Enqueue(old,1) && q.Dispatch(1,null)==1 && q.LabWaiting==0,"推力礼物指令 "+old);
        q.Enqueue("Owner Foot",1);
        q.Enqueue("Gift19",100);
        int dispatched=q.Dispatch(32,null);
        Check(dispatched==32 && q.LabWaiting==69,"大连送分帧不丢份数");
        q.Dispatch(128,null);
        Check(q.Counts[18]==100 && q.Counts[19]==1 && q.LabWaiting==0,"单送和百连送分发数");
        Check(!q.Enqueue("unknown",1) && !q.Enqueue("Gift19",0),"拒绝无效指令与数量");
        q.LabClear();
        q.Enqueue("StarBoost", 10000, "A");
        q.Enqueue("StarBoost", 1, "B");
        q.Enqueue("ToyTrain", 2, "C");
        q.Enqueue("OwnerFoot", 5, "D");
        q.Enqueue("LightDice", 1, "E");
        var order = new List<string>();
        for (int i = 0; i < 7; i++)
            q.DispatchNamed(1, (_, sender, avatar) => order.Add(sender));
        Check(string.Concat(order) == "ADEADAD" && q.LabWaiting == 10002,
            "万连送跨帧轮转，高价全屏礼物优先");
        q.DispatchNamed(10002, (_, sender, avatar) => order.Add(sender));
        Check(order[order.Count - 1] == "B" && q.LabWaiting == 0 && q.Counts[1] == 10001,
            "同类礼物保留发送者顺序和总数");
        q.Enqueue("StarBoost", 100);
        q.Enqueue("ToyTrain", 1);
        q.LabClear();
        q.Enqueue("OwnerFoot", 1);
        Check(q.Dispatch(128, null) == 1 && q.Counts[19] == 1 && q.LabWaiting == 0,
            "清空队列后复用动画通道无残留");
        q.Enqueue("ToyTrain", 2, "T");
        q.Dispatch(1, null);
        q.Enqueue("ClawMachine", 1, "C");
        q.Enqueue("WakeOwner", 1, "W");
        q.Enqueue("OwnerFoot", 1, "F");
        order.Clear();
        q.DispatchNamed(128, (_, sender, avatar) => order.Add(sender));
        Check(string.Concat(order) == "WFCT", "高价插入剩余连送之前，同价按到达顺序");
        q.Enqueue("PillowCover", 6, "Alex", null, "a");
        q.Enqueue("Gift05", 4, "Alex", null, "a");
        q.Enqueue("Gift05", 1, "Alex", null, "b");
        Check(q.LabPendingBatches == 2 && q.LabWaiting == 11, "同一观众合批，同名不同观众隔离");
        q.LabClear();
        q.Enqueue("BounceBubble", 6, "Kai", null, "k");
        q.Enqueue("BounceBubble", 4, "Kai", null, "k");
        q.Enqueue("BounceBubble", 1, "Kai", null, "k");
        Check(q.LabPendingBatches == 2 && q.LabWaiting == 11, "泡泡合批满十后保留后续份数");
        q.LabClear();
        order.Clear();
        q.Enqueue("OwnerFoot", 1);
        q.Enqueue("ClawMachine", 1);
        q.Enqueue("ToyTrain", 3);
        Check(q.LabDispatchAvailable(128, slot => slot == 17) == 3 && q.Counts[17] == 3 &&
              q.LabWaiting == 2 && q.LabDispatchAvailable(128, slot => false) == 0,
            "高价档暂不可用时火车照常分发，全阻塞时及时返回");
        Check(q.Dispatch(2,null) == 2 && q.Counts[19] == 1 && q.Counts[24] == 1 && q.LabWaiting == 0,
            "高价档恢复后各分发一次");
        q.LabClear();
        q.Enqueue("WakeOwner", 2, "A", null, "a");
        q.DispatchNamed(1, (_, sender, avatar) => order.Add(sender));
        q.Enqueue("WakeOwner", 1, "B", null, "b");
        q.DispatchNamed(128, (_, sender, avatar) => order.Add(sender));
        Check(string.Concat(order) == "AAB" && q.Counts[25] == 3 && q.LabWaiting == 0,
            "唤醒主人连送和追加送礼逐份保留发送者");
        Check(SheepHud.LabGiftPrice(2) == 30 && SheepHud.LabGiftPrice(3) == 30 &&
              SheepHud.LabGiftPrice(9) == 100 && SheepHud.LabGiftPrice(13) == 299,
            "冠名大羊、弹飞泡泡、影分身、火箭炮支援按飞书计价");
        log($"规则检查共 {total} 项，失败 {failed} 项");
        return failed;
    }

    private static void CaptureGiftModel(GameObject hammer, string filename)
    {
        var camera = Camera.main;
        if (!camera) return;
        var transforms = hammer.GetComponentsInChildren<Transform>();
        var layers = Array.ConvertAll(transforms, item => item.gameObject.layer);
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        int mask = camera.cullingMask;
        var clear = camera.clearFlags;
        var background = camera.backgroundColor;
        try
        {
            const int previewLayer = 31;
            foreach (var item in transforms) item.gameObject.layer = previewLayer;
            camera.cullingMask = 1 << previewLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.14f, .17f, .22f);
            Vector3 center = hammer.GetComponentInChildren<MeshRenderer>().bounds.center;
            camera.transform.position = center + new Vector3(.5f, .38f, -1.45f);
            camera.transform.LookAt(center);
            ToyDashSmoke.Capture(filename);
        }
        finally
        {
            for (int i = 0; i < transforms.Length; i++) transforms[i].gameObject.layer = layers[i];
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.cullingMask = mask;
            camera.clearFlags = clear;
            camera.backgroundColor = background;
        }
    }

    internal static IEnumerator<string> HammerModel(SheepArena arena, SheepHud hud)
    {
        hud.LabRestart();
        while (arena.WildCount < 10) yield return "等待铁锤目标生成";
        if (!hud.ReceiveLiveGift("SheepSlow", 1, "Hammer Tester", null))
            throw new InvalidOperationException("铁锤单送被拒绝");
        GameObject hammer = null;
        while (!hammer && hud.LabDone(0) == 0)
        {
            yield return "等待 FBX 铁锤出现";
            hammer = GameObject.Find("Gift Hammer");
        }
        if (!hammer || !Array.Exists(hammer.GetComponentsInChildren<MeshFilter>(),
            mesh => mesh.sharedMesh && mesh.sharedMesh.name.Contains("hammer")))
            throw new InvalidOperationException("FBX 模型未接入");
        if (!hammer.GetComponentInChildren<MeshRenderer>().sharedMaterial.mainTexture)
            throw new InvalidOperationException("铁锤原始贴图未绑定");
        CaptureGiftModel(hammer, "gift-hammer-fbx");
        if (!hud.ReceiveLiveGift("SheepSlow", 10, "Hammer Tester", null))
            throw new InvalidOperationException("铁锤十连被拒绝");
        while (hud.LabDone(0) < 11) yield return "等待铁锤单送加十连结算";
        if (hud.LabDone(0) != 11) throw new InvalidOperationException("铁锤执行次数异常");
        Debug.Log("HAMMER MODEL PASS: imported mesh and 11 impacts");
    }

    internal static IEnumerator<string> StarModel(SheepArena arena, SheepHud hud)
    {
        hud.LabRestart();
        while (arena.WildCount < 10) yield return "等待彩色星星目标";
        if (!hud.ReceiveLiveGift("star_boost", 1, "Star Tester", null))
            throw new InvalidOperationException("星星单送被拒绝");
        GameObject star = null;
        while (!star && hud.LabDone(1) == 0)
        {
            yield return "等待 FBX 星星出现";
            star = GameObject.Find("Gift Star");
        }
        var renderer = star ? star.GetComponentInChildren<MeshRenderer>() : null;
        if (!renderer || renderer.sharedMaterial.shader.name != "ToyDash/Candy Star" ||
            !renderer.sharedMaterial.shader.isSupported || renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount <= 11)
            throw new InvalidOperationException("彩色 FBX 星星或渐变材质未接入");
        CaptureGiftModel(star, "gift-star-candy");
        if (!hud.ReceiveLiveGift("star_boost", 10, "Star Tester", null))
            throw new InvalidOperationException("星星十连被拒绝");
        var parent = star.transform.parent;
        var seen = new HashSet<int> { star.GetInstanceID() };
        while (hud.LabDone(1) < 11)
        {
            foreach (Transform child in parent)
                if (child.name == "Gift Star") seen.Add(child.GetInstanceID());
            yield return "等待星星单送加十连结算";
        }
        if (seen.Count != 11) throw new InvalidOperationException($"实际看到 {seen.Count}/11 颗星星");
        if (hud.LabDone(1) != 11) throw new InvalidOperationException("星星执行次数异常");
        Debug.Log("STAR MODEL PASS: imported mesh, candy shader and 11 impacts");
    }

    internal static IEnumerator<string> DiceModels(SheepArena arena, SheepHud hud)
    {
        hud.LabRestart();
        string[] senders = { "Luna", "Mia", "StarryNight_2026", "Kai", "Ivy", "Noah", "Echo", "Sora", "Olivia", "Leo" };
        for (int i = 0; i < senders.Length; i++)
            if (!hud.ReceiveLiveGift(i < 5 ? "hunter_dice" : "prey_dice", 1, senders[i], null))
                throw new InvalidOperationException("Dice sender queue failed");
        while (hud.LabDone(7) < 5 || hud.LabDone(8) < 5) yield return "Dice senders";
        yield return "Dice sender render";
        foreach (string sender in senders)
            if (!UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.transform.parent.name == "Sender" && t.text.StartsWith(sender.Substring(0, 2))))
                throw new InvalidOperationException("Missing die sender " + sender);
        ToyDashSmoke.Capture("dice-senders");
        hud.LabRestart();
        if (!hud.ReceiveLiveGift("hunter_dice", 1, "Hunter Tester", null) ||
            !hud.ReceiveLiveGift("prey_dice", 10, "Prey Tester", null))
            throw new InvalidOperationException("骰子入队失败");
        while (hud.LabDone(7) == 0) yield return "等待两种模型停稳";
        if (!hud.LabDiceReady) throw new InvalidOperationException("两个骰子未识别出全部六面");
        if (!hud.LabDiceLanded()) throw new InvalidOperationException("骰子的顶面与结果不符");
        yield return "等待骰子预览渲染";
        ToyDashSmoke.Capture("gift-dice-fbx");
        while (hud.LabDone(8) < 10) yield return "等待超出十颗的骰子结算";
        if (hud.LabDone(7) != 1 || hud.LabDone(8) != 10 || !hud.LabDiceLanded())
            throw new InvalidOperationException("骰子单送和十连验证失败");
        hud.LabRestart();
        var round = arena.Round;
        round.LabSetDarkness(2020);
        round.LabSetDarkness(2000);
        if (!hud.ReceiveLiveGift("named_sheep", 27, "Viewer", null, "viewer") ||
            !hud.ReceiveLiveGift("hunter_dice", 1, "Viewer", null))
            throw new InvalidOperationException("冠名和净化骰子入队失败");
        while (hud.LabDone(7) == 0) yield return "等待冠名期间净化骰子结算";
        float flightDeadline = Time.time + 1.5f;
        while (round.Darkness > 1990 && Time.time < flightDeadline) yield return "Dice score flight";
        if (hud.LabDone(2) != 27 || round.Darkness > 1990 || round.Side != Polarity.Chase ||
            round.SwitchRemaining < SheepRound.WarningSeconds - 1f)
            throw new InvalidOperationException("冠名期间骰子越线未立即预警");
        var sky = Camera.main.GetComponent<Skybox>();
        if (!sky || sky.material.GetFloat("_Night") < .99f)
            throw new InvalidOperationException("预警期间应保持夜景");
        while (round.SwitchRemaining > 0) yield return "等待净化预警结束";
        if (round.Side != Polarity.Catch || round.Purifications != 1)
            throw new InvalidOperationException("冠名期间未切换抓羊");
        float until = Time.time + .8f;
        while (Time.time < until) yield return "等待天空渐变";
        if (sky.material.GetFloat("_Night") > .01f)
            throw new InvalidOperationException("抓羊后未恢复白天");
        Debug.Log("DICE SWITCH PASS");
        Debug.Log("DICE MODEL PASS: twelve faces detected, matching top faces, and 11 results");
    }

    // Each yield waits for a later game frame. The same checks run from the window and batch verification.
    internal static IEnumerator<string> Scene(SheepArena a,SheepHud h,Action<string> log)
    {
        void Require(bool ok,string label)
        {
            if(!ok) throw new InvalidOperationException(label);
            log("通过  "+label);
        }
        h.LabRestart();
        var r=a.Round;
        while(a.WildCount<10) yield return "等待羊群生成";
        Require(h.ReceiveLiveGift("shadow_clones", 2, "Clone Tester", null) &&
            h.ReceiveLiveGift("weapon_drop", 1, "Blaster Tester", null) &&
            h.ReceiveLiveGift("toy_train", 2, "Train Tester", null) &&
            h.ReceiveLiveGift("toy_slots", 4, "Slot Tester", null), "新礼物送出");
        while (h.LabDone(9) < 2 || h.LabDone(13) < 1 || h.LabDone(17) < 1)
            yield return "等待两组分身、发射器和两组火车出场";
        Require(a.LabTrainCount == 1 && h.LabDone(17) == 1, "第二份火车等待首轮追击结束");
        int cloneActors = 0, trains = 0;
        foreach (var sceneTransform in a.GetComponentsInChildren<Transform>(true))
        {
            if (sceneTransform.name == "Shepherd Echo") cloneActors++;
            if (sceneTransform.name == "Toy Locomotive") trains++;
        }
        Require(cloneActors == a.LabCloneActors() && trains == 3, "两组分身逐秒出场，三辆火车轮流追击");
        Require(GameObject.Find("Toy Blaster") != null, "玩具发射器出场");
        ToyDashSmoke.Capture("gift-spectacle-launch");
        while (h.LabDone(14) < 4) yield return "等待四份老虎机跨两批开奖";
        Require(h.LabDone(14) == 4, "老虎机每份独立开奖");
        ToyDashSmoke.Capture("gift-spectacle-slots");
        while (h.LabDone(17) < 2) yield return "等待第二轮火车接续追击";
        Require(a.LabTrainCount == 1, "第二轮火车独立接续");
        h.LabRestart();
        while (a.WildCount < 10) yield return "重开观众互动回归";

        Require(h.ReceiveLiveGift("named_sheep", 1, "First Viewer", null, "first") &&
            h.ReceiveLiveGift("named_sheep", 2, "First Viewer", null, "first") &&
            h.ReceiveLiveGift("named_sheep", 1, "Second Viewer", null, "second"), "冠名礼物接收");
        while (h.LabDone(2) < 4) yield return "等待两位观众冠名";
        Require(a.LabHasNaming("First Viewer", 3) && a.LabHasNaming("Second Viewer", 1),
            "同人续送原羊，不同观众分别认领");
        var initialDarkness = r.Darkness;
        Require(h.ReceiveLiveComment(" rUn ") && !h.ReceiveLiveComment("888") && !h.ReceiveLiveComment("6") && !h.ReceiveLiveComment("8") && !h.ReceiveLiveComment("2016") && !h.ReceiveLiveComment("I have 8 cats") && !h.ReceiveLiveComment("6 8") && !h.ReceiveLiveComment("hello"),
            "英文指令忽略大小写和首尾空格，数字及普通消息不触发");
        yield return "评论黑化";
        Require(r.Darkness == initialDarkness + 1, "评论黑化恰好一点");
        Require(h.ReceiveLiveComment("CATCH"), "评论净化接收");
        yield return "评论净化";
        Require(r.Darkness == initialDarkness, "评论净化恰好一点");
        Require(h.ReceiveLiveGift("hunter_dice", 1, "Hunter Tester", null) &&
            h.ReceiveLiveGift("prey_dice", 10, "Prey Tester", null), "骰子单送和十连入队");
        while (h.LabDone(7) < 1 || h.LabDone(8) < 10) yield return "等待两批骰子逐份生效";
        Require(h.LabDone(7) == 1 && h.LabDone(8) == 10, "骰子实际结算一份与十份");
        Require(r.Darkness - initialDarkness >= 300 && r.Darkness - initialDarkness <= 2940,
            "骰子点数在区间且使用固定方向");
        h.LabRestart();
        while (a.WildCount < 10) yield return "重开泡泡回归";

        Require(h.ReceiveLiveGift("bounce_bubble", 1, "Bubble Tester", null), "弹飞泡泡单送接收");
        while (a.ActiveBubbleSender != "Bubble Tester") yield return "等待单送生效";
        Require(a.BubbleFlightSeconds > 3.5f && a.BubbleFlightSeconds <= 4f && !a.LabOceanActive, "单送飞行四秒");
        Require(h.ReceiveLiveGift("弹飞泡泡", 10, "Flight Tester", null), "十连接收");
        while (a.ActiveBubbleSender != "Flight Tester") yield return "等待十连合并生效";
        Require(a.BubbleFlightSeconds > 9.5f && a.BubbleFlightSeconds <= 10f && a.LabOceanActive &&
            a.ProtectionSeconds == a.BubbleFlightSeconds, "十连海洋世界、飞行和保护同步十秒");
        Require(h.ReceiveLiveGift("bounce_bubble", 50, "Flock Tester", null), "五十连接收");
        while (a.ActiveBubbleSender != "Flock Tester") yield return "等待大额泡泡首批生效";
        Require(a.BubbleCombo == 10 && a.BubbleFlightSeconds > 9.5f && a.BubbleFlightSeconds <= 10f && a.LabOceanActive, "大额泡泡首批按十连生效");
        h.LabRestart();
        while (a.WildCount < 10) yield return "重新生成回归测试羊群";
        while(r.Score==0)
        {
            a.LabApproach(false);
            yield return "实际接触野羊";
        }
        Require(a.LabFollowers>0,"抓羊入队");
        h.ReceiveLiveGift("Owner Foot",1,"测试观众",null);
        while(h.LabDone(19)<1 || a.KingAction=="") yield return "等待羊王出现";
        Require(r.King && r.Darkness==4000 && h.LabDone(19)==1,"主人之脚单送，羊王出现");
        ToyDashSmoke.Capture("gift-spectacle-stomp");
        h.ReceiveLiveGift("Owner Hand",1,"测试观众",null);
        while(h.LabDone(18)<1 || a.KingAction!="") yield return "等待净化";
        Require(r.RunLead==0 && !r.King && r.Side==Polarity.Chase,"双方模式礼物等分时保留原模式");
        r.Push(0,2000);
        while (r.SwitchRemaining>0) yield return "等待净化领先三秒";
        Require(r.Side==Polarity.Catch && a.LabFollowers==0,"净化领先后散队");
        Require(h.ReceiveLiveGift("Blacken Flock S",2,"测试观众",null),"黑化推力连送");
        while (h.LabDone(6)<2) yield return "等待两份黑化推力";
        h.LabRestart();
        r.LabSetSheep(SheepRound.MaxSheep - 100);
        long beforeTriple = r.RunGiftScore;
        h.ReceiveLiveGift("Owner Foot",3,"测试观众",null);
        while (h.LabDone(19)<3 || r.RunGiftScore < beforeTriple + 9000)
            yield return "等待三轮大脚与最后一次推力到账";
        Require(h.LabDone(19)==3 && r.RunGiftScore == beforeTriple + 9000, "三轮大脚累计提供 9000 点推力");
        h.ReceiveLiveGift("Owner Hand",3,"测试观众",null);
        while (h.LabDone(18)<3) yield return "等待三次净化";
        Require(h.LabDone(18)==3 && r.Darkness==0 && !r.King,"三轮大脚后净化三次");
        h.LabRestart();
        r.LabSetSheep(SheepRound.MaxSheep - 1);
        while(r.Status==RoundStatus.Playing)
        {
            a.LabApproach(false);
            yield return $"{SheepRound.MaxSheep - 1} 只羊实抓最后一只羊";
        }
        Require(r.Score==SheepRound.TargetScore && r.Status==RoundStatus.Cleared,$"{SheepRound.MaxSheep} 只羊胜利结算");
        while (SheepHud.CinematicPlaying) yield return "等待结算演出";
        long previousCoins = a.Gifts.TotalCoins;
        Require(h.ReceiveLiveGift("StarBoost",3,"A",null,"a",paid:true) &&
            a.Gifts.TotalCoins == previousCoins,"结算页收礼不改变本局贡献");
        h.NextRound();
        Require(a.Gifts.TotalCoins == 3 && a.Gifts.OverallTopThree().Length == 1 &&
            a.Gifts.OverallTopThree()[0].Contribution == 3,
            "星星连送带入新局并直接上榜");
        h.ReceiveLiveGift("HunterDice",1,"A",null,"a",paid:true);
        var leaders = a.Gifts.OverallTopThree();
        Require(leaders.Length == 1 && leaders[0].Contribution == 23,
            "净化骰子和星星连送合并计入个人总额");
        h.LabRestart();
        while (a.WildCount < 10) yield return "等待礼物目标生成";
        string[] actions = { "SheepSlow", "star_boost", "pillow_cover", "owner_sneeze" };
        int[] slots = { 0, 1, 4, 10 };
        for (int i = 0; i < actions.Length; i++)
            Require(h.ReceiveLiveGift(actions[i], 1, "Test viewer", null), actions[i] + " 单送接收");
        GameObject hammer = null;
        while (!hammer && h.LabDone(0) == 0)
        {
            yield return "等待 FBX 铁锤出现";
            hammer = GameObject.Find("Gift Hammer");
        }
        Require(hammer && Array.Exists(hammer.GetComponentsInChildren<MeshFilter>(),
            mesh => mesh.sharedMesh && mesh.sharedMesh.name.Contains("hammer")), "落锤使用导入的 FBX 模型");
        CaptureGiftModel(hammer, "gift-hammer-fbx");
        while (Array.Exists(slots, slot => h.LabDone(slot) < 1))
            yield return "等待四项礼物单送生效";
        Require(GameObject.Find("ToyDashGiftPillow(Clone)") != null, "场景中出现枕头模型");
        for (int i = 0; i < actions.Length; i++)
            Require(h.ReceiveLiveGift(actions[i], 10, "Test viewer", null), actions[i] + " 十连接收");
        int maxPillows = 0;
        while (Array.Exists(slots, slot => h.LabDone(slot) < 11))
        {
            int pillows = 0;
            foreach (var mesh in a.GetComponentsInChildren<MeshFilter>())
                if (mesh.name == "ToyDashGiftPillow(Clone)") pillows++;
            maxPillows = Math.Max(maxPillows, pillows);
            yield return "等待十连逐份执行";
        }
        Require(maxPillows == 2, "枕头同屏上限为两个");
        foreach (int slot in slots)
            Require(h.LabAccepted(slot) == 11 && h.LabDone(slot) == 11, $"礼物 {slot + 1:D2} 单送加十连实际执行 11 次");
    }
}
