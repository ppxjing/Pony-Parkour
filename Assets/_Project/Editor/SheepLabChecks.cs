using System;
using System.Collections.Generic;
using ToyDash;
using UnityEngine;

internal static class SheepLabChecks
{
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
        r.Push(59,40);
        Check(r.Darkness==2019 && r.SwitchRemaining==0 && r.RunTotal==59 && r.CatchTotal==40,"抵消后在缓冲区，双方全额累计");
        r.Push(1,0);
        Check(r.Side==Polarity.Catch && r.SwitchRemaining==2,"2020 开始两秒预警");
        r.Tick(1);
        r.SetPaused(true);
        r.Tick(10);
        r.SetPaused(false);
        r.Push(0,39);
        Check(r.SwitchRemaining==1 && r.Darkness==1981,"暂停冻结，反推不取消");
        r.Tick(1);
        Check(r.Side==Polarity.Chase && r.SwitchRemaining==0,"1981 保留逃跑");
        r.Push(0,1);
        Check(r.Side==Polarity.Chase && r.SwitchRemaining==2,"1980 立即反向预警");
        r.Tick(2);
        Check(r.Side==Polarity.Catch && r.Score==1 && r.Purifications==1,"净化保留羊数");

        r.ApplyModeGift(Polarity.Chase);
        Check(r.Side==Polarity.Catch && !r.King && r.SwitchRemaining==2 && r.Darkness==4000,"大脚结算立即预警");
        r.Tick(2);
        Check(r.Side==Polarity.Chase && r.King && r.SwitchRemaining==0,"大脚预警结束召唤羊王");
        Check(r.TryTakeHit(5) && !r.TryTakeHit() && r.Score==-4,"羊王撞掉五只羊且立即免疫");
        r.Tick(SheepRound.ImmunitySeconds);
        Check(r.TryTakeHit() && r.Combo==2,"无敌结束后再次命中");
        r.Push(0,400);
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
        Check(r.Side==Polarity.Chase && r.SwitchRemaining==2 && r.Darkness==0,"娃娃机结算后预警两秒");
        r.Tick(2);
        Check(r.Side==Polarity.Catch && !r.King,"娃娃机预警结束进入抓羊模式");
        r.ApplyModeGift(Polarity.Catch);
        Check(r.SwitchRemaining==0,"抓羊模式不重复预警");
        r.Push(0,10000);
        Check(r.Darkness==0 && r.CatchTotal==18881,"净化贡献保留溢出");
        for(int i=0;i<10;i++) r.Push(1,0);
        Check(r.Darkness==10,"反向推力立即生效且无倍率");
        var hold = new SheepRound();
        hold.TryStart(1000);
        hold.NotifyGift();
        hold.Tick(4);
        hold.NotifyGift();
        hold.Tick(5);
        Check(hold.Darkness==1000,"连送刷新五秒暂停");
        hold.Tick(1);
        Check(hold.Darkness==1003 && hold.RunTotal==3,"恢复独立摆动并累计");
        hold.ApplyModeGift(Polarity.Chase);
        hold.Tick(2);
        hold.NotifyGift();
        hold.Tick(28);
        Check(hold.Darkness==4000,"普通礼物不缩短三十秒暂停");
        hold.Tick(1);
        Check(hold.Darkness==3997 && hold.CatchTotal==3,"端点反射后向左");
        var locked = new SheepRound();
        locked.TryStart(0);
        locked.Push(20,0);
        locked.Push(0,40);
        locked.Tick(2);
        Check(locked.Side==Polarity.Chase,"反推跨越两端仍完成锁定切换");
        locked.Tick(.01f);
        Check(locked.SwitchRemaining==2,"无额外保护期");
        r.LabSetSheep(SheepRound.MaxSheep - 1);
        Check(r.TryCatch() && r.Status==RoundStatus.Cleared && !r.TryCatch() && r.Wins==1,$"{SheepRound.MaxSheep} 只羊只结算一次");
        var station = new SheepRound();
        station.TryStart(1000);
        Check(!station.UseToyShot(), "善良阶段不可使用玩具炮");
        station.Force(Polarity.Chase);
        station.ClearDarkSheep(3);
        Check(station.ChaseCapacity == 97 && station.Darkness == 3985 && station.Score == 0, "黑羊减员只增加 CATCH 进度");
        for (int i=0; i<5; i++) station.UseToyShot();
        Check(!station.UseToyShot() && station.ToyReload == 600, "五次后弹药用尽");
        station.Force(Polarity.Chase);
        Check(station.ChaseCapacity == 97, "重复黑化不补羊");
        station.Force(Polarity.Catch);
        station.Force(Polarity.Chase);
        Check(station.ChaseCapacity == 100 && station.ToyAmmo == 0, "重新黑化补羊不补弹");
        station.Tick(599);
        Check(station.ToyAmmo == 0, "补弹前仍然不可用");
        station.Tick(1);
        Check(station.ToyAmmo == 5, "十分钟补满五发");
        var drift=new SheepRound();
        drift.TryStart(0);
        drift.Tick(6.67f);
        drift.Tick(1);
        Check(drift.SwitchRemaining==1 && drift.Side==Polarity.Catch,"自动过线留足两秒");
        var cycle = new SheepRound();
        cycle.TryStart(2000);
        cycle.Tick(1);
        Check(cycle.Darkness==3, "自然摆动每秒3点");
        for (int i=1; i<1333; i++) cycle.Tick(1);
        cycle.Tick(1f/3);
        Check(cycle.Darkness==4000 && cycle.Side==Polarity.Chase, "自然摆动到黑化端");
        for (int i=0; i<1333; i++) cycle.Tick(1);
        cycle.Tick(1f/3);
        Check(cycle.Darkness==0 && cycle.RunTotal==4000 && cycle.CatchTotal==4000 && cycle.Side==Polarity.Catch, "自然摆动完整往返");
        drift.Force(Polarity.Catch);
        Check(drift.SwitchRemaining==0 && drift.SwitchFeedback==0 && drift.Darkness==0,"主人之手取消预警");
        drift.Push(2200,0);
        drift.SetPaused(true);
        drift.TryEnd();
        Check(drift.TryStart(-1) && drift.RunTotal==0 && drift.CatchTotal==0 && drift.SwitchRemaining==0 && drift.Side==Polarity.Chase,"结束后重开清除预警");
        var gifts = new SheepRound();
        gifts.TryStart(-1);
        gifts.Push(0, 604);
        Check(gifts.Darkness == 1397 && gifts.Side == Polarity.Chase && gifts.Predict(0) == 2,
            "1397 立即预警，仍保持逃跑");
        gifts.Tick(1);
        gifts.Push(0, 20);
        Check(gifts.SwitchRemaining == 1, "追加净化不重置倒计时");
        gifts.Tick(1);
        Check(gifts.Side == Polarity.Catch && gifts.Purifications == 1, "满两秒切换抓羊");
        gifts.Push(643, 0);
        gifts.Tick(1.5f);
        gifts.Push(0, 1);
        Check(gifts.SwitchRemaining == .5f, "反向礼物不打断倒计时");
        gifts.Push(1, 0);
        gifts.Force(Polarity.Catch);
        Check(gifts.Side == Polarity.Catch && gifts.SwitchFeedback == 0, "强制换边仍立即生效");
        var q=new ToyGiftQueue();
        q.Enqueue("Owner Foot",1);
        q.Enqueue("Gift19",100);
        int dispatched=q.Dispatch(32,null);
        Check(dispatched==32 && q.LabWaiting==69,"大连送分帧不丢份数");
        q.Dispatch(128,null);
        Check(q.Counts[18]==100 && q.Counts[19]==1 && q.LabWaiting==0,"单送和百连送分发数");
        Check(!q.Enqueue("unknown",1) && !q.Enqueue("Gift19",0),"拒绝无效指令与数量");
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
        while (hud.LabDone(1) < 11) yield return "等待星星单送加十连结算";
        if (hud.LabDone(1) != 11) throw new InvalidOperationException("星星执行次数异常");
        Debug.Log("STAR MODEL PASS: imported mesh, candy shader and 11 impacts");
    }

    internal static IEnumerator<string> DiceModels(SheepArena arena, SheepHud hud)
    {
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
        if (hud.LabDone(2) != 27 || round.Darkness > 1980 || round.Side != Polarity.Chase ||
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
        while (h.LabDone(9) < 2 || h.LabDone(13) < 1 || h.LabDone(17) < 2)
            yield return "等待两组分身、发射器和两组火车出场";
        int cloneActors = 0, trains = 0;
        foreach (var sceneTransform in a.GetComponentsInChildren<Transform>(true))
        {
            if (sceneTransform.name == "Shepherd Echo") cloneActors++;
            if (sceneTransform.name == "Toy Locomotive") trains++;
        }
        Require(cloneActors == 6 && trains == 6, "两份各生成六个分身和六辆火车");
        Require(GameObject.Find("Toy Blaster") != null, "玩具发射器出场");
        ToyDashSmoke.Capture("gift-spectacle-launch");
        while (h.LabDone(14) < 4) yield return "等待四份老虎机跨两批开奖";
        Require(h.LabDone(14) == 4, "老虎机每份独立开奖");
        ToyDashSmoke.Capture("gift-spectacle-slots");
        h.LabRestart();
        while (a.WildCount < 10) yield return "重开观众互动回归";

        Require(h.ReceiveLiveGift("named_sheep", 1, "First Viewer", null, "first") &&
            h.ReceiveLiveGift("named_sheep", 2, "First Viewer", null, "first") &&
            h.ReceiveLiveGift("named_sheep", 1, "Second Viewer", null, "second"), "冠名礼物接收");
        while (h.LabDone(2) < 4) yield return "等待两位观众冠名";
        var namedTags = a.GetComponentsInChildren<TextMesh>();
        Require(Array.Exists(namedTags, tag => tag.text.Contains("First Viewer  ×3")) &&
            Array.Exists(namedTags, tag => tag.text.Contains("Second Viewer  ×1")), "同人续送原羊，不同观众分别认领");
        long initialDarkness = r.Darkness;
        Require(h.ReceiveLiveComment("888") && !h.ReceiveLiveComment("6 8") && !h.ReceiveLiveComment("hello"),
            "重复数字仅一条，混合方向拒绝");
        yield return "评论黑化";
        Require(r.Darkness == initialDarkness + 1, "评论黑化恰好一点");
        Require(h.ReceiveLiveComment("66"), "评论净化接收");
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
        Require(a.ProtectionSeconds <= 3f && a.BubbleFlightSeconds == 0, "单送最多三秒");
        Require(h.ReceiveLiveGift("弹飞泡泡", 10, "Flight Tester", null), "十连接收");
        while (a.ActiveBubbleSender != "Flight Tester") yield return "等待十连合并生效";
        Require(a.BubbleFlightSeconds > 4.5f, "十连触发主播飞行");
        Require(h.ReceiveLiveGift("bounce_bubble", 50, "Flock Tester", null), "五十连接收");
        while (a.ActiveBubbleSender != "Flock Tester") yield return "等待五十连合并生效";
        Require(a.BubbleFlightSeconds > 4.5f, "五十连触发飞行");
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
        Require(r.Side==Polarity.Catch && !r.King && a.LabFollowers==0,"主人之手越过锁定并散队");
        h.ReceiveLiveGift("Blacken Flock S",2,"测试观众",null);
        while(h.LabDone(6)<2) yield return "两份小黑化翅膀并行生效，约 3 秒";
        Require(r.Darkness==80 && h.LabAccepted(6)==2 && h.LabDone(6)==2,"两份翅膀完整执行，黑化值 80");
        h.ReceiveLiveGift("Owner Foot",3,"测试观众",null);
        h.ReceiveLiveGift("Owner Hand",3,"测试观众",null);
        while(h.LabDone(18)<4) yield return "等待十秒追踩结束后净化";
        Require(h.LabDone(19)==2 && h.LabDone(18)==4 && r.Darkness==0 && !r.King,"大脚批次只执行一轮，随后三次净化");
        r.LabSetSheep(SheepRound.MaxSheep - 1);
        while(r.Status==RoundStatus.Playing)
        {
            a.LabApproach(false);
            yield return $"{SheepRound.MaxSheep - 1} 只羊实抓最后一只羊";
        }
        Require(r.Score==SheepRound.TargetScore && r.Status==RoundStatus.Cleared,$"{SheepRound.MaxSheep} 只羊胜利结算");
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
