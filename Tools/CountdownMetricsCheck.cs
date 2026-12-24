#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using ToyDash;

// Copy into Assets only in the isolated test project.
public static class CountdownMetricsCheck
{
    public static void Run()
    {
        var items = new List<JObject>();
        var metrics = new LiveMetrics(0, true, (_, json) =>
        {
            var row = JObject.Parse(json);
            if ((string)row["kind"] != "gift_analysis") return;
            foreach (JObject x in row["data"]["items"]) items.Add(x);
        });
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("Countdown metrics: " + label);
        }
        metrics.Connected(0);
        var r = new SheepRound();
        r.TryStart(0);
        metrics.Round(r, 1);
        metrics.Enqueue(ToyGiftQueue.StarSlot, 2, 2);
        metrics.Round(r, 5);
        r.ApplyGiftSheep(SheepRound.MaxSheep - r.SheepCount);
        metrics.Enqueue(ToyGiftQueue.StarSlot, 3, 6);
        metrics.CountdownHud(r, true, 7);
        metrics.CountdownHud(r, true, 8);
        r.Tick(2);
        metrics.Round(r, 9);
        r.InterruptSettlement(ToyGiftQueue.BananaSlot);
        metrics.Enqueue(ToyGiftQueue.BananaSlot, 4, 9);
        r.InterruptSettlement();
        metrics.CountdownHud(r, false, 9);
        r.ApplyGiftSheep(-1);
        metrics.Enqueue(ToyGiftQueue.StarSlot, 1, 10);
        metrics.Round(r, 11);
        r.ApplyGiftSheep(1);
        metrics.CountdownHud(r, true, 11);
        r.Tick(1);
        r.SetPaused(true);
        metrics.Round(r, 12);
        metrics.CountdownHud(r, false, 12);
        metrics.Enqueue(ToyGiftQueue.StarSlot, 5, 13);
        r.SetPaused(false);
        metrics.Round(r, 14);
        metrics.CountdownHud(r, true, 14);
        r.Tick(SheepRound.SettlementSeconds - 1);
        metrics.Round(r, 13 + SheepRound.SettlementSeconds);
        metrics.Close("quit", 15 + SheepRound.SettlementSeconds);
        var events = items.Where(x => (string)x["metric"] == "goal_clock").ToList();
        Check(string.Join(",", events.Select(x => (string)x["action"])) ==
            "reach,show,reset,hide,drop,reach,show,hide,show,clear", "transition order");
        Check((int)events.Last()["attempt"] == 2 && (string)events[2]["gift_name"] == "Blue Lightning" &&
            (float)events[2]["previous_s"] == SheepRound.SettlementSeconds - 2, "reset source");
        double Sum(string stage, string field) => items.Where(x => (string)x["stage"] == stage)
            .Sum(x => (double?)x[field] ?? 0);
        Check(Sum("normal","seconds")==4 && Sum("held","seconds")==2 && Sum("recovery","seconds")==2 &&
            Sum("paused","seconds")==2 && Sum("visible","seconds")==2+SheepRound.SettlementSeconds, "exposure");
        Check(Sum("normal","units")==2 && Sum("held","units")==3 && Sum("visible","units")==4 &&
            Sum("paused","units")==5 && Sum("recovery","units")==1, "receipt stage");
        UnityEngine.Debug.Log("COUNTDOWN METRICS PASS");
        LiveMetricsCheck.Run();
    }
}
#endif
