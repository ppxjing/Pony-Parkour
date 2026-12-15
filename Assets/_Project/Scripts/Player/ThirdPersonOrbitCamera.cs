using UnityEngine;

namespace Adventure.Player
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ThirdPersonOrbitCamera : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private PlayerInputReader input;
        [Header("Framing")]
        [SerializeField, Min(0.5f)] private float distance = 4.5f;
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float pitch = 18f;
        [SerializeField] private float minPitch = -25f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField, Min(0)] private float mouseSensitivity = 0.12f;
        [SerializeField, Min(0.1f)] private float followSharpness = 16f;
        [SerializeField, Min(0.1f)] private float rotationSharpness = 12f;
        [SerializeField, Min(0.1f)] private float distanceSharpness = 10f;
        [Header("Mouse capture")]
        [SerializeField] private bool lockCursor = true;
        [Header("Collision")]
        [SerializeField, Min(0.05f)] private float collisionRadius = 0.2f;
        [SerializeField, Min(0)] private float collisionPadding = 0.08f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        private RaycastHit[] hits = new RaycastHit[32];
        private Vector3 pivot;
        private Quaternion smoothedRotation;
        private float currentDistance;
        private bool ownsCursor;
        private bool inputBlocked;
        private Transform livingTarget;
        private float livingPitch;
        private RaceStartCountdown startCountdown;
        private bool wasCountingDown;
        public bool DirectLook { get; set; }
        internal bool RocketView { get; set; }
        internal bool RocketClickAllowed { get; private set; }
        public float DistanceOverride { get; set; }
        internal float SpringFocus { get; set; }
        internal float MagnetFocus { get; set; }
        internal float WindFocus { get; set; }
        private float windYaw;
        internal bool WindAlongDepth { get; set; }
        internal float PillowFocus { get; set; }
        internal float ParcelFocus { get; set; }
        internal Vector3 ParcelOffset { get; set; }
        internal float TrainFocus { get; set; }
        internal float FootWide, FootFinal;
        internal float FootFocus { get; set; }
        internal float StageBlend { get; set; }
        internal float StageZoomCompensation => StageBlend < .99f ? 1f :
            Mathf.Clamp(DistanceOverride / Mathf.Max(currentDistance, .1f), 1f, 2.5f);
        internal Vector3 StageCenter { get; set; }
        internal Quaternion StageAim { get; set; } = Quaternion.identity;
        private float FollowDistance => (DistanceOverride > 0f ? DistanceOverride : distance) * (1f - .55f * SpringFocus)
            + FootWide * 12f + FootFinal * 8f + FootFocus * 3.6f + WindFocus * 5f + Mathf.Max(MagnetFocus * 1.65f, Mathf.Max(ParcelFocus * 8f, Mathf.Max(PillowFocus * 4f, TrainFocus * 5f)));

        private void Awake()
        {
            // Beach originally contains a showcase camera. Always make the
            // PlayerRig camera authoritative when this prefab is spawned there.
            if (gameObject.scene.name == "Beach" || gameObject.scene.name == "Bedroom")
            {
                Camera ownCamera = GetComponent<Camera>();
                ownCamera.enabled = true;
                foreach (Camera sceneCamera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (sceneCamera != ownCamera) sceneCamera.gameObject.SetActive(false);

                Transform rig = transform.root;
                ThirdPersonMotor motor = rig.GetComponentInChildren<ThirdPersonMotor>(true);
                PlayerInputReader reader = rig.GetComponentInChildren<PlayerInputReader>(true);
                Transform foundTarget = null;
                foreach (Transform child in rig.GetComponentsInChildren<Transform>(true))
                    if (child.name == "CameraTarget") { foundTarget = child; break; }
                if (foundTarget != null) target = foundTarget;
                if (motor != null) playerRoot = motor.transform;
                if (reader != null) input = reader;
            }
            livingTarget = target;
            livingPitch = pitch;
        }

        private void OnEnable()
        {
            SnapToTarget();
            if (Application.isPlaying && lockCursor && !inputBlocked) CaptureCursor();
        }
        private void Start()
        {
            startCountdown = FindFirstObjectByType<RaceStartCountdown>();
            // Scene setup may place or rotate the player after this camera's OnEnable.
            AlignBehindPlayer();
        }

        private void AlignBehindPlayer()
        {
            if (playerRoot != null) yaw = playerRoot.eulerAngles.y;
            pitch = Mathf.Clamp(livingPitch, minPitch, maxPitch);
            SnapToTarget();
        }

        private float stompShakeUntil;
        internal Vector2 ContactTilt { get; set; }
        internal void ShakeForStomp() => stompShakeUntil = Time.time + .18f;

        private const float OwnerImpactDuration = .3f;
        private float ownerImpactStart = float.NegativeInfinity;

        private float footKick;
        internal void ShakeForOwnerFoot(float strength)
        {
            if (!isActiveAndEnabled || RocketView) return;
            footKick = strength;
            ownerImpactStart = Time.time;
            // The arena resolves contact after this camera's LateUpdate.
            transform.localRotation *= OwnerImpactRotation(0f);
        }

        private Quaternion OwnerImpactRotation(float age)
        {
            float fade = 1f - age / OwnerImpactDuration;
            float kick = footKick * fade * fade * Mathf.Cos(age * 49f);
            return Quaternion.Euler(2.4f * kick, 0f, .55f * kick);
        }

        private void LateUpdate()
        {
            if (target == null || input == null || StageBlend == 1) return;
            if (GamePauseMenu.IsAnyPaused || ToyDash.SheepHud.CinematicPlaying) return;
#if UNITY_EDITOR
            if (ToyDash.SheepHud.GiftPanelOpen) return;
#endif
            bool countingDown = startCountdown != null && startCountdown.IsCountingDown;
            if (countingDown || wasCountingDown)
            {
                // Countdown runs at timeScale 0: snap instead of interpolating, and
                // discard mouse movement until the race starts (including the release frame).
                AlignBehindPlayer();
                wasCountingDown = countingDown;
                return;
            }
            bool capturedThisFrame = false;
            if (lockCursor && !inputBlocked)
            {
                if (input.ReleaseCursorPressed) ReleaseCursor();
                else if (input.CaptureCursorPressed && Cursor.lockState != CursorLockMode.Locked)
                { CaptureCursor(); capturedThisFrame = true; }
            }
            if (!inputBlocked && (!lockCursor || Cursor.lockState == CursorLockMode.Locked) && !capturedThisFrame)
            {
                // Mouse delta is already displacement per frame; do not multiply it by deltaTime.
                Vector2 delta = input.Look * mouseSensitivity;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            }
            RocketClickAllowed = !capturedThisFrame && !inputBlocked && (!lockCursor || Cursor.lockState == CursorLockMode.Locked);
            if (RocketView)
            {
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
                return;
            }
            // Keep the pivot close to the shepherdess when a gust moves her away from the box.
            float parcelWeight = Mathf.Clamp01(ParcelFocus * 1.8f) * (1f - .75f * Mathf.Max(TrainFocus, WindFocus));
            var followPoint = target.position + ParcelOffset * parcelWeight
                + Vector3.up * (FootFocus * .75f + FootWide * .85f + FootFinal * 3.2f);
            pivot = Vector3.Lerp(pivot, Vector3.Lerp(FieldPivot(followPoint), StageCenter, StageBlend),
                1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            float framingPitch = Mathf.Lerp(pitch, Mathf.Max(pitch, 60f), PillowFocus);
            framingPitch = Mathf.Lerp(framingPitch, Mathf.Max(framingPitch, 59f), TrainFocus);
            framingPitch = Mathf.Lerp(framingPitch, Mathf.Max(framingPitch, 40f), ParcelFocus);
            framingPitch = Mathf.Lerp(framingPitch, 54f, FootWide);
            framingPitch = Mathf.Lerp(framingPitch, 13f, FootFinal);
            Quaternion aim = Quaternion.Euler(framingPitch, yaw, 0);
            if (WindFocus <= 0)
                windYaw = Mathf.Cos(yaw * Mathf.Deg2Rad) >= 0 ? 0 : 180;
            else
                aim = Quaternion.Slerp(aim, Quaternion.Euler(Mathf.Lerp(WindAlongDepth ? 38f : 16f, 46f, TrainFocus), windYaw, 0), WindFocus);
            aim = Quaternion.Slerp(aim, StageAim, StageBlend);
            smoothedRotation = DirectLook ? aim :
                Quaternion.Slerp(smoothedRotation, aim, 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime));
            PlaceCamera(false);
        }
        // The stage footprint includes the full camera corridor. Cut directly after the video.
        internal void FrameConcert(Vector3 focus, Quaternion aim, float distance)
        {
            StageCenter = pivot = focus;
            StageAim = smoothedRotation = aim;
            StageBlend = 1;
            DistanceOverride = currentDistance = distance;
            transform.SetPositionAndRotation(focus - aim * Vector3.forward * distance, aim);
        }

        internal bool IntroApproach { get; set; }
        internal void FaceIntroPoint(Vector3 point, bool seated, bool immediate)
        {
            if(!target) return;
            var delta=point-(seated ? transform.position : FieldPivot(target.position));
            if(delta.sqrMagnitude<.001f) return;
            var angles=Quaternion.LookRotation(delta).eulerAngles;
            float weight=immediate ? 1 : 1-Mathf.Exp(-7*Time.unscaledDeltaTime);
            yaw=Mathf.LerpAngle(yaw,angles.y,weight);
            // The elevated box is above the player. Keep the following camera off the floor.
            float lower=seated ? minPitch : Mathf.Max(minPitch,3f);
            pitch=Mathf.Lerp(pitch,Mathf.Clamp(Mathf.DeltaAngle(0,angles.x),lower,maxPitch),weight);
            if(seated) transform.rotation=Quaternion.Euler(pitch,yaw,0);
            else SnapToTarget();
        }

        public void SnapToTarget()
        {
            ownerImpactStart = float.NegativeInfinity;
            if (target == null) return;
            pivot = FieldPivot(target.position);
            smoothedRotation = Quaternion.Euler(pitch, yaw, 0);
            currentDistance = FollowDistance;
            giftPitch = 0;
            PlaceCamera(true);
        }
        public void Configure(Transform newTarget, Transform newPlayerRoot, PlayerInputReader newInput)
        {
            target = newTarget;
            livingTarget = newTarget;
            playerRoot = newPlayerRoot;
            input = newInput;
            SnapToTarget();
        }
        public void FollowWithoutInput(Transform newTarget)
        {
            target = newTarget;
            inputBlocked = true;
            // Keep the current view direction while smoothly following the falling body.
            Vector3 angles = transform.eulerAngles;
            yaw = angles.y;
            pitch = angles.x;
            ReleaseCursor();
        }
        public void RestorePlayerControl()
        {
            target = livingTarget;
            inputBlocked = false;
            yaw = playerRoot != null ? playerRoot.eulerAngles.y : yaw;
            pitch = Mathf.Clamp(livingPitch, minPitch, maxPitch);
            SnapToTarget();
            if (lockCursor) CaptureCursor();
        }
        private float ClearCameraDistance(Vector3 backward)
        {
            float safeDistance = FollowDistance;
            int count;
            // Ignored mechanisms still occupy query results. Grow the reusable buffer
            // if full so a wall behind a dense mechanism is not accidentally missed.
            while (true)
            {
                count = Physics.SphereCastNonAlloc(pivot, collisionRadius, backward, hits, FollowDistance, obstructionMask, QueryTriggerInteraction.Ignore);
                if (count < hits.Length) break;
                System.Array.Resize(ref hits, hits.Length * 2);
            }
            for (int i = 0; i < count; i++)
            {
                if (playerRoot != null && hits[i].collider.transform.IsChildOf(playerRoot)) continue;
                var ignored = hits[i].collider.GetComponentInParent<CameraObstructionIgnore>();
                if (ignored != null && ignored.isActiveAndEnabled) continue;
                safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hits[i].distance - collisionPadding));
            }
            return safeDistance;
        }

        private float giftPitch;
        private CharacterController giftSubject;
        private bool FieldView => FootFocus <= .01f && StageBlend <= .01f &&
            (TrainFocus > 0 || WindFocus > 0 || ParcelFocus > 0 || giftPitch > 0);

        // The default orbit target sits above the capsule. A ray to that point can
        // clear a stack of boxes while the player is still hidden behind the stack.
        private Vector3 FieldPivot(Vector3 original)
        {
            if (!FieldView || !playerRoot) return original;
            if (!giftSubject || giftSubject.transform != playerRoot)
                giftSubject = playerRoot.GetComponent<CharacterController>();
            if (!giftSubject || !giftSubject.enabled) return original;
            var center = giftSubject.bounds.center;
            float weight = Mathf.Max(TrainFocus, WindFocus);
            return Vector3.Lerp(original, center, Mathf.Clamp01(weight * 3f));
        }

        private void ClearGiftSightline(ref Quaternion pose, ref Vector3 backward, ref float clearance)
        {
            // Prefer a steep angle with the same heading so movement stays predictable.
            // Keep the raised angle until the original ray has enough room to return.
            float desired = Mathf.Min(4f, FollowDistance * .8f);
            float normalPitch = Mathf.DeltaAngle(0, pose.eulerAngles.x);
            if (clearance >= desired || normalPitch >= giftPitch)
                giftPitch = Mathf.MoveTowards(giftPitch, 0f, 52f * Time.deltaTime);
            if (clearance >= desired && (giftPitch <= 0f || giftPitch <= normalPitch)) return;
            float heading = pose.eulerAngles.y;
            for (int i = 0; i < 4; i++)
            {
                float angle = i == 0 ? giftPitch : i == 1 ? 60f : i == 2 ? 76f : 89.5f;
                if (angle <= 0f || angle <= normalPitch || (i > 0 && (angle <= giftPitch || clearance >= desired))) continue;
                var high = Quaternion.Euler(angle, heading, 0f);
                var ray = high * Vector3.back;
                float available = ClearCameraDistance(ray);
                if (available < clearance && (i != 0 || available < desired)) continue;
                if (i > 0 && available < clearance + .2f) continue;
                pose = high;
                backward = ray;
                clearance = available;
                giftPitch = angle;
            }
        }

        private float parcelOverhead;
        private float footClearPitch;
        private void PlaceCamera(bool snap)
        {
            Quaternion pose = smoothedRotation;
            Vector3 backward = pose * Vector3.back;
            float safeDistance = ClearCameraDistance(backward);
            // The knockback can leave the shepherdess against a box. Look over it
            // without changing the heading that controls forward movement.
            if(IntroApproach && safeDistance<2.5f)
            {
                Vector3 start=pivot, best=start;
                for(int step=1;step<=6 && safeDistance<2.5f;step++)
                {
                    pivot=start+Vector3.up*(step*.45f);
                    float room=ClearCameraDistance(backward);
                    if(room<=safeDistance) continue;
                    safeDistance=room;
                    best=pivot;
                }
                pivot=best;
            }
            // A long volley can put a crate between the orbit and the landing point.
            // Preserve the player's yaw. Test each steeper sightline before pulling in.
            if (FootFocus > .01f)
            {
                float wanted = FollowDistance * .82f;
                float pitchNow = Mathf.DeltaAngle(0, pose.eulerAngles.x);
                footClearPitch = Mathf.MoveTowards(footClearPitch, 0, 44f * Time.deltaTime);
                float lift = Mathf.Max(pitchNow, footClearPitch);
                for (int i = 0; i < 4; i++)
                {
                    if (i > 0 && safeDistance >= wanted) break;
                    float candidate = i == 0 ? lift : i == 1 ? 60 : i == 2 ? 75 : 86;
                    if (candidate <= pitchNow || (i > 0 && candidate <= lift)) continue;
                    Quaternion higher = Quaternion.Euler(candidate, pose.eulerAngles.y, 0);
                    float clearance = ClearCameraDistance(higher * Vector3.back);
                    if (clearance < safeDistance || (i > 0 && clearance < safeDistance + .5f)) continue;
                    if (i > 0) footClearPitch = candidate;
                    pose = higher;
                    backward = pose * Vector3.back;
                    safeDistance = clearance;
                }
            }
            else footClearPitch = 0;
            // In a corner, try looking down over the prop instead of zooming into the flock.
            if (ParcelFocus > .05f && !snap)
            {
                float raise = Mathf.InverseLerp(7f, 3f, safeDistance) * Mathf.Clamp01(ParcelFocus * 2);
                parcelOverhead = Mathf.MoveTowards(parcelOverhead, raise,
                    Time.deltaTime * (raise > parcelOverhead ? 5f : 1.8f));
                if (parcelOverhead > 0)
                {
                    Quaternion high = Quaternion.Slerp(pose, Quaternion.Euler(82f, yaw, 0), parcelOverhead);
                    float clearance = ClearCameraDistance(high * Vector3.back);
                    if (clearance >= safeDistance)
                    {
                        pose = high;
                        backward = pose * Vector3.back;
                        safeDistance = clearance;
                    }
                }
            }
            else parcelOverhead = 0;
            if (FieldView)
            {
                ClearGiftSightline(ref pose, ref backward, ref safeDistance);
                // When pressed flush against a wall even a vertical cast may graze it.
                if (safeDistance < 2.2f)
                {
                    // A fast knockback can leave the smoothed pivot inside scenery for
                    // one frame. Retest from the capsule before changing the heading.
                    if (giftSubject && giftSubject.enabled)
                    {
                        pivot = giftSubject.bounds.center;
                        safeDistance = ClearCameraDistance(backward);
                    }
                    float heading = pose.eulerAngles.y;
                    for (int i = 0; i < 8 && safeDistance < 4f; i++)
                    {
                        // Under a low overhang, also try looking out horizontally.
                        var high = Quaternion.Euler(i < 4 ? 69f : 22f, heading + 90f * (i % 4), 0f);
                        var ray = high * Vector3.back;
                        float room = ClearCameraDistance(ray);
                        if (room < safeDistance + .3f) continue;
                        pose = high;
                        backward = ray;
                        safeDistance = room;
                    }
                }
            }
            else giftPitch = 0f;
            // Move inward immediately to avoid clipping; ease outward when an obstruction clears.
            currentDistance = snap || safeDistance < currentDistance ? safeDistance : Mathf.Lerp(currentDistance, safeDistance, 1f - Mathf.Exp(-distanceSharpness * Time.deltaTime));
            float remaining = Mathf.Max(0f, stompShakeUntil - Time.time);
            Vector3 shake = Vector3.up * (remaining * Mathf.Sin(remaining * 95f));
            // Apply only to the rendered pose, leaving aim and collision smoothing untouched.
            float impactAge = Time.time - ownerImpactStart;
            if (impactAge < OwnerImpactDuration)
                pose *= OwnerImpactRotation(impactAge);
            if (!snap && ContactTilt != Vector2.zero)
                pose *= Quaternion.Euler(ContactTilt.x, 0, ContactTilt.y);
            ContactTilt = Vector2.zero;
            transform.SetPositionAndRotation(pivot + backward * currentDistance + shake, pose);
        }
        private void CaptureCursor()
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; ownsCursor = true; }
        private void ReleaseCursor()
        { if (!ownsCursor) return; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; ownsCursor = false; }
        private void OnDisable() { ReleaseCursor(); }
        private void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }
        private void OnValidate()
        { maxPitch = Mathf.Max(minPitch, maxPitch); pitch = Mathf.Clamp(pitch, minPitch, maxPitch); }
    }
}

