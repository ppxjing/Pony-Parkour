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
        var key = LiveMetrics.HostKey("game", "PRIVATE");
        Check(key != null && key == LiveMetrics.HostKey("game", "PRIVATE") &&
            key != LiveMetrics.HostKey("other", "PRIVATE") && key != LiveMetrics.HostKey("game", "other") &&
            LiveMetrics.HostKey("game", "") == null, "host scope");
        Check(LiveHostProfile.Parse("{}") == null &&
            LiveHostProfile.Parse("{\"payload\":{\"user_info\":[]}}") == null, "legacy and invalid profile");
        var profile = LiveHostProfile.Parse(@"{""payload"":{""user_info"":{
            ""nickname"":"" 测试主播🐑 "", ""avatar_url"":""https://example.invalid/PRIVATE"", ""region"":""jp""}}}");
        Check(profile?.Nickname == "测试主播🐑" && profile.Region == "JP" &&
            profile.AvatarUrl == "https://example.invalid/PRIVATE", "host profile");
        m.Connected(1, key, profile);
        var host = rows[0]["data"];
        Check((bool)host["host_info_present"] && (bool)host["host_has_avatar"] &&
            (string)host["host_region"] == "JP" && !host.ToString().Contains("PRIVATE") &&
            (string)host["host_nickname"] == profile.Nickname && host["host_nickname_key"] == null,
            "profile telemetry");
        Check((string)rows[0]["data"]["host_key"] == key, "connected host");
        r.TryStart(1000,GameDifficulty.Normal);
        m.Round(r,1);
        m.DifficultyChanged(GameDifficulty.Normal,GameDifficulty.Easy,"pause");
        var q = new ToyGiftQueue();
        int slot = ToyGiftQueue.ResolveSlot("BounceBubble");
        Check(slot==3 && ToyGiftQueue.ResolveSlot("unknown")==-1,"routing");
        int batch = ToyGiftQueue.MaxBubbleCombo;
        int total = batch + 3;
        m.Request(slot,total,false);
        m.Request(slot,total,true);
        q.Enqueue("BounceBubble",total,"PRIVATE","PRIVATE","PRIVATE");
        m.Opening(true);
        m.Opening(false,true);
        m.Comment(1,3,"PRIVATE");
        m.Comment(1,2,"PRIVATE");
        m.Comment(-1,1,"PRIVATE");
        m.Comment(-1,2,null);
        m.Comment(0,4,"PRIVATE");
        m.Comment(0,1,"PRIVATE2");
        m.Likes(123);
        m.Enqueue(slot,total,1,"PRIVATE");
        q.Dispatched = m.Dispatch;
        q.DispatchViewer(1,null,(n,name,url)=>m.Started(slot,n,2));
        m.Done(slot,batch);
        m.AssetError(slot);
        m.VideoError();
        r.Push(3000,0);
        r.Tick(6);
        // Pressure lead and timed role changes are independent.
        r.EnterPhase(Polarity.Chase);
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
            r.TryStart(1000,GameDifficulty.Easy);
            m.Round(r,65+i*10,startSource: "next_round");
            if (i==0)
            {
                m.Enqueue(slot,1,65,"PRIVATE");
                m.Started(slot,1,65);
                m.Done(slot);
            }
            else m.Opening(true);
            r.ApplyGiftSheep(i==0 ? SheepRound.TargetScore : -SheepRound.TargetScore);
            r.Tick(SheepRound.SettlementSeconds);
            m.Round(r,75+i*10);
        }
        for (int i=1; i<=750; i++) m.Frame(61+i/30d,0,100);
        m.Close("connection_lost",86);
        m.Close("quit",87);
        JObject Find(string kind) => (JObject)rows.Find(x=>(string)x["kind"]==kind)["data"];
        var audience = rows.FindLast(x=>(string)x["kind"]=="audience")["data"];
        Check((int)audience["catch_count"]==5 && (int)audience["run_count"]==3 &&
            (int)audience["command_users"]==2 && (int)audience["add_count"]==5 && (int)audience["add_users"]==2 && (int)audience["missing_commenter_count"]==2 &&
            (int)audience["likes"]==123,"commands");
        Check((int)audience["gift_senders"]==1 && (int)audience["gift_coins"]==(total+1)*SheepHud.GiftPrice(slot) &&
            rows.FindAll(x=>(string)x["kind"]=="first_gift").Count==1,"paid gifts");
        Check(rows.Exists(x=>(int?)x["data"]["samples"]==1 && (int?)x["data"]["coins"]==10),"impact");
        Check(rows.Exists(x=>(string)x["data"]["state"]=="completed") &&
            rows.Exists(x=>(string)x["data"]["state"]=="interrupted"),"guide");
        Check(rows.Exists(x=>(string)x["data"]["source"]=="next_round" && (string)x["data"]["previous_result"]=="Ended" &&
            (double?)x["data"]["replay_s"]==0),"replay");
        // Zero sheep leaves the current game running. Disconnect interrupts the last round.
        Check((string)Find("session_end")["screen"]=="game","exit screen");
        var gift=Find("gift");
        Check((long)gift["received"]==total && (long)gift["queued"]==total && (long)gift["duplicates"]==1,"retry");
        Check((long)gift["started"]==batch && (long)gift["finished"]==batch && (long)gift["overdue"]==3,"delay");
        Check(rows.Exists(x=>(long?)x["data"]["interrupted"]==3 && (long?)x["data"]["overdue"]==0),"late delivery");
        Check(rows.Exists(x=>(long?)x["data"]["failed"]==2),"reject");
        Check((int)Find("errors")["video_failures"]==1 && (int)Find("errors")["asset_failures"]==1,"errors");
        Check((int)Find("health")["fps"]==60 && rows.Exists(x=>(double?)x["data"]["fps_delta"]==-30),"fps");
        Check(rows.Exists(x=>(string)x["data"]["result"]=="Cleared") &&
            rows.Exists(x=>(string)x["data"]["result"]=="interrupted"),"win/disconnect");
        Check((int)Find("health")["peak_sheep"]==300,"load");
        var end=Find("round_end");
        Check((string)Find("round_start")["difficulty"]=="Normal" && (string)end["difficulty"]=="Easy" &&
            (string)Find("difficulty_change")["difficulty"]=="Easy" &&
            rows.Exists(x=>(string)x["kind"]=="round_start" && (string)x["data"]["difficulty"]=="Easy"),"difficulty");
        Check((string)end["result"]=="Ended" && (int)end["reversals"]==1 && (int)end["switches"]==1 &&
            (double)end["hunter_s"]+(double)end["prey_s"]==20,"round");
        Check(rows.FindAll(x=>(string)x["kind"]=="session_end").Count==1,"disconnect");
        Check(rows.TrueForAll(x=>(bool)x["is_test"] && !x.ToString().Contains("PRIVATE")),"privacy");
        Debug.Log("LIVE METRICS PASS rows="+rows.Count);
    }
}
#endif
