using System;
using System.Collections.Generic;
using System.Linq;
using ToyDash;
using UnityEngine;

internal static class SheepLabChecks
{
    internal static IEnumerator<string> Palm(SheepArena a, SheepHud h)
    {
        // Keep screenshot readback time out of the next animation step.
        Time.captureFramerate = 30;
        h.LabRestart();
        while (a.WildCount < 10) yield return "Starting palm check";
        const int slot = 26;
        int total = 0;
        foreach (var (start, gifts, expected) in new[] { (0, 1, 0), (0, 3, 0), (0, 1, 1), (1, 1, 0) })
        {
            a.Round.LabSetSheep(start);
            yield return "Preparing palm target";
            if (!h.ReceiveLiveGift("Palm", gifts, "QA", null, "palm"))
                throw new Exception("Palm rejected");
            total += gifts;
            float deadline = Time.time + 4;
            bool caught = false;
            while (h.LabDone(slot) < total && Time.time < deadline)
            {
                if (expected == 1 && !caught && a.LabPalmInFlight)
                {
                    a.Round.LabSetSheep(1);
                    caught = true;
                }
                yield return "Waiting for palm";
            }
            if (total == 1)
            {
                ToyDashSmoke.Capture("empty-palm");
                float rebound = Time.time + .13f;
                while (Time.time < rebound) yield return "Palm impact";
                ToyDashSmoke.Capture("empty-palm-flat");
            }
            if (h.LabDone(slot) != total || h.LabWaiting != 0 || a.Round.SheepCount != expected)
                throw new Exception($"Palm done={h.LabDone(slot)}/{total} waiting={h.LabWaiting} sheep={a.Round.SheepCount}/{expected}");
            Debug.Log($"PALM PASS start={start} gifts={gifts} caught={caught} sheep={expected}");
            float until = Time.time + .85f;
            while (Time.time < until) yield return "Palm recovery";
        }
        // Advance the animation faster than real audio to expose lingering voices.
        Time.captureFramerate = 10;
        a.Round.LabSetSheep(150);
        if (!h.ReceiveLiveGift("Palm", 300, "QA", null, "palm"))
            throw new Exception("Palm x300 rejected");
        total += 300;
        var sources = a.GetComponents<AudioSource>();
        var hand = Resources.Load<AudioClip>("ToyDash/GiftAudio/Hand");
        float limit = Time.time + 100;
        int peak = 0;
        while (h.LabDone(slot) < total && Time.time < limit)
        {
            peak = Math.Max(peak, sources.Count(s => s.clip == hand && s.isPlaying));
            yield return "Palm x300";
        }
        while (GameObject.Find("Palm") && Time.time < limit) yield return "Palm x300 recovery";
        if (Time.time >= limit || h.LabDone(slot) != total || h.LabWaiting != 0 ||
            peak > 1 || sources.Any(s => s.clip == hand && s.isPlaying))
            throw new Exception($"Palm x300 done={h.LabDone(slot)}/{total} waiting={h.LabWaiting} peak={peak}");
        Debug.Log($"PALM x300 PASS peak={peak} remaining=0");
    }

    internal static IEnumerator<string> GiftMix(SheepArena a, SheepHud h)
    {
        int total = 0, failures = 0;
        foreach (var test in new (string name, int mask, int bubbles, int[] slots)[] {
            ("stationaryParcels", 4, 0, new[]{23,23,23}),
            ("field", 7, 0, new[]{17,21,23}),
            ("deep", 12, 50, new[]{3,23}),
            ("deepField", 15, 50, new[]{17,21,23,3}),
            ("flight", 15, 20, new[]{17,21,23,3}),
            ("team", 895, 1, new[]{17,21,23,9,13,3,20,1,4}),
            ("palm", 135, 0, new[]{17,21,23,26}),
            ("palmBubble", 136, 20, new[]{3,26,26,26,26,26,26,26,26}),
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
                if (done || Time.time - start > Math.Max(60, expected[17] * 25)) break;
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

    // Stop input and wait for the scene to finish, independently of the
    // fixed-duration throughput tests, which can end with a large backlog.
    internal static IEnumerator<string> PanelDrain(SheepArena arena, SheepHud hud)
    {
        hud.LabRestart();
        while (arena.WildCount < 10) yield return "Starting panel drain";
        int[] slots = SheepHud.LabPanelSlots();
        if (slots.Length == 0 || slots.Distinct().Count() != slots.Length) throw new Exception("Panel slots");
        Debug.Log("PANEL slots=" + string.Join(",", slots));
        long coins = arena.Gifts.TotalCoins;
        foreach (int s in slots)
        {
            string sender = "All" + s;
            if (!hud.ReceiveLiveGift(ToyGiftQueue.Commands[s], 1, sender, null, sender, paid:true))
                throw new Exception("Panel rejection " + s);
            coins += SheepHud.LabGiftPrice(s) ?? throw new Exception("No panel price " + s);
        }
        float started = Time.time, reportAt = started;
        int hits = 0;
        while (true)
        {
            if (arena.Round.IsComplete || arena.Gifts.TotalCoins != coins)
                throw new Exception($"Unexpected settlement or coins {arena.Gifts.TotalCoins}/{coins}");
            if (arena.LabTrainFoot || (arena.LabPremium && arena.LabFieldBusy))
                throw new Exception("Exclusive overlapped field");
            hits = Math.Max(hits, arena.LabTrainHits);
            bool done = hud.LabShowsIdle && hud.LabWaiting == 0;
            foreach (int s in slots)
            {
                if (hud.LabAccepted(s) != 1 || hud.LabDispatched(s) > 1 ||
                    hud.LabDone(s) > hud.LabDispatched(s) || hud.LabSkipped(s) != 0)
                    throw new Exception("Panel count mismatch " + s);
                done &= hud.LabDone(s) == 1;
            }
            if (done) break;
            if (Time.time >= reportAt)
            {
                string pending = string.Join(",", slots.Where(s => hud.LabDone(s) == 0));
                Debug.Log($"PANELDRAIN outstanding={pending} {hud.LabSchedulingState}");
                reportAt += 10;
            }
            if (Time.time - started > 360) throw new TimeoutException("Panel drain");
            yield return "Draining panel gifts";
        }
        if (hits != 10) throw new Exception("Incomplete train " + hits);
        Debug.Log($"PANELDRAIN PASS slots={slots.Length} hits={hits} coins={coins} waiting=0 elapsed={Time.time-started:F1}");
    }

    // Repro for the shared 500-price queue. Check actual scene completions,
    // not just dequeue counts. A later claw must not block the first train.
    internal static IEnumerator<string> QueueDrain(SheepArena arena, SheepHud hud)
    {
        hud.LabRestart();
        while (arena.WildCount < 10) yield return "Waiting for flock";
        void Give(int slot, int count, string name)
        {
            if (!hud.ReceiveLiveGift(ToyGiftQueue.Commands[slot], count, name, null, name, paid:true))
                throw new Exception("Rejected " + slot);
        }
        Give(17, 12, "Train");
        Give(24, 1, "Claw");
        Give(1, 1, "Courier");
        int trains = 0;
        bool joined = false, resumed = false;
        int hits = 0;
        float began = Time.time;
        while (true)
        {
            if (arena.Round.IsComplete) throw new Exception("Unexpected round end");
            if (Time.time - began > 360) throw new TimeoutException("Queue did not drain");
            foreach (int slot in new[] { 17, 24, 1, 19, 21 })
                if (hud.LabDone(slot) > hud.LabDispatched(slot) || hud.LabDispatched(slot) > hud.LabAccepted(slot))
                    throw new Exception("Duplicate " + slot);
            if (arena.LabTrainFoot || (arena.LabPremium && arena.LabFieldBusy))
                throw new Exception("Exclusive overlapped field");
            if (hud.LabDone(17) > trains)
            {
                if (trains > 0 && hits != 10) throw new Exception("Train cut short " + trains + " hits=" + hits);
                hits = 0;
                trains++;
                if (trains > 1 && hud.LabDone(19) != 1) throw new Exception("Higher price missed handoff");
                Debug.Log($"DRAIN train={trains} waiting={hud.LabWaiting} elapsed={Time.time-began:F1}");
            }
            hits = Math.Max(hits, arena.LabTrainHits);
            if (!joined && trains == 1 && arena.LabTrainHit)
            {
                Give(19, 1, "Foot");
                joined = true;
            }
            if (joined && !resumed && arena.LabPremium)
            {
                if (trains != 1 || hud.LabDone(1) != 1) throw new Exception("Field did not finish");
                Give(21, 1, "Dryer");
                resumed = true;
            }
            if (hud.LabDone(24) != 0 && trains != 12) throw new Exception("Claw overtook train");
            if (resumed && hud.LabDone(24) == 1 && !arena.LabPremium && !arena.LabFieldBusy) break;
            yield return "Queue drain " + trains;
        }
        foreach (int slot in new[] { 17, 24, 1, 19, 21 })
            if (hud.LabDone(slot) != hud.LabAccepted(slot)) throw new Exception("Incomplete " + slot);
        if (hits != 10 || hud.LabWaiting != 0) throw new Exception("Last train incomplete or leftover tickets");
        Debug.Log("DRAIN PASS train=12 hits=120 foot=1 claw=1 courier=1 dryer=1 waiting=0");

        // Both purchases arrive inside the final second. The reversing foot
        // must pass the earlier wake ticket without discarding it.
        arena.Round.LabSetSheep(SheepRound.MaxSheep);
        while (arena.Round.SettlementRemaining > .8f) yield return "Late settlement";
        if (arena.Round.IsComplete || arena.Round.SettlementRemaining <= 0)
            throw new Exception("Missed countdown");
        long coins = arena.Gifts.TotalCoins;
        Give(25, 1, "Wake");
        Give(19, 1, "Counter");
        while (hud.LabDone(19) < 2)
        {
            if (arena.Round.IsComplete || hud.LabDone(25) != 0)
                throw new Exception("Counter did not go first");
            yield return "Waiting for reversal";
        }
        if (arena.Round.SettlementRemaining > 0 || arena.Round.SheepCount >= SheepRound.MaxSheep)
            throw new Exception("Counter did not cancel settlement");
        while (hud.LabDone(25) == 0 || arena.LabPremium)
        {
            if (arena.Round.IsComplete) throw new Exception("Interrupted wake");
            yield return "Restoring original ticket";
        }
        if (hud.LabDone(25) != 1 || hud.LabDone(19) != 2 || hud.LabWaiting != 0 ||
            arena.Gifts.TotalCoins - coins != 6000) throw new Exception("Counter accounting");
        Debug.Log("COUNTER PASS final second, foot before wake, restored=1 extraCoins=6000");

        hud.LabRestart();
        while (arena.WildCount < 10) yield return "Waiting for peel scene";
        Give(20, 11, "Peels");
        while (hud.LabDone(20) < 10) yield return "Filling peel field";
        float fullAt = Time.time;
        while (hud.LabDone(20) < 11)
        {
            if (Time.time - fullAt > 2 || arena.LabPeels > 32) throw new Exception("Peel replacement blocked");
            yield return "Replacing oldest peel";
        }
        if (hud.LabWaiting != 0 || hud.LabDone(20) != 11 || arena.LabPeels != 32)
            throw new Exception("Peel grant duplicated or lost");
        arena.SetPaused(true);
        arena.EndRound();
        hud.StartRound();
        if (arena.LabPeels != 32 || hud.LabWaiting != 0) throw new Exception("Peel carry failed");
        Debug.Log("PEEL PASS carried=32 delivered=11 waiting=0");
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
        if (comparisonSlots == 0)
        {
            available = new List<int>(SheepHud.LabPanelSlots());
            common = common.Where(available.Contains).ToArray();
            log("PANEL slots=" + string.Join(",", available));
        }
        int sent = 0, frames = 0, lastReport = -1;
        double start = Time.realtimeSinceStartupAsDouble;
        string report = "开始发礼";
        while (true)
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - start;
            if (arena.Round.IsComplete && !SheepHud.CinematicPlaying) hud.StartRound();
            int target = mode == 3 ? 1000 : Math.Min(rate * seconds, (int)(elapsed * rate));
            for (int budget = 256; sent < target && budget-- > 0;)
            {
                int slot = mode switch
                {
                    3 => 1, 4 => 7 + sent % 2,
                    5 => available[sent % available.Count],
                    _ => common[sent % common.Length]
                };
                if (comparisonSlots == 0 && SheepHud.GiftHidden(slot))
                    throw new InvalidOperationException("Hidden gift " + slot);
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
                if (mode == 5 && (lastReport % 10 == 0 || finished))
                    log("GIFTWATCH " + hud.LabSchedulingState);
                if(finished)
                {
                    log("压测发礼结束 "+report);
                    for(int i=0;i<ToyGiftQueue.Commands.Length;i++)
                    {
                        long count=hud.LabAccepted(i);
                        if(count==0) continue;
                        long applied=hud.LabDone(i);
                        if(applied>hud.LabDispatched(i) || hud.LabDispatched(i)>count) throw new InvalidOperationException("重复执行 "+i);
                        log($"GIFTSTAT {i} {ToyGiftQueue.Commands[i]} received={count} dispatched={hud.LabDispatched(i)} applied={applied} pending={count-applied} {hud.LabBlocked(i)}");
                    }
                    if (mode == 5 && seconds >= 300 && comparisonSlots == 0 &&
                        (hud.LabDone(1) == 0 || hud.LabDone(7) + hud.LabDone(8) == 0 ||
                         hud.LabDone(19) + hud.LabDone(24) + hud.LabDone(25) + hud.LabDone(29) == 0))
                        throw new InvalidOperationException("No progress in courier, dice or exclusive gifts");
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
        Check(r.TryStart(0) && r.Side==Polarity.Catch && r.SheepCount==10 && r.FlockCount==10,"白天十羊开局");
        for(int i=0;i<9;i++) r.TryCatch();
        r.Push(100000,40);
        Check(r.RunGiftScore==100000 && r.CatchGiftScore==40 && r.SwitchRemaining==0,"贡献保留，普通推力不改变昼夜");
        r.Tick(SheepRound.PhaseSeconds-SheepRound.WarningSeconds);
        Check(r.SwitchRemaining==3 && !r.TryCatch(),"自然变身暂停拾取");
        r.SetPaused(true);
        r.Tick(30);
        Check(r.SwitchRemaining==3,"暂停冻结时钟");
        r.SetPaused(false);
        r.Tick(3);
        Check(r.Side==Polarity.Chase && r.PhaseRemaining==SheepRound.PhaseSeconds && !r.Enraged && !r.King,"黑夜无狂暴和羊王");
        Check(r.TryTakeHit() && r.TryTakeHit() && r.SheepCount==17 && r.SettlementRemaining==0,"独立攻击各扣一分");
        for (int i=2;i<8;i++) Check(r.TryTakeHit(),"同波各狼独立攻击");
        Check(!r.TryTakeHit() && r.SheepCount==11,"同波围攻最多八次");
        r.Tick(1.25f);
        Check(!r.TryTakeHit(),"跨帧围攻限流");
        r.Tick(.25f);
        Check(r.TryTakeHit(5) && r.SheepCount==10,"大狼最后一口不超过白天剩余拾取量");
        r.Tick(.5f);
        Check(!r.TryTakeHit(),"上一波未满也有间隔");
        r.Tick(58);
        r.ReversePhase();
        r.Tick(2.99f);
        Check(!r.TryTakeHit() && r.SwitchRemaining>0,"反转缓冲暂停攻击");
        r.ReversePhase();
        Check(r.Side==Polarity.Chase && r.PhaseRemaining==SheepRound.PhaseSeconds-60 && r.SwitchFeedback>0,"反转取消还原剩余时间");
        r.ReversePhase();
        r.Tick(3);
        Check(r.Side==Polarity.Catch && r.Purifications==1 && r.SheepCount==10,"变身保留羊数");
        r.Tick(2*SheepRound.PhaseSeconds);
        Check(r.Side==Polarity.Catch && r.PhaseRemaining==SheepRound.PhaseSeconds,"完整昼夜周期");
        r.LabSetSheep(SheepRound.MaxSheep-1);
        Check(r.TryCatch() && r.SettlementRemaining==10,"达标开始倒计时");
        r.Tick(3);
        r.LabSetSheep(SheepRound.MaxSheep+500);
        Check(r.SettlementRemaining==7,"超额收集不重置倒计时");
        r.LabSetSheep(SheepRound.MaxSheep-1);
        Check(r.SettlementRemaining==0,"跌破目标取消倒计时");
        r.TryCatch();
        r.ReversePhase();
        r.Tick(3);
        Check(r.Side==Polarity.Chase && r.SettlementRemaining==7,"胜利期间昼夜正常切换");
        r.Tick(7);
        Check(r.Status==RoundStatus.Cleared && r.Wins==1 && !r.TryTakeHit(),"胜利只结算一次");
        Check(r.TryStart(0) && r.SheepCount==10 && r.FlockCount==10 && r.PhaseRemaining==SheepRound.PhaseSeconds && r.Side==Polarity.Catch,"重开清空所有倒计时");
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
        Check(string.Concat(order) == "WFTC", "高价插入剩余连送之前，同价按到达顺序");
        q.Enqueue("ClawMachine", 1, "C");
        q.Enqueue("ToyTrain", 1, "T");
        order.Clear();
        q.DispatchNamed(128, (_, sender, avatar) => order.Add(sender));
        Check(string.Concat(order) == "CT", "同价娃娃机先到时先播放");
        q.Enqueue("PillowCover", 6, "Alex", null, "a");
        q.Enqueue("Gift05", 4, "Alex", null, "a");
        q.Enqueue("Gift05", 1, "Alex", null, "b");
        Check(q.LabPendingBatches == 2 && q.LabWaiting == 11, "同一观众合批，同名不同观众隔离");
        q.LabClear();
        q.Enqueue("BounceBubble", 16, "Kai", null, "k");
        q.Enqueue("BounceBubble", 4, "Kai", null, "k");
        q.Enqueue("BounceBubble", 1, "Kai", null, "k");
        Check(q.LabPendingBatches == 2 && q.LabWaiting == 21, "泡泡合批满二十后保留后续份数");
        q.LabClear();
        order.Clear();
        q.Enqueue("OwnerFoot", 1);
        q.Enqueue("ClawMachine", 1);
        q.Enqueue("ToyTrain", 3);
        Check(q.LabDispatchAvailable(128, slot => slot == 17) == 0 && q.LabWaiting == 5,
            "同价队首娃娃机阻塞时火车不插队");
        Check(q.LabDispatchAvailable(128, slot => slot == 24 || slot == 17) == 4 &&
              q.Counts[24] == 1 && q.Counts[17] == 3 && q.LabWaiting == 1 &&
              q.LabDispatchAvailable(128, slot => false) == 0,
            "高价档阻塞时同价娃娃机和火车依序分发");
        Check(q.Dispatch(2,null) == 1 && q.Counts[19] == 1 && q.LabWaiting == 0,
            "高价档恢复后只分发一次");
        q.LabClear();
        q.Enqueue("WakeOwner", 2, "A", null, "a");
        q.DispatchNamed(1, (_, sender, avatar) => order.Add(sender));
        q.Enqueue("WakeOwner", 1, "B", null, "b");
        q.DispatchNamed(128, (_, sender, avatar) => order.Add(sender));
        Check(string.Concat(order) == "AAB" && q.Counts[25] == 3 && q.LabWaiting == 0,
            "唤醒主人连送和追加送礼逐份保留发送者");
        Check(SheepHud.LabGiftPrice(7)==20 && SheepHud.LabGiftPrice(8)==20, "Dice panel prices");
        Check(SheepHud.GiftHidden(4) && SheepHud.GiftHidden(14) && SheepHud.GiftHidden(23) &&
              SheepHud.LabGiftPrice(17) == 500 && SheepHud.LabGiftPrice(24) == 500,
            "礼物测试面板隐藏旧礼物并同步火车与娃娃机价格");
        Check(SheepHud.LabGiftPrice(2) == 10 && SheepHud.LabGiftPrice(3) == 10 &&
              SheepHud.LabGiftPrice(9) == 30 && SheepHud.LabGiftPrice(21) == 30 && SheepHud.LabGiftPrice(13) == 399 && SheepHud.LabGiftPrice(22) == 399,
            "冠名大狼、送羊泡泡、影分身、火箭炮支援按飞书计价");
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
        if (hud.LabDone(1) != 11) throw new InvalidOperationException("铁锤执行次数异常");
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
        arena.Round.LabSetSheep(100);
        foreach(int face in new[]{5,5,5,5,5, 1,2,3,4,5, 1,2,3,4,6, 4,4,4,1,1}) hud.LabDiceFaces.Enqueue(face);
        string[] senders = { "Luna", "Mia", "Noah", "Echo" };
        for (int i = 0; i < senders.Length; i++)
            if (!hud.ReceiveLiveGift(i < 2 ? "hunter_dice" : "prey_dice", 1, senders[i], null))
                throw new InvalidOperationException("Dice sender queue failed");
        while(hud.LabDiceCount<20) yield return "Waiting for cups";
        float shake=Time.time+.14f;
        while(Time.time<shake) yield return "Render cups";
        ToyDashSmoke.Capture("dice-cups");
        while (hud.LabDone(7) < 2 || hud.LabDone(8) < 2) yield return "Dice senders";
        if(hud.LabDiceCount!=20 || !hud.LabDiceLanded()) throw new InvalidOperationException("Missing simultaneous dice");
        yield return "Dice sender render";
        foreach (string sender in senders)
            if (!UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)
                .Any(t => t.isActiveAndEnabled && t.transform.parent.name == "Sender" && t.text.StartsWith(sender.Substring(0, 2))))
                throw new InvalidOperationException("Missing die sender " + sender);
        ToyDashSmoke.Capture("dice-senders");
        hud.LabRestart();
        arena.Round.LabSetSheep(3000);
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
        round.LabSetSheep(100);
        foreach(int face in new[]{6,6,6,6,6,1,2,3,4,5}) hud.LabDiceFaces.Enqueue(face);
        int beforeDice = round.SheepCount;
        if (!hud.ReceiveLiveGift("hunter_dice", 1, "Viewer", null))
            throw new InvalidOperationException("Light die rejected");
        while(hud.LabDiceCount==0) yield return "Light cup";
        shake=Time.time+.18f;
        while(Time.time<shake) yield return "Shaking";
        if(!UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None)
            .Any(g=>g.name=="Dice cup" && g.isActiveAndEnabled))
            throw new InvalidOperationException("Missing cup before release");
        if(!hud.LabCupVisible)
            throw new InvalidOperationException("Missing 3D cup or enamel shader");
        ToyDashSmoke.Capture("dice-light-cup");
        if(hud.LabReleasedDice!=0) throw new InvalidOperationException("Dice visible during shake");
        for(int n=1;n<=5;n++)
        {
            while(hud.LabReleasedDice<n) yield return "Release die "+n;
            if(hud.LabReleasedDice!=n || !hud.LabCupVisible || hud.LabDone(7)!=0)
                throw new InvalidOperationException("Expected individual release "+n);
            if(n>1 && (!hud.LabDieClear(n-2) || hud.LabDieAge(n-2)>=.56f))
                throw new InvalidOperationException("Expected previous die clear but still bouncing at release "+n);
            while(hud.LabDieAge(n-1)<.14f) yield return "Drop "+n;
            if(hud.LabReleasedDice!=n) throw new InvalidOperationException("Skipped die "+n);
            ToyDashSmoke.Capture("dice-drop-"+n);
        }
        while (hud.LabDone(7) == 0) yield return "Waiting for the light die";
        yield return "First incoming sheep";
        float sample = Time.time + .43f;
        while (Time.time < sample) yield return "Light die run";
        ToyDashSmoke.Capture("dice-enter");
        while(arena.LabDiceRunning(0,0))
        {
            if(hud.LabDiceCount!=5) throw new InvalidOperationException("Early incoming dice exit");
            yield return "Incoming sheep";
        }
        float until = Time.time + 1f;
        while(Time.time<until)
        {
            if(hud.LabDiceCount!=5) throw new InvalidOperationException("Missing gain hold");
            yield return "Hold gain";
        }
        ToyDashSmoke.Capture("dice-gain-hold");
        while(hud.LabDiceCount>0) yield return "Gain fade";
        int gain = round.SheepCount - beforeDice;
        if (gain != 30) throw new InvalidOperationException("Light die sheep count "+gain);
        int beforeExit = round.SheepCount;
        if (!hud.ReceiveLiveGift("prey_dice",1,"Viewer",null))
            throw new InvalidOperationException("Dark die rejected");
        while (hud.LabDone(8)==0) yield return "Waiting for the dark die";
        sample=Time.time+.45f;
        while (Time.time<sample) yield return "Dark die run";
        ToyDashSmoke.Capture("dice-exit");
        while(arena.LabDiceRunning(1,0))
        {
            if(hud.LabDiceCount!=5) throw new InvalidOperationException("Early outgoing dice exit");
            yield return "Outgoing sheep";
        }
        until=Time.time+1f;
        while(Time.time<until)
        {
            if(hud.LabDiceCount!=5) throw new InvalidOperationException("Missing loss hold");
            yield return "Hold loss";
        }
        ToyDashSmoke.Capture("dice-loss-hold");
        while(hud.LabDiceCount>0) yield return "Loss fade";
        int loss=beforeExit-round.SheepCount;
        if(loss!=27) throw new InvalidOperationException("Dark die sheep count "+loss);
        Debug.Log($"DICE RUN PASS +{gain} / -{loss}");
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
        yield return "RUN 踢飞";
        Require(r.Darkness == initialDarkness, "RUN 踢飞不改变黑化值");
        Require(h.ReceiveLiveComment("CATCH"), "评论净化接收");
        yield return "评论净化";
        Require(r.Darkness == initialDarkness - 1, "评论净化恰好一点");
        r.LabSetSheep(1000);
        Require(h.ReceiveLiveGift("hunter_dice", 1, "Hunter Tester", null) &&
            h.ReceiveLiveGift("prey_dice", 10, "Prey Tester", null), "骰子单送和十连入队");
        while (h.LabDone(7) < 1 || h.LabDone(8) < 10) yield return "等待两批骰子逐份生效";
        Require(h.LabDone(7) == 1 && h.LabDone(8) == 10, "骰子实际结算一份与十份");
        while (a.LabDiceRunning(0,0) || a.LabDiceRunning(0,1) || a.LabDiceRunning(1,0) || a.LabDiceRunning(1,1)) yield return "Dice settlement";
        Require(1000 - r.SheepCount >= 155 && 1000 - r.SheepCount <= 430,
            "骰子点数在区间且使用固定方向");
        h.LabRestart();
        while (a.WildCount < 10) yield return "重开泡泡回归";

        Require(h.ReceiveLiveGift("bounce_bubble", 1, "Bubble Tester", null), "弹飞泡泡单送接收");
        while (a.ActiveBubbleSender != "Bubble Tester") yield return "等待单送生效";
        Require(a.BubbleCombo == 1 && a.BubbleFlightSeconds == 0 && a.ProtectionSeconds == 0 && !a.LabOceanActive, "单送仅泡泡羊");
        Require(h.ReceiveLiveGift("弹飞泡泡", 10, "Half Tester", null), "十连接收");
        while (a.ActiveBubbleSender != "Half Tester") yield return "等待十连生效";
        Require(a.BubbleCombo == 10 && a.BubbleFlightSeconds == 0 && !a.LabOceanActive, "十连仅泡泡羊");
        Require(h.ReceiveLiveGift("弹飞泡泡", 20, "Flight Tester", null), "二十连接收");
        while (a.ActiveBubbleSender != "Flight Tester") yield return "等待二十连合并生效";
        Require(a.BubbleCombo == 20 && !a.LabOceanActive && a.ProtectionSeconds == 0, "泡泡连送不再触发海洋");
        Require(h.ReceiveLiveGift("RobotVacuum", 1, "Ocean Tester", null), "海洋世界接收");
        while (!a.LabOceanActive) yield return "等待海洋世界";
        Require(a.BubbleFlightSeconds > 9 && a.ProtectionSeconds == a.BubbleFlightSeconds, "海洋飞行保护");
        while (a.LabOceanActive) yield return "等待吸羊完成";
        Require(a.LabOceanTarget >= 350 && a.LabOceanTarget <= 450 && a.VacuumPoints == a.PreviewGain &&
            a.VacuumPoints == a.LabOceanTarget && a.VacuumCollected == a.VacuumPoints && a.LabOceanPulls == 0, "海洋抓羊总数");
        h.LabRestart();
        while (a.WildCount < 10) yield return "重新生成回归测试羊群";
        while(r.Score==SheepRound.StartingSheep)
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
        h.StartRound(); // Keep this arena alive for the ledger assertions below.
        Require(a.Gifts.TotalCoins == 3 && a.Gifts.OverallTopThree().Length == 1 &&
            a.Gifts.OverallTopThree()[0].Contribution == 3,
            "星星连送带入新局并直接上榜");
        h.ReceiveLiveGift("HunterDice",1,"A",null,"a",paid:true);
        var leaders = a.Gifts.OverallTopThree();
        Require(leaders.Length == 1 && leaders[0].Contribution == 33,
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
