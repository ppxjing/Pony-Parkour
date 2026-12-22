using System.Collections.Generic;
using UnityEngine;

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

        // 羊球直径 5 以内保留原尺寸，之后场景礼物与羊球同比例放大。
        const float GiftReferenceDiameter = 5f;

        float WorldGiftScale => HasContactBall ? Mathf.Max(1f, radius * 2f / GiftReferenceDiameter) : 1f;

        // Use the horizontal footprint used by TouchesBall, including after wall correction.
        bool ClearOfFlock(Vector3 point, float margin)
        {
            if (!HasContactBall) return true;
            var delta = point - flockCenter;
            float clearance = radius + margin;
            return delta.x * delta.x + delta.z * delta.z >= clearance * clearance;
        }

        // Extend the original ground offset just far enough to exit the flock along that ray.
        Vector3 GiftOffset(Vector3 origin, Vector3 offset, float margin)
        {
            if (ClearOfFlock(origin + offset, margin)) return offset;
            var direction = offset.normalized;
            var center = Vector3.ProjectOnPlane(flockCenter - origin, Vector3.up);
            float along = Vector3.Dot(center, direction);
            float reach = radius + margin;
            float exit = along + Mathf.Sqrt(Mathf.Max(0f, reach * reach - center.sqrMagnitude + along * along));
            return direction * (exit + .05f);
        }

        // Ground clearance alone still lets the ball hide an entrance directly behind it.
        Vector3 GiftFlankOffset(Vector3 feet, Vector3 offset, Vector3 side, float margin)
        {
            if (WorldGiftScale > 1f)
            {
                float lateral = Vector3.Dot(feet + offset - flockCenter, side);
                float blend = Mathf.SmoothStep(0f, 1f, WorldGiftScale - 1f);
                offset += side * (Mathf.Max(0f, radius + margin - lateral) * blend);
            }
            return GiftOffset(feet, offset, margin);
        }

        // Apply only to the gameplay camera. Keep animation poses, placement and hit tests
        // in world units, including on frames where the same gift is rendered twice.
        readonly List<(Transform model, Vector3 scale)> giftRenderScales = new(32);

        void OnEnable()
        {
            Camera.onPreCull += FrameWorldGifts;
            Camera.onPostRender += RestoreWorldGifts;
        }

        void RestoreWorldGifts(Camera camera)
        {
            if (camera != view) return;
            foreach (var (model, scale) in giftRenderScales)
                if (model) model.localScale = scale;
            giftRenderScales.Clear();
        }

        void FrameWorldGifts(Camera camera)
        {
            if (camera != view) return;
            RestoreWorldGifts(camera);
            if (radius * 2f <= GiftReferenceDiameter || !ball || !ball.gameObject.activeInHierarchy ||
                MiniGame || RocketViewActive || creatorActive || DiscoPlaying) return;

            float multiplier = WorldGiftScale;
            void ScaleGift(Transform model)
            {
                if (!model || !model.gameObject.activeInHierarchy) return;
                giftRenderScales.Add((model, model.localScale));
                model.localScale *= multiplier;
            }

            foreach (var peel in bananaRoots.Values) ScaleGift(peel);
            foreach (var wolf in namedSheep) ScaleGift(wolf.Visual);
            foreach (var box in parcels) ScaleGift(box.Root);
            foreach (var gift in spectacle)
            {
                if (gift.Bombs != null)
                    foreach (var bomb in gift.Bombs) ScaleGift(bomb.Body);
                if (gift.Slot == 9 && gift.Actors != null)
                    foreach (var clone in gift.Actors) ScaleGift(clone);
            }
        }

        // Naturally replenished white sheep. Comment drops and wolf capacity are separate.
        public int NightWhiteCount => Round.Difficulty switch
        {
            GameDifficulty.Easy => DayPopulation,
            GameDifficulty.Normal => 400,
            _ => 300
        };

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
