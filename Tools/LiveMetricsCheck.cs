#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ToyDash;

public static class LiveMetricsCheck
{
    public static void Run() => Exercise(null);
    public static void Exercise(Action<string,string> output)
    {
        var rows = new List<JObject>();
        void Check(bool ok,string why) { if (!ok) throw new Exception("Metrics check: " + why); }
        void Emit(string session,string payload)
        {
            var row = JObject.Parse(payload);
            rows.Add(row);
            output?.Invoke(session,payload);
        }
        var m = new LiveMetrics(0, true, Emit);
        var r = new SheepRound();
        m.Connected(1);
        r.TryStart(1000);
        m.Round(r,1);
        var q = new ToyGiftQueue();
        int slot = ToyGiftQueue.ResolveSlot("BounceBubble");
        Check(slot==3 && ToyGiftQueue.ResolveSlot("unknown")==-1,"routing");
        m.Request(slot,13,false);
        m.Request(slot,13,true);
        q.Enqueue("BounceBubble",13,"PRIVATE","PRIVATE","PRIVATE");
        m.Enqueue(slot,13,1);
        q.Dispatched = m.Dispatch;
        q.DispatchViewer(1,null,(n,name,url)=>m.Started(slot,n,2));
        m.Done(slot,10);
        m.AssetError(slot);
        m.VideoError();
        r.Push(3000,0);
        r.Tick(6);
        m.Round(r,11);
        r.SetPaused(true);
        m.Round(r,21);
        for (int i=1; i<=3600; i++) m.Frame(1+i/60d,3,300);
        q.DispatchViewer(1,null,(n,name,url)=>m.Started(slot,n,62));
        m.Done(slot,3,interrupted:true);
        m.Request(1,2,false);
        m.Reject(1,2);
        r.TryEnd();
        m.Round(r,65);
        for (int i=0; i<2; i++)
        {
            r.TryStart(1000);
            m.Round(r,65+i*10);
            r.ApplyGiftSheep(i==0 ? SheepRound.TargetScore : -SheepRound.TargetScore);
            r.Tick(SheepRound.SettlementSeconds);
            m.Round(r,75+i*10);
        }
        for (int i=1; i<=750; i++) m.Frame(61+i/30d,0,100);
        m.Close("connection_lost",86);
        m.Close("quit",87);
        JObject Find(string kind) => (JObject)rows.Find(x=>(string)x["kind"]==kind)["data"];
        var gift=Find("gift");
        Check((long)gift["received"]==13 && (long)gift["queued"]==13 && (long)gift["duplicates"]==1,"retry");
        Check((long)gift["started"]==10 && (long)gift["finished"]==10 && (long)gift["overdue"]==3,"delay");
        Check(rows.Exists(x=>(long?)x["data"]["interrupted"]==3 && (long?)x["data"]["overdue"]==0),"late delivery");
        Check(rows.Exists(x=>(long?)x["data"]["failed"]==2),"reject");
        Check((int)Find("errors")["video_failures"]==1 && (int)Find("errors")["asset_failures"]==1,"errors");
        Check((int)Find("health")["fps"]==60 && rows.Exists(x=>(double?)x["data"]["fps_delta"]==-30),"fps");
        Check(rows.Exists(x=>(string)x["data"]["result"]=="Cleared") &&
            rows.Exists(x=>(string)x["data"]["result"]=="Failed"),"win/loss");
        Check((int)Find("health")["peak_sheep"]==300,"load");
        var end=Find("round_end");
        Check((string)end["result"]=="Ended" && (int)end["reversals"]==1 && (int)end["switches"]==1 &&
            (double)end["hunter_s"]+(double)end["prey_s"]==20,"round");
        Check(rows.FindAll(x=>(string)x["kind"]=="session_end").Count==1,"disconnect");
        Check(rows.TrueForAll(x=>(bool)x["is_test"] && !x.ToString().Contains("PRIVATE")),"privacy");
        Debug.Log("LIVE METRICS PASS rows="+rows.Count);
    }
}
#endif
