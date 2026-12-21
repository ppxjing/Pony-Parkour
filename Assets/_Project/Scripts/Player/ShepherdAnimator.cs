using UnityEngine;

namespace Adventure.Player
{
    /// <summary>
    /// Drives the Shepherd character's Animator from the player's movement:
    /// Idle when standing, Walk for normal movement, Running while Shift-sprinting, TurnLeft/TurnRight
    /// when turning on the spot, and a held running pose in the air (the model has no jump clip).
    /// Lives on the selected player visual, under ThirdPersonMotor's Visuals node.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShepherdAnimator : MonoBehaviour
    {
        [SerializeField] private float crossFade = .12f;
        [SerializeField, Tooltip("Turning faster than this (deg/s) while standing plays a turn clip.")]
        private float turnInPlaceRate = 90f;
        [SerializeField, Tooltip("Seconds off the ground before the jump pose is used (ignores small bumps).")]
        private float airborneDelay = .12f;

        private static readonly int IdleState = Animator.StringToHash("Idle");
        private static readonly int WalkState = Animator.StringToHash("Walk");
        private static readonly int RunState = Animator.StringToHash("Run");
        private static readonly int TurnLeftState = Animator.StringToHash("TurnLeft");
        private static readonly int TurnRightState = Animator.StringToHash("TurnRight");
        private static readonly int JumpState = Animator.StringToHash("Jump");

        private Animator animator;
        private ThirdPersonMotor motor;
        private CharacterController body;
        private Transform yawSource;
        private float previousYaw;
        private float smoothedYawRate;
        private float airborneFor;
        private Vector3 previousPosition;
        private float smoothedSpeed;
        private int current = -1;
        private Transform hips, head, leftArm, rightArm, leftLeg, rightLeg;
        private Transform leftShin, rightShin, spine;
        private PushArm leftPush, rightPush;
        private float swimBlend, stroke;

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            motor = GetComponentInParent<ThirdPersonMotor>();
            if (motor != null) body = motor.GetComponent<CharacterController>();
            yawSource = transform.parent != null ? transform.parent : transform;
            previousYaw = yawSource.eulerAngles.y;
            if (motor != null) previousPosition = motor.transform.position;
            if (animator != null)
            {
                foreach (var bone in animator.GetComponentsInChildren<Transform>(true))
                {
                    switch (bone.name)
                    {
                        case "mixamorig_Hips": hips = bone; break;
                        case "mixamorig_LeftForeArm": leftElbow = bone; break;
                        case "mixamorig_RightForeArm": rightElbow = bone; break;
                        case "mixamorig_Head": head = bone; break;
                        case "mixamorig_LeftArm": leftArm = bone; break;
                        case "mixamorig_RightArm": rightArm = bone; break;
                        case "mixamorig_LeftUpLeg": leftLeg = bone; break;
                        case "mixamorig_RightUpLeg": rightLeg = bone; break;
                        case "mixamorig_LeftLeg": leftShin = bone; break;
                        case "mixamorig_RightLeg": rightShin = bone; break;
                        case "mixamorig_Spine": spine = bone; break;
                    }
                }
                if (leftArm && leftElbow) leftPush = new PushArm(leftArm, leftElbow, yawSource, -1);
                if (rightArm && rightElbow) rightPush = new PushArm(rightArm, rightElbow, yawSource, 1);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        internal bool RidingVacuum, VacuumWin;
        internal bool FlockPose;

        bool bonkDeformed;
        Vector3 bonkRestScale, bonkRestPosition;

        internal void ResetBonkShape()
        {
            if (!bonkDeformed) return;
            transform.localScale = bonkRestScale;
            transform.localPosition = bonkRestPosition;
            bonkDeformed = false;
        }

        private void OnDisable() => ResetBonkShape();

        // Compress the costume and rig together about the soles. The motor stays full size.
        internal void ShapeBonk(float flat, float spring)
        {
            ResetBonkShape();
            if (flat == 0 && spring == 0) return;
            bonkRestScale = transform.localScale;
            bonkRestPosition = transform.localPosition;
            bonkDeformed = true;
            var pivot = transform.parent.InverseTransformPoint(motor.FootPosition);
            var factor = new Vector3(1 + 1.85f * flat - .38f * spring,
                1 - .84f * flat + .65f * spring, 1 + .55f * flat - .22f * spring);
            transform.localScale = Vector3.Scale(bonkRestScale, factor);
            transform.localPosition = pivot + Vector3.Scale(bonkRestPosition - pivot, factor);
        }

        // Sample the hat after the crouch so a passenger stays seated even while running.
        internal Vector3 PoseCommentBonk(float crouch, float wobble, float height)
        {
            if (!head || !hips || !animator || !animator.enabled)
                return motor.FootPosition + Vector3.up * height;
            PoseFlock(true, crouch, 0);
            if (spine) spine.Rotate(yawSource.forward, 16f * wobble, Space.World);
            head.Rotate(yawSource.right, -32f * crouch, Space.World);
            head.Rotate(yawSource.forward, -25f * wobble, Space.World);
            if (leftArm) leftArm.Rotate(yawSource.forward, 40f * wobble, Space.World);
            if (rightArm) rightArm.Rotate(yawSource.forward, 40f * wobble, Space.World);
            float vertical = bonkDeformed ? transform.localScale.y / bonkRestScale.y : 1;
            return head.position + Vector3.up * (.18f * height * vertical);
        }

        // Used on a temporary visual without a motor, before baking the shared rider mesh.
        internal Vector3 SampleChargeSeat()
        {
            animator.Play(IdleState, 0, 0);
            animator.Update(0);
            PoseFlock(false, 1, hips.position.y);
            return hips.position;
        }

        // The arena runs after animation sampling. Move only the rig, never the controller.
        internal void PoseFlock(bool impact, float weight, float seatY)
        {
            if (!hips || !animator || !animator.enabled || weight <= 0) return;
            Vector3 right = yawSource.right, forward = yawSource.forward;
            float lift = impact ? -.16f * body.bounds.size.y : seatY - hips.position.y;
            hips.position += Vector3.up * (lift * weight);
            if (spine) spine.Rotate(right, (impact ? 42 : 13) * weight, Space.World);
            if (head) head.Rotate(right, (impact ? 19 : -10) * weight, Space.World);
            float bend = (impact ? -48 : -54) * weight;
            if (leftLeg) leftLeg.Rotate(right, bend, Space.World);
            if (rightLeg) rightLeg.Rotate(right, bend, Space.World);
            if (!impact)
            {
                if (leftLeg) leftLeg.Rotate(yawSource.up, -29 * weight, Space.World);
                if (rightLeg) rightLeg.Rotate(yawSource.up, 29 * weight, Space.World);
            }
            float knee = (impact ? 83 : 58) * weight;
            if (leftShin) leftShin.Rotate(right, knee, Space.World);
            if (rightShin) rightShin.Rotate(right, knee, Space.World);
            float spread = (impact ? 78 : 28) * weight;
            if (leftArm) leftArm.Rotate(forward, -spread, Space.World);
            if (rightArm) rightArm.Rotate(forward, spread, Space.World);
            if (leftArm) leftArm.Rotate(right, -51 * weight, Space.World);
            if (rightArm) rightArm.Rotate(right, -51 * weight, Space.World);
        }
        private static readonly int[] DanceStates = {
            Animator.StringToHash("Call"), Animator.StringToHash("PointLoop"),
            Animator.StringToHash("PointSend"), Animator.StringToHash("PointComplete")
        };
        internal bool Dancing { get; private set; }
        internal float DanceSway;
        private int danceIndex;

        internal void ToggleDance()
        {
            Dancing = !Dancing;
            danceIndex = 0;
        }

        private void Update()
        {
            if (animator == null || motor == null || body == null || Time.deltaTime <= 0f)
                return;

            float dt = Time.deltaTime;
            // Measure what the viewer sees: the body's actual horizontal travel this frame.
            Vector3 position = motor.transform.position;
            Vector3 moved = position - previousPosition;
            previousPosition = position;
            float rawSpeed = moved.sqrMagnitude > 25f ? 0f : new Vector2(moved.x, moved.z).magnitude / dt; // ignore teleports
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, rawSpeed, 1f - Mathf.Exp(-15f * dt));
            float speed = smoothedSpeed;
            float yaw = yawSource.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(previousYaw, yaw) / dt;
            previousYaw = yaw;
            smoothedYawRate = Mathf.Lerp(smoothedYawRate, yawRate, 1f - Mathf.Exp(-12f * dt));
            airborneFor = motor.IsGrounded ? 0f : airborneFor + dt;

            int state;
            float playSpeed = 1f;
            if (motor.WatchingCreator || RidingVacuum || motor.BananaAirborne || FlockPose) state = IdleState;
            else if (motor.Swimming)
            {
                state = IdleState;
                stroke += dt * (speed > .2f ? 6f : 2f);
            }
            else if (airborneFor > airborneDelay)
            {
                state = JumpState;
            }
            else if (speed < .2f)
            {
                if (smoothedYawRate > turnInPlaceRate) state = TurnRightState;
                else if (smoothedYawRate < -turnInPlaceRate) state = TurnLeftState;
                else state = IdleState;
            }
            else if (motor.RunsAtFullSpeed)
            {
                state = RunState;
                playSpeed = Mathf.Clamp(speed / Mathf.Max(.1f, motor.SprintSpeed) * 1.3f, .9f, 1.6f);
            }
            else
            {
                state = WalkState;
                playSpeed = Mathf.Clamp(speed / Mathf.Max(.1f, motor.MoveSpeed) * 1.5f, .7f, 1.7f);
            }

            if (!motor.WatchingCreator && Dancing && state == IdleState && !RidingVacuum && !motor.BananaAirborne && !motor.Swimming)
            {
                var clip = animator.GetCurrentAnimatorStateInfo(0);
                if (clip.shortNameHash == DanceStates[danceIndex] && !animator.IsInTransition(0) &&
                    clip.normalizedTime >= .94f)
                    danceIndex = (danceIndex + 1) % DanceStates.Length;
                state = DanceStates[danceIndex];
                playSpeed = 1.35f;
            }
            if (state == WalkState || state == RunState) playSpeed *= motor.ArenaSpeedScale;
            PlayMotion(state, playSpeed);
        }

        internal void LookAtCreator()
        {
            if (spine) spine.Rotate(yawSource.right,-10,Space.World);
            if (head) head.Rotate(yawSource.right,-24,Space.World);
        }

        internal bool PushingFlock { get; set; }

        // Build the pose before locomotion clips can introduce arm swing or wrist twist.
        private sealed class PushArm
        {
            private readonly Transform arm, elbow;
            private readonly Quaternion upper, lower;
            private readonly Transform[] handBones;
            private readonly Quaternion[] rest;

            public PushArm(Transform arm, Transform elbow, Transform facing, float side)
            {
                this.arm = arm;
                this.elbow = elbow;
                Quaternion inverse = Quaternion.Inverse(facing.rotation);
                Quaternion Align(Transform bone, Transform tip, Vector3 direction) =>
                    Quaternion.FromToRotation(inverse * (tip.position - bone.position), direction)
                    * inverse * bone.rotation;
                upper = Align(arm, elbow, new Vector3(side * .1f, -.15f, .15f));
                if (elbow.childCount == 0) return;
                Transform hand = elbow.GetChild(0);
                lower = Align(elbow, hand, new Vector3(-side * .07f, .08f, .21f));
                handBones = hand.GetComponentsInChildren<Transform>(true);
                rest = new Quaternion[handBones.Length];
                for (int i = 0; i < handBones.Length; i++) rest[i] = handBones[i].localRotation;
            }

            public void Hold(Quaternion facing)
            {
                arm.rotation = facing * upper;
                if (handBones == null) return;
                elbow.rotation = facing * lower;
                for (int i = 0; i < handBones.Length; i++) handBones[i].localRotation = rest[i];
            }
        }

        private void LateUpdate()
        {
            if (motor && motor.WatchingCreator)
            {
                if (Time.deltaTime > 0 && animator && animator.enabled) LookAtCreator();
                return;
            }
            if (RidingVacuum && animator && animator.enabled)
            {
                float angle = VacuumWin ? 135 : 46;
                if (leftArm) leftArm.Rotate(yawSource.forward,-angle,Space.World);
                if (rightArm) rightArm.Rotate(yawSource.forward,angle,Space.World);
                return;
            }
            if (!motor || !motor.enabled || !animator || !animator.enabled || !hips || Time.deltaTime <= 0) return;
            if (motor.BlastPhase < 1f)
            {
                PoseBombBlast(motor.BlastPhase);
                return;
            }
            if (motor.TrainFlip < 1f || motor.BananaAirborne || motor.BananaSlowRemaining > 0f)
            {
                PoseAirFlip();
                return;
            }
            if (Dancing && current == DanceStates[danceIndex])
            {
                hips.Rotate(yawSource.forward, 8 * DanceSway, Space.World);
                if (spine) spine.Rotate(yawSource.up, 17 * DanceSway, Space.World);
                if (leftArm) leftArm.Rotate(yawSource.forward, -38 + 32 * DanceSway, Space.World);
                if (rightArm) rightArm.Rotate(yawSource.forward, 38 + 32 * DanceSway, Space.World);
                return;
            }
            swimBlend = Mathf.MoveTowards(swimBlend, motor.Swimming ? 1f : 0f, Time.deltaTime * 5);
            if (swimBlend <= 0)
            {
                if (PushingFlock && !motor.RocketEquipped)
                {
                    if (spine) spine.Rotate(yawSource.right, 9f, Space.World);
                    leftPush?.Hold(yawSource.rotation);
                    rightPush?.Hold(yawSource.rotation);
                }
                if (motor.RocketEquipped)
                {
                    if (spine) spine.Rotate(yawSource.right, 6f - motor.RocketKick * 15f, Space.World);
                    float h = body.bounds.size.y;
                    Vector3 grip = motor.FootPosition + yawSource.forward * ((.19f-.15f*motor.RocketKick)*h);
                    AimArm(leftArm, leftElbow, grip + yawSource.rotation * new Vector3(-.13f,.53f,.015f)*h,
                        grip + yawSource.rotation * new Vector3(.11f,.64f,.1f)*h);
                    AimArm(rightArm, rightElbow, grip + yawSource.rotation * new Vector3(.28f,.51f,-.12f)*h,
                        grip + yawSource.rotation * new Vector3(.36f,.60f,-.06f)*h);
                }
                return;
            }
            Vector3 axis = yawSource.right;
            float reach = Mathf.Clamp01(smoothedSpeed / 2f);
            float lean = (25f + 36f * reach + 4f * Mathf.Sin(stroke)) * swimBlend;
            hips.Rotate(axis, lean, Space.World);
            if (head) head.Rotate(axis, -lean * .6f, Space.World);
            float pull = (66 + 24 * Mathf.Cos(stroke)) * swimBlend;
            if (leftArm) leftArm.Rotate(axis, -pull, Space.World);
            if (rightArm) rightArm.Rotate(axis, -pull, Space.World);
            float kick = Mathf.Sin(stroke * 2) * 18f * swimBlend;
            if (leftLeg) leftLeg.Rotate(axis, kick, Space.World);
            if (rightLeg) rightLeg.Rotate(axis, -kick, Space.World);
        }

        private void PoseBombBlast(float phase)
        {
            // Splay on launch, tumble off-axis, then open up before landing.
            float weight = Mathf.SmoothStep(0, 1, phase * 12) * Mathf.SmoothStep(0, 1, (1 - phase) * 8);
            float kick = Mathf.Sin(phase * 8 * Mathf.PI) * weight;
            float tuck = Mathf.Sin(phase * Mathf.PI);
            Vector3 axis = yawSource.right;
            hips.Rotate(axis, -720f * Mathf.SmoothStep(0, 1, phase), Space.World);
            hips.Rotate(yawSource.forward, 38f * tuck + 9f * kick, Space.World);
            axis = hips.right;
            if (spine) spine.Rotate(axis, 24f * tuck, Space.World);
            if (head) head.Rotate(axis, -18f * weight + 12f * kick, Space.World);
            if (leftLeg) leftLeg.Rotate(axis, -52f * tuck + 48f * kick, Space.World);
            if (rightLeg) rightLeg.Rotate(axis, -52f * tuck - 48f * kick, Space.World);
            if (leftShin) leftShin.Rotate(axis, 60f * weight - 40f * kick, Space.World);
            if (rightShin) rightShin.Rotate(axis, 60f * weight + 40f * kick, Space.World);
            if (leftArm) leftArm.Rotate(hips.forward, -105f * weight - 38f * kick, Space.World);
            if (rightArm) rightArm.Rotate(hips.forward, 105f * weight - 38f * kick, Space.World);
        }

        private void PoseAirFlip()
        {
            Vector3 axis = yawSource.right;
            float phase = motor.TrainFlip < 1f ? motor.TrainFlip : motor.BananaFlip;
            float tuck = Mathf.Sin(phase * Mathf.PI);
            float recovery = motor.BananaSlowRemaining;
            float crouch = Mathf.SmoothStep(0f, 1f, (recovery - .68f) / .32f);
            float sway = recovery * Mathf.Sin(recovery * 14f);
            // Rotate around the hips so the head and boots orbit the body centre.
            hips.Rotate(axis, phase * 360f, Space.World);
            hips.Rotate(yawSource.forward, sway * 10f, Space.World);
            hips.position -= Vector3.up * (body.bounds.size.y * .065f * crouch);
            if (spine) spine.Rotate(axis, 35f * tuck + 25f * crouch, Space.World);
            if (head) head.Rotate(axis, 22f * tuck - 10f * crouch, Space.World);
            float thigh = -105f * tuck - 32f * crouch;
            float knee = 120f * tuck + 60f * crouch;
            if (leftLeg) leftLeg.Rotate(axis, thigh, Space.World);
            if (rightLeg) rightLeg.Rotate(axis, thigh, Space.World);
            if (leftShin) leftShin.Rotate(axis, knee, Space.World);
            if (rightShin) rightShin.Rotate(axis, knee, Space.World);
            float spread = motor.TrainFlip < 1f || motor.BananaAirborne ? 70f * (1f - tuck) : 54f * recovery;
            if (leftArm) leftArm.Rotate(yawSource.forward, -spread, Space.World);
            if (rightArm) rightArm.Rotate(yawSource.forward, spread, Space.World);
            if (leftArm) leftArm.Rotate(axis, -72f * tuck, Space.World);
            if (rightArm) rightArm.Rotate(axis, -72f * tuck, Space.World);
        }

        public void AnimateClone(float speed, bool airborne)
        {
            if (!animator) return;
            int state = airborne ? JumpState : speed < .2f ? IdleState : RunState;
            PlayMotion(state, state == RunState ? Mathf.Clamp(speed / 2f, .8f, 1.5f) : 1f);
        }

        private Transform leftElbow, rightElbow;

        internal bool PoseCatch(float lift, float weight, out Vector3 cradle, out Quaternion facing)
        {
            cradle = default;
            facing = yawSource.rotation;
            if (!motor || !motor.enabled || !animator || !animator.enabled || !leftArm || !rightArm ||
                !leftElbow || !rightElbow || leftElbow.childCount == 0 || rightElbow.childCount == 0 ||
                RidingVacuum || FlockPose || motor.RocketEquipped || motor.BananaAirborne ||
                motor.TrainFlip < 1f || swimBlend > 0f) return false;

            // Keep the running stride and pitch the torso into the scoop.
            if (spine) spine.Rotate(yawSource.right, (18f - 24f * lift) * weight, Space.World);
            if (head) head.Rotate(yawSource.right, -12f * lift * weight, Space.World);
            Vector3 left = LiftArm(leftArm, leftElbow, -1f, lift, weight);
            Vector3 right = LiftArm(rightArm, rightElbow, 1f, lift, weight);
            cradle = (left + right) * .5f;
            return true;
        }

        private Vector3 LiftArm(Transform arm, Transform elbow, float side, float lift, float weight)
        {
            Transform hand = elbow.GetChild(0);
            Quaternion upper = arm.localRotation, lower = elbow.localRotation;
            Vector3 bend = new Vector3(.25f * side, -.86f + 1.72f * lift, .58f);
            Vector3 reach = new Vector3(-.36f * side, .12f + .82f * lift, 1f - .56f * lift);
            AimArm(arm, elbow, arm.position + yawSource.rotation * bend,
                arm.position + yawSource.rotation * bend.normalized * Vector3.Distance(arm.position, elbow.position)
                + yawSource.rotation * reach);
            Vector3 target = hand.position;
            arm.localRotation = Quaternion.Slerp(upper, arm.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(lower, elbow.localRotation, weight);
            return target;
        }

        public void HoldSheep()
        {
            PoseArm(leftArm, leftElbow, -1f);
            PoseArm(rightArm, rightElbow, 1f);
        }

        private void PoseArm(Transform arm, Transform elbow, float side)
        {
            if (!arm || !elbow || !transform.parent) return;
            var body = transform.parent;
            var bend = body.TransformPoint(new Vector3(side * .25f, .82f, .23f));
            var palm = body.TransformPoint(new Vector3(side * .09f, .82f, .46f));
            AimArm(arm, elbow, bend, palm);
        }

        private static void AimArm(Transform arm, Transform elbow, Vector3 bend, Vector3 palm)
        {
            if (!arm || !elbow) return;
            arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, bend - arm.position) * arm.rotation;
            if (elbow.childCount == 0) return;
            elbow.rotation = Quaternion.FromToRotation(elbow.GetChild(0).position - elbow.position,
                palm - elbow.position) * elbow.rotation;
        }

        private void PlayMotion(int state, float playSpeed)
        {
            // Re-issue the cross-fade whenever the Animator is neither in nor heading to the wanted
            // state, so quick landings or interrupted fades can never leave a stale pose playing.
            bool inState = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == state;
            bool heading = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == state;
            if (state != current || (!inState && !heading))
            {
                animator.CrossFadeInFixedTime(state, crossFade);
                current = state;
            }
            animator.speed = playSpeed;
        }
    }
}
