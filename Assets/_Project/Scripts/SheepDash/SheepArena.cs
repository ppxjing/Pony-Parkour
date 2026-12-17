using System.Collections.Generic;
using Adventure.AI;
using Adventure.Player;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    [DefaultExecutionOrder(100)]
    public sealed partial class SheepArena : MonoBehaviour
    {
        [SerializeField] private ThirdPersonMotor player;
        internal ThirdPersonMotor PlayerMotor => player;
        [SerializeField] private NavMeshAgent sheepPrefab;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform arenaFloor;
        [SerializeField] private float fleeNoticeDistance = 13f;
        [SerializeField] private float contactPadding = 0.20f;
        private const int MaxFollowers = 50;
        [Header("Animated sheep (Assets/ToyDashSheep)")]
        [SerializeField] private GameObject animatedSheepModel;
        [SerializeField] private RuntimeAnimatorController sheepAnimator;
        [SerializeField] private Material normalSheepMaterial;
        [SerializeField] private Material evilSheepMaterial;

        private static readonly int WalkState = Animator.StringToHash("Walk");
        private static readonly int RunState = Animator.StringToHash("Run");
        private static readonly int ShakeState = Animator.StringToHash("Shake");
        private const float ShakeDuration = .27f;
        private const float TeaseDuration = 1.1f;

        private sealed partial class Sheep
        {
            public NavMeshAgent Agent;
            public Parcel Trap;
            public bool ParcelFrozen, ParcelUpdatePosition, ParcelUpdateRotation;
            public float BeforeFreezeSpeed;
            public bool Follows, MustSeparate, BubbleBouncing;
            public float Size = 1;
            // Keep contact size independent from the animated silhouette.
            public float PreyScaleBonus;
            public float VisualSize = 1f;
            private float displayedSize = 1f, sizeFrom = 1f, sizeTarget = 1f, sizeAge;

            public void ApplyRoleScale(float preyWeight, float dt)
            {
                float target = Dressed ? Size * FollowerScale : Size;
                if (sizeTarget != target)
                {
                    sizeFrom = displayedSize;
                    sizeTarget = target;
                    sizeAge = 0f;
                }
                if (displayedSize != sizeTarget)
                {
                    sizeAge += dt;
                    displayedSize = Mathf.SmoothStep(sizeFrom, sizeTarget, sizeAge / RoleScaleSeconds);
                }
                float next = displayedSize + preyWeight * PreyScaleBonus;
                if (next == VisualSize) return;
                // Preserve the pose of sheep temporarily animated by gifts instead of AnimateSheep.
                Visual.localScale *= next / VisualSize;
                VisualSize = next;
                if (Dressed) Halo.localScale = Vector3.one * next;
            }
            public TrailRenderer Trail;
            public Vector3 TrailOrigin;
            public Transform Mask;
            public float NextPathUpdate, RecoverUntil;
            public float PathPhase;
            public bool CloseAttacker;
            public Vector3 ChaseSample;
            public float ChaseSampleTime, BlockedUntil;
            public int PerimeterSlot = -1;
            public Vector3 LastFleePosition;
            public float FleeStallTime;
            public bool WasFleeing;
            public float RestUntil;
            public bool Roaming, Teasing;
            public Renderer[] Eyes;
            public Renderer Model;
            public Vector3 PreviousPosition;
            public Transform Visual;
            public float CatchTime = float.NegativeInfinity;
            public Vector3 JumpStart, JumpEnd, JumpLift;
            public float JumpElapsed, JumpDuration, NextJumpCheck;
            public NavMeshLinkTraversal Traversal;
            public bool WasAirborne;
            public float LandingUntil;
            public bool MagnetPull;
            public TrailRenderer MagnetWake;
            public LineRenderer MagnetLink;
            public Animator Animator;
            public int AnimState;
            public float StrideWeight;
            public float ShakeUntil;
            public bool HammerReserved, StarReserved;
            public int BlasterHits;
            public float BlasterDamageAge;
            public float HammerUntil, StarUntil, NextStarTrail;
            public float LostSince = -1f;
        }

        private readonly List<Sheep> flock = new List<Sheep>();
        private Vector3[] spacingPositions = new Vector3[SheepRound.WildSheepCount + SheepRound.TargetScore];
        private Vector3[] spacingOffsets = new Vector3[SheepRound.WildSheepCount + SheepRound.TargetScore];
        private bool[] spacingActive = new bool[SheepRound.WildSheepCount + SheepRound.TargetScore];
        private int[] spacingNext = new int[SheepRound.WildSheepCount + SheepRound.TargetScore];
        private readonly Dictionary<(int x, int z), int> spacingHeads = new Dictionary<(int, int), int>(512);
        private int pathSequence;
        private int followers;
        private static readonly float[] FleeAngles = { 0f, 35f, -35f, 70f, -70f, 105f, -105f };
        private NavMeshPath escapePath;
        private static readonly float[] CornerEscapeAngles = { 70f, -70f, 105f, -105f, 145f, -145f, 0f, 35f, -35f };
        private int escapeChecksRemaining;
        private float SheepSpeed => Mathf.Max(0f, player.MoveSpeed * .92f);
        private float RoamingJumpSpeed => Mathf.Max(0f, player.MoveSpeed - .01f);
        [Tooltip("Fleeing (near the player) run speed as a fraction of the player's Shift sprint speed.")]
        [SerializeField, Range(.5f, 1f)] private float runSpeedOfPlayerSprint = .9f;
        // Reference pace for animation. Roaming uses a fraction of this speed.
        private float SheepWalkSpeed => player.MoveSpeed;
        private float SheepRunSpeed => Mathf.Max(SheepWalkSpeed, player.SprintSpeed * runSpeedOfPlayerSprint);
        private static readonly float[] PounceDistances = { 1.2f, 2f, 3f };
        private static readonly float[] JumpAngles = { 0f, 25f, -25f };
        private int jumpChecksRemaining;
        private int spawnSector;
        private const float FrontReinforcementInterval = 1.25f;
        private const int MaxCloseAttackers = 24;
        private const int CandidateLimit = MaxCloseAttackers * 3;
        private readonly Sheep[] attackers = new Sheep[CandidateLimit];
        private readonly float[] attackDistances = new float[CandidateLimit];
        private NavMeshPath pursuitPath;
        private float nextAttackSelection, rescueUntil, starGuardUntil;
        private bool crowded, rescueWasActive;
        private bool reinforceSides;
        private float nextPursuitReposition;
        private float shockwaveGrace;
        internal int FlockCount => flock.Count;
        public int WildCount => flock.Count - followers;
        private Vector3 playerStart;
        private Vector3 sheepSpawnCenter;
        private float sheepSpawnSampleDistance = 3f;
        private float? roomFloorY;
        private Bounds roomBounds;
        private readonly System.Collections.Generic.List<Vector3> groundSpawnSites = new();
        private readonly System.Collections.Generic.List<Vector3> upperSpawnSites = new();
        private CharacterController playerCapsule;
        private float magnetUntil;

        private Vector3 previousPlayerFeet;
        private Polarity previousSide;
        internal float WorldFlipAge { get; private set; } = 2f;
        private const float RoleScaleSeconds = .65f;
        private float preyScaleProgress, preyScaleWeight;
        private Quaternion playerFacing;
        private ThirdPersonOrbitCamera orbit;
        private Camera view;
        private readonly Plane[] spawnViewPlanes = new Plane[6];
        private const float BaseFov = 65f;
        private GiftAudioMix feedbackAudio;
        internal void ApplyAudioSettings() => feedbackAudio?.ApplySettings();
        internal event System.Action<int, int> GiftStarted;
        internal void GiftCue(int slot) => feedbackAudio.Cue(slot, DiscoPlaying || vacuumRoot);
        private AudioClip catchSound, hitSound;
        private ParticleSystem feedbackBurst;
        private Material feedbackGlint;
        private float nextFeedbackSound;
        private SkinnedMeshRenderer[] ponyRenderers;
        private Material[][] originalMaterials;
        private Material[][] immunityMaterials;
        private Material normalEye, redEye, teamEye, teamWool;
        private GameObject sheepModel;
        private Material wildModelMaterial, teamModelMaterial, chaseModelMaterial;
        private bool immunityVisible;
        public float FeedbackTime { get; private set; } = float.NegativeInfinity;
        public bool LastContactWasCatch { get; private set; }
        public SheepRound Round { get; } = new SheepRound();
        public SheepGiftLedger Gifts { get; } = new SheepGiftLedger();

#if UNITY_EDITOR
        [System.NonSerialized] private bool reloadLocked;
#endif

        private void Awake()
        {
            HunterOrPrey.HunterSettings.Apply();
#if UNITY_EDITOR
            // Hot reload loses the audio mix and HUD caches without rerunning Awake.
            // Keep them alive until this play session ends or the arena is unloaded.
            if (Application.IsPlaying(gameObject) && !reloadLocked)
            {
                UnityEditor.EditorApplication.LockReloadAssemblies();
                reloadLocked = true;
            }
#endif
            // Set the level source before the intro and gift mix cache their restore levels.
            var music = FindFirstObjectByType<LevelBackgroundMusic>();
            if (music && music.TryGetComponent(out roomMusic))
                roomMusic.volume = HunterOrPrey.HunterSettings.Music;

            playerStart = player.transform.position;
            sheepSpawnCenter = spawnPoint.position;
            playerFacing = player.transform.rotation;
            player.ArenaControls = true;
            player.UnlimitedSprint = true; // hold Shift to sprint, no duration or cooldown
            playerCapsule = player.GetComponent<CharacterController>();
            movementInput = player.GetComponent<PlayerInputReader>();
            orbit = player.transform.root.GetComponentInChildren<ThirdPersonOrbitCamera>(true);
            if (orbit != null)
            {
                orbit.DirectLook = true;
                orbit.DistanceOverride = 3.3f;
                view = orbit.GetComponent<Camera>();
                view.fieldOfView = BaseFov;
                view.gameObject.AddComponent<ToyDashColorGrade>();
            }
            SealFloorGaps();
            BuildToyStation();
            PreloadVacuumAssets();
            // Sprint trail: colourful glow from the feet instead of behind the waist.
            player.SprintEffectOffset = new Vector3(0f, .06f, -.15f);

            Shader standard = Shader.Find("Standard");
            normalEye = new Material(standard) { color = new Color(.12f, .07f, .06f) };
            redEye = new Material(standard) { color = Color.red };
            redEye.EnableKeyword("_EMISSION");
            redEye.SetColor("_EmissionColor", new Color(1.5f, .02f, .02f));
            PrepareOwnerFoot();
            teamEye = new Material(standard) { color = new Color(.04f, .36f, .26f) };
            teamWool = new Material(standard) { color = new Color(.72f, .94f, .77f) };
            if (animatedSheepModel != null && normalSheepMaterial != null && evilSheepMaterial != null)
            {
                // Animated kind/evil sheep share one skeleton: swap materials instead of models.
                sheepModel = animatedSheepModel;
                wildModelMaterial = new Material(normalSheepMaterial);
                LoadFollowerOutfit();
                teamModelMaterial = new Material(normalSheepMaterial);
                chaseModelMaterial = new Material(evilSheepMaterial);
            }
            else
            {
                sheepModel = Resources.Load<GameObject>("ToyDash/SheepWhite");
            }
            Shader sheepShader = Resources.Load<Shader>("ToyDash/SheepVertexColor");
            if (wildModelMaterial == null && sheepModel != null && sheepShader != null)
            {
                wildModelMaterial = new Material(sheepShader);
                teamModelMaterial = new Material(sheepShader) { color = teamWool.color };
                chaseModelMaterial = new Material(sheepShader);
                chaseModelMaterial.SetFloat("_Chasing", 1f);
            }
            CreateFeedback();
            RefreshMovement();
        }

        private AudioSource roomMusic;
        private AudioClip hunterMusic, preyMusic;
        private int hunterSample, preySample;
        private float roomPitch;

        private void SelectRoomMusic(bool prey)
        {
            var next = prey && preyMusic ? preyMusic : hunterMusic;
            if (!next || roomMusic.clip == next) return;

            // Resume each track across repeated role changes.
            if (roomMusic.clip == hunterMusic) hunterSample = roomMusic.timeSamples;
            else if (roomMusic.clip == preyMusic) preySample = roomMusic.timeSamples;
            roomMusic.clip = next;
            roomMusic.timeSamples = next == preyMusic ? preySample : hunterSample;
            roomMusic.Play();
        }

        private void Start()
        {
            quilt = SleepingQuilt.Install(player, Round, this);
            BuildClaw();
            if (roomMusic)
            {
                roomPitch = roomMusic.pitch;
                hunterMusic = roomMusic.clip;
                preyMusic = Resources.Load<AudioClip>("Audio/BGM/Simulacra");
                if (preyMusic) preyMusic.LoadAudioData();
                else Debug.LogWarning("Missing Simulacra BGM. Keeping the room music.", this);
            }
            feedbackAudio.Bind(roomMusic);
            // The selected player model (the shepherdess here) is swapped in on sceneLoaded, which runs
            // after Awake, so cache the visible renderers now.
            ponyRenderers = System.Array.FindAll(
                player.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.enabled);
            originalMaterials = new Material[ponyRenderers.Length][];
            immunityMaterials = new Material[ponyRenderers.Length][];
            var immunityShader = Resources.Load<Shader>("ToyDash/PreyImmunity");
            for (int i = 0; i < ponyRenderers.Length; i++)
            {
                originalMaterials[i] = ponyRenderers[i].sharedMaterials;
                immunityMaterials[i] = System.Array.ConvertAll(originalMaterials[i],
                    source => MakeImmunityMaterial(source, immunityShader));
            }

            if (!roomFloorY.HasValue)
                return;

            // The inherited parkour starts are on elevated platforms. Start the
            // chase on the room floor, where the player and flock can roam.
            var filter = new NavMeshQueryFilter
            {
                agentTypeID = sheepPrefab.agentTypeID,
                areaMask = sheepPrefab.areaMask
            };
            Vector3 floorStart = new Vector3(playerStart.x, roomFloorY.Value, playerStart.z);
            if (NavMesh.SamplePosition(floorStart, out NavMeshHit hit, 2f, filter) &&
                Mathf.Abs(hit.position.y - floorStart.y) < .35f)
            {
                playerStart = hit.position + Vector3.up * .03f;
                player.TeleportAndReset(playerStart, playerFacing);
                if (orbit != null) orbit.SnapToTarget();
            }

            sheepSpawnCenter.y = roomFloorY.Value + .05f;
            sheepSpawnSampleDistance = 1.25f;
            CacheRoomSpawnSites(filter);
        }

        public bool StartRound(int startingBalance)
        {
            if (!Round.TryStart(startingBalance))
                return false;

            foreach (Sheep sheep in flock)
            {
                sheep.Agent.gameObject.SetActive(false);
                Destroy(sheep.Agent.gameObject);
            }

            ResetKing();
            ResetToyStation();
            ResetActionGifts(resetCounts: false);
            ResetProtectionBubble(keepWaiting: true);
            ResetSpectacleGifts(clearQueue: false);
            ResetNamedSheep(clearQueue: false);
            HideFollowerFeedback();
            seenPurifications = LastDamage = 0;
            RestoreCatchVisuals();
            lift = default;
            flock.Clear();
            followers = 0;
            spawnSector = 0;
            escapeHeading = Vector3.zero;
            reinforceSides = true;
            nextPursuitReposition = Time.time + 1.25f;
            shockwaveGrace = 0f;
            Gifts.Reset();
            player.TeleportAndReset(playerStart, playerFacing);
            ResetLikeChest();
            magnetUntil = 0f;
            previousPlayerFeet = player.FootPosition;
            previousSide = Round.Side;
            WorldFlipAge = 2f;
            preyScaleProgress = preyScaleWeight = Round.Side == Polarity.Chase ? 1f : 0f;
            FeedbackTime = float.NegativeInfinity;
            nextFeedbackSound = 0f;
            feedbackBurst.Clear();
            RefreshMovement();
            return true;
        }

        public void SetPaused(bool paused)
        {
            Round.SetPaused(paused);
            RefreshMovement();
        }

#if UNITY_EDITOR
        internal void PreviewEnding(bool win)
        {
            if (Round.Status != RoundStatus.Playing) return;
            Round.PreviewEnding(win);
            RefreshMovement();
        }
#endif

        public void EndRound()
        {
            if (Round.TryEnd())
                RefreshMovement();
        }

        private void LateUpdate()
        {
            if (SheepHud.CinematicPlaying) return;
#if UNITY_EDITOR
            // Zero delta time alone would still allow spawning, contacts and gift emissions.
            if (SheepHud.GiftPanelOpen) { feedbackAudio.Tick(true,false,0); PauseVacuumAudio(true); PauseDisco(true); return; }
#endif
            feedbackAudio.Tick(Round.Status == RoundStatus.Paused, DiscoPlaying || vacuumRoot, Time.unscaledDeltaTime);
            if (roomMusic)
            {
                if (Round.Status == RoundStatus.Playing)
                    SelectRoomMusic(Round.Side == Polarity.Chase);
                float tempo = Round.Status != RoundStatus.Playing || Round.Side == Polarity.Catch ? 1 :
                    Round.King ? 1.17f : Round.Enraged ? 1.12f : 1.05f;
                roomMusic.pitch = Mathf.MoveTowards(roomMusic.pitch,roomPitch*tempo,Time.unscaledDeltaTime*.23f);
            }
            if (Round.Status != RoundStatus.Paused) RestoreCatchVisuals();
            if (Round.Status != RoundStatus.Playing)
            {
                if (Round.Status != RoundStatus.Paused && IntroRound == null) HideWaterGun();
                if (IntroRound != null) TickIntroWater();
                if (introStation)
                {
                    TickToyStation();
                    if (toySeated) MoveCannonPracticeSheep();
                }
                if (Round.Status != RoundStatus.Paused) StopFlockPose();
                return;
            }

            if (toySeated && (autoEnterClaw || disco || dryerModel || TryGetBlasterState(out _, out _)))
                LeaveToyStation();
            TickSpringShoes();
            if (!dryerModel && !usingClaw && TickVacuum())
            {
                HideWaterGun();
                StopFlockPose();
                rescueWasActive = true;
                PauseDisco(true);
                return;
            }
            TickParcels();
            if (!dryerModel) TickClaw();
            if (Round.Status != RoundStatus.Playing) { RefreshMovement(); return; }
            TickDisco();
            Round.Tick(Time.deltaTime, SettlementBlocked);
            if (Round.IsComplete) { RefreshMovement(); return; }
            TickSpectacleGifts(player.FootPosition);
            TickToyStation();
            if (seenPurifications != Round.Purifications)
            {
                seenPurifications = Round.Purifications;
                followers = 0;
                foreach (var animal in flock)
                {
                    animal.Follows = false;
                    SetFollowerOutfit(animal, false);
                    if (animal.Boosted) animal.Agent.autoTraverseOffMeshLink = false;
                    animal.MustSeparate = true;
                    animal.NextPathUpdate = 0;
                }
            }
            shockwaveGrace = Mathf.Max(0f, shockwaveGrace - Time.deltaTime);
            bool flipped = previousSide != Round.Side;
            if (flipped && disco) RefreshDiscoFlock();
            WorldFlipAge = flipped ? 0f : Mathf.Min(2f, WorldFlipAge + Time.deltaTime);
            previousSide = Round.Side;
            // Reverse along the same curve if a gift changes sides mid-transition.
            preyScaleProgress = Mathf.MoveTowards(preyScaleProgress, Round.Side == Polarity.Chase ? 1f : 0f,
                Time.deltaTime / RoleScaleSeconds);
            preyScaleWeight = Mathf.SmoothStep(0f, 1f, preyScaleProgress);
            if (!view) view = Camera.main;
            if (view) GeometryUtility.CalculateFrustumPlanes(view, spawnViewPlanes);
            bool hunting = Round.Side == Polarity.Chase;
            if (hunting && flock.Count > Round.ChaseCapacity)
                TrimChaseFlock(Round.ChaseCapacity);
            int needed = hunting ? Round.ChaseCapacity - flock.Count : SheepRound.WildSheepCount - WildCount;
            for (int i = 0; i < Mathf.Min(needed, 8); i++)
                SpawnSheep();

            TickHairDryer(Time.deltaTime);
            TickWaterGun(hunting);
            bool trainRunning = spectacle.Exists(g => g.Slot == 17);
            if (trainCoatings.Count > 0 && trainRunning)
            {
                Vector3 center = playerCapsule.bounds.center;
                foreach (var paint in trainCoatings.Values) paint.SetVector(RiderCenter, center);
            }
            Vector3 feet = player.FootPosition;
            float capsuleHeight = playerCapsule.bounds.size.y;
            float capsuleRadius = playerCapsule.bounds.extents.x;
            TickActionGifts(feet);
            TickProtectionBubble();
            TickNamedSheep();
            RefreshFollowerOrder();
            Vector3 followTarget = feet;
            float leaderPadding = 0f;
            bool chasing = Round.Side == Polarity.Chase;
            // The encore allows contact catches without changing polarity or PK totals.
            bool encore = DiscoEncore;
            bool canCatch = disco ? encore : !chasing;
            TickFlockPose(feet + Vector3.up * springLift, capsuleHeight);
            bool cloneTargetsChanged = RefreshPreyClones(chasing);
            jumpChecksRemaining = 3;
            escapeChecksRemaining = 3;
            bool frozen = ParcelFreezesFlock;
            if (flipped)
            {
                reinforceSides = true;
                nextPursuitReposition = Time.time + 1.25f;
                if (chasing && !frozen)
                    ReleaseFlipShockwave(feet);
                foreach (Sheep sheep in flock)
                {
                    if (!sheep.Animator || !sheep.Animator.isActiveAndEnabled)
                        continue;
                    sheep.Animator.speed = 1f;
                    sheep.Animator.Play(ShakeState, 0, 0f);
                    sheep.AnimState = ShakeState;
                    sheep.ShakeUntil = Time.time + ShakeDuration;
                }
            }
            bool fleeTrain = chasing && trainRunning;
            if (fleeTrain && king != null && phase != Ram.Follow) FinishDash(true);
            if (!fleeTrain && !frozen && !usingClaw && !toySeated && !disco && flockFlight <= 0) UpdateKing(feet);
            if (flipped)
            {
                foreach (var animal in flock)
                {
                    animal.RecoverUntil = 0;
                    animal.CloseAttacker = false;
                    animal.BlockedUntil = 0;
                }
            }
            bool protectedByStation = OnStationTop(feet);
            bool rescueActive = RescueActive();
            if (rescueWasActive && !rescueActive) rescueUntil = actionTime + 2f;
            rescueWasActive = rescueActive;
            if (chasing && !toySeated && !fleeTrain && !disco && !frozen && (flipped || cloneTargetsChanged || actionTime >= nextAttackSelection))
                SelectAttackers(feet);
            if (chasing && !toySeated && !fleeTrain && !disco && !crowded && !rescueActive && actionTime >= rescueUntil && needed <= 0 && Time.time >= nextPursuitReposition)
            {
                nextPursuitReposition = Time.time + FrontReinforcementInterval;
                RepositionTrailingSheep(feet, reinforceSides);
                reinforceSides = !reinforceSides;
            }
            for (int i = 0; i < flock.Count && Round.Status == RoundStatus.Playing; i++)
            {
                Sheep sheep = flock[i];
                SetParcelFrozen(sheep, frozen);
                if (frozen) continue;
                if (sheep.Trap == null) UpdateRageLook(sheep);
                SetFollowerOutfit(sheep, sheep.Follows && (!chasing || encore));
                sheep.ApplyRoleScale(preyScaleWeight, Time.deltaTime);
                UpdatePreyHorns(sheep);
                if (sheep.Trap != null) continue;
                UpdatePursuitJump(sheep);
                if (sheep.MagnetPull) continue;
                if (sheep.BubbleBouncing)
                {
                    AnimateSheep(sheep, false, chasing, false, SheepWalkSpeed, feet);
                    sheep.PreviousPosition = sheep.Agent.transform.position;
                    continue;
                }
                Vector3 sheepPosition = sheep.Agent.transform.position;
                if ((usingClaw || (toySeated && !fleeTrain)) && !driftingFlock.ContainsKey(sheep))
                {
                    var threat = usingClaw ? aimPoint : CannonThreat;
                    if (toySeated) ApplySheepAppearance(sheep,false,true);
                    RunFromAim(sheep, sheepPosition, threat, toySeated);
                    AnimateSheep(sheep, false, true, true, SheepWalkSpeed, threat);
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                Vector3 offset = sheepPosition - feet;
                bool follows = sheep.Follows;
                ApplySheepAppearance(sheep, follows && !chasing, chasing && !disco);

                if (sheep.MustSeparate && !IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius))
                    sheep.MustSeparate = false;
                if (chasing && player.StarBoostActive && sheep != king && !disco &&
                    !driftingFlock.ContainsKey(sheep) && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink &&
                    IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius))
                {
                    Vector3 away = Vector3.ProjectOnPlane(offset, Vector3.up);
                    BounceSheep(sheep, sheepPosition, away.sqrMagnitude > .001f ? away.normalized : player.transform.forward);
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                bool eligible = !canCatch
                    ? !fleeTrain && !protectedByStation && actionTime >= starGuardUntil && preyClonePositions.Count == 0 && !disco && shieldSeconds <= 0 && shockwaveGrace <= 0f && player.CanReceiveRacerImpact && Round.ImmunityRemaining <= 0 && (sheep == king ? phase == Ram.Dash : sheep.CloseAttacker && actionTime >= sheep.RecoverUntil)
                    : !follows && !sheep.MustSeparate;
                bool touching = eligible && IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius);
                bool magnetCatch = eligible && !touching && !chasing && Time.time < magnetUntil &&
                    IsInMagnetRange(sheepPosition, sheep.Size);
                if (touching || magnetCatch)
                {
                    int beforeHit = Round.SheepCount;
                    if (!canCatch && Round.TryTakeHit(sheep == king ? 5 : 1))
                    {
                        Vector3 direction = Vector3.ProjectOnPlane(sheepPosition - sheep.PreviousPosition, Vector3.up).normalized;
                        if (sheep.JumpDuration <= 0f || direction == Vector3.zero)
                            direction = Vector3.ProjectOnPlane(-offset, Vector3.up).normalized;
                        if (direction == Vector3.zero)
                            direction = player.transform.forward;
                        float force = Mathf.Min(18f, 5f + 2f * Round.Combo);
                        LastDamage = beforeHit - Round.SheepCount;
                        if (sheep == king) { direction = aim; force = 24; FinishDash(true); }
                        else
                        {
                            sheep.RecoverUntil = actionTime + 1.5f;
                            nextAttackSelection = 0;
                            sheep.NextPathUpdate = 0;
                            if (Round.Enraged) force *= 1.3f;
                        }
                        Vector3 impact = direction * force + Vector3.up * (sheep == king ? 8f : 4.3f);
                        if (!player.Swimming && TryFlockEscape(feet, capsuleHeight, capsuleRadius, direction, out var escape))
                            impact = escape;
                        player.TryReceiveSheepImpact(impact, 0.25f, 0f);
                        PlayContactFeedback(false, sheepPosition, false);
                        ShowContactFlash(sheepPosition, LastDamage);
                    }
                    else if (canCatch && !follows && Round.TryCatch(encore))
                    {
                        if (touching) ShowContactFlash(sheepPosition, 0);

                        SpawnCatchPop(sheep);
                        JoinFollowerChain(sheep);
                        sheep.PreviousPosition = sheepPosition;
                        if (sheep.Model != null)
                            sheep.Model.sharedMaterial = ViewerAppearance(sheep, teamModelMaterial);
                        else
                            sheep.Visual.Find("Wool").GetComponent<Renderer>().sharedMaterial = teamWool;

                        if (magnetCatch && Round.Status == RoundStatus.Playing && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink)
                            BeginMagnetPull(sheep, sheepPosition, feet);
                        else
                        {
                            BeginCatchLift(sheep);
                            PlayContactFeedback(true, sheepPosition, !touching);
                        }
                        // Finish this forward pass before reordering the chain.
                        flock.RemoveAt(i);
                        flock.Add(sheep);
                        i--;
                        continue;
                    }
                }


                if (disco && sheep.JumpDuration <= 0 && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink)
                {
                    DanceSheep(sheep);
                    continue;
                }
                if (flockFlight > 0 && driftingFlock.ContainsKey(sheep))
                {
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                if ((sheep != king || phase == Ram.Follow) && (flipped || cloneTargetsChanged || Time.time >= sheep.NextPathUpdate))
                {
                    // Keep a stable slot even after synchronized resets or a slow frame.
                    float interval = (chasing ? sheep.CloseAttacker : follows) ? .12f : .25f;
                    float now = Time.time;
                    float remaining = 1f - Mathf.Repeat(now / interval - sheep.PathPhase, 1f);
                    sheep.NextPathUpdate = now + interval * remaining;
                    if (fleeTrain && sheep.JumpDuration <= 0 && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink)
                    {
                        var agent = sheep.Agent;
                        agent.speed = SheepRunSpeed * ActionGiftSpeed(sheep);
                        agent.stoppingDistance = .05f;
                        UpdateEscapeRoute(sheep, sheepPosition, feet,
                            new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask });
                    }
                    else UpdateSheepPath(sheep, sheepPosition, feet, followTarget, chasing, leaderPadding);
                }

                AnimateSheep(sheep, !chasing && !follows && offset.sqrMagnitude < 225f, chasing,
                    !chasing && !follows && offset.sqrMagnitude <= fleeNoticeDistance * fleeNoticeDistance,
                    SheepWalkSpeed, feet);
                if (sheep == king && phase == Ram.Windup)
                    sheep.Visual.rotation = Quaternion.LookRotation(aim) * Quaternion.Euler(22,0,0);
                if (sheep == king && phase == Ram.Stunned)
                    sheep.Visual.rotation *= Quaternion.Euler(0,0,12*Mathf.Sin(Time.time*12));
                sheep.PreviousPosition = sheepPosition;
                if (follows)
                {
                    followTarget = sheepPosition;
                    leaderPadding = FollowerPadding(sheep);
                }
            }
            // All catch sources have scored. Only retire physical followers after the iteration.
            if (canCatch && followers > MaxFollowers)
                TrimFlock(MaxFollowers, followersOnly: true);
            RefreshFollowerOrder();
            if (!frozen && !disco && flockFlight <= 0) SeparateGroundedSheep();
            UpdateConversation(feet);
            TickCatchLift();
            previousPlayerFeet = feet;

            if (view != null && !usingClaw)
            {
                float hitPulse = Mathf.Clamp01(1f - (Time.time - FeedbackTime) / .22f);
                float fov = BaseFov + DryerFocus * 10f + dryerPulse * 4f + (player.StarBoostActive ? 8f : player.IsSprinting ? 6f : 0f) + (flockFlight > 0 ? 7f : 0f) +
                    hitPulse * (LastContactWasCatch ? 1.5f : -4f);
                if (orbit && orbit.WaterAim)
                    fov = Mathf.Lerp(fov, 60f + (player.IsSprinting ? 1.5f : 0f), orbit.ShoulderBlend);
                if (RocketViewActive) fov = 72f + player.RocketKick * 4f + hitPulse * 2f;
                else if (disco && orbit && orbit.StageBlend > 0)
                {
                    // Widen the lens if a wall prevents the stage camera from pulling back.
                    float stageFov = 2f * Mathf.Rad2Deg * Mathf.Atan(
                        Mathf.Tan(BaseFov * .5f * Mathf.Deg2Rad) * orbit.StageZoomCompensation);
                    fov = Mathf.Lerp(fov, stageFov, orbit.StageBlend);
                }
                view.fieldOfView = Mathf.Lerp(view.fieldOfView, fov, 1f - Mathf.Exp(-22f * Time.deltaTime));
            }

            // Sample after collisions so a new hit (including a consecutive hit) flashes immediately.
            if (Round.Status == RoundStatus.Playing)
                UpdateImmunityVisual();
            else
                RefreshMovement();
        }

        private struct CatchLift
        {
            public Sheep Animal;
            public long Order;
            public float Elapsed;
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public bool Applied;
        }

        private CatchLift lift;
        private ShepherdAnimator catcher;

        private void BeginCatchLift(Sheep sheep)
        {
            RestoreCatchVisuals();
            if (!catcher) catcher = player.GetComponentInChildren<ShepherdAnimator>();
            lift = new CatchLift { Animal = sheep, Order = sheep.CatchOrder };
        }

        private void RestoreCatchVisuals()
        {
            if (!lift.Applied) return;
            lift.Applied = false;
            Transform visual = lift.Animal.Visual;
            if (!visual) return;
            visual.SetLocalPositionAndRotation(lift.Position, lift.Rotation);
            visual.localScale = lift.Scale;
        }

        private void TickCatchLift()
        {
            Sheep s = lift.Animal;
            if (s == null) return;
            if (!s.Visual || !s.Follows || s.CatchOrder != lift.Order || s.Trap != null ||
                s.BubbleBouncing || lift.Elapsed >= .64f)
            {
                lift = default;
                return;
            }

            float t = lift.Elapsed;
            float fade = Mathf.SmoothStep(1, 0, (t - .42f) / .22f);
            float rise = Mathf.SmoothStep(0, 1, (t - .09f) / .25f) * fade;
            float weight = Mathf.SmoothStep(0, 1, t / .11f) * fade;
            lift.Elapsed += Mathf.Min(Time.deltaTime, .08f);
            if (!catcher || !catcher.PoseCatch(rise, weight, out var hands, out var facing)) return;

            Transform visual = s.Visual;
            lift.Position = visual.localPosition;
            lift.Rotation = visual.localRotation;
            lift.Scale = visual.localScale;
            lift.Applied = true;
            float h = playerCapsule.bounds.size.y;
            float release = Mathf.Clamp01((t - .40f) / .24f);
            float blend = Mathf.SmoothStep(0, 1, t / .14f) * Mathf.SmoothStep(1, 0, release);
            Vector3 grip = hands + facing * new Vector3(0, -.045f, .025f) * h;
            visual.position = Vector3.Lerp(visual.position, grip, blend)
                + facing * new Vector3(.39f, .32f, 0) * (h * Mathf.Sin(release * Mathf.PI));
            visual.rotation = Quaternion.Slerp(visual.rotation, facing * Quaternion.Euler(0, 90, 9 * rise), blend);
            visual.localScale = Vector3.Lerp(lift.Scale, Vector3.one * .82f, blend);
        }

        private void SeparateGroundedSheep()
        {
            // The chibi sheep's ears make it ~.7 m wide, so keep bodies a bit further apart than that.
            float minimum = animatedSheepModel != null ? .66f : .65f;
            int count = flock.Count;
            if (count > spacingPositions.Length)
            {
                spacingPositions = new Vector3[count * 2];
                spacingOffsets = new Vector3[count * 2];
                spacingActive = new bool[count * 2];
                spacingNext = new int[count * 2];
            }

            for (int i = 0; i < count; i++)
            {
                Sheep sheep = flock[i];
                spacingActive[i] = sheep.Trap == null && sheep.JumpDuration <= 0f && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink;
                spacingPositions[i] = sheep.Agent.transform.position;
                spacingOffsets[i] = Vector3.zero;
            }

            // Each cell spans the old 2 m cutoff. Insert after querying so every
            // pair is processed once, with the original index order for exact overlaps.
            spacingHeads.Clear();
            for (int j = 0; j < count; j++)
            {
                if (!spacingActive[j]) continue;
                int x = Mathf.FloorToInt(spacingPositions[j].x * .5f);
                int z = Mathf.FloorToInt(spacingPositions[j].z * .5f);
                spacingNext[j] = -1;
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!spacingHeads.TryGetValue((x + dx, z + dz), out int head)) continue;
                    if (dx == 0 && dz == 0) spacingNext[j] = head;
                    for (int i = head; i >= 0; i = spacingNext[i])
                    {
                        Vector3 offset = spacingPositions[i] - spacingPositions[j];
                        if (Mathf.Abs(offset.y) >= .45f)
                            continue;
                        offset.y = 0f;
                        if (offset.sqrMagnitude >= 4f) continue;
                        float separation = minimum + FollowerPadding(flock[i]) + FollowerPadding(flock[j]);
                        if (offset.sqrMagnitude >= separation * separation)
                            continue;

                        float distance = offset.magnitude;
                        Vector3 direction = distance > .001f ? offset / distance :
                            ((i + j) % 2 == 0 ? Vector3.right : Vector3.forward);
                        Vector3 correction = direction * ((separation - distance) * .5f);
                        spacingOffsets[i] += correction;
                        spacingOffsets[j] -= correction;
                    }
                }
                spacingHeads[(x, z)] = j;
            }

            // Caught sheep in the line must not sink into the pony: keep them outside its capsule.
            if (animatedSheepModel != null && Round.Side != Polarity.Chase)
            {
                Vector3 feet = player.FootPosition;
                float keepOut = (playerCapsule != null ? playerCapsule.bounds.extents.x : .4f) + .5f;
                for (int i = 0; i < count; i++)
                {
                    if (!spacingActive[i] || !flock[i].Follows)
                        continue;
                    Vector3 away = spacingPositions[i] - feet;
                    if (Mathf.Abs(away.y) >= .6f)
                        continue;
                    away.y = 0f;
                    float distance = away.magnitude;
                    float followerDistance = keepOut + FollowerPadding(flock[i]);
                    if (distance >= followerDistance)
                        continue;
                    Vector3 direction = distance > .001f ? away / distance : -player.transform.forward;
                    spacingOffsets[i] += direction * (followerDistance - distance);
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (spacingOffsets[i].sqrMagnitude > .000001f)
                    flock[i].Agent.Move(Vector3.ClampMagnitude(spacingOffsets[i], .2f));
            }
        }

        private readonly List<(Sheep animal, float distance)> surplus = new();

        private void TrimChaseFlock(int limit) => TrimFlock(limit, followersOnly: false);

        private void TrimFlock(int limit, bool followersOnly)
        {
            // Retain nearby sheep and active gifts. Retry protected sheep after the effect ends.
            var feet = player.FootPosition;
            foreach (var sheep in flock)
            {
                if (sheep.Boosted || (followersOnly && !sheep.Follows))
                    continue;
                if (sheep == king || sheep.Trap != null || sheep.HammerReserved ||
                    sheep.StarReserved || sheep.MagnetPull || sheep.BubbleBouncing ||
                    !sheep.Visual.gameObject.activeSelf || driftingFlock.ContainsKey(sheep) ||
                    clawLocks.Contains(sheep)) continue;
                surplus.Add((sheep, (sheep.Agent.transform.position - feet).sqrMagnitude));
            }
            surplus.Sort((a,b) =>
            {
                // Keep newly caught sheep where possible, even during a burst.
                if (followersOnly)
                {
                    bool recentA = Time.time - a.animal.CatchTime < PlusDuration;
                    bool recentB = Time.time - b.animal.CatchTime < PlusDuration;
                    if (recentA != recentB) return recentA ? 1 : -1;
                }
                return b.distance.CompareTo(a.distance);
            });
            foreach (var entry in surplus)
            {
                if ((followersOnly ? followers : flock.Count) <= limit) break;
                RemoveGiftSheep(entry.animal);
            }
            surplus.Clear();
        }

        private void SpawnSheep()
        {
            TrySpawnSheep(player.FootPosition, ViewForward(), (spawnSector++ % 4) * 90f);
        }

        private void CacheRoomSpawnSites(NavMeshQueryFilter filter)
        {
            var mesh = NavMesh.CalculateTriangulation();
            var path = new NavMeshPath();
            var cells = new System.Collections.Generic.HashSet<Vector3Int>();
            for (int i = 0; i + 2 < mesh.indices.Length; i += 3)
            {
                Vector3 center = (mesh.vertices[mesh.indices[i]] + mesh.vertices[mesh.indices[i + 1]] +
                    mesh.vertices[mesh.indices[i + 2]]) / 3f;
                if (center.x < roomBounds.min.x || center.x > roomBounds.max.x ||
                    center.z < roomBounds.min.z || center.z > roomBounds.max.z ||
                    center.y < roomFloorY.Value - .4f || center.y > roomFloorY.Value + 17f ||
                    !NavMesh.SamplePosition(center, out NavMeshHit hit, .3f, filter))
                    continue;

                Vector3 point = hit.position;
                var cell = Vector3Int.FloorToInt(new Vector3(point.x / 2f, point.y, point.z / 2f));
                if (cells.Contains(cell) || !NavMesh.CalculatePath(playerStart, point, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                    continue;

                cells.Add(cell);
                (point.y > roomFloorY.Value + .6f ? upperSpawnSites : groundSpawnSites).Add(point);
            }
        }

        private bool TryChooseRoomSpawn(Vector3 feet, bool upper, out Vector3 position)
        {
            var sites = upper ? upperSpawnSites : groundSpawnSites;
            position = default;
            float best = .78f * .78f;
            bool found = false;
            for (int i = 0; i < Mathf.Min(8, sites.Count); i++)
            {
                Vector3 candidate = sites[Random.Range(0, sites.Count)];
                float clearance = SpawnClearance(candidate, feet);
                if (clearance <= best)
                    continue;

                best = clearance;
                position = candidate;
                found = true;
            }
            return found;
        }

        private bool IsHiddenSpawn(Vector3 feet)
        {
            if (!view)
                return false;

            // Include the head, feet and a margin for animation at the edge of the screen.
            Bounds body = new Bounds(feet + Vector3.up * .5f, new Vector3(1.2f, 1.2f, 1.2f));
            if (!GeometryUtility.TestPlanesAABB(spawnViewPlanes, body))
                return true;

            // Probe a grid covering the projected silhouette, including the gaps between props.
            Vector3 origin = view.transform.position;
            Vector3 center = body.center;
            const float radius = .85f;
            Vector3 right = view.transform.right * radius;
            Vector3 up = view.transform.up * radius;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                Vector3 target = center + x * right + y * up;
                Vector3 ray = target - origin;
                if (!Physics.Raycast(origin, ray.normalized, out RaycastHit hit, ray.magnitude - radius,
                    view.cullingMask, QueryTriggerInteraction.Ignore))
                    return false;
                Renderer cover = hit.collider.GetComponent<Renderer>();
                if (!cover || !cover.enabled || cover.forceRenderingOff ||
                    cover.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly ||
                    !cover.sharedMaterial || cover.sharedMaterial.renderQueue >= 3000 ||
                    hit.transform.IsChildOf(player.transform) || hit.collider.GetComponentInParent<NavMeshAgent>())
                    return false;
            }
            return true;
        }

        private float SpawnClearance(Vector3 position, Vector3 feet)
        {
            if ((position - feet).sqrMagnitude < 25f)
                return 0f;

            float nearest = float.PositiveInfinity;
            foreach (Sheep existing in flock)
                nearest = Mathf.Min(nearest, (existing.Agent.transform.position - position).sqrMagnitude);
            return nearest;
        }

        private Vector3 ViewForward()
        {
            return Vector3.ProjectOnPlane(view != null ? view.transform.forward : player.transform.forward,
                Vector3.up).normalized;
        }

        private bool RescueActive()
        {
            if (ParcelFreezesFlock || shieldSeconds > 0 || usingClaw || disco || flockFlight > 0 ||
                ProtectionSeconds > 0 || BubbleFlightSeconds > 0 || dryerModel || playerStar || player.StarBoostActive ||
                actionTime < starGuardUntil || preyClonePositions.Count > 0 || tornadoes.Count > 0)
                return true;
            foreach (var gift in spectacle)
                if (gift.Slot == 9 || gift.Slot == 13) return true;
            return false;
        }

        // Reserve a walkable exit. Prefer steering input over knockback velocity.
        private const float ExitCos = .819152f; // 35 degrees on each side
        private const int SectorCount = 20;
        private const int Ranks = 3;
        private readonly Vector3[] perimeter = new Vector3[SectorCount * Ranks];
        private readonly Vector3[] perimeterDirections = new Vector3[SectorCount * Ranks];
        private readonly float[] lanePressure = new float[SectorCount];
        private readonly int[] occupancy = new int[SectorCount * Ranks];
        private Vector3 escapeHeading;
        private PlayerInputReader movementInput;

        private bool InExit(Vector3 offset)
        {
            offset.y = 0;
            return Vector3.Dot(escapeHeading, offset.normalized) > ExitCos;
        }

        private void PlanPursuit(Vector3 feet)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            Vector3 forward = ViewForward();
            Vector2 input = movementInput ? movementInput.Move : Vector2.zero;
            bool steering = input.sqrMagnitude > .04f;
            Vector3 wanted = steering
                ? (forward * input.y + Vector3.Cross(Vector3.up, forward) * input.x).normalized
                : escapeHeading == Vector3.zero ? forward : escapeHeading;
            escapeHeading = wanted;
            // When idle, prefer the least obstructed route. Once moving, yield to the player's stick.
            System.Array.Clear(lanePressure, 0, lanePressure.Length);
            if (!steering)
            {
                foreach (var sheep in flock)
                {
                    if (sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing) continue;
                    Vector3 delta = sheep.Agent.transform.position - feet;
                    if (delta.sqrMagnitude > 36f) continue;
                    float angle = Vector3.SignedAngle(wanted, Vector3.ProjectOnPlane(delta, Vector3.up), Vector3.up);
                    int sector = Mathf.RoundToInt(angle * SectorCount / 360f) + SectorCount;
                    for (int j = -2; j <= 2; j++)
                        lanePressure[(sector + j) % SectorCount] += Mathf.Abs(j) == 2 ? 1.5f : 3f;
                }
            }
            if (NavMesh.SamplePosition(feet, out var origin, 2f, filter))
            {
                float best = float.NegativeInfinity;
                for (int i = 0; i < SectorCount; i++)
                {
                    Vector3 dir = Quaternion.AngleAxis(i * 360f / SectorCount, Vector3.up) * wanted;
                    float clear = NavMesh.Raycast(origin.position, origin.position + dir * 7f, out var wall, filter)
                        ? wall.distance : 7f;
                    float score = Mathf.Min(clear, 5f) + (steering ? 8f : 1f) * Vector3.Dot(wanted, dir)
                        - Mathf.Min(5f, lanePressure[i]);
                    if (clear < 1.5f) score -= 6f;
                    if (score > best) { best = score; escapeHeading = dir; }
                }
            }

            // Share sampled goals across the whole flock and keep navmesh projection out of the lane.
            for (int i = 0; i < SectorCount; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(i * 360f / SectorCount, Vector3.up) * Vector3.forward;
                for (int rank = 0; rank < Ranks; rank++)
                {
                    int slot = i * Ranks + rank;
                    occupancy[slot] = -1;
                    if (InExit(dir)) continue;
                    Vector3 target = feet + dir * (5f + 1.5f * rank);
                    if (!NavMesh.SamplePosition(target, out var hit, 1.65f, filter)) continue;
                    Vector3 offset = hit.position - feet;
                    if (InExit(offset) || offset.sqrMagnitude < 16f) continue;
                    perimeter[slot] = hit.position;
                    perimeterDirections[slot] = offset.normalized;
                    occupancy[slot] = 0;
                }
            }
        }

        private void AssignPerimeter(Sheep sheep, Vector3 feet)
        {
            Vector3 position = sheep.Agent.transform.position;
            Vector3 bearing = Vector3.ProjectOnPlane(position - feet, Vector3.up).normalized;
            int best = -1;
            float cost = float.PositiveInfinity;
            for (int i = 0; i < perimeter.Length; i++)
            {
                if (occupancy[i] < 0) continue;
                float turn = 1f - Vector3.Dot(bearing, perimeterDirections[i]);
                float candidate = turn * 24f + occupancy[i] * 4f + (i == sheep.PerimeterSlot ? -2f : 0f)
                    + (perimeter[i] - position).sqrMagnitude * .01f;
                if (candidate < cost) { cost = candidate; best = i; }
            }
            sheep.PerimeterSlot = best;
            if (best >= 0) occupancy[best]++;
        }

        // Keep a stable pursuit group, rotating out blocked agents.
        private void SelectAttackers(Vector3 feet)
        {
            nextAttackSelection = actionTime + .25f;
            if (preyClonePositions.Count == 0) PlanPursuit(feet);
            int count = 0, nearby = 0;
            foreach (var sheep in flock)
            {
                if (sheep == king || sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing ||
                    actionTime < sheep.RecoverUntil || !sheep.Agent.isOnNavMesh) continue;
                Vector3 delta = sheep.Agent.transform.position - feet;
                float distance = delta.sqrMagnitude;
                if (distance <= 25f) nearby++;
                // Only the perimeter leaves an opening. Turning must not cancel a pursuit.
                if (sheep.CloseAttacker && actionTime - sheep.ChaseSampleTime >= 1f)
                {
                    var point = sheep.Agent.transform.position;
                    if (distance > 1f && (point - sheep.ChaseSample).sqrMagnitude < .09f &&
                        sheep.JumpDuration <= 0 && !sheep.Agent.isOnOffMeshLink)
                        sheep.BlockedUntil = actionTime + 1.5f;
                    sheep.ChaseSampleTime = actionTime;
                    sheep.ChaseSample = point;
                }
                if (actionTime < sheep.BlockedUntil) distance += 10000f;
                else if (sheep.CloseAttacker) distance *= .8f;
                int slot = count;
                while (slot > 0 && distance < attackDistances[slot - 1])
                {
                    if (slot < CandidateLimit)
                    {
                        attackers[slot] = attackers[slot - 1];
                        attackDistances[slot] = attackDistances[slot - 1];
                    }
                    slot--;
                }
                if (slot == CandidateLimit) continue;
                attackers[slot] = sheep;
                attackDistances[slot] = distance;
                if (count < CandidateLimit) count++;
            }
            // Straight-line distance alone favors sheep on the wrong floor. Test only
            // the nearest candidates, retaining jumpers as fallback on isolated platforms.
            if (preyClonePositions.Count == 0 && count > MaxCloseAttackers)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
                if (NavMesh.SamplePosition(feet, out var goal, 2f, filter))
                {
                    pursuitPath ??= new NavMeshPath();
                    int reachable = 0;
                    for (int i = 0; i < count && reachable < MaxCloseAttackers; i++)
                    {
                        var sheep = attackers[i];
                        var agent = sheep.Agent;
                        if (sheep.JumpDuration > 0 || agent.isOnOffMeshLink)
                        {
                            if (!sheep.CloseAttacker) continue;
                        }
                        else if (!agent.CalculatePath(goal.position, pursuitPath) ||
                            pursuitPath.status != NavMeshPathStatus.PathComplete) continue;
                        // Stable insertion preserves the nearest fallback for unreachable slots.
                        for (int j = i; j > reachable; j--) attackers[j] = attackers[j - 1];
                        attackers[reachable++] = sheep;
                    }
                }
            }
            count = Mathf.Min(count, MaxCloseAttackers);
            crowded = nearby >= 8;
            foreach (var sheep in flock)
            {
                bool selected = System.Array.IndexOf(attackers, sheep, 0, count) >= 0;
                if (selected != sheep.CloseAttacker)
                {
                    sheep.NextPathUpdate = 0;
                    sheep.ChaseSampleTime = actionTime;
                    sheep.ChaseSample = sheep.Agent.transform.position;
                }
                sheep.CloseAttacker = selected;
                if (!selected && sheep != king && sheep.Trap == null && preyClonePositions.Count == 0)
                    AssignPerimeter(sheep, feet);
            }
        }

        private void RepositionTrailingSheep(Vector3 feet, bool includeSides)
        {
            Vector3 movement = Vector3.ProjectOnPlane(feet - previousPlayerFeet, Vector3.up);
            Vector3 forward = movement.sqrMagnitude > Mathf.Pow(Time.deltaTime, 2f)
                ? movement.normalized : ViewForward();
            int rearCount = 0;
            foreach (Sheep sheep in flock)
            {
                Vector3 offset = Vector3.ProjectOnPlane(sheep.Agent.transform.position - feet, Vector3.up);
                if (!sheep.Follows && Vector3.Dot(forward, offset.normalized) < -.55f)
                    rearCount++;
            }

            // Protect the rear wave. Draw replacements from distant rear surplus or side stragglers.
            int attempts = includeSides ? 4 : 2;
            for (int batch = 0; batch < attempts; batch++)
            {
                Sheep trailing = null;
                bool donorIsRear = false;
                float farthestDistance = 13f * 13f;
                foreach (Sheep sheep in flock)
                {
                    if (sheep.Trap != null || sheep == king || sheep.CloseAttacker || sheep.Boosted || sheep.Follows || sheep.JumpDuration > 0f || !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink)
                        continue;

                    Vector3 position = sheep.Agent.transform.position;
                    Vector3 offset = Vector3.ProjectOnPlane(position - feet, Vector3.up);
                    float bearing = Vector3.Dot(forward, offset.normalized);
                    bool isRear = bearing < -.55f;
                    if (roomFloorY.HasValue && position.y > roomFloorY.Value + .6f)
                        continue;
                    if (offset.sqrMagnitude <= farthestDistance || bearing > .35f || (isRear && rearCount <= 24))
                        continue;
                    if (view != null)
                    {
                        Vector3 viewport = view.WorldToViewportPoint(position + Vector3.up * .3f);
                        if (viewport.z > 0f && viewport.x > -.05f && viewport.x < 1.05f &&
                            viewport.y > -.05f && viewport.y < 1.05f)
                            continue;
                    }

                    trailing = sheep;
                    donorIsRear = isRear;
                    farthestDistance = offset.sqrMagnitude;
                }

                if (trailing == null)
                    break;

                float angle = batch < 2 ? 0f : batch == 2 ? 90f : -90f;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    if (!TrySpawnSheep(feet, forward, angle, trailing))
                        continue;
                    if (donorIsRear)
                        rearCount--;
                    break;
                }
            }
        }

        private bool TrySpawnSheep(Vector3 feet, Vector3 forward, float sectorAngle, Sheep recycled = null)
        {
            float angle = sectorAngle + Random.Range(-37f, 37f);
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            Vector3 center = new Vector3(feet.x, sheepSpawnCenter.y, feet.z);
            Vector3 candidate = center + direction * Random.Range(recycled == null ? 5.5f : 8f, recycled == null ? 13f : 16f);
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            Vector3 spawnPosition;
            bool useUpperFloor = spawnSector % 4 == 0;
            if (recycled != null || !TryChooseRoomSpawn(feet, useUpperFloor, out spawnPosition))
            {
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, sheepSpawnSampleDistance, filter) ||
                    (roomFloorY.HasValue && Mathf.Abs(hit.position.y - roomFloorY.Value) > .6f) ||
                    Vector3.ProjectOnPlane(hit.position - feet, Vector3.up).sqrMagnitude < 25f ||
                    SpawnClearance(hit.position, feet) < .78f * .78f)
                    return false;
                spawnPosition = hit.position;
            }
            if (OnStationTop(spawnPosition) || !IsHiddenSpawn(spawnPosition))
                return false;
            if (recycled != null)
            {
                Vector3 offset = Vector3.ProjectOnPlane(spawnPosition - feet, Vector3.up);
                if (InExit(offset) || Vector3.Dot(direction, offset.normalized) < .8f || !recycled.Agent.Warp(spawnPosition))
                    return false;

                if (recycled.Trail) recycled.Trail.Clear();
                recycled.Agent.ResetPath();
                recycled.PreviousPosition = spawnPosition;
                recycled.NextPathUpdate = 0f;
                return true;
            }

            CreateSheep(spawnPosition);
            return true;
        }

        private Sheep CreateSheep(Vector3 spawnPosition)
        {
            NavMeshAgent agent = Instantiate(sheepPrefab, spawnPosition, Quaternion.identity, transform);
            Transform visual = new GameObject("Sheep Visual").transform;
            visual.SetParent(agent.transform, false);
            while (agent.transform.childCount > 1)
                agent.transform.GetChild(0).SetParent(visual, false);
            Renderer model = null;
            Animator animator = null;
            if (wildModelMaterial != null)
            {
                GameObject imported = Instantiate(sheepModel, visual, false);
                model = imported.GetComponentInChildren<Renderer>();
                if (model != null && sheepAnimator != null)
                {
                    animator = imported.GetComponentInChildren<Animator>();
                    if (animator == null)
                        animator = imported.AddComponent<Animator>();
                    animator.runtimeAnimatorController = sheepAnimator;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.CullCompletely;
                    animator.Play(WalkState, 0, Random.value);
                }
                if (model != null)
                {
                    Bounds bounds = model.bounds;
                    // The chibi sheep has a big head, so size it a little shorter than the old block sheep.
                    float scale = (sheepModel == animatedSheepModel ? .45f : .76f) / bounds.size.z;
                    imported.transform.localScale *= scale;
                    Vector3 pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    imported.transform.localPosition = (visual.position - pivot) * scale;
                    model.sharedMaterial = Round.Side == Polarity.Chase && !disco ? chaseModelMaterial : wildModelMaterial;
                    for (int i = 0; i < visual.childCount - 1; i++)
                        visual.GetChild(i).gameObject.SetActive(false);
                }
                else
                    Destroy(imported);
            }
            var eyes = model == null ? new[] { CreateEye(visual, -.067f), CreateEye(visual, .067f) } :
                System.Array.Empty<Renderer>();
            // Match the standing silhouette, including fully grown horns, before pose animation.
            float targetHeight = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.localScale.y);
            float hornHeight = (HornPivot.y + PreyHornMesh.bounds.max.y) * Mathf.Abs(visual.lossyScale.y);
            float baseHeight = Mathf.Max(model ? model.bounds.size.y : agent.height, hornHeight);
            agent.radius = WildRadius;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.autoBraking = Round.Side != Polarity.Chase;
            agent.speed = SheepSpeed;
            agent.acceleration = 30f;
            var created = new Sheep
            {
                Traversal = agent.gameObject.AddComponent<NavMeshLinkTraversal>(),
                Agent = agent, Eyes = eyes, Model = model, Visual = visual, PreviousPosition = spawnPosition,
                PreyScaleBonus = baseHeight > .001f ? targetHeight / baseHeight - 1f : 0f,
                Animator = animator, AnimState = WalkState,
                // Odd stride spreads consecutive spawns across all 256 time slots.
                PathPhase = ((pathSequence++ * 157) & 255) / 256f,
                NextPathUpdate = Time.time + Random.Range(0f, 0.25f)
            };
            created.ApplyRoleScale(preyScaleWeight, 0f);
            UpdatePreyHorns(created);
            flock.Add(created);
            return created;
        }

        private float QuiltOffset(Sheep sheep, Vector3 position)
        {
            if (!quilt || sheep.JumpDuration > 0f || sheep.Traversal.IsJumping ||
                !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink) return 0f;
            return quilt.FootOffset(position);
        }

        private int NearbySheep(Vector3 point)
        {
            int count = 0;
            foreach (var animal in flock)
            {
                if (animal.Trap != null || animal.BubbleBouncing) continue;
                Vector3 delta = animal.Agent.transform.position - point;
                if (Mathf.Abs(delta.y) < 1.5f && delta.x * delta.x + delta.z * delta.z <= 9f)
                    count++;
            }
            return count;
        }

        private bool TryFlockEscape(Vector3 feet, float height, float radius, Vector3 incoming, out Vector3 launch)
        {
            launch = Vector3.zero;
            int nearby = NearbySheep(feet);
            if (nearby < 4) return false;

            // At gravity 25, a lift of 10 gives .8 s airborne and a 2 m apex.
            // Include the motor's ground slide when checking the end of the route.
            float best = float.NegativeInfinity;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 22.5f, 0) * incoming;
                for (int speed = 9; speed >= 7; speed -= 2)
                {
                    float flight = .8f * (speed - .4f);
                    float slide = (speed - .8f) * (speed - .8f) / 50f;
                    Vector3 landing = feet + dir * flight;
                    int pressure = NearbySheep(landing);
                    if (pressure >= nearby) continue;
                    float score = speed + Vector3.Dot(dir, incoming) + Vector3.Dot(dir, escapeHeading)
                        - 3f * pressure - NearbySheep(landing + dir * slide);
                    // Prefer landing away from the wall over sliding along it into another trap.
                    if (Physics.CheckSphere(landing + Vector3.up * 1.6f, 1.5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) score -= 3f;
                    if (score <= best || !ClearEscapeArc(feet, dir, flight, slide, height, radius)) continue;
                    best = score;
                    launch = dir * speed + Vector3.up * 10f;
                }
            }
            return launch != Vector3.zero;
        }

        private static bool ClearEscapeArc(Vector3 feet, Vector3 dir, float flight, float slide, float height, float radius)
        {
            var previous = feet;
            for (int segment = 1; segment <= 5; segment++)
            {
                float t = Mathf.Min(segment * .25f, 1f);
                Vector3 next = feet + dir * (flight * t + (segment == 5 ? slide : 0f))
                    + Vector3.up * (8f * t * (1f - t));
                Vector3 travel = next - previous;
                if (Physics.CapsuleCast(previous + Vector3.up * (radius + .08f),
                    previous + Vector3.up * (height - radius), radius, travel.normalized,
                    travel.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                if (segment >= 4 && !Physics.Raycast(next + Vector3.up * .25f, Vector3.down, .65f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                previous = next;
            }
            return true;
        }

        private bool IsTouching(Sheep sheep, Vector3 sheepPosition, Vector3 feet, float height, float radius)
        {
            Vector3 current = feet - sheepPosition;
            Vector3 previous = previousPlayerFeet - sheep.PreviousPosition;
            // Treat large discontinuities as teleports so they can't collect a line of sheep.
            if ((previousPlayerFeet - feet).sqrMagnitude > 9f)
                previous = current;

            Vector2 start = new Vector2(previous.x, previous.z);
            Vector2 travel = new Vector2(current.x, current.z) - start;
            float t = travel.sqrMagnitude > .00001f ?
                Mathf.Clamp01(-Vector2.Dot(start, travel) / travel.sqrMagnitude) : 1f;
            float reach = radius + sheepPrefab.radius * sheep.Size + (Round.Side == Polarity.Chase ? contactPadding : .08f);
            if ((start + travel * t).sqrMagnitude > reach * reach) return false;

            Vector3 sheepAtContact = Vector3.Lerp(sheep.PreviousPosition, sheepPosition, t);
            float quiltOffset = QuiltOffset(sheep, sheepAtContact);
            sheepAtContact.y += quiltOffset;
            float separation = Mathf.Lerp(previous.y, current.y, t) - quiltOffset;
            if (separation > sheep.Agent.height * sheep.Size + .06f || separation + height < .05f)
                return false;
            Vector3 feetAtContact = Vector3.Lerp(previousPlayerFeet, feet, t);
            float contactY = Mathf.Clamp(sheepAtContact.y + .35f, feetAtContact.y + .05f,
                feetAtContact.y + height - .05f);
            Vector3 origin = new Vector3(feetAtContact.x, contactY, feetAtContact.z);
            return !Physics.Linecast(origin, sheepAtContact + Vector3.up * .35f, out RaycastHit obstruction,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                obstruction.collider.transform.IsChildOf(player.transform);
        }

        private void ApplySheepAppearance(Sheep sheep, bool friendly, bool dark)
        {
            Material eye = friendly ? teamEye : dark ? redEye : normalEye;
            foreach (Renderer renderer in sheep.Eyes)
                if (renderer.sharedMaterial != eye) renderer.sharedMaterial = eye;
            if (!sheep.Model) return;
            Material appearance = friendly ? teamModelMaterial : dark ? chaseModelMaterial : wildModelMaterial;
            if (sheep.NameTag) appearance = ViewerAppearance(sheep, appearance);
            if (sheep.Model.sharedMaterial != appearance)
                sheep.Model.sharedMaterial = appearance;
        }

        private void UpdateSheepPath(Sheep sheep, Vector3 position, Vector3 feet, Vector3 leader, bool chasing, float leaderPadding)
        {
            NavMeshAgent agent = sheep.Agent;
            if (!agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.JumpDuration > 0f)
                return;

            bool following = sheep.Follows && !chasing;
            if (chasing) feet = CloneLure(position, feet);
            Vector3 target = following ? leader : feet;
            bool near = Vector3.ProjectOnPlane(position - feet, Vector3.up).sqrMagnitude <=
                fleeNoticeDistance * fleeNoticeDistance;
            if (chasing || following || near)
            {
                sheep.Roaming = sheep.Teasing = false;
                sheep.RestUntil = 0f;
            }
            float baseSpeed = following || near ? SheepRunSpeed : SheepWalkSpeed * .36f;
            if (chasing)
            {
                baseSpeed = SheepSpeed;
                // Close the gap on long runs, then ease off within dodging distance.
                if (sheep != king && preyClonePositions.Count == 0)
                {
                    float gap = Vector3.ProjectOnPlane(position - feet, Vector3.up).magnitude;
                    float catchUp = Mathf.InverseLerp(3f, 9f, gap);
                    baseSpeed = player.IsSprinting
                        ? player.SprintSpeed * Mathf.Lerp(.98f, 1.12f, catchUp)
                        : player.MoveSpeed * Mathf.Lerp(.99f, 1.25f, catchUp);
                }
                if (Round.Enraged) baseSpeed *= 1.1f;
            }
            agent.speed = baseSpeed * ActionGiftSpeed(sheep) * (sheep.Boosted && !following ? .65f : 1f);
            agent.autoBraking = !chasing;
            agent.stoppingDistance = following ? .78f + leaderPadding + FollowerPadding(sheep) : .05f;

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!following && !chasing)
            {
                if (sheep.Boosted || (!TryStartDodgeJump(sheep, position, feet, filter) &&
                    !TryStartRoamingJump(sheep, position, feet)))
                    UpdateEscapeRoute(sheep, position, feet, filter);
                return;
            }

            sheep.WasFleeing = false;
            if (chasing && sheep != king && actionTime < sheep.RecoverUntil)
            {
                agent.speed = 0;
                sheep.NextPathUpdate = 0;
                return;
            }

            if (chasing && sheep != king && !sheep.CloseAttacker && preyClonePositions.Count == 0)
            {
                agent.autoBraking = true;
                agent.stoppingDistance = .55f;
                int slot = sheep.PerimeterSlot;
                if (slot >= 0 && occupancy[slot] >= 0)
                {
                    Vector3 goal = perimeter[slot];
                    // A routing detour around furniture can send the outer flock back through
                    // the player. Peel off sideways first when already inside the opening.
                    Vector3 offset = Vector3.ProjectOnPlane(position - feet, Vector3.up);
                    if (offset.sqrMagnitude < 36f && InExit(offset))
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, escapeHeading);
                        if (Vector3.Dot(side, offset) < 0) side = -side;
                        Vector3 step = position + side * 3f + escapeHeading * 1.5f;
                        if (!agent.Raycast(step, out _) && NavMesh.SamplePosition(step, out var landing, .7f, filter))
                            goal = landing.position;
                    }
                    if (!agent.hasPath || (agent.destination - goal).sqrMagnitude > .25f)
                        agent.SetDestination(goal);
                }
                else if (agent.hasPath) agent.ResetPath();
                return;
            }

            if (chasing && !sheep.Boosted && TryStartPursuitJump(sheep, position, feet, filter))
                return;

            // Spread approach points around the player within contact range.
            if (chasing)
            {
                Vector3 bearing = Vector3.ProjectOnPlane(position - feet, Vector3.up);
                if (bearing.sqrMagnitude > .001f)
                    target += bearing.normalized * .38f;
            }

            // A missing projection is common while the target is airborne. Keep the previous route.
            if (chasing && sheep.CloseAttacker && NavMesh.SamplePosition(feet, out var anchor, 2f, filter))
            {
                // An approach offset can project onto another floor at the edge of a ramp.
                if (!NavMesh.SamplePosition(target, out var approach, .65f, filter) ||
                    NavMesh.Raycast(anchor.position, approach.position, out _, filter))
                    target = anchor.position;
            }
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, following || chasing ? 4f : .6f, filter) &&
                (following || !sheep.Boosted || Mathf.Abs(hit.position.y - position.y) < .6f) &&
                (!agent.hasPath || (agent.destination - hit.position).sqrMagnitude > .04f))
                agent.SetDestination(hit.position);

            if (following)
                UpdateFollowerCatchUp(sheep, position, feet, leader, filter);
        }

        // The bedroom NavMesh is split into many islands the pony can jump between but the agents can't
        // walk between, so caught sheep used to be shaken off the line. When a follower has no walkable
        // route (or is left far behind / on another level) it hops after the pony instead.
        private void UpdateFollowerCatchUp(Sheep sheep, Vector3 position, Vector3 feet, Vector3 leader,
            NavMeshQueryFilter filter)
        {
            NavMeshAgent agent = sheep.Agent;
            Vector3 toLeader = leader - position;
            float flat = new Vector2(toLeader.x, toLeader.z).magnitude;
            bool noRoute = !agent.pathPending && agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete;
            bool otherLevel = Mathf.Abs(toLeader.y) > .6f && flat < 8f;
            bool lost = otherLevel || (flat > 1.6f && (noRoute || flat > 6f));
            if (!lost)
            {
                sheep.LostSince = -1f;
                return;
            }
            if (sheep.LostSince < 0f)
                sheep.LostSince = Time.time;
            float lostFor = Time.time - sheep.LostSince;
            if (lostFor < .35f)
                return;

            Vector3 back = -Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            if (back == Vector3.zero) back = Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, back);
            Vector3[] offsets = { back * 1.0f, back * .9f + side * .8f, back * .9f - side * .8f, side * 1.0f, -side * 1.0f, back * 1.8f };
            foreach (Vector3 offset in offsets)
            {
                if (!NavMesh.SamplePosition(feet + offset, out NavMeshHit landing, .9f, filter) ||
                    Mathf.Abs(landing.position.y - feet.y) > .6f)
                    continue;
                Vector3 travel = landing.position - position;
                float distance = new Vector2(travel.x, travel.z).magnitude;
                if (distance > 10f || travel.y > 5f || !HasLandingSpace(sheep, landing.position))
                    continue;

                Vector3 lift = Vector3.up * Mathf.Max(1.1f, travel.y + 1f);
                Vector3 direction = Vector3.ProjectOnPlane(travel, Vector3.up);
                if (direction.sqrMagnitude < .001f) direction = -back;
                // Prefer a clean arc; if none is found soon, hop anyway on a higher arc (a brief brush
                // past a ledge mid-air reads better than the sheep being left behind).
                bool clear = JumpArcIsClear(position, landing.position, lift);
                if (!clear && lostFor >= .8f)
                {
                    lift = Vector3.up * Mathf.Max(1.6f, travel.y + 1.6f);
                    clear = true;
                }
                if (clear)
                {
                    BeginSheepJump(sheep, position, landing.position, direction.normalized,
                        Mathf.Clamp(distance / 7f, .45f, .9f), lift, allowNamed: true);
                    sheep.LostSince = -1f;
                    return;
                }
                // No clear arc for a while: move it up quietly while nobody can see it.
                if (lostFor > 2.5f && IsHiddenSpawn(position) && IsHiddenSpawn(landing.position) &&
                    agent.Warp(landing.position))
                {
                    agent.ResetPath();
                    if (sheep.Trail) sheep.Trail.Clear();
                    sheep.PreviousPosition = landing.position;
                    sheep.LostSince = -1f;
                    return;
                }
            }

            // The pony's level is full (small box tops fit only a few sheep): gather close by instead,
            // e.g. at the foot of the ledge, rather than waiting far away.
            float currentFlat = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(feet.x, feet.z));
            if (lostFor < .8f || currentFlat < 3.5f)
                return;
            for (int ring = 0; ring < 8; ring++)
            {
                Vector3 offset = Quaternion.AngleAxis(ring * 45f, Vector3.up) * back * 2.2f;
                if (!NavMesh.SamplePosition(feet + offset + Vector3.down * 2f, out NavMeshHit near, 2.5f, filter))
                    continue;
                Vector3 travel = near.position - position;
                float distance = new Vector2(travel.x, travel.z).magnitude;
                float nearFlat = Vector2.Distance(new Vector2(near.position.x, near.position.z), new Vector2(feet.x, feet.z));
                if (nearFlat > 3f || distance > 10f || travel.y > 5f || !HasLandingSpace(sheep, near.position))
                    continue;
                Vector3 direction = Vector3.ProjectOnPlane(travel, Vector3.up);
                if (direction.sqrMagnitude < .001f) direction = -back;
                BeginSheepJump(sheep, position, near.position, direction.normalized,
                    Mathf.Clamp(distance / 7f, .45f, .9f), Vector3.up * Mathf.Max(1.3f, travel.y + 1.2f));
                sheep.LostSince = Time.time; // stays "lost" until the pony comes back to its level
                return;
            }

            // Still stranded (walled-in corner, isolated NavMesh island, or far behind): hop toward the
            // pony in steps of up to 8 m until it reaches walkable ground connected to the pony.
            if (lostFor < 1.2f)
                return;
            Vector3 toward = Vector3.ProjectOnPlane(feet - position, Vector3.up);
            float step = Mathf.Min(8f, toward.magnitude - 2f);
            if (step < 1.5f)
                return;
            toward.Normalize();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Vector3 aim = position + Quaternion.AngleAxis((attempt == 1 ? 25f : attempt == 2 ? -25f : 0f), Vector3.up) * toward * step;
                if (!NavMesh.SamplePosition(aim, out NavMeshHit hop, 2f, filter))
                    continue;
                Vector3 travel = hop.position - position;
                if (travel.y > 5f || Vector3.Dot(Vector3.ProjectOnPlane(travel, Vector3.up), toward) < 1f ||
                    !HasLandingSpace(sheep, hop.position))
                    continue;
                float distance = new Vector2(travel.x, travel.z).magnitude;
                BeginSheepJump(sheep, position, hop.position, Vector3.ProjectOnPlane(travel, Vector3.up).normalized,
                    Mathf.Clamp(distance / 8f, .45f, 1f), Vector3.up * Mathf.Max(1.6f, travel.y + 1.4f));
                sheep.LostSince = Time.time - .9f; // re-check soon after landing
                return;
            }
        }

        private void Roam(Sheep sheep, Vector3 position, Vector3 away, NavMeshQueryFilter filter)
        {
            NavMeshAgent agent = sheep.Agent;
            if (agent.pathPending || agent.hasPath || Time.time < sheep.RestUntil)
                return;
            if (sheep.Roaming)
            {
                sheep.Roaming = false;
                sheep.RestUntil = Time.time + (sheep.Teasing ? TeaseDuration : Random.Range(.2f, .95f));
                return;
            }

            float crowding = SheepCrowding(sheep, position, out Vector3 spread);
            bool crowded = crowding >= .2f && spread.sqrMagnitude >= .01f;
            float gap = away.magnitude - fleeNoticeDistance;
            bool tease = !crowded && gap > 2f && gap < 7f && Random.value < .25f;
            Vector3 direction = crowded ? spread.normalized :
                Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
            float distance = Random.Range(2f, 5f);
            sheep.Teasing = false;
            for (int i = 0; i < 6; i++)
            {
                bool approach = tease && i == 0;
                Vector3 step = approach ? -away.normalized * (gap - .8f) :
                    Quaternion.AngleAxis(i * 137.5f, Vector3.up) * direction * (i < 3 ? distance : 1.3f);
                Vector3 target = position + step;
                if (!NavMesh.SamplePosition(target, out NavMeshHit hit, .5f, filter) ||
                    Vector3.ProjectOnPlane(away + (hit.position - position), Vector3.up).sqrMagnitude <=
                        fleeNoticeDistance * fleeNoticeDistance ||
                    NavMesh.Raycast(position, hit.position, out _, filter) ||
                    SheepCrowding(sheep, hit.position, out _) > Mathf.Max(.2f, crowding - .1f) ||
                    !agent.SetDestination(hit.position))
                    continue;

                sheep.Roaming = true;
                sheep.Teasing = approach;
                return;
            }
            sheep.RestUntil = Time.time + Random.Range(.3f, .8f);
        }

        private void UpdateEscapeRoute(Sheep sheep, Vector3 position, Vector3 feet, NavMeshQueryFilter filter)
        {
            NavMeshAgent agent = sheep.Agent;
            Vector3 away = Vector3.ProjectOnPlane(position - feet, Vector3.up);
            bool threatened = away.sqrMagnitude <= fleeNoticeDistance * fleeNoticeDistance;
            if (!threatened)
            {
                if (sheep.WasFleeing && agent.hasPath)
                    agent.ResetPath();
                sheep.WasFleeing = false;
                sheep.FleeStallTime = 0f;
                Roam(sheep, position, away, filter);
                return;
            }
            sheep.FleeStallTime = sheep.WasFleeing && !agent.pathPending &&
                (sheep.LastFleePosition - position).sqrMagnitude < .04f ? sheep.FleeStallTime + .25f : 0f;
            sheep.WasFleeing = true;
            sheep.LastFleePosition = position;
            Vector3 escape = away.sqrMagnitude < .0001f ? -ViewForward() : away.normalized;
            bool stalled = sheep.FleeStallTime >= .5f;
            Vector3 best = position;
            float bestScore = float.NegativeInfinity;
            foreach (float angle in FleeAngles)
            {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * escape;
                Vector3 candidate = position + direction * 4.5f;
                if (NavMesh.Raycast(position, candidate, out NavMeshHit edge, filter))
                    candidate = Vector3.MoveTowards(edge.position, position, .4f);
                float distance = Vector3.Distance(position, candidate);
                if (distance < .9f || !NavMesh.FindClosestEdge(candidate, out NavMeshHit boundary, filter))
                    continue;

                float score = distance + 2f * Mathf.Min(boundary.distance, 1.5f) +
                    .7f * Vector3.Dot(direction, escape) - 1.5f * SheepCrowding(sheep, candidate, out _);
                if (score <= bestScore)
                    continue;
                bestScore = score;
                best = candidate;
            }

            // When a direct exit is cramped or motion stalls, let the NavMesh route around corners.
            if ((stalled || bestScore < 4f) && escapeChecksRemaining > 0)
            {
                escapeChecksRemaining--;
                escapePath ??= new NavMeshPath();
                float crowdingLimit = SheepCrowding(sheep, position, out _) + .5f;
                foreach (float angle in CornerEscapeAngles)
                {
                    Vector3 probe = position + Quaternion.AngleAxis(angle, Vector3.up) * escape * 6f;
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit opening, 1.5f, filter) ||
                        Mathf.Abs(opening.position.y - position.y) > .45f ||
                        Vector3.Distance(opening.position, feet) < away.magnitude + .25f ||
                        !NavMesh.FindClosestEdge(opening.position, out NavMeshHit boundary, filter) ||
                        boundary.distance < .5f ||
                        SheepCrowding(sheep, opening.position, out _) > crowdingLimit ||
                        !NavMesh.CalculatePath(position, opening.position, filter, escapePath) ||
                        escapePath.status != NavMeshPathStatus.PathComplete ||
                        !HasSafeEscapeStart(escapePath, feet, away))
                        continue;

                    if (!agent.SetPath(escapePath))
                        continue;
                    sheep.FleeStallTime = 0f;
                    sheep.NextPathUpdate = Time.time + .65f;
                    return;
                }
            }

            if (best != position && (!agent.hasPath || (agent.destination - best).sqrMagnitude > .16f))
                agent.SetDestination(best);
        }

        private float SheepCrowding(Sheep sheep, Vector3 position, out Vector3 spread)
        {
            const float radius = 2f;
            float crowding = 0f;
            spread = Vector3.zero;
            foreach (Sheep neighbor in flock)
            {
                if (neighbor == sheep || neighbor.Follows || neighbor.JumpDuration > 0f)
                    continue;

                Vector3 offset = position - neighbor.Agent.transform.position;
                if (Mathf.Abs(offset.y) > .45f)
                    continue;
                offset.y = 0f;
                float distanceSquared = offset.sqrMagnitude;
                if (distanceSquared >= radius * radius)
                    continue;

                float distance = Mathf.Sqrt(distanceSquared);
                float weight = 1f - distance / radius;
                crowding += weight;
                spread += offset.normalized * weight;
            }
            return crowding;
        }

        private static bool HasSafeEscapeStart(NavMeshPath path, Vector3 feet, Vector3 away)
        {
            Vector3[] corners = path.corners;
            if (corners.Length < 2)
                return false;

            Vector3 start = Vector3.ProjectOnPlane(corners[0] - feet, Vector3.up);
            Vector3 step = Vector3.ProjectOnPlane(corners[1] - corners[0], Vector3.up);
            float closest = step.sqrMagnitude > .0001f
                ? Mathf.Clamp01(-Vector3.Dot(start, step) / step.sqrMagnitude)
                : 0f;
            float clearance = Mathf.Min(1.2f, away.magnitude * .9f);
            return (start + step * closest).sqrMagnitude >= clearance * clearance;
        }

        private bool TryStartDodgeJump(Sheep sheep, Vector3 start, Vector3 feet, NavMeshQueryFilter filter)
        {
            Vector3 away = Vector3.ProjectOnPlane(start - feet, Vector3.up);
            if (jumpChecksRemaining <= 0 || Time.time < sheep.NextJumpCheck ||
                away.sqrMagnitude > 9f || Mathf.Abs(start.y - feet.y) > .8f)
                return false;

            jumpChecksRemaining--;
            sheep.NextJumpCheck = Time.time + .65f;
            Vector3 forward = away.sqrMagnitude > .01f ? away.normalized : -ViewForward();
            Vector3 lift = Vector3.up * .7f;
            foreach (float angle in CornerEscapeAngles)
            {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                Vector3 probe = start + direction * 2.6f;
                if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, .65f, filter) ||
                    Mathf.Abs(hit.position.y - start.y) > .55f ||
                    (hit.position - feet).sqrMagnitude < away.sqrMagnitude + 1f ||
                    !HasLandingSpace(sheep, hit.position) || !JumpArcIsClear(start, hit.position, lift))
                    continue;

                BeginSheepJump(sheep, start, hit.position, direction, .56f, lift);
                sheep.NextJumpCheck = Time.time + 1.35f;
                return true;
            }

            return false;
        }

        private bool TryStartRoamingJump(Sheep sheep, Vector3 start, Vector3 playerFeet)
        {
            if (jumpChecksRemaining <= 0 || Time.time < sheep.NextJumpCheck)
                return false;

            sheep.NextJumpCheck = Time.time + Random.Range(1.25f, 2.25f);
            jumpChecksRemaining--;
            Vector3 landing = start;
            float bestScore = float.NegativeInfinity;
            bool fleeing = (start - playerFeet).sqrMagnitude < fleeNoticeDistance * fleeNoticeDistance;
            foreach (Vector3 site in upperSpawnSites)
            {
                Vector3 offset = site - start;
                float rise = offset.y;
                offset.y = 0f;
                if (rise < .35f || rise > 2.1f || offset.sqrMagnitude < .36f || offset.sqrMagnitude > 12.25f)
                    continue;

                float clearanceGain = (site - playerFeet).magnitude - (start - playerFeet).magnitude;
                if ((fleeing && clearanceGain < -.15f) || !HasLandingSpace(sheep, site))
                    continue;

                float score = rise - .2f * offset.magnitude - SheepCrowding(sheep, site, out _);
                if (fleeing)
                    score += .5f * clearanceGain;
                if (score <= bestScore || !JumpArcIsClear(start, site))
                    continue;

                bestScore = score;
                landing = site;
            }

            if (landing == start)
                return false;

            Vector3 direction = Vector3.ProjectOnPlane(landing - start, Vector3.up).normalized;
            BeginSheepJump(sheep, start, landing, direction,
                Mathf.Clamp(Vector3.Distance(start, landing) / Mathf.Max(.01f, RoamingJumpSpeed), .42f, .85f));
            sheep.NextJumpCheck = Time.time + 3f;
            return true;
        }

        private bool TryStartPursuitJump(Sheep sheep, Vector3 start, Vector3 target, NavMeshQueryFilter filter)
        {
            Vector3 offset = Vector3.ProjectOnPlane(target - start, Vector3.up);
            float rise = target.y - start.y;
            if (jumpChecksRemaining <= 0 || Time.time < sheep.NextJumpCheck ||
                offset.sqrMagnitude > 25f || rise < -.65f || rise > 4f)
            {
                if (jumpChecksRemaining <= 0 && Time.time >= sheep.NextJumpCheck &&
                    offset.sqrMagnitude <= 25f && rise >= .3f && rise <= 4f)
                    sheep.NextPathUpdate = Time.time;
                return false;
            }

            sheep.NextJumpCheck = Time.time + (rise >= .3f ? .25f : .7f);
            jumpChecksRemaining--;
            Vector3 toward = offset.sqrMagnitude > .09f ? offset.normalized : ViewForward();
            if (rise < .3f)
                return TryStartPounce(sheep, start, target, offset, toward, filter);

            foreach (float angle in JumpAngles)
            {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * toward;
                for (float reach = Mathf.Clamp(offset.magnitude, 1.25f, 5f); reach >= .6f; reach -= .65f)
                {
                    Vector3 probe = start + direction * reach;
                    probe.y = target.y;
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit landing, .65f, filter) ||
                        landing.position.y - start.y < .45f || Mathf.Abs(landing.position.y - target.y) > .45f ||
                        (landing.position - target).sqrMagnitude >= (start - target).sqrMagnitude ||
                        !HasLandingSpace(sheep, landing.position))
                        continue;

                    Vector3 lift = Vector3.up * (1.25f + rise * .6f);
                    if (!JumpArcIsClear(start, landing.position, lift))
                        continue;
                    BeginSheepJump(sheep, start, landing.position, direction,
                        Mathf.Clamp(Vector3.Distance(start, landing.position) / Mathf.Max(.01f, SheepSpeed), .42f, .85f), lift);
                    return true;
                }
            }
            return TryStartPounce(sheep, start, target, offset, toward, filter);
        }

        private bool TryStartPounce(Sheep sheep, Vector3 start, Vector3 target, Vector3 offset, Vector3 toward,
            NavMeshQueryFilter filter)
        {
            float reach = playerCapsule.bounds.extents.x + sheepPrefab.radius + contactPadding;
            if (offset.sqrMagnitude > (reach + 1.2f) * (reach + 1.2f))
                return false;

            // The pony can stand on a prop with no NavMesh. Cross past it to a lower landing.
            foreach (float angle in JumpAngles)
            {
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * toward;
                foreach (float distance in PounceDistances)
                {
                    Vector3 probe = start + direction * distance;
                    if (!NavMesh.SamplePosition(probe, out NavMeshHit landing, .5f, filter) ||
                        Mathf.Abs(landing.position.y - start.y) > .5f ||
                        Vector3.Dot(landing.position - start, toward) < .65f ||
                        !HasLandingSpace(sheep, landing.position))
                        continue;

                    Vector3 midpoint = (start + landing.position) * .5f;
                    Vector3 apexOffset = Vector3.ProjectOnPlane(target - midpoint, Vector3.up);
                    if (apexOffset.sqrMagnitude > reach * reach)
                        continue;

                    Vector3 lift = Vector3.up * Mathf.Max(.42f, target.y + .12f - midpoint.y);
                    if (!JumpArcIsClear(start, landing.position, lift))
                        continue;

                    BeginSheepJump(sheep, start, landing.position, direction, .65f, lift);
                    return true;
                }
            }
            return false;
        }
        private void ReleaseFlipShockwave(Vector3 feet)
        {
            const float radius = 9f;
            shockwaveGrace = .65f;

            for (int i = 0; i < flock.Count; i++)
            {
                Sheep sheep = flock[i];
                NavMeshAgent agent = sheep.Agent;
                if (!agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.JumpDuration > 0f)
                    continue;

                Vector3 start = agent.transform.position;
                Vector3 away = Vector3.ProjectOnPlane(start - feet, Vector3.up);
                if (away.sqrMagnitude >= radius * radius || Mathf.Abs(start.y - feet.y) > 1.5f)
                    continue;

                Vector3 outward = away.sqrMagnitude > .001f ? away.normalized :
                    Quaternion.AngleAxis(i * 137.5f, Vector3.up) * Vector3.forward;
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                float push = Mathf.Lerp(7f, 3f, away.magnitude / radius);
                foreach (float angle in FleeAngles)
                {
                    Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * outward;
                    Vector3 target = start + direction * push;
                    if (NavMesh.Raycast(start, target, out NavMeshHit edge, filter))
                        target = Vector3.MoveTowards(edge.position, start, .45f);
                    if (Vector3.Dot(target - start, direction) < 1f ||
                        !NavMesh.SamplePosition(target, out NavMeshHit landing, .5f, filter) ||
                        Mathf.Abs(landing.position.y - start.y) > .5f ||
                        Vector3.ProjectOnPlane(landing.position - feet, Vector3.up).sqrMagnitude <= away.sqrMagnitude ||
                        !HasLandingSpace(sheep, landing.position) || !JumpArcIsClear(start, landing.position))
                        continue;

                    BeginSheepJump(sheep, start, landing.position, direction, .55f);
                    break;
                }
            }
        }

        private static void BeginSheepJump(Sheep sheep, Vector3 start, Vector3 end, Vector3 direction, float duration, Vector3? lift = null, bool allowNamed = false)
        {
            if (sheep.Trap != null || (!allowNamed && sheep.Boosted) || sheep.MagnetPull) return;
            sheep.JumpStart = start;
            sheep.JumpEnd = end;
            sheep.JumpLift = lift ?? Vector3.up * 1.25f;
            sheep.JumpElapsed = 0f;
            sheep.JumpDuration = duration;
            sheep.Agent.isStopped = true;
            sheep.Agent.updatePosition = false;
            sheep.Agent.transform.rotation = Quaternion.LookRotation(direction);
        }
        private bool HasLandingSpace(Sheep jumper, Vector3 landing)
        {
            if (OnStationTop(landing)) return false;
            foreach (Sheep other in flock)
            {
                if (other == jumper)
                    continue;

                if ((other.Agent.transform.position - landing).sqrMagnitude < .78f * .78f ||
                    (other.JumpDuration > 0f && (other.JumpEnd - landing).sqrMagnitude < .78f * .78f))
                    return false;
            }
            return true;
        }

        private static Vector3 JumpPosition(Vector3 start, Vector3 end, float t, Vector3 lift)
        {
            return Vector3.Lerp(start, end, t) + lift * (4f * t * (1f - t));
        }

        private bool JumpArcIsClear(Vector3 start, Vector3 end, Vector3? lift = null)
        {
            Vector3 bodyOffset = Vector3.up * .29f;
            Vector3 previous = start + bodyOffset;
            for (int step = 1; step <= 8; step++)
            {
                Vector3 next = JumpPosition(start, end, step / 8f, lift ?? Vector3.up * 1.25f) + bodyOffset;
                Vector3 travel = next - previous;
                if (Physics.SphereCast(previous, .19f, travel.normalized, out RaycastHit hit, travel.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.collider.transform.IsChildOf(player.transform))
                    return false;
                previous = next;
            }
            return true;
        }

        private void UpdatePursuitJump(Sheep sheep)
        {
            if (sheep.JumpDuration <= 0f)
                return;

            NavMeshAgent agent = sheep.Agent;
            if (sheep.MagnetPull)
            {
                UpdateMagnetPull(sheep);
                return;
            }
            sheep.JumpElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(sheep.JumpElapsed / sheep.JumpDuration);
            agent.transform.position = JumpPosition(sheep.JumpStart, sheep.JumpEnd, t, sheep.JumpLift);
            if (t < 1f)
                return;

            if (!agent.Warp(sheep.JumpEnd))
                agent.Warp(sheep.JumpStart);
            agent.updatePosition = true;
            if (agent.isOnNavMesh)
            {
                agent.transform.position = agent.nextPosition;
                agent.ResetPath();
                agent.isStopped = false;
            }
            sheep.BubbleBouncing = false;
            sheep.JumpDuration = 0f;
            sheep.NextPathUpdate = 0f;
        }

        // Map both ballistic paths to a common phase with the apex at .5.
        private static Vector2 JumpPose(float progress, float apex)
        {
            apex = Mathf.Clamp(apex, .05f, .95f);
            float t = progress < apex ? .5f * progress / apex
                : .5f + .5f * Mathf.InverseLerp(apex, 1f, progress);
            float pitch = -21f * Mathf.Sin(2f * Mathf.PI * t);
            float stretch = .14f * Mathf.Sin(3f * Mathf.PI * t);
            return new Vector2(stretch, pitch);
        }

        private static Vector2 StridePose(AnimatorStateInfo clip)
        {
            bool running = clip.shortNameHash == RunState;
            if (!running && clip.shortNameHash != WalkState) return Vector2.zero;
            float phase = Mathf.Repeat(clip.normalizedTime, 1f) * Mathf.PI * 2f;
            float rise = .5f - .5f * Mathf.Cos(phase * (running ? 1f : 2f));
            return new Vector2(rise * (running ? .095f : .032f), -Mathf.Sin(phase) * (running ? 8f : 2f));
        }

        private void AnimateSheep(Sheep sheep, bool canTaunt, bool chasing, bool nearPlayer, float walkSpeed,
            Vector3 playerFeet)
        {
            // Parcel and rocket deliveries hide the model while the agent still moves.
            // Keep the last displayed state until its animator can accept a transition.
            if (sheep.Animator && !sheep.Animator.isActiveAndEnabled) return;
            // Keep animating just beyond the frustum without inflating the bounds used by name tags.
            if (sheep.Animator && view)
            {
                var body = new Bounds(sheep.Agent.transform.position, Vector3.one * 4f);
                var mode = GeometryUtility.TestPlanesAABB(spawnViewPlanes, body)
                    ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullCompletely;
                if (sheep.Animator.cullingMode != mode) sheep.Animator.cullingMode = mode;
            }
            float speed = sheep.Agent.velocity.magnitude;
            bool airborne = sheep.JumpDuration > 0f || sheep.Traversal.IsJumping;
            if (sheep.WasAirborne && !airborne) sheep.LandingUntil = Time.time + .24f;
            sheep.WasAirborne = airborne;
            bool landing = !airborne && Time.time < sheep.LandingUntil;
            if (sheep.Animator != null)
            {
                Vector3 moved = Vector3.ProjectOnPlane(sheep.Agent.transform.position - sheep.PreviousPosition, Vector3.up);
                float dt = Mathf.Max(Time.deltaTime, .0001f);
                float movedSpeed = moved.magnitude / dt;
                // Caught sheep in the line keep their face on the shepherd;
                // everyone else faces the way they actually move (the agent's own rotation lags).
                Vector3 look = sheep.Follows && !chasing
                    ? Vector3.ProjectOnPlane(playerFeet - sheep.Agent.transform.position, Vector3.up)
                    : movedSpeed > .25f ? moved : Vector3.ProjectOnPlane(sheep.Visual.forward, Vector3.up);
                Quaternion current = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(sheep.Visual.forward, Vector3.up).sqrMagnitude > .0001f
                        ? Vector3.ProjectOnPlane(sheep.Visual.forward, Vector3.up) : Vector3.forward, Vector3.up);
                sheep.Visual.rotation = look.sqrMagnitude > .0001f
                    ? Quaternion.RotateTowards(current, Quaternion.LookRotation(look, Vector3.up), 720f * dt)
                    : current;
                speed = movedSpeed;

                if (Time.time >= sheep.ShakeUntil)
                {
                    // Hysteresis keeps the clip stable as agents brake and accelerate in a crowd.
                    bool moving = movedSpeed > .25f;
                    float pace = movedSpeed / Mathf.Max(.1f, walkSpeed);
                    float runThreshold = sheep.AnimState == RunState ? .55f : .75f;
                    bool run = airborne || (moving && (chasing || nearPlayer || pace >= runThreshold));
                    int state = run ? RunState : WalkState;
                    if (sheep.AnimState != state)
                    {
                        sheep.Animator.CrossFadeInFixedTime(state, .12f);
                        sheep.AnimState = state;
                    }
                    sheep.Animator.speed = airborne ? .65f : !moving ? 0f :
                        run ? Mathf.Clamp(pace * 1.85f, .9f, 2.4f)
                            : Mathf.Clamp(pace * 2.5f, .5f, 1.65f);
                }
                else
                    sheep.Animator.speed = 1f;
            }
            float liftHeight;
            if (sheep.Animator != null)
            {
                // The FBX moves the legs but has no vertical body travel. Follow the clip clock
                // so the suspension and landing stay in step even when playback speed changes.
                bool grounded = !airborne && !landing && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink;
                float target = grounded && sheep.AnimState != ShakeState
                    ? Mathf.InverseLerp(.25f, 2.6f, speed) : 0f;
                sheep.StrideWeight = Mathf.MoveTowards(sheep.StrideWeight, target, 10f * Time.deltaTime);
                Vector2 pose = StridePose(sheep.Animator.GetCurrentAnimatorStateInfo(0));
                if (sheep.Animator.IsInTransition(0))
                    pose = Vector2.Lerp(pose, StridePose(sheep.Animator.GetNextAnimatorStateInfo(0)),
                        sheep.Animator.GetAnimatorTransitionInfo(0).normalizedTime);
                liftHeight = pose.x * sheep.StrideWeight;
                sheep.Visual.rotation *= Quaternion.Euler(pose.y * sheep.StrideWeight, 0f, 0f);
            }
            else
            {
                sheep.Visual.localRotation = Quaternion.identity;
                float hop = Mathf.Abs(Mathf.Sin(Time.time * (10f + speed * .7f) + sheep.Agent.GetInstanceID()));
                liftHeight = hop * .11f * Mathf.Clamp01(speed / 2.6f);
            }
            float elapsed = Time.time - sheep.CatchTime;
            float pop = elapsed < .32f ? Mathf.Sin(elapsed / .32f * Mathf.PI) : 0f;
            float idleHop = 0f;
            float stretch = 0f;
            if (airborne)
            {
                float height = sheep.JumpEnd.y - sheep.JumpStart.y;
                Vector2 pose = sheep.JumpDuration > 0f
                    ? JumpPose(sheep.JumpElapsed / sheep.JumpDuration, .5f + height / Mathf.Max(.01f, 8f * sheep.JumpLift.y))
                    : JumpPose(sheep.Traversal.JumpProgress, sheep.Traversal.JumpApex);
                stretch = pose.x;
                sheep.Visual.rotation *= Quaternion.Euler(pose.y, 0f, 0f);
                liftHeight = 0f;
            }
            else if (landing)
            {
                float t = 1f - (sheep.LandingUntil - Time.time) / .24f;
                stretch = -.24f * Mathf.Sin(2f * Mathf.PI * t) * (1f - t);
                liftHeight = 0f;
            }
            else if (canTaunt && speed < .15f && !sheep.Agent.pathPending)
            {
                float beat = sheep.Teasing && sheep.RestUntil > Time.time
                    ? TeaseDuration - (sheep.RestUntil - Time.time)
                    : Mathf.Repeat(Time.time + (sheep.Agent.GetInstanceID() & 31) * .13f, 3.2f);
                if (beat < .9f)
                {
                    float t = Mathf.Repeat(beat, .45f) / .45f;
                    idleHop = .26f * Mathf.Sin(t * Mathf.PI);
                    Vector2 pose = JumpPose(t, .5f);
                    stretch = pose.x * .65f;
                    sheep.Visual.rotation *= Quaternion.Euler(pose.y * .55f, 0f, 0f);
                }
            }
            if (sheep.Boosted) pop = Mathf.Max(pop, ComboPulse(sheep) * .65f);
            sheep.Visual.localPosition = Vector3.up * (liftHeight + pop * .38f + idleHop);
            float quiltOffset = QuiltOffset(sheep, sheep.Agent.transform.position);
            if (quiltOffset != 0f) sheep.Visual.position += Vector3.up * quiltOffset;
            if (dryerModel && WindStrength > 0 && sheep.JumpDuration <= 0)
            {
                float angle = dryerAge * 6 + (sheep.Agent.GetInstanceID() & 63);
                float lift = WindStrength * (.65f + .54f * Mathf.Sin(angle));
                sheep.Visual.localPosition += Vector3.up * lift;
                sheep.Visual.rotation = Quaternion.AngleAxis(-lift * 54f, DryerTiltAxis) * sheep.Visual.rotation;
            }
            float width = 1f / Mathf.Sqrt(1f + stretch);
            float lateral = width * (1f + pop * .12f);
            sheep.Visual.localScale = sheep.VisualSize * new Vector3(lateral, (1f + stretch) * (1f + pop * .32f), lateral);
        }

        private void SealFloorGaps()
        {
            if (arenaFloor == null)
                return;

            Collider[] tiles = arenaFloor.GetComponentsInChildren<Collider>();
            if (tiles.Length == 0)
                return;

            Bounds bounds = tiles[0].bounds;
            roomFloorY = bounds.max.y;
            foreach (Collider tile in tiles)
                bounds.Encapsulate(tile.bounds);

            roomBounds = bounds;
            AddBoundary("Floor backing", new Vector3(bounds.center.x, bounds.min.y - .04f, bounds.center.z),
                new Vector3(bounds.size.x, bounds.size.y, bounds.size.z));
            const float height = 18f;
            float wallY = bounds.max.y + height * .5f - 1f;
            AddBoundary("West boundary", new Vector3(bounds.min.x - .25f, wallY, bounds.center.z),
                new Vector3(.5f, height, bounds.size.z + 1f));
            AddBoundary("East boundary", new Vector3(bounds.max.x + .25f, wallY, bounds.center.z),
                new Vector3(.5f, height, bounds.size.z + 1f));
            AddBoundary("South boundary", new Vector3(bounds.center.x, wallY, bounds.min.z - .25f),
                new Vector3(bounds.size.x, height, .5f));
            AddBoundary("North boundary", new Vector3(bounds.center.x, wallY, bounds.max.z + .25f),
                new Vector3(bounds.size.x, height, .5f));
        }

        private void AddBoundary(string boundaryName, Vector3 position, Vector3 size)
        {
            var boundary = new GameObject(boundaryName);
            boundary.transform.SetParent(transform);
            boundary.transform.position = position;
            boundary.AddComponent<BoxCollider>().size = size;
        }

        private void CreateFeedback()
        {
            feedbackAudio = new GiftAudioMix(gameObject);
            catchSound = MakeContactSound("Sheep caught", 520f, 900f, .14f);
            hitSound = MakeContactSound("Player hit", 760f, 210f, .32f);
            var effects = new GameObject("Contact burst");
            effects.transform.SetParent(transform, false);
            catchRing = ContactTexture(false);
            hitRays = ContactTexture(true);
            feedbackBurst = effects.AddComponent<ParticleSystem>();
            feedbackBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = feedbackBurst.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.19f, .38f);
            main.startSize = new ParticleSystem.MinMaxCurve(.07f, .16f);
            main.gravityModifier = .8f;
            var emission = feedbackBurst.emission;
            emission.enabled = false;
            feedbackGlint = new Material(Resources.Load<Shader>("ToyDash/GiftStar/StarSilk"));
            feedbackGlint.SetFloat("_Shape", 3);
            feedbackBurst.GetComponent<ParticleSystemRenderer>().sharedMaterial = feedbackGlint;
            var size = feedbackBurst.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0, .35f), new Keyframe(.16f, 1), new Keyframe(.52f, .83f), new Keyframe(1, 0)));
        }

        private static AudioClip MakeContactSound(string clipName, float startHz, float endHz, float seconds)
        {
            const int sampleRate = 22050;
            var samples = new float[Mathf.CeilToInt(seconds * sampleRate)];
            float phase = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float progress = i / (float)samples.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(startHz, endHz, progress) / sampleRate;
                float envelope = Mathf.Min(1f, progress * 35f) * (1f - progress) * (1f - progress);
                samples[i] = (Mathf.Sin(phase) + .22f * Mathf.Sin(2f * phase)) * envelope * .65f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void PlayContactFeedback(bool caught, Vector3 position, bool emitBurst = true, float pitch = 1f)
        {
            LastContactWasCatch = caught;
            FeedbackTime = Time.time;
            feedbackBurst.transform.position = position + Vector3.up * .38f;
            var main = feedbackBurst.main;
            main.startColor = caught ? new Color(.60f, 1f, .33f) : new Color(1f, .27f, .13f);
            main.startSpeed = caught ? 2.6f : 4.2f;
            if (emitBurst) feedbackBurst.Emit(caught ? 12 : 20);
            if (!caught)
                feedbackAudio.PlayHit(hitSound, pitch);
            else if (Time.time >= nextFeedbackSound)
            {
                feedbackAudio.PlayOneShot(catchSound, .34f, 0);
                nextFeedbackSound = Time.time + .09f;
            }
        }

        private void RefreshMovement()
        {
            bool playing = Round.Status == RoundStatus.Playing;
            if (!playing) LeaveToyStation();
            if (!playing && Round.Status != RoundStatus.Paused) { feedbackAudio.Reset(); ReleaseOwnerFoot(); EndRocketView(); }
            if (contactFlash) contactFlash.gameObject.SetActive(false);
            if (orbit) orbit.ContactTilt = Vector2.zero;
            ResetConversation();
            PauseDryer(!playing);
            if (!playing && Round.Status != RoundStatus.Paused) ClearDryer(keepProgress: true);
            if (!playing && Round.Status != RoundStatus.Paused) { ResetVacuum(keepWaiting: true); ClearParcels(keepWaiting: true); }
            if (!playing && Round.Status != RoundStatus.Paused) ExitClaw();
            PauseVacuumAudio(!playing);
            if (Round.Status == RoundStatus.Paused) PauseDisco(true);
            else if (!playing) StopDisco();
            player.enabled = playing && !vacuumRoot && !usingClaw;
            if (orbit != null)
                orbit.enabled = playing && !usingClaw && !vacuumRoot;
            if (!playing)
            {
                SetImmunityVisual(false);
                if (protectionShell) protectionShell.gameObject.SetActive(false);
                if (Round.Status != RoundStatus.Paused)
                {
                    if (player.StarBoostActive) carryBoost = Mathf.Max(0, boostEnds - actionTime);
                    StopFlockPose();
                    ClearPlayerStar(true);
                    ResetProtectionBubble(keepWaiting: true);
                    ResetLikeChest();
                }
                if (view != null) view.fieldOfView = BaseFov;
            }
            foreach (Sheep sheep in flock)
            {
                if (sheep.Agent.isOnNavMesh)
                    sheep.Agent.isStopped = !playing || ParcelFreezesFlock || SheepMovementHeld(sheep);
            }
        }

        private Renderer CreateEye(Transform parent, float x)
        {
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Sheep Eye";
            eye.transform.SetParent(parent, false);
            eye.transform.localPosition = new Vector3(x, .37f, .4f);
            eye.transform.localScale = new Vector3(.055f, .065f, .037f);
            eye.GetComponent<Collider>().enabled = false;
            Destroy(eye.GetComponent<Collider>());
            var renderer = eye.GetComponent<Renderer>();
            renderer.sharedMaterial = normalEye;
            return renderer;
        }

        private static readonly int ImmunityProgress = Shader.PropertyToID("_ImmunityProgress");

        private static Material MakeImmunityMaterial(Material original, Shader shader)
        {
            if (!original || !shader || !shader.isSupported || !original.HasProperty("_MainTex") ||
                original.name.Contains("ShepherdEye") || original.name.Contains("ShepherdMouth"))
                return original;

            return new Material(shader)
            {
                mainTexture = original.mainTexture,
                mainTextureOffset = original.mainTextureOffset,
                mainTextureScale = original.mainTextureScale,
                color = original.HasProperty("_Color") ? original.color : Color.white
            };
        }

        private void UpdateImmunityVisual()
        {
            SetImmunityVisual(Round.Side == Polarity.Chase && Round.ImmunityRemaining > 0);
            if (!immunityVisible) return;
            float progress = 1f - Round.ImmunityRemaining / SheepRound.ImmunitySeconds;
            for (int i = 0; i < immunityMaterials.Length; i++)
                for (int j = 0; j < immunityMaterials[i].Length; j++)
                    if (immunityMaterials[i][j] != originalMaterials[i][j])
                        immunityMaterials[i][j].SetFloat(ImmunityProgress, progress);
        }

        private void SetImmunityVisual(bool visible)
        {
            if (immunityVisible == visible)
                return;
            immunityVisible = visible;
            ApplyPlayerMaterials();
        }

        private void ApplyPlayerMaterials()
        {
            if (ponyRenderers == null) return;
            var materials = player && player.StarBoostActive && starMaterials != null
                ? starMaterials : immunityVisible ? immunityMaterials : originalMaterials;
            for (int i = 0; i < ponyRenderers.Length; i++)
                if (ponyRenderers[i]) ponyRenderers[i].sharedMaterials = materials[i];
        }

        private void OnDestroy()
        {
            if (player) player.FlockPace = 1f;
#if UNITY_EDITOR
            if (reloadLocked)
            {
                reloadLocked = false;
                UnityEditor.EditorApplication.UnlockReloadAssemblies();
            }
#endif
            DisposeToyStation();
            if(clawShow) Destroy(clawShow.transform.parent.gameObject);
            Destroy(clawMotor);
            Destroy(clawJackpot);
            if (springLift != 0f) SetSpringLift(0f);
            Destroy(springSneaker);
            Destroy(springCoil);
            Destroy(springOrange);
            Destroy(springSteel);
            Destroy(waterFlash);
            Destroy(waterShot);
            Destroy(waterHit);
            Destroy(springWhite);
            Destroy(springRainbow);
            Destroy(springPulse);
            if (orbit) orbit.SpringFocus = 0f;
            if (orbit) orbit.MagnetFocus = 0f;
            Destroy(rainbowBands);
            StopDisco();
            if (vacuumRoot && player) ResetVacuum();
            foreach (var sheep in namedSheep)
                if (sheep.Portrait) Destroy(sheep.Portrait);
            if (pearlMaterial) Destroy(pearlMaterial);
            if (waterMaterial) Destroy(waterMaterial);
            if (reefMaterial) Destroy(reefMaterial);
            DestroyNamedLooks();
            starVfx?.Dispose();
            foreach (var costume in starCostumes.Values) Destroy(costume);
            if (dryerWind) Destroy(dryerWind);
            DestroyActionGiftMaterials();
            DestroySpectacleMaterials();
            if (woolPaint) Destroy(woolPaint);
            if (orbit) orbit.ParcelFocus = 0;
            if (cartonShell) Destroy(cartonShell);
            if (cartonFlap) Destroy(cartonFlap);
            if (cartonInk) Destroy(cartonInk);
            if (parcelGlow) Destroy(parcelGlow);
            if (parcelFlow) Destroy(parcelFlow);
            if (shieldPaint) Destroy(shieldPaint);
            if (gatePaint) Destroy(gatePaint);
            if (burstPaint) Destroy(burstPaint);
            if (ribbonPaint) Destroy(ribbonPaint);
            if (magnetRangeMaterial) Destroy(magnetRangeMaterial);
            Destroy(magnetPaint);
            Destroy(horseshoe);
            Destroy(fluxPaint);
            Destroy(fluxTexture);
            Destroy(likeSparkles);
            Destroy(likeSparkleInk);
            SetImmunityVisual(false);
            if (immunityMaterials != null)
                for (int i = 0; i < immunityMaterials.Length; i++)
                    for (int j = 0; j < immunityMaterials[i].Length; j++)
                        if (immunityMaterials[i][j] != originalMaterials[i][j])
                            Destroy(immunityMaterials[i][j]);
            if (roomMusic) roomMusic.pitch = roomPitch;
            Destroy(hornMesh); Destroy(rageInk); Destroy(kingInk); Destroy(hornInk); Destroy(royalHornInk);
            Destroy(warningInk); Destroy(emberInk);
            Destroy(normalEye);
            Destroy(redEye);
            Destroy(teamEye);
            Destroy(teamWool);
            Destroy(wildModelMaterial);
            Destroy(teamModelMaterial);
            Destroy(mintHalo);
            Destroy(haloMaterial);
            Destroy(chaseModelMaterial);
            Destroy(catchSound);
            Destroy(hitSound);
            if (contactFlash) Destroy(contactFlash.gameObject);
            if (catchRing) Destroy(catchRing);
            if (feedbackGlint) Destroy(feedbackGlint);
            if (moteAtlas) Destroy(moteAtlas);
            if (hitRays) Destroy(hitRays);
        }
    }
}



