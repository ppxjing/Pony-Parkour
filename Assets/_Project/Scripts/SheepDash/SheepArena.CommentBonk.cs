using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Only one animal can sit on the hat at a time. Extra drops still join the flock.
        // Leave the hat just before the shepherdess starts springing back at +.39s.
        const float BonkHit = .38f, BonkRelease = BonkHit + .36f;
        float nextBonk;
        bool pendingBonk;
        AudioClip commentBoing;
        Transform bonkStars;
        float starsStarted;
        static readonly int BonkFocus = Shader.PropertyToID("_BonkFocus");
        static readonly int BonkRider = Shader.PropertyToID("_BonkRider");
        readonly LineRenderer[] bonkTrails = new LineRenderer[4];
        Shader focusShader, originalWool, originalTeam, originalChase;
        bool focusingBonk;
        Material bonkInk;
        CommandBuffer bonkOutline;
        Camera outlineCamera;
        const CameraEvent OutlineEvent = CameraEvent.BeforeImageEffects;
        static readonly int Silhouette = Shader.PropertyToID("_BonkSilhouette");
        static readonly int DistanceRow = Shader.PropertyToID("_BonkDistanceRow");

        void ReleaseBonkOutline()
        {
            if (bonkOutline == null) return;
            if (outlineCamera) outlineCamera.RemoveCommandBuffer(OutlineEvent, bonkOutline);
            bonkOutline.Release();
            bonkOutline = null;
            outlineCamera = null;
        }

        // Outline only the sheep performing the hat drop.
        void DrawBonkOutline()
        {
            if (!focusingBonk || !view || !isActiveAndEnabled)
            {
                ReleaseBonkOutline();
                return;
            }
            if (!bonkInk)
            {
                var shader = Resources.Load<Shader>("ToyDash/BonkOutline");
                if (!shader || !shader.isSupported) return;
                bonkInk = new Material(shader);
            }
            if (outlineCamera != view)
            {
                ReleaseBonkOutline();
                outlineCamera = view;
                bonkOutline = new CommandBuffer { name = "Comment animal outline" };
                view.AddCommandBuffer(OutlineEvent, bonkOutline);
            }
            var cmd = bonkOutline;
            cmd.Clear();
            // Keep the stroke proportional to the short edge in landscape and portrait.
            float aspect = Mathf.Clamp(view.aspect, .25f, 4f);
            int w = Mathf.RoundToInt(360 * Mathf.Max(1, aspect));
            int h = Mathf.RoundToInt(360 * Mathf.Max(1, 1/aspect));
            bonkInk.SetVector("_BonkStep", new Vector4(1f/w,1f/h,0,0));
            cmd.GetTemporaryRT(Silhouette, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            cmd.GetTemporaryRT(DistanceRow, w, h, 0, FilterMode.Point, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            cmd.SetRenderTarget(Silhouette);
            cmd.ClearRenderTarget(false,true,Color.clear);
            foreach (var drop in commentDrops)
            {
                if (!drop.Bonk) continue;
                var s = drop.Animal;
                if (s.Model && s.Model.enabled) cmd.DrawRenderer(s.Model, bonkInk, 0, 0);
            }
            cmd.Blit(Silhouette, DistanceRow, bonkInk, 1);
            cmd.Blit(DistanceRow, Silhouette, bonkInk, 2);
            cmd.Blit(Silhouette, BuiltinRenderTextureType.CameraTarget, bonkInk, 3);
            cmd.ReleaseTemporaryRT(DistanceRow);
            cmd.ReleaseTemporaryRT(Silhouette);
        }

        void FocusComment(bool active)
        {
            if (!active) ReleaseBonkOutline();
            if (!active && !focusingBonk) return;
            if (active && !focusingBonk)
            {
                if (!focusShader) focusShader = Resources.Load<Shader>("ToyDash/FlockSightline");
                if (!focusShader || !focusShader.isSupported || !wildModelMaterial ||
                    !wildModelMaterial.HasProperty("_MainTex")) return;
                originalWool = wildModelMaterial.shader;
                originalTeam = teamModelMaterial.shader;
                originalChase = chaseModelMaterial.shader;
                wildModelMaterial.shader = teamModelMaterial.shader = chaseModelMaterial.shader = focusShader;
            }
            focusingBonk = active;
            float h = active ? SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y) : 0;
            // Keep the skirt and outstretched arms visible down to ground level.
            bool impact = active && bonkStars && bonkStars.gameObject.activeSelf;
            var center = active ? player.FootPosition + Vector3.up * (h * (impact ? .48f : 1)) : Vector3.zero;
            var focus = new Vector4(center.x, center.y, center.z, h * (impact ? 1.36f : 1));
            wildModelMaterial.SetVector(BonkFocus, focus);
            teamModelMaterial.SetVector(BonkFocus, focus);
            chaseModelMaterial.SetVector(BonkFocus, focus);
            if (shellMaterial) shellMaterial.SetVector(BonkFocus, focus);
            if (wolfMaterial) wolfMaterial.SetVector(BonkFocus, focus);
            if (active) return;
            wildModelMaterial.shader = originalWool;
            teamModelMaterial.shader = originalTeam;
            chaseModelMaterial.shader = originalChase;
            foreach (var line in bonkTrails) if (line) line.enabled = false;
        }

        void DrawBonkTrails(Vector3 position, float height, float fall)
        {
            for (int i = 0; i < bonkTrails.Length; i++)
            {
                var line = bonkTrails[i];
                if (!line) line = bonkTrails[i] = PeelLine(transform, 2, .024f, 0);
                line.enabled = fall < 1;
                if (!line.enabled) continue;
                line.useWorldSpace = true;
                line.startWidth = height * .06f;
                float side = (i < 2 ? -1 : 1) * (.57f + .14f * (i%2));
                var start = position + view.transform.right * (side * height)
                    + Vector3.up * height * (.23f + .26f*(i%2));
                line.SetPosition(0, start);
                line.SetPosition(1, start + Vector3.up * height * (.74f + .4f*fall - .28f*(i%2)));
            }
        }

        bool CanBonk => shepherdPose && player.enabled && !FlockPoseBlocked && !MiniGame &&
            !PremiumActive && !shepherdPose.FlockPose && !RocketViewActive &&
            player.TrainFlip >= 1f && player.BlastPhase >= 1f && player.BananaSlowRemaining <= 0;

        Vector3 bonkBallScale = Vector3.one;
        Vector3 beforeBonkScale, beforeBonkPosition;
        bool ballBonked;

        // Apply after gameplay has sampled the rolling center. The parent pivots at the ground.
        void ShowBallBonk()
        {
            if (ballBonked || bonkBallScale == Vector3.one || !ball || !ball.gameObject.activeSelf) return;
            beforeBonkScale = palmSquash.localScale;
            beforeBonkPosition = palmSquash.position;
            palmSquash.localScale = Vector3.Scale(beforeBonkScale, bonkBallScale);
            // Anchor the near edge so a large flattened flock cannot bury the shepherdess.
            var away = Vector3.ProjectOnPlane(beforeBonkPosition - player.FootPosition, Vector3.up).normalized;
            palmSquash.position += away * (radius * Mathf.Max(0, bonkBallScale.x - 1));
            ballBonked = true;
        }

        void RestoreBallBonk()
        {
            if (ballBonked && palmSquash)
            {
                palmSquash.localScale = beforeBonkScale;
                palmSquash.position = beforeBonkPosition;
            }
            ballBonked = false;
            bonkBallScale = Vector3.one;
        }

        void ResetCommentBonks()
        {
            RestoreBallBonk();
            if (shepherdPose) shepherdPose.ResetBonkShape();
            FocusComment(false);
            pendingBonk = false;
            nextBonk = 0;
            if (bonkStars) bonkStars.gameObject.SetActive(false);
        }

        void BeginCommentBonk(CommentDrop drop)
        {
            pendingBonk = false;
            nextBonk = actionTime + (drop.OnBall ? .24f : .82f);
            drop.Bonk = true;
            var paint = new MaterialPropertyBlock();
            paint.SetFloat(BonkRider, 1);
            if (drop.Animal.Model) drop.Animal.Model.SetPropertyBlock(paint);
            drop.Side = Vector3.Dot(drop.Ground - player.FootPosition, view.transform.right) > 0 ? 1 : -1;
            if (!drop.OnBall) PoseCommentDrop(drop, 0);
        }

        const float BallHit = .46f, BallRelease = BallHit + .13f;
        static float BallFlight(float age) => Mathf.Clamp01((age - BallRelease) / .86f);

        void PoseBallDrops()
        {
            for (int i = 0; i < commentDrops.Count; i++)
            {
                var drop = commentDrops[i];
                if (drop.OnBall) PoseCommentDrop(drop, BallFlight(drop.Age));
            }
        }

        void PoseCommentDrop(CommentDrop drop, float flight)
        {
            var animal = drop.Animal;
            var root = animal.Agent.transform;
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            float hit = drop.OnBall ? BallHit : BonkHit;
            float hitAge = drop.Age - hit;
            float fall = Mathf.Clamp01(drop.Age / hit);
            float squash = Mathf.SmoothStep(0, 1, hitAge / .065f) *
                           Mathf.SmoothStep(1, 0, (hitAge - .14f) / .16f);
            float sway = Mathf.Sin(hitAge * 24f) * squash;
            if (drop.OnBall && flight == 0)
            {
                // Track the visible crown through rolling and squash, then launch in world space.
                if (HasContactBall)
                {
                    drop.Launch = ball.position + Vector3.up * (radius * palmSquash.localScale.y);
                    drop.BallRadius = radius;
                }
                root.position = drop.Launch + Vector3.up * (drop.BallRadius * .34f * (1 - fall * fall));
                if (hitAge >= 0 && hitAge < Time.deltaTime)
                {
                    CommentSparkles(drop.Launch, true);
                    PlayCommentSpring();
                }
            }
            else if (flight == 0)
            {
                if (hitAge >= 0 && hitAge < Time.deltaTime && CanBonk) BonkImpact();
                var hat = CanBonk
                    ? shepherdPose.PoseCommentBonk(squash * .24f, sway, height)
                    : player.FootPosition + Vector3.up * height;
                drop.Launch = hat + Vector3.up * (height * .035f);
                root.position = drop.Launch + Vector3.up * (height * 1.14f * (1 - fall * fall * fall));
                DrawBonkTrails(root.position, height, CanBonk ? fall : 1);
            }
            else
            {
                // Release in world space so running away doesn't drag the landing target.
                float arc = drop.OnBall ? drop.BallRadius * .96f : height * 1.36f;
                root.position = Vector3.Lerp(drop.Launch, drop.Ground, flight) +
                    Vector3.up * (4 * flight * (1 - flight) * arc);
            }

            var toCamera = Vector3.ProjectOnPlane(view.transform.position - drop.Launch, Vector3.up);
            var facing = toCamera.sqrMagnitude > .001f ? Quaternion.LookRotation(toCamera) : Quaternion.identity;
            // Show the face through impact, then tumble once clear of the hat.
            float tumble = Mathf.InverseLerp(.18f, 1, flight);
            float roll = drop.Side * (6 * (1 - fall) + 360 * Mathf.SmoothStep(0, 1, tumble)) + 6 * sway;
            float elevation = Mathf.Atan2(view.transform.position.y - root.position.y, toCamera.magnitude);
            float pitch = -Mathf.Clamp(elevation * Mathf.Rad2Deg, 0, 24);
            animal.Visual.rotation = facing * Quaternion.Euler(pitch * (1 - flight), drop.Side * 15, roll);

            float modelHeight = NormalSheepDepth;
            // The camera backs away from a large flock. Keep the gag legible at that distance.
            float depth = view.WorldToViewportPoint(drop.Launch).z;
            float readableHeight = Mathf.Clamp(depth * .30f, height, height * 2.25f);
            if (drop.OnBall) readableHeight = drop.BallRadius * .38f;
            float seatScale = readableHeight * (.48f * 1.8f) /
                              Mathf.Max(.001f, modelHeight * Mathf.Abs(root.lossyScale.y));
            float shrink = drop.OnBall ? Mathf.InverseLerp(.38f, 1, flight) : flight;
            float scale = Mathf.SmoothStep(seatScale, animal.VisualSize, shrink);
            float flat = squash * .13f;
            animal.Visual.localScale = new Vector3(1 + flat, 1 - flat, 1 + flat) * scale;
            // Roll about the belly instead of the hooves.
            animal.Visual.position = root.position + (Vector3.up - animal.Visual.up) *
                (.5f * modelHeight * Mathf.Abs(animal.Visual.lossyScale.y) * Mathf.Sin(Mathf.PI * flight));
        }

        void BonkImpact()
        {
            if (orbit) orbit.ShakeForOwnerFoot(.14f);
            PlayCommentSpring();
            StartBonkStars();
        }

        void PlayCommentSpring()
        {
            if (!commentBoing) commentBoing = MakeContactSound("Hat spring", 155, 1050, .29f);
            feedbackAudio.PlayOneShot(commentBoing, .31f, 0, 1.16f);
        }

        void StartBonkStars()
        {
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
            bonkStars.gameObject.SetActive(true);
            TickBonkStars();
        }

        void TickBonkStars()
        {
            if (!bonkStars || !bonkStars.gameObject.activeSelf) return;
            float age = actionTime - starsStarted;
            if (age >= .75f || !CanBonk)
            {
                if (shepherdPose) shepherdPose.ResetBonkShape();
                bonkStars.gameObject.SetActive(false);
                return;
            }
            // Hold the pancake after the animal takes off, then overshoot and settle.
            float flat = Mathf.SmoothStep(0, 1, age / .055f) *
                         Mathf.SmoothStep(1, 0, (age - .39f) / .08f);
            float spring = Mathf.SmoothStep(0, 1, (age - .47f) / .065f) *
                           Mathf.SmoothStep(1, 0, (age - .535f) / .105f);
            flat += .25f * Mathf.SmoothStep(0, 1, (age - .64f) / .04f) *
                    Mathf.SmoothStep(1, 0, (age - .68f) / .07f);
            shepherdPose.ShapeBonk(flat, spring);
            float spread = 1 + .9f * flat - .27f * spring;
            bonkBallScale = new Vector3(spread, 1 - .84f * flat + .65f * spring, spread);
            float h = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            bonkStars.SetPositionAndRotation(player.FootPosition + Vector3.up * (h * (.95f - .62f * flat + .46f * spring)),
                view.transform.rotation);
            float burst = 1 - Mathf.SmoothStep(0, 1, age / .32f);
            float size = h * (.21f + .17f * burst) * Mathf.SmoothStep(1, 0, (age - .5f) / .25f);
            for (int i = 0; i < bonkStars.childCount; i++)
            {
                var star = bonkStars.GetChild(i);
                float turn = i / 5f + age * 1.75f;
                Vector3 direction = PeelDirection(turn);
                star.localPosition = Quaternion.Euler(71, 0, -12) * direction * (h * (.72f + .14f * burst + .24f * flat));
                float clearFace = Mathf.SmoothStep(0, 1, Mathf.Abs(direction.x) * 2 + age * 3 - .75f);
                star.localScale = Vector3.one * (size * clearFace);
                star.localRotation = Quaternion.Euler(0, 0, turn * 270);
            }
        }
    }
}
