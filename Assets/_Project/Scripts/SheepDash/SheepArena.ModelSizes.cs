namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // 模型尺寸倍率。1f 为上一版森林地图的原始大小，2f 为两倍。
        // 调整后保存，等 Unity 编译完成再开始一局。请使用大于 0 的数值。
        public const float SheepModelScale = 0.85f;      // 白羊、礼物白羊
        public const float WolfModelScale = 0.85f;       // 夜狼、冠名狼
        public const float ShepherdModelScale = 1.2f;   // 牧羊女、跟随镜头
        public const float SheepBallScale = 0.85f;       // 羊球及其表面的羊
        public const float GiftModelScale = 1f;       // 独立的场景礼物模型

        public const int NightWhiteCount = 100;

        // 森林白天场地数量，填正整数，不改变得分和夜间狼数。
        public const int FieldSheepCount = 500;   // 全场白羊，包含远处静止的羊
        public const int NearbySheepCount = 205;  // 牧羊女周围活动的目标数，包含在全场数量内

        // 运行时可以在 SheepArena 的 Inspector 临时试数值，0 表示沿用上面的设置。
        [UnityEngine.SerializeField, UnityEngine.Min(0)] private int fieldSheepOverride;
        [UnityEngine.SerializeField, UnityEngine.Min(0)] private int nearbySheepOverride;
        public int DayPopulation => ForestActive
            ? System.Math.Max(1, fieldSheepOverride > 0 ? fieldSheepOverride : FieldSheepCount)
            : SheepRound.WildSheepCount;
        private int NearbyTarget => System.Math.Clamp(nearbySheepOverride > 0 ? nearbySheepOverride : NearbySheepCount, 1, DayPopulation);

        // 羊和狼复用同一个寻路对象。切换时抵消父节点已应用的倍率。
        private float IslandScale => islandShore ? ShepherdModelScale : 1f;
        private float ForestScale => ForestActive ? 1.25f * IslandScale : 1f;
        private float WhiteScale => islandShore ? SheepModelScale : 1f;
        private float BallScale => islandShore ? SheepBallScale : 1f;
        private float BaseSheepDepth => sheepModel == animatedSheepModel ? .45f : .76f;
        private float NormalSheepDepth => BaseSheepDepth * WhiteScale;
        private float NightWolfScale => 3.2f * (islandShore ? WolfModelScale / IslandScale : 1f);
    }
}
