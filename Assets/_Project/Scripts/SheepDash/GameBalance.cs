namespace ToyDash
{
    // 森林模式调参表。修改后保存，等待 Unity 编译完成，再开始新一局。
    // 目标数和黑夜开关以玩家已保存的选择为先。速度和概率用小数表示，时间单位为秒。
    internal static class GameBalance
    {
        // ① 各档难度。三元组从左到右为「开局、完成一半、达标」，中间自动插值。
        // goal 默认目标 | night 黑夜规则 | flee 白羊逃跑倍率 | pursuit 普通狼追击倍率
        // wave 攻击波次间隔 | first 首只大狼所需羊数 | cap 大狼上限
        // whites 夜晚白羊 | wolves 夜晚基础狼群（含大狼）| close 同时近身攻击上限
        internal static readonly Mode Easy = new Mode(
            goal: 3000, night: Night.OptionalOn, flee: .70f, pursuit: .80f,
            wave: 2.5f, first: 300, cap: 3,
            whites: (400, 300, 200), wolves: (60, 100, 140), close: (2, 4, 6));

        internal static readonly Mode Normal = new Mode(
            goal: 5000, night: Night.OptionalOn, flee: 1f, pursuit: .90f,
            wave: 2f, first: 200, cap: 4,
            whites: (280, 200, 120), wolves: (100, 150, 200), close: (4, 8, 14));

        internal static readonly Mode Hard = new Mode(
            goal: 8000, night: Night.OptionalOn, flee: 0.95f, pursuit: .95f,
            wave: 1.5f, first: 100, cap: 5,
            whites: (210, 150, 90), wolves: (110, 150, 210), close: (8, 12, 18),
            strictPursuit: true); // 困难模式短冲刺也受追击倍率限制，近距离不再额外减速

        // ② 开局、目标、昼夜。Required 强制开启，OptionalOn 可关闭，OptionalOff 默认关闭。
        internal enum Night { Required, OptionalOn, OptionalOff }
        internal const int StartingSheep = 10;
        internal const int MinGoal = 3000, MaxGoal = 20000;
        internal const int PhaseSeconds = 180;       // 白天、黑夜各自持续时间
        internal const float WarningSeconds = 3f;    // 昼夜切换预警
        internal const float SettlementSeconds = 10f; // 胜负结算倒计时

        // ③ 森林白羊。场景 Inspector 的数量覆盖值为 0 时使用这里的数量。
        internal const int FieldSheepCount = 500;    // 白天全场
        internal const int NearbySheepCount = 205;   // 其中近身活动的数量
        internal const float AlertDistance = 4f;     // 警戒距离（米）
        internal const float WhiteSheepSpeedScale = .8f; // 白羊基础速度倍率，逃跑时再乘 flee
        internal const int EarlyFlockLimit = 100;    // 森林中低于此羊数时遇到滚球也直跑
        internal const float EscapeHopChance = .30f; // 满足起跳条件时的概率
        internal const int ForwardHopsPerSideHop = 4; // 每几次前跳允许一次侧跳，0 表示只前跳
        internal const float HopSeconds = .48f, HopHeight = .72f;
        internal const float HopCheckMin = 1.25f, HopCheckMax = 2.25f, HopCooldown = 2f;

        // ④ 狼群。第一只出现后按实际羊数递增，跟胜利目标无关。
        internal const int SheepPerExtraWolf = 500; // 必须大于 0
        internal const int WolfDamage = 1, LargeWolfDamage = 5;
        internal const float LargeWolfScale = 1.8f; // 相对普通狼
        internal const float LargeWolfSpeed = 1.15f; // 乘追击倍率，最高为牧羊女跑速
        internal const int WolvesPerWave = 8;        // 单波最多命中次数
        internal const float BiteWindow = .5f;       // 首次命中后的有效窗口
        internal const double RespawnSeconds = 1.5;  // 武器击退后补充狼群的间隔

#if UNITY_5_3_OR_NEWER
        // 大型狼皮肤，按红、绿、蓝顺序填写 0–1 的数值，最后一位保持 1。
        internal static readonly UnityEngine.Vector4 FurShadow = new(.02f, .14f, .36f, 1f);
        internal static readonly UnityEngine.Vector4 FurLight = new(.38f, .82f, 1f, 1f);
        internal static readonly UnityEngine.Vector4 FurTips = new(.60f, .22f, .08f, 1f);
        internal static readonly UnityEngine.Vector4 FurRim = new(.16f, .62f, .90f, 1f);
        internal static readonly UnityEngine.Vector4 WolfEyes = new(1f, .56f, .04f, 1f);
#endif

        // ⑤ 连续受击保护。按攻击波次计算，同一波多次命中只计一次。
        internal const double RepeatWaveSeconds = 6, RecoverySeconds = 10;
        internal const int ReliefLevels = 2;         // 保护等级上限
        internal const int FewerWolvesPerLevel = 2;  // 每级减少的近身攻击狼
        internal const int MinCloseWolves = 1;
        internal const float SpeedLossPerLevel = .05f; // 每级降低的追击比例
        // 夜间被狼吃掉的羊计入损失，收羊抵消损失，平稳时每秒消退。
        internal const int LossPerBiteRelief = 12, MaxBiteRelief = 3;
        internal const double LossDecayPerSecond = 1;

        // 以下为配置读取逻辑，日常调参只改上面。
        internal static Mode For(GameDifficulty mode) => mode switch
        {
            GameDifficulty.Easy => Easy,
            GameDifficulty.Normal => Normal,
            _ => Hard
        };

        internal sealed class Mode
        {
            internal readonly int Goal, First, Cap;
            internal readonly float Flee, Pursuit, Wave;
            internal readonly bool StrictPursuit, CanToggleNight, NightEnabled;
            internal readonly (int start, int mid, int end) Whites, Wolves, Close;

            internal Mode(int goal, Night night, float flee, float pursuit, float wave, int first, int cap,
                (int,int,int) whites, (int,int,int) wolves, (int,int,int) close, bool strictPursuit = false)
            {
                Goal = System.Math.Clamp(goal, MinGoal, MaxGoal);
                CanToggleNight = night != Night.Required;
                NightEnabled = night != Night.OptionalOff;
                Flee = flee;
                Pursuit = pursuit;
                Wave = wave;
                First = first;
                Cap = cap;
                Whites = whites;
                Wolves = wolves;
                Close = close;
                StrictPursuit = strictPursuit;
            }
        }
    }
}
