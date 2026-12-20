using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // The crowd shares one streak. A burst still drops every animal, but only one
        // can sit on the shepherdess at once, even for a single batched ADD command.
        const float BonkWindow = 2.5f, BonkHit = .26f, BonkRelease = .59f;
        internal const int MaxCommentStreak = 5;
        internal int CommentStreak => actionTime - lastAdd <= BonkWindow ? commentStreak : 0;
        internal float CommentPulse => Mathf.Clamp01(1 - (actionTime - lastAdd) / .36f);
        int commentStreak;
        float lastAdd, nextBonk;
        bool pendingBonk;
        AudioClip commentBoing;
        Transform bonkStars;
        float starsStarted;
        int starTier;

        bool CanBonk => shepherdPose && player.enabled && !FlockPoseBlocked && !MiniGame &&
            !PremiumActive && !shepherdPose.FlockPose && !RocketViewActive &&
            player.TrainFlip >= 1f && player.BlastPhase >= 1f && player.BananaSlowRemaining <= 0;

        void CountCommentBonk(int count)
        {
            commentStreak = Mathf.Min(MaxCommentStreak, CommentStreak + Mathf.Min(count, MaxCommentStreak));
            lastAdd = actionTime;
            pendingBonk = true;
        }

        void ResetCommentBonks()
        {
            pendingBonk = false;
            commentStreak = 0;
            nextBonk = 0;
            if (bonkStars) bonkStars.gameObject.SetActive(false);
        }

        void BeginCommentBonk(CommentDrop drop)
        {
            pendingBonk = false;
            nextBonk = actionTime + .82f;
            drop.Bonk = commentStreak >= MaxCommentStreak ? 3 : commentStreak >= 3 ? 2 : 1;
            drop.Side = Vector3.Dot(drop.Ground - player.FootPosition, view.transform.right) > 0 ? 1 : -1;
            PoseCommentDrop(drop, 0);
        }

        void PoseCommentDrop(CommentDrop drop, float flight)
        {
            var animal = drop.Animal;
            var root = animal.Agent.transform;
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            bool night = Round.Side == Polarity.Chase;
            float strength = (drop.Bonk - 1) * .5f;
            float hitAge = drop.Age - BonkHit;
            float fall = Mathf.Clamp01(drop.Age / BonkHit);
            float squash = Mathf.SmoothStep(0, 1, hitAge / .065f) *
                           Mathf.SmoothStep(1, 0, (hitAge - .14f) / .19f);
            float sway = Mathf.Sin(hitAge * 24f) * squash;
            if (flight == 0)
            {
                var hat = CanBonk
                    ? shepherdPose.PoseCommentBonk(squash * (.67f + .46f * strength), sway, height)
                    : player.FootPosition + Vector3.up * height;
                drop.Launch = hat + Vector3.up * (height * (night ? .095f : .035f));
                root.position = drop.Launch + Vector3.up * (height * 1.45f * (1 - fall * fall));
                if (hitAge >= 0 && hitAge < Time.deltaTime && CanBonk) BonkImpact(drop.Bonk);
            }
            else
            {
                // Release in world space so running away doesn't drag the landing target.
                root.position = Vector3.Lerp(drop.Launch, drop.Ground, flight) +
                    Vector3.up * (4 * flight * (1 - flight) * height * (.68f + .22f * strength));
            }

            var toCamera = Vector3.ProjectOnPlane(view.transform.position - drop.Launch, Vector3.up);
            var facing = toCamera.sqrMagnitude > .001f ? Quaternion.LookRotation(toCamera) : Quaternion.identity;
            float roll = drop.Side * (22 * (1 - fall) + 360 * Mathf.SmoothStep(0, 1, flight)) + 17 * sway;
            animal.Visual.rotation = facing * Quaternion.Euler(0, drop.Side * (night ? 43 : 18), roll);

            // Normalize the two very different silhouettes during the gag. Always return
            // the original role scale before the agent joins the flock.
            float modelHeight = night ? .42f * NightWolfScale : NormalSheepDepth;
            // The camera backs away from a large flock. Keep the gag legible at that distance.
            float depth = view.WorldToViewportPoint(drop.Launch).z;
            float readableHeight = Mathf.Clamp(depth * .30f, height, height * 2.25f);
            float seatScale = readableHeight * (.48f + .44f * strength) /
                              Mathf.Max(.001f, modelHeight * Mathf.Abs(root.lossyScale.y));
            float scale = Mathf.SmoothStep(seatScale, animal.VisualSize, flight);
            float flat = squash * (night ? .18f : .24f + .18f * strength);
            animal.Visual.localScale = new Vector3(1 + flat, 1 - flat, 1 + flat) * scale;
            // Roll about the belly instead of the hooves.
            animal.Visual.position = root.position + (Vector3.up - animal.Visual.up) *
                (.5f * modelHeight * Mathf.Abs(animal.Visual.lossyScale.y) * Mathf.Sin(Mathf.PI * flight));
        }

        void BonkImpact(int tier)
        {
            if (!commentBoing) commentBoing = MakeContactSound("Hat spring", 155, 1050, .29f);
            feedbackAudio.PlayOneShot(commentBoing, .31f, 0, 1.38f - .22f * tier);
            if (!bonkStars)
            {
                bonkStars = new GameObject("Comment stars").transform;
                bonkStars.SetParent(transform, false);
                for (int i = 0; i < 5; i++)
                {
                    var star = new GameObject("Star");
                    star.transform.SetParent(bonkStars, false);
                    AddFlatStar(star);
                }
            }
            starsStarted = actionTime;
            starTier = tier;
            bonkStars.gameObject.SetActive(true);
            TickBonkStars();
        }

        void TickBonkStars()
        {
            if (!bonkStars || !bonkStars.gameObject.activeSelf) return;
            float age = actionTime - starsStarted;
            if (age >= .75f || !CanBonk)
            {
                bonkStars.gameObject.SetActive(false);
                return;
            }
            float h = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            bonkStars.SetPositionAndRotation(player.FootPosition + Vector3.up * (h * (.95f + .32f * age)),
                view.transform.rotation);
            float size = h * (.12f + .03f * starTier) * Mathf.SmoothStep(1, 0, (age - .5f) / .25f);
            for (int i = 0; i < bonkStars.childCount; i++)
            {
                var star = bonkStars.GetChild(i);
                float turn = i / 5f + age * 1.75f;
                Vector3 direction = PeelDirection(turn);
                star.localPosition = Quaternion.Euler(71, 0, -12) * direction * (h * (.43f + .1f * starTier));
                float clearFace = Mathf.SmoothStep(0, 1, Mathf.Abs(direction.x) * 2 + age * 3 - .75f);
                star.localScale = Vector3.one * (size * clearFace);
                star.localRotation = Quaternion.Euler(0, 0, turn * 270);
            }
        }
    }
}
