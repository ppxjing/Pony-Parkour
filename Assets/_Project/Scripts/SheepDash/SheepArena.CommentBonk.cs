using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        Courier kicker;
        int pendingKicks;
        float kickStart, kickFloor;
        bool struck, kickStars;
        const float Contact = .34f;

        internal bool QueueCommentKicks(int count)
        {
            if (Round.Status != RoundStatus.Playing || count < 1) return false;
            pendingKicks = (int)System.Math.Min(3L, pendingKicks + (long)count);
            return true;
        }

        void TickCommentKick()
        {
            TickBonkStars();
            bool active = kicker != null && kicker.Body.gameObject.activeSelf;
            if (!CanBonk || player.Swimming || player.WatchingCreator)
            {
                if (active) kicker.Body.gameObject.SetActive(false);
                FocusComment(false);
                return;
            }
            if (!active)
            {
                if (pendingKicks == 0 || !player.CanReceiveKick) return;
                if (kicker == null)
                {
                    kicker = new Courier { Body = new GameObject("Comment kicker").transform, Side = 1 };
                    kicker.Body.SetParent(transform, false);
                    BuildCourierBody(kicker, true);
                }
                kicker.Body.gameObject.SetActive(true);
                kicker.Side *= -1;
                kickStart = actionTime;
                struck = false;
            }
            float age = actionTime - kickStart;
            if (age >= .79f && struck)
            {
                kicker.Body.gameObject.SetActive(false);
                FocusComment(false);
                return;
            }
            FocusComment(true);
            float h = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            var away = Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized * kicker.Side;
            var feet = player.FootPosition;
            if (!struck)
            {
                kickFloor = feet.y;
                if (!player.CanReceiveKick)
                {
                    kicker.Body.gameObject.SetActive(false);
                    FocusComment(false);
                    return;
                }
                if (age >= Contact)
                {
                    struck = true;
                    pendingKicks--;
                    shepherdPose.KickDirection = -away;
                    player.KickRequested = true;
                    if (orbit) orbit.ShakeForOwnerFoot(.14f);
                    PlayCommentSpring();
                    StartBonkStars(true);
                    var spark = new ParticleSystem.EmitParams {
                        position = feet + (Vector3.up * .4f + away * .16f) * h,
                        startColor = new Color(1,.76f,.12f), startLifetime = .24f, startSize = h * .09f };
                    for (int i=0; i<12; i++)
                    {
                        spark.velocity = view.transform.rotation * PeelDirection(i/12f) * (h * 2);
                        feedbackBurst.Emit(spark,1);
                    }
                }
            }
            feet.y = kickFloor;
            float enter = Mathf.SmoothStep(0,1,age/.27f);
            float exit = Mathf.SmoothStep(0,1,(age-.49f)/.30f);
            float swing = Mathf.SmoothStep(0,1,(age-.22f)/.12f) - Mathf.SmoothStep(0,1,(age-.41f)/.16f);
            float wind = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age/.29f));
            float stride = Mathf.Sin(age*35) * (1-enter+exit);
            var c = kicker;
            float size = WorldGiftScale;
            float scale = h * .78f * size;
            c.Body.localScale = Vector3.one * (scale * Mathf.SmoothStep(0,1,age/.11f) * (1-exit));
            var facing = Quaternion.LookRotation(away) * Quaternion.Euler(19*swing-12*wind,0,0);
            var hip = feet + away * (h * (.16f + size * (.52f + 1.12f*(1-enter+exit)))) +
                Vector3.up * (scale * (.29f+.09f*Mathf.Abs(stride)+.12f*swing));
            c.Body.SetPositionAndRotation(hip - facing * Vector3.up * (.29f*c.Body.localScale.y), facing);
            Limb(c.Left,new(-.12f,.29f,0),new(-.12f,.06f,.14f*stride),.19f);
            // Keep the enlarged courier's foot at the shepherdess's waist.
            var target = new Vector3(.12f,.19f,-.72f);
            if (size > 1f && swing > 0f)
                target = c.Body.InverseTransformPoint(feet + (Vector3.up * .4f + away * .16f) * h);
            var toe = Vector3.Lerp(new(.12f,.08f+.13f*wind,.31f*wind-.16f*stride),target,swing);
            Limb(c.Right,new(.12f,.29f,0),toe,.21f);
            AimCourierArm(c,0,new(-.14f,.59f+.35f*swing,.22f*swing));
            AimCourierArm(c,1,new(.14f,.66f+.16f*wind,-.27f*swing));
        }

        AudioClip commentBoing;
        Transform bonkStars;
        float starsStarted;
        static readonly int BonkFocus = Shader.PropertyToID("_BonkFocus");
        Shader focusShader, originalWool, originalTeam, originalChase;
        bool focusingBonk;
        void FocusComment(bool active)
        {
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
        }

        bool CanBonk => shepherdPose && player.enabled && !FlockPoseBlocked && !MiniGame &&
            !PremiumActive && !shepherdPose.FlockPose && !RocketViewActive &&
            player.TrainFlip >= 1f && player.BananaSlowRemaining <= 0;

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
            pendingKicks = 0;
            if (player) player.KickRequested = false;
            if (kicker != null) kicker.Body.gameObject.SetActive(false);
            if (bonkStars) bonkStars.gameObject.SetActive(false);
        }

        void PlayCommentSpring()
        {
            if (!commentBoing) commentBoing = MakeContactSound("Hat spring", 155, 1050, .29f);
            feedbackAudio.PlayOneShot(commentBoing, .31f, 0, 1.16f);
        }

        void StartBonkStars(bool fromKick = false)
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
            kickStars = fromKick;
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
            if (kickStars) flat = spring = 0;
            else shepherdPose.ShapeBonk(flat, spring);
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
