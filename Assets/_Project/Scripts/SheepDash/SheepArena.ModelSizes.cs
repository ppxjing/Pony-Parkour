namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // 模型尺寸倍率。1f 为上一版森林地图的原始大小，2f 为两倍。
        // 调整后保存，等 Unity 编译完成再开始一局。请使用大于 0 的数值。
        public const float SheepModelScale = 1f;      // 白羊、礼物白羊
        public const float WolfModelScale = 1f;       // 夜狼、冠名狼
        public const float ShepherdModelScale = 1f;   // 牧羊女、跟随镜头
        public const float SheepBallScale = 1f;       // 羊球及其表面的羊
        public const float GiftModelScale = 1f;       // 独立的场景礼物模型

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
