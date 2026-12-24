using Adventure.Obstacles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Adventure.Player
{
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputReader))]
    [DisallowMultipleComponent]
    public sealed class ThirdPersonMotor : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Rotate this visual container, leaving the player collision root independent of the model.")]
        [SerializeField] private Transform visuals;
        [Header("Movement")]
        [SerializeField, Min(0)] private float moveSpeed = 5f;
        [SerializeField, Min(0.1f)] private float acceleration = 25f;
        [SerializeField, Min(0)] private float turnSpeed = 720f;
        [SerializeField, Min(0)] private float pushTurnLimit = 300f;
        [Header("Sprint")]
        [SerializeField, Min(1f)] private float sprintSpeedMultiplier = 2f;
        [SerializeField, Min(0.05f)] private float sprintDuration = 1f;
        [Tooltip("Cooldown begins after the sprint ends. Pausing also pauses this timer.")]
        [SerializeField, Min(0f)] private float sprintCooldown = 3f;
        [SerializeField] private ParticleSystem sprintEffectPrefab;
        [Tooltip("Emission position relative to Visuals; negative Z places it behind the character.")]
        [SerializeField] private Vector3 sprintEffectOffset = new Vector3(0f, 0.5f, -0.5f);
        private ParticleSystem sprintEffect;
        private float sprintRemaining, sprintCooldownRemaining;
        private float springShoesUntil;
        private bool springJumpActive;
        private float SpringShoeJumpHeight => jumpHeight * 4f;
        internal float SpringJumpSpeed => springJumpActive ? verticalVelocity : 0f;
        internal bool SpringJumpActive => springJumpActive;
        internal bool CanReceiveKick => IsGrounded && !WatchingCreator && !footSquashed &&
            !bubbleFlight && !BananaAirborne && !IsSlipping && Time.time >= racerControlLockUntil;
        internal bool KickRequested;
        internal bool Kicked { get; private set; }
        internal bool JumpedThisFrame => jumpFrame == Time.frameCount;
        private int jumpFrame = -1;
        private bool bubbleFlight;
        private const float SwimRecoilDrag = 24f;
        private const float SwimLiftDrag = 20f;
        internal bool Swimming => bubbleFlight;

        internal bool ManualBubbleFlight { get; private set; }
        private const float BubbleRiseDuration = 1.25f;
        internal const float BubbleRiseHeight = 8f;
        private float bubbleRiseRemaining;

        internal void SetBubbleFlight(bool active, bool manual = false, bool startingBubble = false)
        {
            // Queued bubbles can start without an intervening grounded frame.
            if (!active) bubbleRiseRemaining = 0f;
            else if (startingBubble || !bubbleFlight) bubbleRiseRemaining = BubbleRiseDuration;
            ManualBubbleFlight = active && manual;
            if (bubbleFlight == active) return;
            bubbleFlight = active;
            externalHorizontalVelocity = Vector3.zero;
            Kicked = KickRequested = springJumpActive = false;
            lavaAirborne=false;
            lavaRemaining=0f;
            verticalVelocity = 0f;
            lastGrounded = jumpRequested = float.NegativeInfinity;
            if (!active)
            {
                visuals.rotation = Quaternion.Euler(0f, visuals.eulerAngles.y, 0f);
                return;
            }
            bananaSpinDuration = 0f;
            CancelSlip();
            ClearSupport();
        }

        private float BubbleVerticalSpeed(float cameraSpeed, float dt)
        {
            if (bubbleRiseRemaining > 0f)
            {
                // Ease out over a fixed distance, even when the camera points down.
                float before = bubbleRiseRemaining / BubbleRiseDuration;
                bubbleRiseRemaining = Mathf.Max(0f, bubbleRiseRemaining - dt);
                float after = bubbleRiseRemaining / BubbleRiseDuration;
                return BubbleRiseHeight * (before * before - after * after) / dt;
            }
            if (!ManualBubbleFlight) return cameraSpeed;
            var keys = Keyboard.current;
            if (!input.isActiveAndEnabled || TutorialMove.HasValue || keys == null) return cameraSpeed;
            bool up = keys.spaceKey.isPressed || keys.qKey.isPressed;
            bool down = keys.ctrlKey.isPressed || keys.eKey.isPressed;
            if (up && down) return 0f;
            return up ? MoveSpeed : down ? -MoveSpeed : cameraSpeed;
        }

        internal float ExtendSpringShoes(float seconds)
        {
            return springShoesUntil = Mathf.Max(Time.time, springShoesUntil) + seconds;
        }

        internal bool WaterAiming { get; private set; }

        // The orbit consumes this frame's mouse delta after movement in Update.
        internal void SetWaterAim(bool aiming)
        {
            WaterAiming = aiming && !IsSlipping && !BananaAirborne && TrainFlip >= 1f;
            if (WaterAiming && visuals && cameraTransform)
                visuals.rotation = Quaternion.Euler(0,cameraTransform.eulerAngles.y,0);
        }

        internal bool RocketEquipped { get; set; }
        // Zero in other games and while empty-handed. Only turning moves the player around the ball.
        internal float FlockPivotDistance { get; set; }
        internal Transform RocketVisuals => visuals;
        internal float RocketKick { get; set; }
        internal float ArenaSpeedScale => ArenaControls ? .7f : 1f;
        public float MoveSpeed => moveSpeed * ArenaSpeedScale;
        internal float ArenaRunSpeed => MoveSpeed * CurrentSpeedMultiplier();

        private float CurrentSpeedMultiplier()
        {
            float speedMultiplier = ArenaControls || IsSprinting ? sprintSpeedMultiplier : 1f;
            if (bubbleFlight && !ArenaControls && !IsSprinting) speedMultiplier = 1.25f;
            if (RocketEquipped) speedMultiplier *= .9f;
            if (!bubbleFlight && !RocketEquipped) speedMultiplier *= FlockPace * ArenaTravelMultiplier;
            if (PillowPressed) speedMultiplier *= .22f;
            if (StarBoostActive) speedMultiplier *= 3f;
            if (Time.time < bananaUntil) speedMultiplier *= .5f;
            return speedMultiplier;
        }

        internal float FlockPace = 1f;
        public float SprintSpeed => MoveSpeed * sprintSpeedMultiplier;
        /// <summary>Where the sprint trail is emitted, relative to Visuals (per-game override).</summary>
        public Vector3 SprintEffectOffset { get => sprintEffectOffset; set => sprintEffectOffset = value; }
        public bool IsSprinting => sprintRemaining > 0f;
        internal bool RunsAtFullSpeed => ArenaControls ? horizontalVelocity.sqrMagnitude > .01f : IsSprinting;
        public float SprintRemaining => sprintRemaining;
        public float SprintCooldownRemaining => sprintCooldownRemaining;
        [Header("Jump and gravity")]
        [SerializeField, Min(0)] private float jumpHeight = 1.4f;
        [SerializeField] private float gravity = -25f;
        [SerializeField, Min(1)] private float terminalSpeed = 35f;
        [SerializeField, Min(0)] private float coyoteTime = 0.1f;
        [SerializeField, Min(0)] private float jumpBufferTime = 0.12f;
        [Header("Prototype recovery")]
        [SerializeField] private float respawnBelowY = -15f;
        private CharacterController controller;
        private PlayerRespawn respawn;
        private SeesawPlatform standingPlatform;
        private SpinningTurntable standingTurntable;
        private RollingCylinderBridge standingRoller;
        private float rollerRideTime;
        public RollingCylinderBridge StandingRoller => standingRoller;
        private Vector3 externalHorizontalVelocity;
        private Vector3 wolfPush;
        private float wolfPushRemaining;
        private const float WolfPushSeconds = .18f;

        internal void PushFromWolf(Vector3 direction)
        {
            if (!isActiveAndEnabled || !controller.enabled || footSquashed || WatchingCreator) return;
            // Replace overlapping impulses so several gifts cannot launch the player across the map.
            wolfPush = Vector3.ProjectOnPlane(direction, Vector3.up).normalized * .38f;
            wolfPushRemaining = WolfPushSeconds;
        }

        private Vector3 StepWolfPush(float dt)
        {
            if (wolfPushRemaining <= 0) return Vector3.zero;
            float before = wolfPushRemaining / WolfPushSeconds;
            wolfPushRemaining = Mathf.Max(0, wolfPushRemaining - dt);
            float after = wolfPushRemaining / WolfPushSeconds;
            return wolfPush * (before * before - after * after);
        }
        private float racerControlLockUntil, racerImpactCooldownUntil;
        public Vector3 PlanarVelocity => horizontalVelocity + externalHorizontalVelocity;
        public bool CanReceiveRacerImpact => isActiveAndEnabled && controller != null && controller.enabled && Time.time >= racerImpactCooldownUntil;
        private float turntableRideTime, detachUntil;
        public SpinningTurntable StandingTurntable => standingTurntable;
        private Transform SupportTransform => standingPlatform != null ? standingPlatform.transform :
            standingTurntable != null ? standingTurntable.transform :
            standingRoller != null ? standingRoller.transform : null;
        private Vector3 supportLocalPoint, supportWorldPoint;
        public SeesawPlatform StandingPlatform => standingPlatform;
        private Vector3 horizontalVelocity, spawnPosition;
        
        private float obstacleRespawnCooldownUntil;
        private float slipRemaining, slipDuration, slipSpeed, slipSpinSpeed;
        private Vector3 slipDirection;
        private Quaternion slipFacing;
        public bool IsSlipping => slipRemaining > 0f;
        public bool IsObstacleStunned => IsSlipping;
private float verticalVelocity, lastGrounded = float.NegativeInfinity, jumpRequested = float.NegativeInfinity;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 FootPosition => controller.bounds.center - Vector3.up * controller.bounds.extents.y;
        internal bool WatchingCreator;
        public bool ArenaControls { get; set; }
        internal float ArenaTravelMultiplier { get; set; } = 1f;

        internal void ScaleMovement(float scale)
        {
            moveSpeed *= scale;
            acceleration *= scale;
            jumpHeight *= scale;
            gravity *= scale;
            terminalSpeed *= scale;
        }
        internal Vector2? TutorialMove { get; set; }
        internal bool TutorialJump { get; set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            respawn = GetComponent<PlayerRespawn>();
            if (input == null) input = GetComponent<PlayerInputReader>();
            spawnPosition = transform.position;
            if (cameraTransform == null || visuals == null)
            { Debug.LogError("ThirdPersonMotor needs Camera Transform and Visuals references.", this); enabled = false; }
        }
        private bool footSquashed;
#if UNITY_EDITOR
        internal void LabResizeVisuals(float ratio)
        {
            visuals.localScale *= ratio;
            if (footSquashed) beforeFootPress *= ratio;
        }
#endif
        private Vector3 beforeFootPress;

        internal void ReceiveOwnerFoot(Vector3 kick)
        {
            if (!isActiveAndEnabled || !controller.enabled) return;
            ClearFootPress();
            CancelSlip();
            ResetSprint();
            horizontalVelocity = externalHorizontalVelocity = Vector3.zero;
            jumpRequested = lastGrounded = float.NegativeInfinity;
            TutorialJump = false;
            if (kick.sqrMagnitude > 0f)
            {
                LaunchFromSupport(kick);
                racerControlLockUntil = Mathf.Max(racerControlLockUntil, Time.time + .19f);
                return;
            }
            // Sweep down to the floor for a stomp that catches a player in flight.
            lavaAirborne=false;
            lavaRemaining=0f;
            verticalVelocity = 0f;
            if (!controller.isGrounded) controller.Move(Vector3.down * 3.5f);
        }

        internal void DriveOwnerSlam(float clearance, float remaining)
        {
            if (!isActiveAndEnabled || !controller.enabled) return;
            horizontalVelocity = externalHorizontalVelocity = Vector3.zero;
            lavaAirborne=false;
            lavaRemaining=0f;
            verticalVelocity = 0f;
            racerControlLockUntil = Mathf.Max(racerControlLockUntil, Time.time + remaining);
            controller.Move(Vector3.down * (clearance * Time.deltaTime / (remaining + Time.deltaTime)));
        }

        internal void ShowFootPress(float elapsed)
        {
            if (elapsed >= .24f) { ClearFootPress(); return; }
            if (!isActiveAndEnabled || !visuals) return;
            if (!footSquashed) beforeFootPress = visuals.localScale;
            footSquashed = true;
            float recovery = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.065f, .24f, elapsed));
            float height = Mathf.Lerp(.18f, 1f, recovery);
            float width = Mathf.Lerp(2.65f, 1f, recovery);
            visuals.localScale = Vector3.Scale(beforeFootPress, new Vector3(width, height, width));
        }

        internal void ClearFootPress()
        {
            if (!footSquashed) return;
            footSquashed = false;
            if (visuals) visuals.localScale = beforeFootPress;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool kick = KickRequested && CanReceiveKick;
            KickRequested = false;
            if (WatchingCreator || footSquashed) return;
            bool bananaAirborne = bananaSpinDuration > 0f;
            if (!bananaAirborne && !bubbleFlight) FollowSupport(dt);
            if (!isActiveAndEnabled) return;
            if (!ArenaControls)
            {
                UpdateSprint(dt);
                if (input.SprintPressed) TryStartSprint();
            }
            bool movementLocked = !bubbleFlight && (bananaAirborne || IsSlipping || Time.time < racerControlLockUntil);
            Vector2 stick = movementLocked ? Vector2.zero : Vector2.ClampMagnitude(TutorialMove ?? input.Move, 1f);
            Vector3 forward = bubbleFlight ? cameraTransform.forward : Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
            Vector3 right = bubbleFlight ? cameraTransform.right : Vector3.Cross(Vector3.up, forward);
            float speedMultiplier = CurrentSpeedMultiplier();
            Vector3 desired = (forward * stick.y + right * stick.x) * (MoveSpeed * speedMultiplier);
            Vector3 planarDesired = Vector3.ProjectOnPlane(desired, Vector3.up);
            horizontalVelocity = ArenaControls ? planarDesired :
                Vector3.MoveTowards(horizontalVelocity, planarDesired, acceleration * speedMultiplier * dt);
            Vector3 aroundBall = Vector3.zero;
            if (RocketEquipped && forward.sqrMagnitude > .001f)
                visuals.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up));
            else if (!WaterAiming && desired.sqrMagnitude > 0.001f)
            {
                var from = visuals.forward;
                bool pushing = FlockPivotDistance > 0 && !bubbleFlight && !movementLocked;
                float degrees = pushing ? Mathf.Min(turnSpeed,pushTurnLimit) : turnSpeed;
                visuals.rotation = Quaternion.RotateTowards(visuals.rotation, Quaternion.LookRotation(desired), degrees * dt);
                if (pushing)
                    aroundBall = Vector3.ProjectOnPlane(from - visuals.forward,Vector3.up) * FlockPivotDistance;
            }

            if (bubbleFlight)
            {
                // Swim input stays independent of the short upward bounce.
                verticalVelocity = Mathf.MoveTowards(verticalVelocity, 0f, SwimLiftDrag * dt);
            }
            else
            {
                if (controller.isGrounded && verticalVelocity <= 0f)
                { lastGrounded = Time.time; verticalVelocity = -2f; }
                if (!bananaAirborne && !IsSlipping && Time.time >= racerControlLockUntil &&
                    (kick || (TutorialMove.HasValue ? TutorialJump : input.JumpPressed))) jumpRequested = Time.time;
                TutorialJump = false;
                if (Time.time - jumpRequested <= jumpBufferTime && Time.time - lastGrounded <= coyoteTime)
                {
                    if (standingTurntable != null)
                        externalHorizontalVelocity += Vector3.ProjectOnPlane(standingTurntable.GetTangentialVelocity(FootPosition), Vector3.up);
                    if (standingRoller != null)
                        externalHorizontalVelocity += Vector3.ProjectOnPlane(standingRoller.GetTangentialVelocity(FootPosition), Vector3.up);
                    ClearSupport();
                    springJumpActive = Time.time < springShoesUntil;
                    Kicked = kick;
                    jumpFrame = Time.frameCount;
                    float height = springJumpActive ? SpringShoeJumpHeight : jumpHeight;
                    verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * height);
                    jumpRequested = lastGrounded = float.NegativeInfinity;
                }
                // Slow only the final train arc, leaving input, gifts and the round clock at normal speed.
                float gravityScale = Time.time < trainSlowUntil ? .72f : 1f;
                if(lavaRemaining>0f)
                {
                    lavaRemaining=Mathf.Max(0f,lavaRemaining-dt);
                    verticalVelocity-=lavaGravity*dt;
                }
                else verticalVelocity = Mathf.Max(verticalVelocity + gravity * gravityScale * dt, -terminalSpeed);
            }
            if (bubbleFlight)
                externalHorizontalVelocity = Vector3.MoveTowards(externalHorizontalVelocity, Vector3.zero, SwimRecoilDrag * dt);
            else if (IsSlipping) UpdateSlip(dt);
            else externalHorizontalVelocity = Vector3.MoveTowards(externalHorizontalVelocity, Vector3.zero,
                (controller.isGrounded && verticalVelocity <= 0f ? 25f : 1f) * dt);
            var previousTurntable = standingTurntable;
            var previousRoller = standingRoller;
            standingPlatform = null;
            standingTurntable = null;
            standingRoller = null;
            if (bananaAirborne)
            {
                horizontalVelocity = Vector3.zero;
                externalHorizontalVelocity = Vector3.zero;
            }
            // Midpoint integration preserves the launch height at low frame rates.
            float arcCorrection=lavaRemaining>0f ? .5f*lavaGravity*dt : 0f;
            float swimVertical = bubbleFlight ? desired.y : 0f;
            if (bubbleFlight) swimVertical = BubbleVerticalSpeed(swimVertical, dt);
            // Integrate a fast outward shove with quadratic drag. Keep it separate from input.
            float end=1f-LavaPhase;
            float start=lavaAirborne ? Mathf.Min(1f,end+dt/LavaFlight) : 0f;
            Vector3 shove=lavaKick*((start*start*start-end*end*end)*LavaFlight/3f);
            var flags = controller.Move(aroundBall + shove + StepWolfPush(dt) + (horizontalVelocity + externalHorizontalVelocity + Vector3.up * (verticalVelocity + arcCorrection + swimVertical)) * dt);
            if (!isActiveAndEnabled) return;
            if (standingTurntable != previousTurntable) turntableRideTime = 0f;
            if (previousTurntable != null && standingTurntable == null && verticalVelocity <= 0f)
                externalHorizontalVelocity += Vector3.ProjectOnPlane(previousTurntable.GetTangentialVelocity(FootPosition), Vector3.up);
            if (standingRoller != previousRoller) rollerRideTime = 0f;
            if (previousRoller != null && standingRoller == null && verticalVelocity <= 0f)
                externalHorizontalVelocity += Vector3.ProjectOnPlane(previousRoller.GetTangentialVelocity(FootPosition), Vector3.up);
            Transform support = SupportTransform;
            if (support != null)
            {
                // Roll the contact at the feet around the cylinder, keeping the capsule upright.
                supportWorldPoint = standingRoller != null ? FootPosition : transform.position;
                supportLocalPoint = support.InverseTransformPoint(supportWorldPoint);
            }
            if ((flags & CollisionFlags.Below) != 0)
            {
                if(lavaAirborne && verticalVelocity<=0f) LavaLandingFrame=Time.frameCount;
                lavaAirborne=false;
                lavaRemaining=0f;
                Kicked = KickRequested = springJumpActive = false;
                if (bananaSpinDuration > 0f && verticalVelocity <= 0f)
                {
                    visuals.rotation = bananaFacing;
                    bananaSpinDuration = 0f;
                    bananaUntil = Time.time + 1f;
                }
            }
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
            if (transform.position.y < respawnBelowY)
            {
                if (respawn != null && respawn.isActiveAndEnabled) respawn.RequestFallRecovery();
                else Respawn();
            }
        }
        public bool TryStartSprint()
        {
            if (ArenaControls || !isActiveAndEnabled || input == null || !input.isActiveAndEnabled ||
                controller == null || !controller.enabled || Time.timeScale <= 0f ||
                IsSlipping || Time.time < racerControlLockUntil || IsSprinting || sprintCooldownRemaining > 0f)
                return false;

            sprintRemaining = Mathf.Max(0.05f, sprintDuration);
            if (sprintEffect == null && sprintEffectPrefab != null)
            {
                // Keep the effect outside Visuals so character swapping does not hide it.
                sprintEffect = Instantiate(sprintEffectPrefab, transform);
                sprintEffect.name = "Sprint Puff Effect";
            }
            if (sprintEffect != null)
            {
                UpdateSprintEffectPose(sprintEffect);
                sprintEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                sprintEffect.Play(true);
            }
            return true;
        }

        private void UpdateSprint(float dt)
        {
            if (IsSprinting)
            {
                if (!input.isActiveAndEnabled || Time.time < racerControlLockUntil)
                {
                    EndSprint();
                    return;
                }
                float activeTime = Mathf.Min(dt, sprintRemaining);
                sprintRemaining = Mathf.Max(0f, sprintRemaining - dt);
                if (sprintRemaining <= 0f)
                {
                    EndSprint();
                    sprintCooldownRemaining = Mathf.Max(0f, sprintCooldownRemaining - (dt - activeTime));
                }
            }
            else
                sprintCooldownRemaining = Mathf.Max(0f, sprintCooldownRemaining - dt);
        }

        private void EndSprint()
        {
            sprintRemaining = 0f;
            sprintCooldownRemaining = Mathf.Max(0f, sprintCooldown);
            horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, MoveSpeed);
            if (sprintEffect != null)
                sprintEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void ResetSprint()
        {
            sprintRemaining = sprintCooldownRemaining = 0f;
            if (sprintEffect != null)
                sprintEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private Material jumpHintMaterial;
        private MaterialPropertyBlock jumpHintProperties;

        private void LateUpdate()
        {
            if (controller.enabled)
                JumpSurfaceHint.Draw(FootPosition, ref jumpHintMaterial, ref jumpHintProperties);
            if (sprintEffect != null) UpdateSprintEffectPose(sprintEffect);
            if (starPuffs && StarBoostActive) UpdateSprintEffectPose(starPuffs);
        }

        private void UpdateSprintEffectPose(ParticleSystem effect)
        {
            effect.transform.position = visuals.TransformPoint(sprintEffectOffset);
            if (effect == starPuffs)
            {
                var capsule = GetComponent<CharacterController>().bounds;
                effect.transform.position = capsule.center - visuals.forward * (capsule.extents.z + .25f);
            }
            effect.transform.rotation = Quaternion.LookRotation(-visuals.forward, Vector3.up);
        }

        private void FollowSupport(float dt)
        {
            Transform support = SupportTransform;
            if (support == null) return;
            if (verticalVelocity > 0f || (standingPlatform != null && !standingPlatform.isActiveAndEnabled)
                || (standingTurntable != null && !standingTurntable.isActiveAndEnabled)
                || (standingRoller != null && !standingRoller.isActiveAndEnabled))
            { ClearSupport(); return; }
            Vector3 point = support.TransformPoint(supportLocalPoint);
            // Carry through the controller so walls/ceilings still block the player.
            controller.Move(point - supportWorldPoint);
            supportWorldPoint = point;
            if (standingTurntable != null)
            {
                turntableRideTime += dt;
                Vector3 launch;
                if (standingTurntable.TryGetLaunch(FootPosition, turntableRideTime, out launch))
                {
                    LaunchFromSupport(launch);
                }
            }
            if (standingRoller != null)
            {
                rollerRideTime += dt;
                Vector3 launch;
                if (standingRoller.TryGetLaunch(FootPosition, rollerRideTime, out launch))
                    LaunchFromSupport(launch);
            }
        }
        // Land before the next eruption on level ground.
        internal const float LavaFlight=.71f;
        Vector3 lavaKick;
        internal float LavaPhase => lavaAirborne ? 1f-lavaRemaining/LavaFlight : 1f;
        internal Vector3 LavaAxis => Vector3.Cross(Vector3.up,lavaKick).normalized;
        float lavaGravity, lavaRemaining;
        bool lavaAirborne;
        internal int LavaLandingFrame { get; private set; } = -1;

        internal void LaunchFromLava(float height, Vector3 direction)
        {
            if(!CanReceiveRacerImpact || bubbleFlight) return;
            LaunchFromSupport(externalHorizontalVelocity + Vector3.up*(4f*height/LavaFlight));
            lavaKick=direction*15f;
            lavaGravity=8f*height/(LavaFlight*LavaFlight);
            lavaRemaining=LavaFlight;
            lavaAirborne=true;
        }

        private void LaunchFromSupport(Vector3 launch)
        {
            lavaAirborne=false;
            lavaRemaining=0f;
            ClearSupport();
            externalHorizontalVelocity = Vector3.ProjectOnPlane(launch, Vector3.up);
            verticalVelocity = launch.y;
            detachUntil = Time.time + 0.2f;
            lastGrounded = jumpRequested = float.NegativeInfinity;
        }
        private void ClearSupport()
        {
            standingPlatform = null;
            standingTurntable = null;
            turntableRideTime = 0f;
            standingRoller = null;
            rollerRideTime = 0f;
        }
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var racer = hit.collider.GetComponentInParent<Adventure.AI.RacerCollisionBody>();
            if (racer != null) racer.TryCollideWithPlayer(this);
            
            var rotatingRod = hit.collider.GetComponentInParent<RotatingPillarRod>();
            if (rotatingRod != null && rotatingRod.isActiveAndEnabled) RespawnFromObstacle(hit.point);

            
if (!isActiveAndEnabled) return;
            var bumper = hit.collider.GetComponentInParent<CompressibleBumper>();
            if (bumper != null) bumper.TryBump(this, hit.normal, hit.point);
            var banana = hit.collider.GetComponentInParent<BananaSlip>();
            if (banana != null) banana.TrySlip(this, hit.normal);
            var prop = hit.collider.GetComponentInParent<PushableProp>();
            if (prop != null) prop.TryPush(this, hit.point, hit.moveDirection);
            var bottle = hit.collider.GetComponentInParent<BeachPushableBottle>();
            if (bottle != null) bottle.TryPush(this, hit.point, hit.moveDirection);
            if (verticalVelocity <= 0f && Time.time >= detachUntil && Vector3.Dot(hit.normal, Vector3.up) > 0.5f)
            {
                var platform = hit.collider.GetComponentInParent<SeesawPlatform>();
                if (platform != null && platform.isActiveAndEnabled && Vector3.Dot(hit.normal, platform.transform.up) > 0.7f)
                {
                    standingTurntable = null;
                    standingRoller = null;
                    standingPlatform = platform;
                    platform.RegisterSupport(this);
                }
                var turntable = hit.collider.GetComponentInParent<SpinningTurntable>();
                if (turntable != null && turntable.isActiveAndEnabled && Vector3.Dot(hit.normal, turntable.transform.forward) > 0.7f)
                {
                    standingPlatform = null;
                    standingRoller = null;
                    standingTurntable = turntable;
                }
                var roller = hit.collider.GetComponentInParent<RollingCylinderBridge>();
                if (roller != null && roller.IsStandingSurface(hit.point, hit.normal))
                {
                    standingPlatform = null;
                    standingTurntable = null;
                    standingRoller = roller;
                }
            }
            var trampoline = hit.collider.GetComponent<TrampolineSurface>();
            if (trampoline != null) trampoline.TryBounce(this, hit.normal);
        }
        public bool TryReceiveRacerImpact(Vector3 velocity, float controlLockTime, float cooldown)
        {
            if (!CanReceiveRacerImpact) return false;
            CancelSlip();
            if (IsSprinting) EndSprint();
            horizontalVelocity = Vector3.zero;
            LaunchFromSupport(velocity);
            racerControlLockUntil = Time.time + Mathf.Max(0f, controlLockTime);
            racerImpactCooldownUntil = Time.time + Mathf.Max(0f, cooldown);
            return true;
        }

        internal bool TryReceiveSheepImpact(Vector3 velocity, float controlLockTime, float cooldown, float swimRecoil = 1f)
        {
            if (!bubbleFlight) return TryReceiveRacerImpact(velocity, controlLockTime, cooldown);
            if (!CanReceiveRacerImpact) return false;
            ClearSupport();
            externalHorizontalVelocity = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity, Vector3.up), 4f) * swimRecoil;
            lavaAirborne=false;
            lavaRemaining=0f;
            verticalVelocity = Mathf.Max(9f, velocity.y) * swimRecoil;
            racerImpactCooldownUntil = Time.time + Mathf.Max(0f, cooldown);
            return true;
        }
#if UNITY_EDITOR
        internal void LabPrepareQuake(Transform model)
        {
            controller = GetComponent<CharacterController>();
            visuals = model;
        }
#endif

        internal bool BananaAirborne => bananaSpinDuration > 0f;
        internal float BananaJumpHeight => SpringShoeJumpHeight;
        internal float BananaFlip => BananaAirborne
            ? Mathf.SmoothStep(0f, 1f, (Time.time - bananaSpinStart) / bananaSpinDuration) : 0f;
        internal float BananaSlowRemaining => Mathf.Max(0f, bananaUntil - Time.time);
        private float bananaUntil;
        private float bananaSpinStart, bananaSpinDuration;
        private Quaternion bananaFacing;
        internal void StepOnGiftBanana()
        {
            float acceleration = Mathf.Abs(gravity);
            float lift = Mathf.Sqrt(2f * acceleration * BananaJumpHeight);
            if (bananaSpinDuration <= 0f) bananaFacing = visuals.rotation;
            bananaSpinStart = Time.time;
            bananaSpinDuration = 2f * lift / acceleration;
            bananaUntil = 0f;
            LaunchFromSupport(Vector3.up * lift);
        }
        internal Transform GiftVisuals => visuals;
        internal bool PillowPressed { get; set; }
        internal void ClearStarPuffs()
        {
            if (starPuffs) starPuffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private ParticleSystem starPuffs;
        private bool starBoostActive;
        internal bool StarBoostActive
        {
            get => starBoostActive;
            set
            {
                if (starBoostActive == value) return;
                starBoostActive = value;
                if (!value)
                {
                    if (starPuffs) starPuffs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    return;
                }
                if (!sprintEffectPrefab) return;
                if (!starPuffs)
                {
                    starPuffs = Instantiate(sprintEffectPrefab, transform);
                    starPuffs.name = "Star Sprint Puffs";
                    starPuffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    foreach (var puff in starPuffs.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var main = puff.main;
                        main.simulationSpace = ParticleSystemSimulationSpace.World;
                        main.startLifetimeMultiplier *= 4f;
                        main.startSizeMultiplier *= 2f;
                        main.maxParticles = Mathf.Max(main.maxParticles, 1500);
                        var emission = puff.emission;
                        emission.rateOverTimeMultiplier *= 8f;
                        emission.rateOverDistance = 16f;
                    }
                }
                UpdateSprintEffectPose(starPuffs);
                starPuffs.Play(true);
            }
        }
        internal Quaternion GiftFacing => visuals ? visuals.rotation : transform.rotation;

        private float trainFlipStart, trainFlipDuration, trainSlowUntil;
        internal float TrainFlip => trainFlipDuration > 0f
            ? Mathf.SmoothStep(0f, 1f, (Time.time - trainFlipStart) / trainFlipDuration) : 1f;

        internal Vector3 PredictTrainOffset(float seconds, float groundY)
        {
            // The same knockback decays much faster after landing. Use actual motion if a wall stopped us.
            Vector3 actual = Vector3.ProjectOnPlane(controller.velocity, Vector3.up);
            float speed = externalHorizontalVelocity.magnitude;
            if (speed < .01f)
                return Vector3.ClampMagnitude(actual, horizontalVelocity.magnitude) * seconds;
            float g = Mathf.Abs(gravity);
            float fall = Mathf.Max(0, FootPosition.y - groundY);
            float flight = (verticalVelocity + Mathf.Sqrt(verticalVelocity * verticalVelocity + 2f * g * fall)) / g;
            float air = Mathf.Min(seconds, Mathf.Min(speed, flight));
            float ground = Mathf.Min(seconds - air, (speed - air) / 25f);
            float distance = air * (speed - .5f * air) + ground * (speed - air - 12.5f * ground);
            Vector3 prediction = horizontalVelocity * seconds + externalHorizontalVelocity.normalized * distance;
            return Vector3.ClampMagnitude(prediction, actual.magnitude * seconds);
        }

        internal bool TryReceiveTrainHit(Vector3 push, float height, bool finale, float pushSpeed)
        {
            if (!TryReceiveGiftGust(push, height, pushSpeed)) return false;
            trainFlipStart = Time.time;
            if (finale && height > .5f)
            {
                verticalVelocity *= Mathf.Sqrt(.72f);
                trainSlowUntil = Time.time + verticalVelocity / (.72f * Mathf.Abs(gravity));
            }
            trainFlipDuration = Mathf.Min(finale ? 1.04f : .65f, 1.9f * Mathf.Sqrt(2f * height / Mathf.Abs(gravity)));
            return true;
        }

        internal bool TryReceiveGiftGust(Vector3 direction, float height, float pushSpeed = 6f)
        {
            if (!isActiveAndEnabled || controller == null || !controller.enabled) return false;
            CancelSlip();
            if (IsSprinting) EndSprint();
            horizontalVelocity = Vector3.zero;
            float lift = Mathf.Sqrt(2f * Mathf.Abs(gravity) * height);
            LaunchFromSupport(direction * pushSpeed + Vector3.up * Mathf.Max(verticalVelocity, lift));
            racerControlLockUntil = Mathf.Max(racerControlLockUntil, Time.time + .22f);
            return true;
        }

        public bool TryStartSlip(float speed, float duration, float spinSpeed)
        {
            if (!isActiveAndEnabled || !controller.enabled || input == null || !input.isActiveAndEnabled ||
                IsSlipping || Time.timeScale <= 0f || Time.time < racerControlLockUntil) return false;
            if (IsSprinting) EndSprint();
            slipDirection = Vector3.ProjectOnPlane(visuals.forward, Vector3.up).normalized;
            if (slipDirection.sqrMagnitude < 0.001f) slipDirection = transform.forward;
            slipFacing = visuals.rotation;
            slipSpeed = Mathf.Max(0f, speed);
            slipDuration = slipRemaining = Mathf.Max(0.05f, duration);
            slipSpinSpeed = spinSpeed;
            horizontalVelocity = Vector3.zero;
            externalHorizontalVelocity = slipDirection * slipSpeed;
            lastGrounded = jumpRequested = float.NegativeInfinity;
            ClearSupport();
            return true;
        }

        private void UpdateSlip(float dt)
        {
            float previous = slipRemaining / slipDuration;
            slipRemaining = Mathf.Max(0f, slipRemaining - dt);
            float remaining = slipRemaining / slipDuration;
            // Integrate a quadratic slowdown; distance is speed * duration / 3 on clear ground.
            float average = (previous * previous * previous - remaining * remaining * remaining)
                * slipDuration / (3f * dt);
            externalHorizontalVelocity = slipDirection * (slipSpeed * average);
            float elapsed = slipDuration - slipRemaining;
            float angle = slipSpinSpeed * (elapsed - elapsed * elapsed / (2f * slipDuration));
            visuals.rotation = Quaternion.AngleAxis(angle, Vector3.up) * slipFacing;
        }

        private void CancelSlip()
        {
            trainFlipDuration = trainSlowUntil = 0;
            if (bananaSpinDuration > 0f && visuals) visuals.rotation = bananaFacing;
            bananaSpinDuration = 0f;
            bananaUntil = 0f;
            if (IsSlipping && visuals != null) visuals.rotation = slipFacing;
            slipRemaining = 0f;
        }

        public bool TryBounce(float height)
        {
            if (!isActiveAndEnabled || controller == null || !controller.enabled || verticalVelocity > 0f || height <= 0f)
                return false;
            ClearSupport();
            verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * height);
            lavaAirborne=false;
            lavaRemaining=0f;
            // Landing consumes buffered jump/coyote time so Space cannot overwrite the launch.
            lastGrounded = jumpRequested = float.NegativeInfinity;
            return true;
        }
        private void OnDisable()
        {
            ClearFootPress();
            if (jumpHintMaterial) Destroy(jumpHintMaterial);
            CancelSlip();
            ResetSprint();
            ClearSupport();
            externalHorizontalVelocity = Vector3.zero;
            detachUntil = 0f;
            obstacleRespawnCooldownUntil = 0f;
            wolfPushRemaining = 0f;
            racerControlLockUntil = racerImpactCooldownUntil = 0f;
            horizontalVelocity = Vector3.zero;
            lavaAirborne=false;
            lavaRemaining=0f;
            verticalVelocity = 0f;
            lastGrounded = jumpRequested = float.NegativeInfinity;
        }
        private void OnValidate()
        { gravity = -Mathf.Max(0.1f, Mathf.Abs(gravity)); }
        public void Respawn()
        {
            if (respawn != null && respawn.isActiveAndEnabled && respawn.CurrentCheckpoint != null)
            {
                respawn.RespawnNow();
                return;
            }

            KitchenRaceManager race = FindFirstObjectByType<KitchenRaceManager>();
            if (race != null && race.RespawnPlayerAtLastCheckpoint(this)) return;
            if (respawn != null && respawn.isActiveAndEnabled) { respawn.RespawnNow(); return; }
            TeleportAndReset(spawnPosition, transform.rotation);
        }

        public void RespawnFromObstacle()
        {
            RespawnFromObstacle(transform.position);
        }

        public void RespawnFromObstacle(Vector3 sourcePosition)
        {
            if (ArenaControls || !isActiveAndEnabled || Time.time < obstacleRespawnCooldownUntil) return;
            obstacleRespawnCooldownUntil = Time.time + 0.35f;
            // Lethal contact must enter the death state before delayed respawn.
            var death = GetComponent<PlayerDeath>();
            if (death != null && death.isActiveAndEnabled)
                death.RequestDeath(sourcePosition);
            else
                Respawn();
        }
        public void TeleportAndReset(Vector3 position, Quaternion rotation) =>
            TeleportAndReset(position, rotation, keepSpringShoes: false);

        internal void TeleportAndReset(Vector3 position, Quaternion rotation, bool keepSpringShoes)
        {
            ClearFootPress();
            if (!keepSpringShoes) springShoesUntil = 0f;
            Kicked = KickRequested = springJumpActive = false;
            CancelSlip();
            ResetSprint();
            wolfPushRemaining = 0f;
            racerControlLockUntil = racerImpactCooldownUntil = 0f;
            ClearSupport();
            externalHorizontalVelocity = Vector3.zero;
            detachUntil = 0f;
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = wasEnabled;
            horizontalVelocity = Vector3.zero;
            lavaAirborne=false;
            lavaRemaining=0f;
            verticalVelocity = 0f;
            lastGrounded = jumpRequested = float.NegativeInfinity;
        }
    

public void ApplyObstacleStun(float duration = 1.25f)
        {
            RespawnFromObstacle();
        }
}
}
