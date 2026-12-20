using UnityEngine;

namespace Adventure.Player
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed partial class ThirdPersonOrbitCamera : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private Transform playerRoot;
        [SerializeField] private PlayerInputReader input;
        [Header("Framing")]
        [SerializeField, Min(0.5f)] private float distance = 4.5f;
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float pitch = 14f;
        [SerializeField] private float minPitch = -25f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField, Min(0)] private float mouseSensitivity = 0.06f;
        [SerializeField, Range(0f, 1f)] private float verticalLookScale = .75f;
        private const float ImpactScale = .35f;
        [SerializeField, Min(0.1f)] private float followSharpness = 16f;
        [SerializeField, Min(0.1f)] private float rotationSharpness = 12f;
        [SerializeField, Min(0.1f)] private float distanceSharpness = 10f;
        [Header("Mouse capture")]
        [SerializeField] private bool lockCursor = true;
        [Header("Collision")]
        [SerializeField, Min(0.05f)] private float collisionRadius = 0.2f;
        [SerializeField, Min(0)] private float collisionPadding = 0.08f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        internal void ScaleCollisionProbe(float scale)
        {
            collisionRadius *= scale;
            collisionPadding *= scale;
        }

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
        private bool waterAim;
        private float waterKick, waterLift;
        internal bool WaterAim
        {
            get => waterAim;
            set
            {
                waterAim = value;
                if (!value) waterKick = waterLift = 0;
            }
        }

        internal void KickWaterAim(float degrees)
        {
            if (WaterAim && !RocketView)
                waterKick = Mathf.Min(2.6f, waterKick + degrees);
        }

        private void UpdateWaterKick(float dt)
        {
            // Keep recoil separate from user pitch, so pulling down still works during recovery.
            // Exact solution of a fast rise following a slower exponential decay.
            const float rise = 55f, decay = 5.8f;
            float fast = Mathf.Exp(-rise*dt), slow = Mathf.Exp(-decay*dt);
            waterLift = waterLift*fast + waterKick*rise/(rise-decay)*(slow-fast);
            waterKick *= slow;
            if (waterLift < .001f && waterKick < .001f) waterLift = waterKick = 0;
        }
        internal float ShoulderBlend { get; private set; }
        private float shoulderRoom;
        internal bool RocketView { get; set; }
        internal bool RocketClickAllowed { get; private set; }
        internal float VacuumFocus { get; set; }
        internal Vector3 FlockFocus { get; set; }
        internal float FlockLift { get; set; }
        public float DistanceOverride { get; set; }
        internal float SpringFocus { get; set; }
        internal float MagnetFocus { get; set; }
        internal float WindFocus { get; set; }
        private float windYaw, windYawOffset, parcelYawOffset;
        internal bool WindAlongDepth { get; set; }
        internal float PillowFocus { get; set; }
        internal float ParcelFocus { get; set; }
        internal Vector3 ParcelOffset { get; set; }
        internal float TrainFocus { get; set; }
        internal float FootWide, FootFinal;
        internal float FootFocus { get; set; }
        internal Transform FootPortrait { get; set; }
        internal float FootReturn { get; set; }
        private Pose? beforePortrait;
        private Light portraitFill;

        // Only change the rendered pose. Movement and the opener both use the orbit's forward axis.
        private void OnPreCull()
        {
            BeginRoomCutaway();
            if (!FootPortrait || !HasGiftSubject()) return;
            Bounds capsule = giftSubject.bounds;
            Vector3 focus = capsule.center + Vector3.up * (capsule.size.y * .25f);
            Vector3 front = Vector3.ProjectOnPlane(FootPortrait.forward, Vector3.up).normalized;
            if (front.sqrMagnitude < .5f) return;
            Vector3 offset = Quaternion.AngleAxis(12f, Vector3.up) * front + Vector3.up * .12f;
            float range = capsule.size.y * .41f;
            if (ClearDistanceFrom(focus, offset.normalized, range) < range)
            {
                offset = Quaternion.AngleAxis(-45f, Vector3.up) * offset;
                if (ClearDistanceFrom(focus, offset.normalized, range) < range) return;
            }
            // Orbit around the face instead of crossing through the player on the way back.
            Vector3 home = transform.position - focus;
            if (home.sqrMagnitude < .001f) return;
            Vector3 start = Quaternion.LookRotation(-offset).eulerAngles;
            Quaternion homeAim = Quaternion.LookRotation(-home);
            Vector3 end = homeAim.eulerAngles;
            Quaternion aim = Quaternion.Euler(Mathf.LerpAngle(start.x, end.x, FootReturn),
                Mathf.LerpAngle(start.y, end.y, FootReturn), 0f);
            Vector3 back = aim * Vector3.back;
            float radius = Mathf.Lerp(range, home.magnitude, FootReturn);
            if (FootReturn > 0f) radius = ClearDistanceFrom(focus, back, radius);
            if (radius < range * .6f) return;
            beforePortrait = new Pose(transform.position, transform.rotation);
            Quaternion correction = transform.rotation * Quaternion.Inverse(homeAim);
            transform.SetPositionAndRotation(focus + back * radius,
                Quaternion.Slerp(Quaternion.identity, correction, FootReturn) * aim);
            if (!portraitFill)
            {
                portraitFill = new GameObject("Portrait fill").AddComponent<Light>();
                portraitFill.transform.SetParent(transform, false);
                portraitFill.type = LightType.Point;
                portraitFill.color = new Color(1f, .91f, .82f);
            }
            portraitFill.range = range * 3f;
            portraitFill.intensity = 1.4f * (1f - FootReturn);
            portraitFill.transform.localPosition = new Vector3(-.32f, .3f, .15f) * range;
            portraitFill.enabled = true;
        }

        private void OnPostRender()
        {
            RestoreRoomMaterials();
            if (beforePortrait is not Pose pose) return;
            portraitFill.enabled = false;
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            beforePortrait = null;
        }
        internal bool WatchingCreator;
        internal float StageBlend { get; set; }
        internal float StageZoomCompensation => StageBlend < .99f ? 1f :
            Mathf.Clamp(DistanceOverride / Mathf.Max(currentDistance, .1f), 1f, 2.5f);
        internal Vector3 StageCenter { get; set; }
        internal Quaternion StageAim { get; set; } = Quaternion.identity;
        private float FollowDistance => Mathf.Lerp(DistanceOverride > 0f ? DistanceOverride : distance, 3f, ShoulderBlend) * (1f - .55f * SpringFocus)
            + FootWide * 12f + FootFinal * 8f + FootFocus * 3.6f + WindFocus * 1.5f + Mathf.Max(MagnetFocus * 1.65f, Mathf.Max(ParcelFocus * 8f, Mathf.Max(PillowFocus * 4f, TrainFocus * 5f)));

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
            footKick = strength * ImpactScale;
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
            if (WatchingCreator || target == null || input == null || StageBlend == 1) return;
            if (GamePauseMenu.IsAnyPaused || ToyDash.SheepHud.CinematicPlaying) return;
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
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
            // Special camera sequences retain their own framing and collision rules.
            float special = Mathf.Max(Mathf.Max(TrainFocus,WindFocus),Mathf.Max(ParcelFocus,PillowFocus));
            special = Mathf.Max(special, Mathf.Max(FootFocus,Mathf.Max(FootWide,FootFinal)));
            special = Mathf.Max(special, Mathf.Max(SpringFocus,MagnetFocus));
            float shoulder = WaterAim && !RocketView && !inputBlocked && StageBlend == 0 ? 1f-Mathf.Clamp01(special*4f) : 0f;
            ShoulderBlend = RocketView ? 0 : Mathf.MoveTowards(ShoulderBlend,shoulder,Time.deltaTime*3.5f);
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
                Vector2 delta = input.Look * (mouseSensitivity * Mathf.Lerp(1f,.82f,ShoulderBlend));
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y * verticalLookScale, minPitch, maxPitch);
            }
            RocketClickAllowed = !capturedThisFrame && !inputBlocked && (!lockCursor || Cursor.lockState == CursorLockMode.Locked);
            if (RocketView)
            {
                waterKick = waterLift = 0;
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
                return;
            }
            if (waterKick > 0 || waterLift > 0) UpdateWaterKick(Time.deltaTime);
            // Keep the pivot close to the shepherdess when a gust moves her away from the box.
            float parcelWeight = Mathf.Clamp01(ParcelFocus * 1.8f) * (1f - .75f * Mathf.Max(TrainFocus, WindFocus));
            var followPoint = target.position + FlockFocus + ParcelOffset * parcelWeight
                + Vector3.up * (FootFocus * .75f + FootWide * .85f + FootFinal * 3.2f);
            UpdateGiftCeiling();
            // Leave headroom for sheep clearing the crown after the field camera recenters.
            var fieldTarget = FieldPivot(followPoint) + Vector3.up * (WindFocus * 1.14f);
            var focus = Vector3.Lerp(fieldTarget, StageCenter, StageBlend);
            var follow = Vector3.Lerp(pivot, focus, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            // Track strafing directly. Keep a little vertical damping over uneven ground.
            var steady = new Vector3(focus.x, Mathf.Lerp(pivot.y,focus.y,1f-Mathf.Exp(-28f*Time.deltaTime)), focus.z);
            pivot = Vector3.Lerp(follow,steady,ShoulderBlend);
            // Keep automatic lift out of the player's stored mouse pitch.
            float framingPitch = OrdinaryFollow
                ? pitch + 23f * FlockLift * Mathf.InverseLerp(maxPitch, 30f, pitch)
                : pitch;
            framingPitch = Mathf.Lerp(framingPitch, Mathf.Max(framingPitch, 60f), PillowFocus);
            framingPitch = Mathf.Lerp(framingPitch, Mathf.Max(framingPitch, 59f), TrainFocus);
            framingPitch = Mathf.Lerp(framingPitch, Mathf.Max(framingPitch, 40f), ParcelFocus);
            framingPitch = Mathf.Lerp(framingPitch, 54f, FootWide);
            framingPitch = Mathf.Lerp(framingPitch, 13f, FootFinal);
            framingPitch = Mathf.Lerp(framingPitch, Mathf.Max(framingPitch, 48f), VacuumFocus);
            // Limit only the automatic turn. Mouse yaw remains immediate.
            if (WindFocus <= 0) windYaw = Mathf.Round(yaw / 180f) * 180f;
            float windTurn = Mathf.Clamp(Mathf.DeltaAngle(yaw, windYaw), -35f, 35f);
            windYawOffset = Mathf.MoveTowards(windYawOffset, windTurn * WindFocus, 70f * Time.deltaTime);
            float windPitch = Mathf.Lerp(WindAlongDepth ? 38f : 10f, 46f, TrainFocus);
            Quaternion aim = Quaternion.Euler(Mathf.Lerp(framingPitch, windPitch, WindFocus), yaw + windYawOffset, 0);
            aim = Quaternion.Slerp(aim, StageAim, StageBlend);
            float parcelTurn = 0f;
            if (coveredGift > 0)
            {
                var angles = aim.eulerAngles;
                float lowPitch = Mathf.Clamp(Mathf.DeltaAngle(0, angles.x), 5f, 19f);
                // Keep the pivot on the player but look toward the landing lane.
                Vector3 lane = Vector3.ProjectOnPlane(ParcelOffset, Vector3.up);
                if (parcelWeight > 0 && lane.sqrMagnitude > .01f)
                {
                    float turn = Mathf.DeltaAngle(angles.y, Quaternion.LookRotation(lane).eulerAngles.y);
                    parcelTurn = Mathf.Clamp(turn, -35f, 35f) * parcelWeight * coveredGift;
                    lowPitch = Mathf.Lerp(lowPitch, 10f, parcelWeight);
                }
                aim = Quaternion.Slerp(aim, Quaternion.Euler(lowPitch, angles.y, 0), coveredGift);
            }
            parcelYawOffset = Mathf.MoveTowards(parcelYawOffset, parcelTurn, 70f * Time.deltaTime);
            if (parcelYawOffset != 0f) aim = Quaternion.AngleAxis(parcelYawOffset, Vector3.up) * aim;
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

        private float introLift;
        private bool introApproach;
        internal bool IntroApproach
        {
            get => introApproach;
            set
            {
                introApproach = value;
                if (!value) introLift = 0f;
            }
        }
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

        internal void ResumeAfterCreator()
        {
            yaw = transform.eulerAngles.y;
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0, transform.eulerAngles.x), minPitch, maxPitch);
            SnapToTarget();
        }

        public void SnapToTarget()
        {
            ownerImpactStart = float.NegativeInfinity;
            if (target == null) return;
            coveredGift = 0;
            pivot = FieldPivot(target.position);
            smoothedRotation = Quaternion.Euler(pitch, yaw, 0);
            currentDistance = FollowDistance;
            giftCorrection = Vector2.zero;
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
        private float ClearCameraDistance(Vector3 backward, float lift = 0f) =>
            ClearDistanceFrom(pivot + Vector3.up * lift, backward, FollowDistance);

        private float ClearDistanceFrom(Vector3 origin, Vector3 backward, float range)
        {
            float safeDistance = range;
            int count;
            // Ignored mechanisms still occupy query results. Grow the reusable buffer
            // if full so a wall behind a dense mechanism is not accidentally missed.
            while (true)
            {
                count = Physics.SphereCastNonAlloc(origin, probeRadius, backward, hits, range, obstructionMask, QueryTriggerInteraction.Ignore);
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

        private Vector2 giftCorrection = Vector2.zero;
        private CharacterController giftSubject;
        private float coveredGift;
        private bool HasGiftSubject()
        {
            if (!playerRoot) return false;
            if (!giftSubject || giftSubject.transform != playerRoot)
                giftSubject = playerRoot.GetComponent<CharacterController>();
            return giftSubject && giftSubject.enabled;
        }

        // Probe from the capsule before parcel/foot framing lifts the pivot through a tabletop.
        private void UpdateGiftCeiling()
        {
            bool framingGift = FieldView || FootFocus > 0 || PillowFocus > 0 || MagnetFocus > 0 || SpringFocus > 0;
            if (!framingGift || StageBlend > 0 || IntroApproach || !HasGiftSubject())
            {
                coveredGift = 0;
                return;
            }
            float range = Mathf.Min(7f, FollowDistance + 1f);
            float room = ClearDistanceFrom(giftSubject.bounds.center, Vector3.up, range);
            coveredGift = Mathf.MoveTowards(coveredGift, room < range ? 1f : 0f,
                (room < range ? 9f : 3f) * Time.deltaTime);
        }
        private bool FieldView => FootFocus <= .01f && StageBlend <= .01f &&
            (TrainFocus > 0 || WindFocus > 0 || ParcelFocus > 0);

        // The default orbit target sits above the capsule. A ray to that point can
        // clear a stack of boxes while the player is still hidden behind the stack.
        private Vector3 FieldPivot(Vector3 original)
        {
            if ((!FieldView && coveredGift <= 0) || !HasGiftSubject()) return original;
            var center = giftSubject.bounds.center;
            float weight = Mathf.Max(TrainFocus, WindFocus);
            return Vector3.Lerp(original, center, Mathf.Max(coveredGift, weight * 3f));
        }

        private Quaternion GiftPose(float basePitch, float baseYaw) =>
            Quaternion.Euler(Mathf.Clamp(basePitch + giftCorrection.x, minPitch, 89.5f),
                baseYaw + giftCorrection.y, 0f);

        private void ClearGiftSightline(ref Quaternion pose, ref Vector3 backward, ref float clearance)
        {
            Vector2 wanted = Vector2.zero;
            Vector3 angles = pose.eulerAngles;
            float pitchNow = Mathf.DeltaAngle(0, angles.x);
            // A downward correction computed from an overhead shot can outlive that
            // shot. Never let it pull a leveling camera below the subject.
            giftCorrection.x = Mathf.Max(giftCorrection.x, Mathf.Min(0f, 5f - pitchNow));
            if (coveredGift > 0) giftCorrection.x = Mathf.Min(0f, giftCorrection.x);
            float minimum = Mathf.Min(4f, FollowDistance * .8f);
            // Keep a usable detour until the normal view has extra room. A box edge
            // should not switch the chosen side back and forth every frame.
            if ((FieldView || coveredGift > 0) && clearance < minimum + .35f)
            {
                float best = clearance;
                if (giftCorrection != Vector2.zero)
                {
                    float room = ClearCameraDistance(GiftPose(pitchNow, angles.y) * Vector3.back);
                    if (room >= minimum)
                    {
                        wanted = giftCorrection;
                        best = room;
                    }
                }
                if (best < minimum)
                {
                    for (int i = coveredGift > 0 ? 7 : 0; i < 11; i++)
                    {
                        if (i == 3 && best >= 2.2f) break;
                        float angle = i == 0 ? 60f : i == 1 ? 76f : i == 2 ? 89.5f : i < 7 ? 69f : 22f;
                        if (coveredGift > 0) angle = Mathf.Min(5f, pitchNow);
                        if (i < 3 && angle <= pitchNow) continue;
                        float turn = i < 3 ? 0f : 90f * ((i - 3) % 4);
                        if (turn == 270f) turn = -90f;
                        if (turn == 180f && giftCorrection.y < 0f) turn = -180f;
                        float heading = angles.y + turn;
                        Quaternion candidate = Quaternion.Euler(angle, heading, 0f);
                        float room = ClearCameraDistance(candidate * Vector3.back);
                        if (room < best + .2f) continue;
                        best = room;
                        wanted = new Vector2(angle - pitchNow, turn);
                        if (best >= minimum) break;
                    }
                }
            }

            // Filter only obstruction correction, so mouse look stays responsive.
            // Always unwind after the gift, even when the normal view is still blocked.
            float speed = wanted == Vector2.zero ? 50f : 90f;
            giftCorrection = Vector2.MoveTowards(giftCorrection, wanted, speed * Time.deltaTime);
            if (giftCorrection != Vector2.zero)
            {
                pose = GiftPose(pitchNow, angles.y);
                backward = pose * Vector3.back;
                // The intermediate ray can hit a different box than either endpoint.
                clearance = ClearCameraDistance(backward);
            }
            // A train can push the subject past a leg faster than the orbit turns.
            // Skip only the blocked arc, trying the nearest clear headings first.
            if (clearance >= 2.5f || FollowDistance < 2.5f) return;
            if (coveredGift <= 0)
            {
                // A gust can carry the player out from under cover straight into a wall.
                // Use the already tested detour if smoothing would bury the camera.
                if (!FieldView || clearance >= 1.8f || wanted == Vector2.zero) return;
                var detour = Quaternion.Euler(pitchNow + wanted.x, angles.y + wanted.y, 0);
                float room = ClearCameraDistance(detour * Vector3.back);
                if (room < 2.5f) return;
                giftCorrection = wanted;
                pose = detour;
                backward = pose * Vector3.back;
                clearance = room;
                currentDistance = Mathf.Max(currentDistance, 2.5f);
                return;
            }
            float headingNow = angles.y + giftCorrection.y;
            for (int i = 1; i <= 11; i++)
            {
                float turn = ((i + 1) / 2) * (i % 2 == 1 ? 30f : -30f);
                var candidate = Quaternion.Euler(8f, headingNow + turn, 0f);
                float room = ClearCameraDistance(candidate * Vector3.back);
                if (room < 2.5f) continue;
                giftCorrection = new Vector2(8f - pitchNow, Mathf.DeltaAngle(angles.y, headingNow + turn));
                pose = candidate;
                backward = pose * Vector3.back;
                clearance = room;
                currentDistance = Mathf.Max(currentDistance, 2.5f);
                break;
            }
        }

        private float parcelOverhead;
        private float footClearPitch;
        private Vector3 previousPivot, previousBack;
        private float ceilingDrop;

        // Preview the moving sightline, but always enforce the real sphere cast this frame.
        private void PreviewObstacles(ref Quaternion pose, ref Vector3 back, ref float room, float dt)
        {
            float range = FollowDistance;
            Vector3 travel = Vector3.ClampMagnitude((pivot - previousPivot) * (.16f / dt), 1.6f);
            Vector3 turn = Vector3.ClampMagnitude((back - previousBack) * (.16f / dt), .35f);
            previousPivot = pivot;
            previousBack = back;
            bool moving = travel.sqrMagnitude + turn.sqrMagnitude * range * range > .0004f;
            float near = range, far = range;
            if (moving)
            {
                near = ClearDistanceFrom(pivot + travel * .5f, (back + turn * .5f).normalized, range);
                far = ClearDistanceFrom(pivot + travel, (back + turn).normalized, range);
            }

            // A shelf can block the raised camera while a flatter orbit still fits underneath.
            // Keep the player's yaw and stored pitch intact, and test the intermediate pose too.
            float pitchNow = Mathf.DeltaAngle(0f, pose.eulerAngles.x);
            float drop = Mathf.Clamp(pitchNow, 0f, 18f);
            float wanted = 0f;
            if (drop > 0f && Mathf.Min(room, Mathf.Min(near, far)) < range - .25f)
            {
                Vector3 lower = Quaternion.AngleAxis(-drop, pose * Vector3.right) * back;
                float lowerRoom = ClearCameraDistance(lower);
                if (lowerRoom >= room && (lowerRoom > room + .25f ||
                    (near < range && ClearDistanceFrom(pivot + travel * .5f, (lower + turn * .5f).normalized, range) > near + .25f) ||
                    (far < range && ClearDistanceFrom(pivot + travel, (lower + turn).normalized, range) > far + .25f)))
                    wanted = drop;
            }
            ceilingDrop = Mathf.MoveTowards(ceilingDrop, wanted, (wanted > 0f ? 100f : 32f) * dt);
            if (ceilingDrop > 0f)
            {
                Quaternion candidate = pose * Quaternion.Euler(-Mathf.Min(drop, ceilingDrop), 0, 0);
                Vector3 direction = candidate * Vector3.back;
                float clearance = ClearCameraDistance(direction);
                if (clearance >= room)
                {
                    pose = candidate;
                    back = direction;
                    room = clearance;
                    if (wanted > 0f) return;
                }
            }
            // Start retracting before crossing a box edge. Predictions never override a nearer wall.
            float forecast = Mathf.Min(near, Mathf.Lerp(range, far, .45f));
            if (forecast < room)
                room = forecast < currentDistance
                    ? Mathf.Min(room, Mathf.Lerp(currentDistance, forecast, 1f - Mathf.Exp(-26f * dt)))
                    : forecast;
        }

        private float clearancePitch;
        private Camera view;
        private float probeRadius = .2f;
        private float ProbeRadius
        {
            get
            {
                if (!view) view = GetComponent<Camera>();
                float near = view.nearClipPlane;
                float halfHeight = near * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
                return Mathf.Max(collisionRadius, Mathf.Sqrt(near*near + halfHeight*halfHeight*(1 + view.aspect*view.aspect)));
            }
        }

        // The arena grounds and pulses the collider-free shell after our LateUpdate.
        // Test the rendered frame without feeding an automatic pitch back into mouse look.
        internal void ProtectFlockView(Vector3 center, float radius)
        {
            if (RoomView) { clearancePitch = 0; return; }
            if (!isActiveAndEnabled || inputBlocked || IntroApproach || RocketView || WaterAim ||
                StageBlend > 0 || FieldView || FootFocus > 0 || FootWide > 0 || FootFinal > 0 ||
                SpringFocus > 0 || PillowFocus > 0 || MagnetFocus > 0 || !HasGiftSubject())
            {
                clearancePitch = 0;
                return;
            }
            Vector3 subject = giftSubject.bounds.center;
            float margin = probeRadius + collisionPadding;
            float shell = radius > 0 ? radius + margin + Mathf.Min(radius * .35f, 1.2f) : 0;
            float minimum = Mathf.Min(FollowDistance, giftSubject.bounds.size.y * 1.25f);
            Vector3 position = transform.position;
            float basePitch = Mathf.DeltaAngle(0, smoothedRotation.eulerAngles.x);
            float held = Mathf.Min(88f, basePitch + clearancePitch);
            clearancePitch = Mathf.MoveTowards(clearancePitch, 0, 44f * Time.deltaTime);
            if (clearancePitch == 0 && (position-center).sqrMagnitude >= shell*shell &&
                (position-subject).sqrMagnitude >= minimum*minimum) return;

            float heading = smoothedRotation.eulerAngles.y;
            Vector3 delta = center - pivot;
            float range = radius > 0 ? Mathf.Max(FollowDistance, delta.magnitude + shell) : FollowDistance;
            float low = Mathf.Min(88, basePitch + clearancePitch);
            float bestGap = Mathf.Min(Vector3.Distance(position,subject) - minimum,
                radius > 0 ? Vector3.Distance(position,center) - shell : float.PositiveInfinity);
            Quaternion correction = Quaternion.Inverse(smoothedRotation) * transform.rotation;
            // If easing down hits the same wall, hold last frame's pitch before searching higher.
            for (int i = held > low ? -1 : 0; i <= 8; i++)
            {
                float angle = i < 0 ? low : Mathf.Lerp(held, 88, i / 8f);
                Quaternion aim = Quaternion.Euler(angle, heading, 0);
                Vector3 back = aim * Vector3.back;
                float room = ClearDistanceFrom(pivot, back, range);
                float along = Vector3.Dot(delta, back);
                float discriminant = shell*shell - delta.sqrMagnitude + along*along;
                float exit = radius > 0 && discriminant > 0 ? along + Mathf.Sqrt(discriminant) : 0;
                float needed = Mathf.Max(minimum, exit);
                float length = Mathf.Min(room, Mathf.Max(currentDistance, needed));
                Vector3 candidate = pivot + back * length;
                // Under low cover keep the best available gap even if no orbit fits the full buffer.
                float gap = Mathf.Min(Vector3.Distance(candidate,subject) - minimum,
                    radius > 0 ? Vector3.Distance(candidate,center) - shell : float.PositiveInfinity);
                if (gap < -.001f && gap <= bestGap) continue;
                bestGap = gap;
                clearancePitch = angle - basePitch;
                transform.SetPositionAndRotation(candidate, aim * correction);
                if (gap >= -.001f)
                {
                    currentDistance = length;
                    return;
                }
            }
        }

        private void PlaceCamera(bool snap)
        {
            probeRadius = ProbeRadius;
            bool throughProps = RoomView;
            if (snap) clearancePitch = 0;
            // A forward focus or a lagging pivot can cross a thin wall before the orbit cast starts.
            if (!throughProps && !inputBlocked && !IntroApproach && StageBlend == 0 && !FieldView && FootFocus == 0 &&
                !WaterAim && SpringFocus == 0 && MagnetFocus == 0 && PillowFocus == 0 && HasGiftSubject())
            {
                Vector3 origin = giftSubject.bounds.center;
                Vector3 offset = pivot - origin;
                float length = offset.magnitude;
                if (length > .001f)
                    pivot = origin + offset.normalized * ClearDistanceFrom(origin, offset.normalized, length);
            }
            Quaternion pose = smoothedRotation;
            Vector3 backward = pose * Vector3.back;
            float safeDistance = throughProps ? FollowDistance : ClearCameraDistance(backward);
            if (!snap && OrdinaryFollow && !throughProps && Time.deltaTime > 0f && previousBack != Vector3.zero)
                PreviewObstacles(ref pose, ref backward, ref safeDistance, Time.deltaTime);
            else
            {
                previousPivot = pivot;
                previousBack = backward;
                ceilingDrop = 0f;
            }
            // Keep collision correction out of the smoothed follow pivot. Probe a
            // gradual descent first, then refine the lowest clear height at the rim.
            if (IntroApproach && (introLift > 0f || safeDistance < 2.5f))
            {
                float lift = Mathf.MoveTowards(introLift, 0f, 3f * Time.deltaTime);
                float room = lift > 0f ? ClearCameraDistance(backward, lift) : safeDistance;
                float wanted = Mathf.Min(2.8f, FollowDistance);
                if (room < wanted)
                {
                    float high = Mathf.Max(lift, introLift);
                    float available = ClearCameraDistance(backward, high);
                    while (available < wanted && high < 2.7f)
                    {
                        high = Mathf.Min(high + .45f, 2.7f);
                        available = ClearCameraDistance(backward, high);
                    }
                    if (available >= wanted)
                    {
                        while (high - lift > .01f)
                        {
                            float mid = (lift + high) * .5f;
                            float clearance = ClearCameraDistance(backward, mid);
                            if (clearance < wanted) lift = mid;
                            else { high = mid; available = clearance; }
                        }
                        lift = high;
                        room = available;
                    }
                }
                introLift = lift;
                safeDistance = room;
            }
            // A long volley can put a crate between the orbit and the landing point.
            // Preserve the player's yaw. Test each steeper sightline before pulling in.
            if (FootFocus > .01f && coveredGift == 0)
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
            if (ParcelFocus > .05f && !snap && coveredGift == 0)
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
            if (!snap && (FieldView || coveredGift > 0 || giftCorrection != Vector2.zero))
                ClearGiftSightline(ref pose, ref backward, ref safeDistance);
            // Move inward immediately to avoid clipping; ease outward when an obstruction clears.
            currentDistance = snap || safeDistance < currentDistance ? safeDistance : Mathf.Lerp(currentDistance, safeDistance, 1f - Mathf.Exp(-distanceSharpness * Time.deltaTime));
            if (throughProps) FitRoomOrbit(ref pose, ref backward, snap);
            else groundLift = 0f;
            Vector3 cameraOffset = backward * currentDistance + Vector3.up * introLift;
            if (introLift > 0f && currentDistance > .01f)
                pose = Quaternion.LookRotation(-cameraOffset);
            if (ShoulderBlend > 0)
            {
                // Retract the shoulder before crossing a wall, ease it back when clear.
                Vector3 right = pose * Vector3.right;
                float width = .56f * ShoulderBlend;
                float room = ClearDistanceFrom(pivot + cameraOffset,right,width);
                room = Mathf.Min(room,ClearDistanceFrom(pivot,right,width));
                shoulderRoom = snap ? room : Mathf.Min(room,shoulderRoom + 3.6f*Time.deltaTime);
                cameraOffset += right * shoulderRoom;
                float length = cameraOffset.magnitude;
                if (length > .001f)
                    cameraOffset *= ClearDistanceFrom(pivot,cameraOffset/length,length)/length;
            }
            else shoulderRoom = 0;
            float remaining = Mathf.Max(0f, stompShakeUntil - Time.time);
            Vector3 shake = Vector3.up * (ImpactScale * remaining * Mathf.Sin(remaining * 95f));
            // Apply only to the rendered pose, leaving aim and collision smoothing untouched.
            float impactAge = Time.time - ownerImpactStart;
            if (impactAge < OwnerImpactDuration)
                pose *= OwnerImpactRotation(impactAge);
            if (!snap && ContactTilt != Vector2.zero)
            {
                Vector2 tilt = ContactTilt * (ImpactScale * (1f - ShoulderBlend));
                pose *= Quaternion.Euler(tilt.x, 0, tilt.y);
            }
            ContactTilt = Vector2.zero;
            if (!snap && waterLift > 0) pose *= Quaternion.Euler(-waterLift*ShoulderBlend*.4f,0,0);
            transform.SetPositionAndRotation(pivot + cameraOffset + shake, pose);
        }
        private void CaptureCursor()
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; ownsCursor = true; }
        private void ReleaseCursor()
        { if (!ownsCursor) return; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; ownsCursor = false; }
        private void OnDisable() { RestoreRoomMaterials(); ReleaseCursor(); }
        private void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }
        private void OnValidate()
        { maxPitch = Mathf.Max(minPitch, maxPitch); pitch = Mathf.Clamp(pitch, minPitch, maxPitch); }
    }
}

