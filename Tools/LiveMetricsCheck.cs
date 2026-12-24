#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ToyDash;

public static class LiveMetricsCheck
{
    private static void CheckGiftTraffic()
    {
        var rows = new List<JObject>();
        var m = new LiveMetrics(0, true, (_, json) => {
            if (json.Contains("PRIVATE")) throw new Exception("viewer leaked");
            var row = JObject.Parse(json);
            if ((string)row["kind"] == "gift") rows.Add((JObject)row["data"]);
        });
        m.Connected(0);
        int light = ToyGiftQueue.ResolveSlot("LightDice"), dark = ToyGiftQueue.ResolveSlot("DarkDice");
        m.Enqueue(light, 2, 50.25, "PRIVATE_A");
        m.Enqueue(light, 3, 59.5, "PRIVATE_A");
        m.Enqueue(light, 4, 59.75, "PRIVATE_B");
        m.Request(light, 100, true);
        m.Enqueue(dark, 90, 59.75, null);
        m.Blocked(light, 10, .25, true);
        m.Blocked(light, 10, .25, true);
        m.Blocked(light, 11, .5, false);
        m.Frame(60, 99, 0);
        var first = rows.Find(x => (string)x["key"] == "LightDice");
        if ((int)first["request_count"] != 3 || (int)first["max_combo"] != 4 ||
            (int)first["peak_1s"] != 7 || (int)first["peak_10s"] != 9 ||
            (int)first["unique_senders"] != 2 || (int)first["max_sender_copies"] != 5 ||
            (double)first["blocked_seconds"] != .5 || (double)first["dice_full_seconds"] != .25)
            throw new Exception("gift traffic totals");
        var other = rows.Find(x => (string)x["key"] == "DarkDice");
        if ((int)other["unique_senders"] != 0 || (int)other["peak_1s"] != 90 || (int)other["max_sender_copies"] != 0)
            throw new Exception("missing sender or shared lane");
        rows.Clear();
        m.Enqueue(light, 1, 60.25, "PRIVATE_A");
        m.Enqueue(light, 2, 60.5, "PRIVATE_A");
        m.Close("quit", 61);
        var next = rows.Find(x => (string)x["key"] == "LightDice");
        if ((int)next["request_count"] != 2 || (int)next["max_combo"] != 2 ||
            (int)next["peak_1s"] != 8 || (int)next["peak_10s"] != 10 ||
            (int)next["unique_senders"] != 1 || (int)next["max_sender_copies"] != 3 ||
            (double)next["blocked_seconds"] != 0 || (double)next["dice_full_seconds"] != 0)
            throw new Exception("rolling peaks and window reset");
    }

    static void CheckPurchases()
    {
        var rows = new List<JObject>();
        var m = new LiveMetrics(0, true, (_, json) => rows.Add(JObject.Parse(json)));
        m.Connected(0);
        int a = ToyGiftQueue.GainSpin, b = ToyGiftQueue.LossSpin;
        m.Enqueue(a, 3, 59, "PRIVATE_A");
        m.Enqueue(a, 1, 59.5, "PRIVATE_B");
        m.Frame(60, 0, 0);
        m.Enqueue(a, 2, 61, "PRIVATE_A"); // Exactly two seconds, across the window.
        m.Request(a, 2, true);
        m.Enqueue(a, 1, 63.1, "PRIVATE_A");
        m.Enqueue(b, 1, 63.2, "PRIVATE_A");
        m.Frame(121, 0, 0);
        m.Enqueue(a, 1, 122, "PRIVATE_A");
        m.Enqueue(b, 1, 122.1, "PRIVATE_A");
        m.Enqueue(a, 1, 122.2, "PRIVATE_A");
        m.Enqueue(b, 4, 123, " ");
        m.Close("quit", 124);
        long Sum(string name, string field)
        {
            long value = 0;
            foreach (var row in rows)
                if ((string)row["kind"] == "gift_purchase" && (string)row["data"]["gift_name"] == name)
                    value += (long)row["data"][field];
            return value;
        }
        long A(string field) => Sum("Scroll", field);
        long B(string field) => Sum("Bell", field);
        if (A("entry_buyers") != 2 || A("first_buyers") != 2 || A("combo_buyers") != 1 ||
            A("combo_requests") != 1 || A("multi_requests") != 2 || A("combo_extra_copies") != 4 ||
            A("repeat_buyers") != 1 || A("repeat_orders") != 3 || A("switch_buyers") != 1 ||
            A("switch_out") != 2 || A("switch_in") != 2 || B("first_buyers") != 1 ||
            B("entry_buyers") != 0 || B("repeat_buyers") != 1 || B("repeat_orders") != 1 ||
            B("unknown_copies") != 4 || B("unknown_requests") != 1 || B("combo_buyers") != 0 ||
            rows.Exists(x => x.ToString().Contains("PRIVATE")))
            throw new Exception("Gift buyer, combo, switch or privacy mismatch");
        long transitions = 0;
        foreach (var row in rows)
            if ((string)row["kind"] == "gift_switch") transitions += (long)row["data"]["transitions"];
        if (transitions != 4) throw new Exception("Gift transition mismatch");
        Debug.Log("GIFT PURCHASE PASS");
    }

    static void CheckExitsAndDelay()
    {
        foreach (string reason in new[]{"quit","platform_disconnect","connection_lost","application_quit"})
        {
            var rows = new List<JObject>();
            var m = new LiveMetrics(0, true, (_, json) => rows.Add(JObject.Parse(json)));
            m.Connected(0);
            var round = new SheepRound();
            round.TryStart(0, GameDifficulty.Normal);
            m.Round(round,1);
            int slot = ToyGiftQueue.StarSlot;
            m.Enqueue(slot,5,2,"A");
            m.Enqueue(slot,1,2.2,"A");
            m.Enqueue(slot,2,2.3,null);
            m.Started(slot,2,3);
            m.Scene("HunterRoundSettings",5);
            round = new SheepRound();
            round.TryStart(0, GameDifficulty.Easy);
            m.Round(round,7);
            if (reason=="quit") m.ConfirmQuit();
            if (reason=="platform_disconnect") m.PlatformDisconnect(123);
            m.Close(reason=="application_quit" ? "quit" : reason,70);
            string expected = reason=="quit" ? "quit_button" : reason;
            if (!rows.Exists(x => (string)x["kind"]=="round_start" && (string)x["data"]["previous_trigger"]=="return_setup" &&
                    (bool)x["data"]["difficulty_changed"] && (bool)x["data"]["via_setup"] && (double)x["data"]["replay_s"]==2) ||
                !rows.Exists(x => (string)x["kind"]=="round_end" && (string)x["data"]["trigger"]==expected) ||
                !rows.Exists(x => (string)x["kind"]=="session_end" && (string)x["data"]["trigger"]==expected &&
                    (reason!="platform_disconnect" || (int?)x["data"]["platform_code"]==123)) ||
                !rows.Exists(x => (string)x["kind"]=="gift" && (string)x["data"]["gift_name"]=="Yellow Lightning" &&
                    (long)x["data"]["overdue"]==6 && (long)x["data"]["overdue_combo"]==4 && (long)x["data"]["overdue_unknown"]==2))
                throw new Exception("Exit or delay mismatch: "+reason);
        }
        Debug.Log("EXIT AND DELAY PASS");
    }

    private static void CheckEconomy()
    {
        var items = new List<JObject>();
        var m = new LiveMetrics(0,true,(_,json) => {
            var row = JObject.Parse(json);
            if ((string)row["kind"]!="gift_analysis") return;
            if (System.Text.Encoding.UTF8.GetByteCount(json)>1000 || json.Contains("PRIVATE"))
                throw new Exception("Invalid analysis packet");
            foreach (JObject item in row["data"]["items"]) items.Add(item);
        });
        var current = typeof(LiveMetrics).GetProperty("Current",System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic);
        if (LiveMetrics.Current != null) throw new Exception("Requires isolated offline test");
        try
        {
            current.SetValue(null,m);
            m.Connected(0);
            var r = new SheepRound();
            r.TryStart(0,GameDifficulty.Normal);
            m.Round(r,1);
            int add = ToyGiftQueue.StarSlot, remove = ToyGiftQueue.BananaSlot;
            m.Enqueue(add,3,2,"PRIVATE_A");
            m.Enqueue(add,1,4,"PRIVATE_A");
            m.Started(add,4,5);
            r.ApplyGiftDelta(add,1);
            m.Enqueue(remove,1,6,"PRIVATE_A"); // Same viewer cannot counter.
            m.Enqueue(add,1,7,"PRIVATE_A");
            m.Enqueue(add,2,8,"PRIVATE_B");
            m.Enqueue(add,1,9,"PRIVATE_C");
            r.EnterPhase(Polarity.Chase);
            m.Round(r,10);
            m.Enqueue(add,1,11,"PRIVATE_D");
            m.Enqueue(add,3,12,null);
            m.Enqueue(remove,1,15,"PRIVATE_B"); // Inclusive 10s boundary.
            m.Started(remove,2,16);
            r.ApplyGiftDelta(remove,-1000);
            r.ApplyGiftDelta(remove,-1000);
            r.ApplyGiftSheep(SheepRound.MaxSheep);
            m.Round(r,20);
            m.Enqueue(ToyGiftQueue.GainSpin,1,21,"PRIVATE_A");
            r.SetPaused(true);
            m.Round(r,22);
            m.Enqueue(ToyGiftQueue.LossSpin,1,23,"PRIVATE_C");
            r.SetPaused(false);
            m.Round(r,25);
            m.Frame(60,0,0);
            m.Enqueue(add,1,61,"PRIVATE_C");
            m.Started(add,4,62);
            m.Enqueue(add,1,63,"PRIVATE_C");
            m.Enqueue(ToyGiftQueue.DaySlot,1,79,"PRIVATE_E");
            m.Started(ToyGiftQueue.DaySlot,1,79);
            m.Close("quit",80);
        }
        finally { current.SetValue(null,null); }

        const string yellow="Yellow Lightning", blue="Blue Lightning";
        long Sum(string metric,string gift,string field,Predicate<JObject> match=null)
        {
            long result=0;
            foreach (var item in items)
                if ((string)item["metric"]==metric && (string)item["gift_name"]==gift &&
                    (match==null || match(item))) result+=(long)item[field];
            return result;
        }
        void Expect(long got,long want,string key)
        {
            if (got!=want) throw new Exception($"Economy {key}: got {got}, expected {want}");
        }
        Expect(Sum("time",null,"seconds",x=>(string)x["period"]=="day"),9,"day duration");
        Expect(Sum("time",null,"seconds",x=>(string)x["period"]=="paused"),3,"pause");
        Expect(Sum("time",null,"seconds"),79,"total exposure");
        Expect(Sum("income",yellow,"coins",x=>(string)x["period"]=="day"),8,"day income");
        Expect(Sum("income","Scroll","coins",x=>(bool)x["countdown"] &&
            (int)x["sheep"]==(int)x["goal"] && (int)x["outfit"]==0 && (string)x["difficulty"]=="Normal"),299,"countdown");
        Expect(Sum("income","Bell","coins",x=>(string)x["period"]=="paused"),299,"paused");
        Expect(Sum("effect",yellow,"gained"),1,"gain");
        Expect(Sum("effect",blue,"lost"),SheepRound.StartingSheep+1,"limited loss");
        Expect(Sum("effect",blue,"zero_delta"),1,"zero");
        Expect(Sum("effect",blue,"responded"),1,"other viewer");
        Expect(Sum("effect",yellow,"responded"),1,"counter");
        Expect(Sum("effect",blue,"unanswered"),1,"no counter");
        Expect(Sum("effect","Power Chip","censored"),1,"censored");
        Expect(Sum("concentration",yellow,"top1"),5,"top1");
        Expect(Sum("concentration",yellow,"top3"),10,"top3");
        Expect(Sum("concentration",yellow,"units"),14,"all copies");
        Expect(Sum("concentration",yellow,"unknown"),3,"anonymous");
        Expect(Sum("tier",yellow,"buyers",x=>(string)x["tier"]=="100-499"),2,"cross-gift tier");
        Expect(Sum("request",yellow,"requests",x=>(int)x["units"]==3),2,"request size");
        Expect(Sum("order",yellow,"orders",x=>(long)x["units"]==4 && (long)x["requests"]==2),1,"combo");
        Expect(Sum("order",yellow,"orders",x=>(long)x["units"]==2 && (long)x["requests"]==2),1,"late combo");
        Expect(Sum("interval",yellow,"seconds"),57,"first repeat interval");
        Expect(Sum("wait",yellow,"before_start"),1,"pre-start repeat");
        Expect(Sum("wait",yellow,"repeat_60"),1,"fixed horizon");
        Expect(Sum("wait",yellow,"eligible_60"),1,"observation time");
        Expect(Sum("wait",yellow,"buyers",x=>(string)x["band"]=="not_started"),1,"not started");
        Debug.Log("GIFT ECONOMY PASS items="+items.Count);
    }

    static void CheckBehaviour()
    {
        var rows=new List<JObject>();
        var items=new List<JObject>();
        var m=new LiveMetrics(0,true,(_,json)=>{
            var row=JObject.Parse(json);
            rows.Add(row);
            if ((string)row["kind"]=="gift_analysis")
                foreach (JObject item in row["data"]["items"]) items.Add(item);
        });
        var r=new SheepRound();
        int star=ToyGiftQueue.StarSlot, peel=ToyGiftQueue.BananaSlot;
        const string a="PRIVATE_A",b="PRIVATE_B",c="PRIVATE_C";
        void Send(int slot,int count,double at,string viewer)
        {
            m.Request(slot,count,false);
            m.Enqueue(slot,count,at,viewer);
        }
        m.Connected(0);
        m.Funnel("start_click",.25);
        m.Funnel("map_confirm",.5);
        m.Scene("ToyDash_Playtest",.75);
        r.TryStart(0);
        m.Round(r,1);
        m.Comment(1,2,a,2);
        m.Comment(-1,1,a,3);
        Send(peel,4,4,b);
        m.Comment(1,1,b,5); // Already paid, excluded.
        Send(star,1,12,a);
        var ledger=new SheepGiftLedger();
        ledger.Credit(a,"","",GiftCategory.AddSheep,1);
        m.Started(star,1,13);
        m.SheepChange(r,star,1);
        m.Done(star,at:14);
        Send(peel,1,16,b);
        Send(star,2,17,c);
        m.RankCredit(ledger,star,c,GiftCategory.AddSheep,2,17);
        ledger.Credit(c,"","",GiftCategory.AddSheep,2);
        Send(star,1,20,a);
        m.Request(star,1,true);
        m.Request(star,1,false);
        m.Reject(star,1);
        var first=new object();
        var second=new object();
        m.Started(peel,4,26,first);
        m.Started(peel,1,27,second);
        m.Done(peel,1,tag:second,at:28);
        m.Done(peel,4,interrupted:true,tag:first,replaced:true,at:29);
        m.Started(star,2,30);
        m.Done(star,2,interrupted:true,at:31);
        r.ApplyGiftSheep(SheepRound.MaxSheep);
        m.Round(r,35);
        r.Tick(.25f);
        m.Round(r,36);
        r.InterruptSettlement();
        m.Round(r,37);
        r.ApplyGiftSheep(-SheepRound.MaxSheep);
        m.Round(r,38);
        m.Frame(61,0,0);
        m.Round(r,302);
        Send(star,1,303,a);
        m.Close("quit",365);
        void Require(bool ok,string key) { if (!ok) throw new Exception("Behaviour "+key); }
        bool Has(string metric,Predicate<JObject> check) => items.Exists(x=>(string)x["metric"]==metric && check(x));
        Require(Has("follow",x=>(string)x["gift_name"]=="Yellow Lightning" && (long)x["before"]==4 && (long)x["after"]==3),"baseline, other viewers only");
        Require(Has("counter",x=>(string)x["gift_name"]=="Yellow Lightning" && (string)x["reply"]=="Blue Lightning" && (int)x["n"]==1),"counter matrix");
        Require(Has("rank",x=>(string)x["outcome"]=="replied" && (string)x["reply"]=="Yellow Lightning"),"overtaken");
        Require(Has("conversion",x=>(int)x["side"]==1 && (double)x["seconds"]==10 && (int)x["users"]==1),"comment to first order");
        Require(Has("commenters",x=>(int)x["catchEligible"]==1 && (int)x["runEligible"]==0),"comment denominator");
        Require(Has("delivery",x=>(string)x["gift_name"]=="Yellow Lightning" && (int)x["changed"]==1 &&
            (int)x["doneBuyers"]==1 && (int)x["repurchased"]==1 && (int)x["repeat60"]==1 &&
            (int)x["pending"]==2 && (int)x["cancelled"]==2),"delivery and repurchase");
        Require(Has("delivery",x=>(string)x["gift_name"]=="Blue Lightning" &&
            (int)x["overwritten"]==4 && (int)x["unchanged"]==1),"out-of-order replacement and zero effect");
        Require(Has("pace",x=>(int)x["minute"]==5 && (int)x["coins"]==1 && (int)x["repeat"]==1),"income decay");
        Require(Has("round_exit",x=>(int)x["breaks"]==2 && (int)x["after_break_coins"]==1 && (double)x["quiet_s"]==62),"countdown and silence");
        Require(Has("silence",x=>(int)x["band"]==60 && (int)x["ended"]==1),"exit gap");
        Require(rows.Exists(x=>(string)x["kind"]=="funnel" && (string)x["data"]["stage"]=="started" &&
            (double)x["data"]["load_s"]==.5 && (double)x["data"]["click_s"]==.75),"funnel timing");
        Require(Has("audit",x=>(long)x["copies"]==10 && (long)x["checkCoins"]==10 &&
            (int)x["request_units"]==11 && (int)x["rejected_units"]==1 && (int)x["duplicate_requests"]==1 &&
            (int)x["unbalanced"]==0 && (int)x["serialization_errors"]==0),"audit totals");
        Require((int)rows[^1]["data"]["expected_rows"]==rows.Count &&
            rows.TrueForAll(x=>!x.ToString().Contains("PRIVATE")),"sequence and privacy");
        Debug.Log("GIFT BEHAVIOUR PASS rows="+rows.Count+" items="+items.Count);
    }

    public static void Run() => Exercise(null);
    public static void Exercise(Action<string,string> output)
    {
        CheckBehaviour();
        CheckEconomy();
        CheckExitsAndDelay();
        CheckGiftTraffic();
        CheckPurchases();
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
        var legacy = LiveHostProfile.Parse(@"{""session_id"":""PRIVATE"",""payload"":{
            ""play_id"":""PRIVATE"",""trigger_encrypted_id"":""PRIVATE"",""user_info"":{""nickname"":""Example""}}}");
        Check(legacy.HasUserInfo && legacy.UserId == null && legacy.RoomId == null, "no guessed identity");
        var roomOnly = LiveHostProfile.Parse(@"{""payload"":{""room_info"":{""roomId"":9007199254740993}}}");
        Check(!roomOnly.HasUserInfo && roomOnly.UserId == null && roomOnly.RoomId == "9007199254740993", "room only");
        var profile = LiveHostProfile.Parse(@"{""payload"":{""room_id"":""PRIVATE_42"",""user_info"":{
            ""userId"":""PRIVATE_42"",
            ""nickname"":"" 测试主播🐑 "", ""avatar_url"":""https://example.invalid/host.jpg?token=PRIVATE#PRIVATE"", ""region"":""jp""}}}");
        Check(profile?.Nickname == "测试主播🐑" && profile.Region == "JP" &&
            profile.AvatarUrl == "https://example.invalid/host.jpg?token=PRIVATE#PRIVATE", "host profile");
        Check(LiveMetrics.HostAvatarUrl(null) == null && LiveMetrics.HostAvatarUrl("invalid") == null &&
            LiveMetrics.HostAvatarUrl("https://PRIVATE@example.invalid/a") == null &&
            LiveMetrics.HostAvatarUrl("http://example.invalid/a") == null, "unsafe avatar address");
        m.Connected(1, key, profile, "game");
        var host = rows[0]["data"];
        Check((string)host["game_id"] == "game" &&
            (string)host["host_user_key"] == LiveMetrics.HostKey("user:game", "PRIVATE_42") &&
            (string)host["room_key"] == LiveMetrics.HostKey("room:game", "PRIVATE_42") &&
            (string)host["room_key"] != (string)host["host_user_key"], "separate game, user and room");
        Check((bool)host["host_info_present"] && (bool)host["host_has_avatar"] &&
            (string)host["host_avatar_url"] == "https://example.invalid/host.jpg" &&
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
