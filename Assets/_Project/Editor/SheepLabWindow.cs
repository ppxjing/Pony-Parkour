using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ToyDash;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class SheepLabWindow : EditorWindow
{
    internal const string ScenePath="Assets/_Project/Scenes/ToyDash_Playtest.unity";
    [MenuItem("Tools/Toy Dash/抓羊测试台")]
    public static void Open()
    {
        var w=GetWindow<SheepLabWindow>("抓羊测试台");
        w.minSize=new Vector2(390,440);
        w.Show();
    }

    private SheepArena arena;
    private SheepHud hud;
    private Vector2 scroll;
    private int tab,sheepCount=SheepRound.MaxSheep - 1,dark=2000,amount=100,slot=19,count=1,frame;
    private string viewer="测试观众",stage="",lastIssue="",lastState="",verdict="";
    private readonly List<string> entries=new();
    private IEnumerator<string> run;
    private double deadline,nextPaint;
    private int errors,initialErrors;
    private static readonly int[] activeSlots = Enumerable.Range(0,ToyGiftQueue.Commands.Length)
        .Where(i=>!SheepHud.EffectsUnsupported(i) && !SheepHud.GiftHidden(i)).ToArray();
    private readonly string[] names=ToyGiftQueue.Effects.Select((name,i)=>$"{i+1:00}  "+(name.Length==0?"占位，未接入效果":name)).ToArray();
    private void OnEnable()
    {
        EditorApplication.update+=Poll;
        Application.logMessageReceived+=OnLog;
    }
    private void OnDisable()
    {
        Stop("测试窗口已关闭");
        EditorApplication.update-=Poll;
        Application.logMessageReceived-=OnLog;
    }
    private void OnLog(string message,string stack,LogType type)
    {
        if(!EditorApplication.isPlaying || (type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert)) return;
        errors++;
        Record(type+" "+message+" "+stack.Split('\n')[0]);
    }
    private void Record(string text)
    {
        if(entries.Count>=1000) entries.RemoveAt(0);
        entries.Add($"{DateTime.Now:HH:mm:ss.fff}  {text}");
    }
    private void Stop(string result)
    {
        if(run==null)return;
        run.Dispose();
        run=null;
        verdict=result;
        Record(result);
        stage="";
    }
    private string Snapshot()
    {
        var r=arena.Round;
        return $"{r.Status}  {(r.Side==Polarity.Catch?"抓羊":"逃跑")}  黑化 {r.Darkness}  羊数 {r.FlockText}  跟随 {arena.LabFollowers}  野羊 {arena.WildCount}  {arena.KingAction}";
    }
    private void Poll()
    {
        if(EditorApplication.timeSinceStartup>=nextPaint)
        {
            nextPaint=EditorApplication.timeSinceStartup+.15;
            if(EditorApplication.isPlaying)
            {
                if(!arena) arena=UnityEngine.Object.FindFirstObjectByType<SheepArena>();
                if(!hud) hud=UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            }
            Repaint();
        }
        if(!EditorApplication.isPlaying || !arena || !hud){Stop("场景已退出，检查中止");return;}
        if(EditorApplication.isPaused || frame==Time.frameCount)return;
        frame=Time.frameCount;
        string issue=arena.LabIssue();
        if(issue!=null && issue!=lastIssue){errors++;Record("异常  "+issue);}
        lastIssue=issue;
        string state=Snapshot();
        if(state!=lastState){Record(state);lastState=state;}
        if(run==null)return;
        try
        {
            if(EditorApplication.timeSinceStartup>deadline) throw new TimeoutException("超时  "+stage);
            if(!run.MoveNext()){Stop(errors==initialErrors?"场景检查通过":"场景检查出现错误，请查看记录");return;}
            if(stage!=run.Current){stage=run.Current;Record(stage);}
        }
        catch(Exception ex){Stop("失败  "+stage+"  "+ex.Message);}
    }
    private static bool Button(string title)=>GUILayout.Button(title,GUILayout.MinHeight(25));
    private static void Header(string title){GUILayout.Space(7);EditorGUILayout.LabelField(title,EditorStyles.boldLabel);}
    private void OnGUI()
    {
        EditorGUILayout.LabelField("TOY DASH    /    正负极抓羊",EditorStyles.boldLabel);
        bool ready=EditorApplication.isPlaying && arena && hud;
        if(!ready)
        {
            EditorGUILayout.HelpBox("规则自检可直接运行。调局势和模拟礼物需要进入抓羊场景。",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if(Button("打开抓羊场景并运行") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(ScenePath);
                    EditorApplication.EnterPlaymode();
                }
        }
        else
        {
            var r=arena.Round;
            EditorGUILayout.LabelField(Snapshot(),EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField($"无敌 {r.ImmunityRemaining:F1}s    连撞 {r.Combo}");
            EditorGUILayout.LabelField($"待分发 {hud.LabWaiting}    瞬时礼物待执行 {hud.LabBursts}    错误 {errors}");
            using(new EditorGUI.DisabledScope(run!=null))
            using(new EditorGUILayout.HorizontalScope())
            {
                if(Button(r.Status==RoundStatus.Setup?"开始测试局":"清队列并重开"))
                {
                    if(r.Status==RoundStatus.Setup || ConfirmReset()) {hud.LabRestart();Record("重开测试局");}
                }
                if(r.Status==RoundStatus.Paused && Button("解除游戏暂停"))hud.Resume();
                if(Button(EditorApplication.isPaused?"继续运行":"暂停画面"))EditorApplication.isPaused=!EditorApplication.isPaused;
                if(Button("单帧")){EditorApplication.isPaused=true;EditorApplication.Step();}
            }
        }
        if(run!=null)
        {
            EditorGUILayout.HelpBox(stage,MessageType.Info);
            if(Button("停止自动检查"))Stop("手动中止，保留当前现场");
        }
        if(!string.IsNullOrEmpty(verdict))EditorGUILayout.HelpBox(verdict,MessageType.Info);
        int next=GUILayout.Toolbar(tab,new[]{"局势与角色","模拟送礼","自动检查","记录"});
        if(next!=tab){scroll=Vector2.zero;tab=next;}
        scroll=EditorGUILayout.BeginScrollView(scroll);
        if(tab==3) Logs();
        else if(tab==2) Checks(ready);
        else if(!ready || arena.Round.Status!=RoundStatus.Playing)
            EditorGUILayout.HelpBox("请先开始测试局。若游戏菜单已暂停，点上方解除游戏暂停。",MessageType.Info);
        else using(new EditorGUI.DisabledScope(run!=null))
        {
            if(tab==0) Situations(); else Gifts();
        }
        EditorGUILayout.EndScrollView();
    }
    private static bool ConfirmReset()=>EditorUtility.DisplayDialog("重开本地测试局","会结束当前局并清空待执行礼物。请勿在连接真实直播时运行。","重开","取消");
    private void SetDark(int value)
    {
        dark=value;
        arena.Round.LabSetDarkness(value);
        Record("设黑化值 "+value);
    }
    internal static void DrawFlockSlider(SheepArena arena)
    {
        var r = arena.Round;
        int goal = SheepRound.MaxSheep;
        EditorGUILayout.LabelField($"羊数 {r.SheepCount} / {goal}    羊球直径 {arena.LabBallDiameter:F2} / {SheepArena.MaxFlockDiameter}");
        EditorGUI.BeginChangeCheck();
        int liveCount = EditorGUILayout.IntSlider(Mathf.Min(r.SheepCount, goal), 0, goal);
        if (EditorGUI.EndChangeCheck()) r.LabSetSheep(liveCount);
    }

    private void Situations()
    {
        var r=arena.Round;
        Header("快速切换局势");
        using(new EditorGUILayout.HorizontalScope())
        {
            dark=EditorGUILayout.IntField(dark);
            if(Button("设置黑化值"))SetDark(dark);
        }
        foreach(var row in new[]{new[]{0,1000,1999,2000},new[]{2001,2500,3199,3200},new[]{3599,3600,3999,4000},new[]{4500,SheepRound.MaxSheep-1,SheepRound.MaxSheep,SheepRound.MaxSheep+1}})
            using(new EditorGUILayout.HorizontalScope())
                foreach(int v in row)if(Button(v.ToString()))SetDark(v);
        EditorGUILayout.HelpBox("中间区保留身份。先点 4000，再点 3600、3599 可检查羊王退出。直接设置不清除持续礼物。",MessageType.None);
        Header("等额推条");
        amount=Mathf.Clamp(EditorGUILayout.IntField("基础点数",amount),1,1000000);
        using(new EditorGUILayout.HorizontalScope())
        {
            if(Button("净化推条"))r.Push(0,amount);
            if(Button("黑化推条"))r.Push(amount,0);
            if(Button("双方同时推"))r.Push(amount,amount);
        }
        Header("模型大小（仅本次运行，不改变碰撞范围）");
        EditorGUI.BeginChangeCheck();
        int hero = EditorGUILayout.IntSlider("牧羊女 (%)", Mathf.RoundToInt(arena.LabHeroSize * 100), 50, 200);
        int sheep = EditorGUILayout.IntSlider("羊 (%)", Mathf.RoundToInt(arena.LabSheepSize * 100), 50, 200);
        if (EditorGUI.EndChangeCheck()) arena.LabSetSizes(hero / 100f, sheep / 100f);
        if (Button("恢复默认大小")) arena.LabSetSizes(1f, 1f);

        Header("羊数和实际碰撞");
        DrawFlockSlider(arena);
        int goal = SheepRound.MaxSheep;
        using(new EditorGUILayout.HorizontalScope())
        {
            if(Button("清零"))r.LabSetSheep(sheepCount = 0);
            if(Button("半目标"))r.LabSetSheep(sheepCount = goal / 2);
            if(Button("满目标"))r.LabSetSheep(sheepCount = goal);
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            sheepCount=EditorGUILayout.IntField(sheepCount);
            if(Button("设置羊数"))r.LabSetSheep(sheepCount);
            if(Button("剩 1 只"))r.LabSetSheep(1);
            if(Button("差 1 只"))r.LabSetSheep(SheepRound.MaxSheep - 1);
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            if(Button("移到一只羊旁"))verdict=arena.LabApproach(false)?"已移动，等待实际碰撞":"暂时没有可用羊";
            if(Button("移到羊王前方"))verdict=arena.LabApproach(true)?"已移动，请观察冲撞":"羊王尚未落地或未出现";
        }
        EditorGUILayout.HelpBox("测试局势会影响当前运行中的游戏。按 Esc 可释放鼠标，切回游戏继续操作。",MessageType.None);
    }
    private void Send(int i,int n)
    {
        bool ok=hud.ReceiveLiveGift("Gift"+(i+1).ToString("00"),n,viewer,null,"lab:"+viewer);
        Record((ok?"已接收  ":"拒绝  ")+names[i]+" ×"+n);
    }
    private void Gifts()
    {
        EditorGUILayout.HelpBox("本地模拟从游戏收礼入口开始，不发送真实礼物。按各礼物的生效节点计数。",MessageType.Info);
        viewer=EditorGUILayout.TextField("模拟昵称",viewer);
        slot=EditorGUILayout.IntPopup("礼物",slot,activeSlots.Select(i=>names[i]).ToArray(),activeSlots);
        count=Mathf.Clamp(EditorGUILayout.IntField("份数",count),1,1000);
        EditorGUILayout.LabelField("价格", SheepHud.LabGiftPrice(slot) is int price
            ? $"单价 {price} coins × {count} 份，合计 {price * count} coins"
            : "未配置单价");
        using(new EditorGUILayout.HorizontalScope())
        {
            foreach(int n in new[]{1,10,50,100})if(Button("×"+n))Send(slot,n);
            if(Button("发送 "+count))Send(slot,count);
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            if(Button("分三次 1+3+6")){Send(slot,1);Send(slot,3);Send(slot,6);}
            if(Button("手 → 脚 → 手")){Send(18,1);Send(19,1);Send(18,1);}
        }
        Header("本次累计");
        for(int i=0;i<names.Length;i++)
        {
            if(i!=slot && hud.LabAccepted(i)==0)continue;
            EditorGUILayout.LabelField(names[i],EditorStyles.boldLabel);
            long done=hud.LabDone(i),skip=hud.LabSkipped(i),total=hud.LabAccepted(i);
            EditorGUILayout.LabelField($"接收 {total} · 分发 {hud.LabDispatched(i)} · 生效 {done} · 待完成 {total-done-skip}");
            if(hud.LabBlocked(i) is string reason) EditorGUILayout.LabelField(reason);
        }
        if(Button("清空待执行礼物和计数") && EditorUtility.DisplayDialog("清空队列","会取消持续效果和未执行的礼物，保留当前羊数和黑化值。","清空","取消"))
        {hud.LabClear();Record("已清空队列及计数");}
    }
    private int stressMode;
    private readonly string[] stressNames = { "每秒 5 份", "每秒 50 份", "每秒 200 份", "单人千连", "净化与黑化对冲", "全礼物混合 5 分钟" };

    private void Checks(bool ready)
    {
        using(new EditorGUI.DisabledScope(run!=null))
        {
            Header("独立规则检查");
            EditorGUILayout.LabelField("检查翻转边界、羊王、端点、无敌、胜负和连送。不会改变当前对局。",EditorStyles.wordWrappedLabel);
            if(Button("运行规则自检"))
            {
                int failed=SheepLabChecks.Rules(Record);
                verdict=failed==0?"规则自检通过，详情见记录":$"规则失败 {failed} 项，详情见记录";
            }
            Header("礼物压力测试");
            stressMode=EditorGUILayout.Popup("负载",stressMode,stressNames);
            EditorGUILayout.LabelField("默认发礼 30 秒，混合模式 300 秒。停止发送后保留队列，便于继续观察。", EditorStyles.wordWrappedLabel);
            using(new EditorGUI.DisabledScope(!ready || UnityEngine.Object.FindFirstObjectByType<TikTokLocalBridge>()))
                if(Button("重开并压测") && ConfirmReset())
                {
                    EditorApplication.isPaused=false;
                    initialErrors=errors;
                    deadline=EditorApplication.timeSinceStartup+400;
                    stage="准备压测";
                    verdict="";
                    run=SheepLabChecks.Stress(arena,hud,stressMode,Record);
                }
            Header("实机场景检查");
            EditorGUILayout.LabelField("会重开一局。自动抓羊、召唤羊王、净化散队、测试连送并实抓最后一只羊。运行期间请勿操作游戏。",EditorStyles.wordWrappedLabel);
            using(new EditorGUI.DisabledScope(!ready))
                if(Button("重开并运行场景检查") && ConfirmReset())
                {
                    EditorApplication.isPaused=false;
                    initialErrors=errors;
                    deadline=EditorApplication.timeSinceStartup+90;
                    stage="准备测试";
                    verdict="";
                    run=SheepLabChecks.Scene(arena,hud,Record);
                }
        }
    }
    private void Logs()
    {
        if(Button("导出最近 1000 条记录"))
        {
            Directory.CreateDirectory("Logs/SheepLab");
            var path=Path.GetFullPath($"Logs/SheepLab/{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
            File.WriteAllLines(path,entries);
            EditorUtility.RevealInFinder(path);
        }
        if(run==null && Button("清空记录")){entries.Clear();errors=0;verdict="";}
        for(int i=entries.Count-1;i>=Math.Max(0,entries.Count-120);i--)
            EditorGUILayout.LabelField(entries[i],EditorStyles.wordWrappedLabel);
    }
}
