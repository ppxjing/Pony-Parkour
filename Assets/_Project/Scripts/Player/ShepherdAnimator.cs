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
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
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
            if (airborneFor > airborneDelay)
            {
                state = JumpState;
            }
            else if (speed < .2f)
            {
                if (smoothedYawRate > turnInPlaceRate) state = TurnRightState;
                else if (smoothedYawRate < -turnInPlaceRate) state = TurnLeftState;
                else state = IdleState;
            }
            else if (motor.IsSprinting)
            {
                state = RunState;
                playSpeed = Mathf.Clamp(speed / Mathf.Max(.1f, motor.SprintSpeed) * 1.3f, .9f, 1.6f);
            }
            else
            {
                state = WalkState;
                playSpeed = Mathf.Clamp(speed / Mathf.Max(.1f, motor.MoveSpeed) * 1.5f, .7f, 1.7f);
            }

            PlayMotion(state, playSpeed);
        }

        public void AnimateClone(float speed, bool airborne)
        {
            if (!animator) return;
            int state = airborne ? JumpState : speed < .2f ? IdleState : RunState;
            PlayMotion(state, state == RunState ? Mathf.Clamp(speed / 2f, .8f, 1.5f) : 1f);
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
