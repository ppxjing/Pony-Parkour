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
        [SerializeField] private Transform forestPond;
        public const int IslandWolfType = 1735102201;
        private NavMeshDataInstance wolfNavigation;
        private int PursuitType => wolfNavigation.valid ? IslandWolfType : sheepPrefab.agentTypeID;
        [SerializeField] private Transform forestGrove;
        internal bool ForestActive => forestPond != null;
        internal Bounds PastureBounds => roomBounds;
        [SerializeField] private Transform islandShore;
        [SerializeField, Range(14f, 34f)] private float grazingRadius = 20f;
        internal Transform IslandShore => islandShore;
        private const float AlertDistance = GameBalance.AlertDistance;
        private const int EarlyFlockLimit = GameBalance.EarlyFlockLimit;
        private bool EarlyFlock => ForestActive && Round.SheepCount < EarlyFlockLimit;
        private const float EscapeHopChance = GameBalance.EscapeHopChance;
        private const int ForwardHopsPerSideHop = GameBalance.ForwardHopsPerSideHop;
        private int forwardHopCredit;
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
            public bool Shaking, Follows, MustSeparate, BubbleBouncing;
            public bool RestingOutside, NightWhite, NaturalNightWhite;
            public bool SkyMoving;
            public bool SkyHop;
            public bool SkyCharger;
            public float Size = 1;
            // Keep contact size independent from the animated silhouette.
            public float PreyScaleBonus;
            public float VisualSize = 1f;
#if UNITY_EDITOR
            public SheepArena LabArena;
#endif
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
#if UNITY_EDITOR
                if (LabArena != null) next *= LabArena.LabSheepSize;
#endif
                if (next == VisualSize) return;
                // Preserve the pose of sheep temporarily animated by gifts instead of AnimateSheep.
                Visual.localScale *= next / VisualSize;
                VisualSize = next;
                if (Dressed) Halo.localScale = Vector3.one * next;
            }
            public TrailRenderer Trail;
            public Vector3 TrailOrigin;
            public float NextPathUpdate, RecoverUntil;
            public float PathPhase;
            public bool CloseAttacker, Pursuing;
            public Vector3 ChaseSample;
            public float ChaseSampleTime, BlockedUntil;
            public Vector3 LastFleePosition;
            public float FleeStallTime;
            public bool WasFleeing;
            public Vector3 StraightRun;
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
            public bool MagnetPull;
            public TrailRenderer MagnetWake;
            public LineRenderer MagnetLink;
            public Animator Animator;
            public int AnimState;
            public bool HammerReserved, StarReserved;
            public int BlasterHits;
            public float BlasterDamageAge;
            public float HammerUntil, StarUntil, NextStarTrail;
            public float LostSince = -1f;
        }

        private readonly List<Sheep> flock = new List<Sheep>();
        private Vector3[] spacingPositions = new Vector3[FieldSheepCount];
        private Vector3[] spacingOffsets = new Vector3[FieldSheepCount];
        private bool[] spacingActive = new bool[FieldSheepCount];
        private int[] spacingNext = new int[FieldSheepCount];
        // Wrap cells every 64 m. Aliases are rejected by the 2 m distance check.
        // The nine adjacent cells always use distinct buckets.
        private static int SpacingBucket(int x, int z) => ((x & 31) << 5) | (z & 31);
        private readonly int[] spacingHeads = new int[32 * 32];
        private int pathSequence;
        private int followers;
        private static readonly float[] FleeAngles = { 0f, 35f, -35f, 70f, -70f, 105f, -105f };
        private NavMeshPath escapePath;
        private static readonly float[] CornerEscapeAngles = { 70f, -70f, 105f, -105f, 145f, -145f, 0f, 35f, -35f };
        private int escapeChecksRemaining;
        private const float WhiteSheepSpeedScale = GameBalance.WhiteSheepSpeedScale;
        private float SheepSpeed => Mathf.Max(0f, player.MoveSpeed * .92f);
        private float RoamingJumpSpeed => Mathf.Max(0f, player.MoveSpeed - .01f * player.ArenaSpeedScale);
        [Tooltip("Fleeing (near the player) run speed as a fraction of the player's full running speed.")]
        [SerializeField, Range(.5f, 1f)] private float runSpeedOfPlayerSprint = .9f;
        // Reference pace for animation. Roaming uses a fraction of this speed.
        private float SheepWalkSpeed => player.MoveSpeed;
        private float SheepRunSpeed => Mathf.Max(SheepWalkSpeed, player.SprintSpeed * runSpeedOfPlayerSprint);
        private static readonly float[] JumpAngles = { 0f, 25f, -25f };
        private int jumpChecksRemaining;
        private int spawnSector;
        private int selectedCloseLimit;
        private const int PackLimit = 50;
        private const float WakeRange = 24f, SleepRange = 30f;
        private const float CarrySeconds = 2.6f, WolfReturnSeconds = 5f;
        private float BiteReach => wolfAvoidanceRadius * 2.25f;
        private const int CandidateLimit = PackLimit;
        private readonly Sheep[] attackers = new Sheep[CandidateLimit];
        private readonly float[] attackDistances = new float[CandidateLimit];
        private NavMeshPath pursuitPath;
        private float nextAttackSelection, rescueUntil, starGuardUntil;
        private bool rescueWasActive;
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
        private int flockGiftSequence;
        private Vector3 skyChargeTarget;
        private const float SkyChargeSeconds = .65f;

        private Vector3 previousPlayerFeet;
        private Polarity previousSide;
        internal float WorldFlipAge { get; private set; } = 2f;
        private const float RoleScaleSeconds = .65f;
        private float preyScaleProgress, preyScaleWeight;
        private Quaternion playerFacing;
        private ThirdPersonOrbitCamera orbit;
        private Camera view;
        private readonly Plane[] spawnViewPlanes = new Plane[6];
        [SerializeField, Range(30f,110f)] private float baseFov = 70f;
        private float BaseFov => baseFov;
        private GiftAudioMix feedbackAudio;
        internal void ApplyAudioSettings()
        {
            feedbackAudio?.ApplySettings();
            if (dryerSound) dryerSound.volume = .55f * HunterOrPrey.HunterSettings.Effects;
        }
        internal event System.Action<int, int> GiftStarted;
        internal void GiftCue(int slot) => feedbackAudio.Cue(slot, DiscoPlaying);
        private AudioClip catchSound, hitSound, biteSound;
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
            if (islandShore)
            {
                var data = Resources.Load<NavMeshData>("IslandWolfNavigation");
                if (data) wolfNavigation = NavMesh.AddNavMeshData(data);
                else Debug.LogError("Missing IslandWolfNavigation. Run IslandWolfBake.Run.");
            }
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
            player.ArenaTravelMultiplier = islandShore ? 1.3f : 1f;
            player.transform.localScale *= PlayerBodyScale;
            player.ScaleMovement(BaseArenaScale);
            cameraBaseDistance *= ArenaScale;
            playerCapsule = player.GetComponent<CharacterController>();
            if (islandShore && forestGrove)
            {
                // Layer exclusions survive controller disable/enable during teleports.
                // TagManager reserves slot 9. An open editor can still have the old,
                // unnamed slot cached until restart, so don't depend on name lookup.
                const int scenery = 9;
                int airWall = LayerMask.NameToLayer("AirWall");
                foreach (var prop in forestGrove.GetComponentsInChildren<Collider>(true))
                {
                    if (prop.isTrigger || prop.gameObject.layer == airWall || prop.transform.IsChildOf(islandShore)) continue;
                    prop.gameObject.layer = scenery;
                }
                playerCapsule.excludeLayers |= 1 << scenery;
                flockCollisionMask &= ~(1 << scenery);
            }
            movementInput = player.GetComponent<PlayerInputReader>();
            orbit = player.transform.root.GetComponentInChildren<ThirdPersonOrbitCamera>(true);
            if (orbit != null)
            {
                orbit.ScaleCollisionProbe(ArenaScale);
                orbit.DirectLook = false;
                orbit.DistanceOverride = cameraBaseDistance;
                view = orbit.GetComponent<Camera>();
                view.fieldOfView = BaseFov;
                view.gameObject.AddComponent<ToyDashColorGrade>();
            }
            SealFloorGaps();
            LoadTheme();
            LoadChristmas();
            if (orbit && arenaFloor) orbit.ConfigureRoomSightline(arenaFloor, forestGrove);

            // Sprint trail: colourful glow from the feet instead of behind the waist.
            player.SprintEffectOffset = new Vector3(0f, .06f, -.15f);

            Shader standard = Shader.Find("Standard");
            normalEye = new Material(standard) { color = new Color(.12f, .07f, .06f) };
            redEye = new Material(standard) { color = Color.red };
            redEye.EnableKeyword("_EMISSION");
            redEye.SetColor("_EmissionColor", new Color(1.5f, .02f, .02f));
            // Earthshaker loads its prefab on demand.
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
        private readonly List<AudioClip> nightTracks = new List<AudioClip>();
        private AudioClip dayTrack;
        private int dayResumeSample;
        private readonly List<AudioClip> remainingTracks = new List<AudioClip>();
        private readonly System.Random musicRandom = new System.Random();
        private static string lastNightOpening;
        private float roomPitch;

        private void PlayDayMusic(int sample)
        {
            roomMusic.clip = dayTrack;
            roomMusic.loop = true;
            roomMusic.timeSamples = sample;
            roomMusic.Play();
        }

        private void SelectRoomMusic(bool prey)
        {
            if (!prey || nightTracks.Count == 0)
            {
                if (dayTrack && roomMusic.clip != dayTrack) PlayDayMusic(dayResumeSample);
                return;
            }

            bool opening = roomMusic.clip == dayTrack;
            if (opening)
                dayResumeSample = roomMusic.timeSamples;
            else if (roomMusic.isPlaying || AudioListener.pause)
                return;

            string exclude = null;
            if (opening || remainingTracks.Count == 0)
            {
                remainingTracks.Clear();
                remainingTracks.AddRange(nightTracks);
                exclude = opening ? lastNightOpening : roomMusic.clip.name;
            }

            // Skip one index for this draw only, keeping the track available later.
            int skip = remainingTracks.Count > 1 && exclude != null
                ? remainingTracks.FindIndex(track => track.name == exclude) : -1;
            int index = musicRandom.Next(remainingTracks.Count - (skip >= 0 ? 1 : 0));
            if (skip >= 0 && index >= skip) index++;
            if (opening) lastNightOpening = remainingTracks[index].name;
            roomMusic.loop = false;
            roomMusic.clip = remainingTracks[index];
            remainingTracks.RemoveAt(index);
            roomMusic.timeSamples = 0;
            roomMusic.Play();
        }

        private void LoadTracks(List<AudioClip> tracks, params string[] names)
        {
            foreach (string name in names)
            {
                var track = Resources.Load<AudioClip>("Audio/BGM/" + name);
                if (track) tracks.Add(track);
                else Debug.LogWarning("Missing BGM: " + name, this);
            }
        }

        SleepingQuilt quilt;

        private void Start()
        {
            quilt = SleepingQuilt.Install(player, Round, this);
            BuildClaw();
            if (roomMusic)
            {
                roomPitch = roomMusic.pitch;
                dayTrack = roomMusic.clip;
                LoadTracks(nightTracks, "Simulacra", "FiveArmies", "TheEscalation", "ClashDefiant");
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
                var body=ponyRenderers[i];
                var slots=body.sharedMaterials;
                originalMaterials[i] = slots;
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

        internal int UnlockedOutfit { get; private set; }

        public bool StartRound(int startingBalance)
        {
            if (!Round.TryStart(startingBalance, HunterOrPrey.HunterSettings.Difficulty))
                return false;
            Round.SetTimedNight(HunterOrPrey.HunterSettings.TimedNight);
            forwardHopCredit = 0;
            if (roomMusic && dayTrack) PlayDayMusic(0);
            UnlockedOutfit = 0;

            foreach (Sheep sheep in flock)
            {
                sheep.Agent.gameObject.SetActive(false);
                Destroy(sheep.Agent.gameObject);
            }

            ResetKing();
            ResetToyStation();
            ResetRollingFlock();
            ResetActionGifts(resetCounts: false);
            ResetProtectionBubble(keepWaiting: true);
            ResetSpectacleGifts(clearQueue: false);
            ResetNamedSheep(clearQueue: false);
            HideFollowerFeedback();
            seenPurifications = LastDamage = 0;
            RestoreCatchVisuals();
            lift = default;
            ClearCommentDrops();
            flock.Clear();
            followers = 0;
            spawnSector = 0;
            openingGrazing = islandShore;
            nextGrazingCheck = 0;
            escapeHeading = Vector3.zero;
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
            if (Round.Status != RoundStatus.Paused && Time.deltaTime > 0) RestoreBallBonk();
            RestoreCreator();
            TickArena();
            TickNightHowl();
            if (Round.Status == RoundStatus.Paused || SheepHud.CinematicPlaying || Time.deltaTime <= 0)
                MuteStorm(true);
            else if (Round.Status != RoundStatus.Playing || Round.Side != Polarity.Chase)
                EndStorm();
            UpdateRollingFlock();
            TickCreator();
            // Creator can reposition both the camera and the flock this frame.
            FrameDryer();
            PoseBallDrops();
            SyncChristmasLambs();
            SyncChristmasRibbon();
            SyncWolves();
            DrawBonkOutline();
            PositionLikeChest();
            ShowBallBonk();
            DrawGiftPortraits(bananas: true);
        }

        private void TickArena()
        {
            if (SheepHud.CinematicPlaying) return;
#if UNITY_EDITOR || TOYDASH_GIFT_TEST
            // Zero delta time alone would still allow spawning, contacts and gift emissions.
            if (SheepHud.GiftPanelOpen) { feedbackAudio.Tick(true,false,0); PauseVacuumAudio(true); PauseDisco(true); return; }
#endif
            feedbackAudio.Tick(Round.Status == RoundStatus.Paused, DiscoPlaying, Time.unscaledDeltaTime);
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
                if (Round.Status != RoundStatus.Paused) HideWaterGun();
                if (Round.Status != RoundStatus.Paused) StopFlockPose();
                return;
            }

            if (toySeated && (autoEnterClaw || disco || dryerModel || TryGetBlasterState(out _, out _)))
                LeaveToyStation();
            TickSpringShoes();
            TickTrail(Time.deltaTime);
            TickGain(Time.deltaTime);
            if (!dryerModel && !usingClaw) TickVacuum();
            TickParcels();
            if (!dryerModel) TickClaw();
            if (Round.Status != RoundStatus.Playing) { RefreshMovement(); return; }
            TickDisco();
            Round.Tick(Time.deltaTime, SettlementBlocked, holdPhaseClock: DiscoPlaying);
            // Only this Playing -> Cleared transition counts, before any result UI or replay.
            if (Round.Status == RoundStatus.Cleared)
                UnlockedOutfit = HunterOrPrey.HunterSettings.RecordOutfitWin();
            if (Round.IsComplete) { RefreshMovement(); return; }
            TickSpectacleGifts(player.FootPosition);

            if (seenPurifications != Round.Purifications)
            {
                seenPurifications = Round.Purifications;
                followers = 0;
                foreach (var animal in flock)
                {
                    animal.NightWhite = false;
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
            if (Round.SwitchRemaining > 0)
            {
                float elapsed = 1 - Round.SwitchRemaining / SheepRound.WarningSeconds;
                preyScaleProgress = Round.Side == Polarity.Chase ? 1 - elapsed : elapsed;
            }
            preyScaleWeight = Mathf.SmoothStep(0f, 1f, preyScaleProgress);
            if (!view) view = Camera.main;
            if (view) GeometryUtility.CalculateFrustumPlanes(view, spawnViewPlanes);
            bool hunting = Round.Side == Polarity.Chase;
            int visitors = CountRainVisitors();
            int whites = 0;
            if (hunting)
            {
                int natural = 0;
                foreach (var animal in flock)
                {
                    if (!animal.NightWhite) continue;
                    whites++;
                    if (animal.NaturalNightWhite) natural++;
                }
                // Flock growth or a paused difficulty change can lower the target.
                if (natural > NightWhiteCount)
                {
                    int before = flock.Count;
                    TrimFlock(before - (natural - NightWhiteCount), false, nightOnly: true);
                    whites -= before - flock.Count;
                }
            }
            int nightLimit = Round.ChaseCapacity + visitors + whites;
            if (hunting && flock.Count > nightLimit)
                TrimChaseFlock(nightLimit);
            // Only trim on a population change. Extra sheep from comments can stay.
            if (hunting) previousDayPopulation = 0;
            else if (ForestActive && previousDayPopulation != DayPopulation)
            {
                if (WildCount > DayPopulation + visitors)
                    TrimFlock(DayPopulation + visitors, followersOnly: false, wildOnly: true);
                if (WildCount <= DayPopulation + visitors) previousDayPopulation = DayPopulation;
            }
            if (islandShore && !burntField) UpdateGrazing(player.FootPosition, LocalGrazing, hunting, whites);
            int needed = hunting ? nightLimit - flock.Count : DayPopulation + visitors - WildCount;
            if (burntField)
                needed = hunting ? RumblingConfig.WolfSurvivors + whites + visitors - flock.Count
                    : RumblingConfig.WhiteSurvivors + visitors - WildCount;
            for (int i = 0; i < Mathf.Min(needed, 8); i++)
                SpawnSheep();
            if (hunting)
                for (int i = 0; i < Mathf.Min((burntField ? RumblingConfig.WhiteSurvivors : NightWhiteCount) - whites, 4); i++)
                    SpawnSheep(true);

            TickCommentDrops();
            if (wolfNavigation.valid)
                foreach (var animal in flock)
                    SyncIslandNavigation(animal, hunting && !animal.NightWhite);
            FocusComment(commentDrops.Exists(d => d.Bonk) && CanBonk);
            TickHairDryer(Time.deltaTime);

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
            bool catchPhase = disco ? encore : !chasing;
            TickFlockPose(feet + Vector3.up * springLift, capsuleHeight);
            bool cloneTargetsChanged = RefreshPreyClones(chasing);
            jumpChecksRemaining = 3;
            escapeChecksRemaining = 3;
            bool frozen = ParcelFreezesFlock || Round.SwitchRemaining > 0;
            bool fleeTrain = chasing && trainRunning;
            if (fleeTrain && king != null && phase != Ram.Follow) FinishDash(true);
            if (flipped)
            {
                foreach (var animal in flock)
                {
                    animal.RecoverUntil = 0;
                    animal.CloseAttacker = animal.Pursuing = animal.Roaming = false;
                    animal.BlockedUntil = 0;
                }
            }
            if (chasing || flipped) UpdateLargeWolves(feet);
            bool rescueActive = RescueActive();
            if (rescueWasActive && !rescueActive) rescueUntil = actionTime + 2f;
            rescueWasActive = rescueActive;
            bool newSkyGift = flockGiftSequence != Round.FlockGiftSequence;
            if (chasing && !creatorActive && !toySeated && !fleeTrain && !disco && !frozen &&
                (flipped || newSkyGift || cloneTargetsChanged || selectedCloseLimit != Round.CloseWolfLimit || actionTime >= nextAttackSelection))
                SelectAttackers(feet);
            if (newSkyGift)
            {
                flockGiftSequence = Round.FlockGiftSequence;
                skyChargeTarget = feet;
                foreach (var s in flock)
                    s.SkyCharger = Round.RenewalSide == Polarity.Chase && chasing && s.CloseAttacker && (s.Agent.transform.position-feet).sqrMagnitude <= 49f;
            }
            if (!chasing || disco || trainRunning || RocketViewActive || VacuumActive || toySeated)
                EndStorm();
            else
                TickStorm(feet, creatorActive || frozen || rescueActive || actionTime < rescueUntil || shockwaveGrace > 0);
            for (int i = 0; i < flock.Count && Round.Status == RoundStatus.Playing; i++)
            {
                Sheep sheep = flock[i];
                bool wolf = chasing && !sheep.NightWhite;
                Vector3 previousRun = sheep.StraightRun;
                if (sheep.JumpDuration <= 0 || wolf) sheep.StraightRun = Vector3.zero;
                bool canCatch = catchPhase || (sheep.NightWhite && !disco);
                if (sheep.RestingOutside && !sheep.ParcelFrozen)
                {
                    if (TryVacuum(sheep,sheep.Agent.transform.position)) i--;
                    continue;
                }
                if (sheep.SkyHop)
                {
                    sheep.Visual.localPosition = Vector3.zero;
                    sheep.SkyHop = false;
                }
                bool held = frozen || (creatorActive && creatorGroup.Contains(sheep));
                SetParcelFrozen(sheep, held);
                if (held)
                {
                    if (Round.SwitchRemaining > 0 && sheep.Trap == null)
                    {
                        sheep.ApplyRoleScale(sheep.NightWhite ? 0f : preyScaleWeight, Time.deltaTime);
                        sheep.Visual.localRotation = Quaternion.Euler(0,0,7 * Mathf.Sin(Time.time * 38 + i));
                        sheep.Shaking = true;
                    }
                    continue;
                }
                if (sheep.Shaking)
                {
                    sheep.Visual.localRotation = Quaternion.identity;
                    sheep.Shaking = false;
                }
                if (sheep.Trap == null) UpdateRageLook(sheep);
                SetFollowerOutfit(sheep, sheep.Follows && (!chasing || encore));
                float spacing = sheep.Dressed ? WildRadius * FollowerScale :
                    wolf && sheep != king ? wolfAvoidanceRadius : WildRadius;
                if (!Mathf.Approximately(sheep.Agent.radius, spacing))
                    sheep.Agent.radius = spacing;
                sheep.ApplyRoleScale(sheep.NightWhite ? 0f : preyScaleWeight, Time.deltaTime);
                UpdatePreyHorns(sheep);
                if (sheep.Trap != null) continue;
                UpdatePursuitJump(sheep);
                if (sheep.MagnetPull) continue;
                if (sheep.BubbleBouncing)
                {
                    AnimateSheep(sheep, wolf, feet);
                    sheep.PreviousPosition = sheep.Agent.transform.position;
                    continue;
                }
                Vector3 sheepPosition = sheep.Agent.transform.position;
                if (TryVacuum(sheep,sheepPosition)) { i--; continue; }
                if (usingClaw && !driftingFlock.ContainsKey(sheep))
                {
                    var threat = aimPoint;
                    RunFromAim(sheep, sheepPosition, threat, false);
                    AnimateSheep(sheep, true, threat);
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                Vector3 offset = sheepPosition - feet;
                bool follows = sheep.Follows;
                ApplySheepAppearance(sheep, follows && !wolf, wolf && !disco);

                if (sheep.MustSeparate && !IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius))
                    sheep.MustSeparate = false;
                if (wolf && player.StarBoostActive && sheep != king && !disco &&
                    !driftingFlock.ContainsKey(sheep) && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink &&
                    IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius))
                {
                    Vector3 away = Vector3.ProjectOnPlane(offset, Vector3.up);
                    BounceSheep(sheep, sheepPosition, away.sqrMagnitude > .001f ? away.normalized : player.transform.forward);
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                bool eligible = !canCatch
                    ? !fleeTrain && actionTime >= starGuardUntil && preyClonePositions.Count == 0 && !disco && shieldSeconds <= 0 && shockwaveGrace <= 0f && Round.WolfBitesOpen && player.CanReceiveRacerImpact && Round.ImmunityRemaining <= 0 && (sheep == king ? phase == Ram.Dash : sheep.CloseAttacker && actionTime >= sheep.RecoverUntil && !InEscapeLane(offset, escapeHeading, radius, Round.EscapeLaneRelief))
                    : !follows && !sheep.MustSeparate;
                eligible &= !creatorActive;
                bool touching = !vacuumRoot && eligible && (IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius) ||
                    TouchesBall(sheepPosition, canCatch, wolfBite: wolf && !canCatch));
                bool magnetCatch = !vacuumRoot && eligible && !touching && !wolf && Time.time < magnetUntil &&
                    IsInMagnetRange(sheepPosition, sheep.Size);
                if (touching || magnetCatch)
                {
                    int beforeHit = Round.SheepCount;
                    if (!canCatch && Round.TryTakeHit(sheep == king || sheep.LargeWolf ? GameBalance.LargeWolfDamage : GameBalance.WolfDamage, out bool launch))
                    {
                        sheep.WolfImpact = .36f;
                        Vector3 toward = Vector3.ProjectOnPlane(feet - sheepPosition, Vector3.up);
                        if (toward.sqrMagnitude > .001f) sheep.Visual.forward = toward.normalized;
                        if (launch)
                        {
                            if (beforeHit > 0 && !ForestActive && !player.Swimming && TryFlockEscape(feet, capsuleHeight, capsuleRadius,
                                toward.sqrMagnitude > .001f ? toward.normalized : Vector3.forward, out var escape))
                                player.TryReceiveSheepImpact(escape, .25f, .8f);
                            else
                            {
                                var away = toward.sqrMagnitude > .001f ? toward.normalized : -player.transform.forward;
                                player.TryReceiveSheepImpact(away * 8f + Vector3.up * 8f, .3f, .8f);
                            }
                        }
                        LastDamage = beforeHit - Round.SheepCount;
                        recentHits = Mathf.Min(4, recentHits + 1.35f);
                        ShowWolfBite(sheepPosition);
                        sheep.StoleSheep = LastDamage > 0;
                        sheep.RecoverUntil = actionTime + WolfReturnSeconds;
                        sheep.CloseAttacker = sheep.Pursuing = sheep.SkyMoving = sheep.SkyCharger = false;
                        nextAttackSelection = 0;
                        RetreatWithSheep(sheep, feet);
                        sheep.NextPathUpdate = 0;
                        sheep.PreviousPosition = sheepPosition;
                        continue;
                    }
                    else if (canCatch && !follows && Round.TryCatch(encore || sheep.NightWhite))
                    {
                        SpawnCatchPop(sheep, amountOnly: true);
                        ShowFlockCatch(sheepPosition);
                        PlayCatchSound();
                        RemoveGiftSheep(sheep);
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
                // Drive the burst directly on the NavMesh, avoiding hundreds of simultaneous path requests.
                if (!creatorActive && actionTime < sheep.CreatorRunUntil && !follows && !fleeTrain &&
                    !vacuumRoot && !toySeated && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink &&
                    sheep.JumpDuration <= 0 && !sheep.Agent.isStopped)
                {
                    sheep.Agent.velocity = sheep.CreatorRun * SheepRunSpeed;
                    sheep.NextPathUpdate = Time.time;
                    AnimateSheep(sheep, wolf, feet);
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                Vector3 danger = feet;
                bool dodgeBall = canCatch && !wolf && !follows && HasContactBall &&
                    TryBallThreat(sheepPosition, feet, out danger);
                if ((!dodgeBall || EarlyFlock) && canCatch && !wolf && !follows && !creatorActive && !fleeTrain && !toySeated && !vacuumRoot &&
                    sheep != king && sheep.JumpDuration <= 0 && sheep.Agent.isOnNavMesh &&
                    !sheep.Agent.isOnOffMeshLink && !sheep.Agent.isStopped &&
                    RunStraightWhenClose(sheep, sheepPosition - danger, previousRun))
                {
                    AnimateSheep(sheep, false, feet);
                    sheep.PreviousPosition = sheepPosition;
                    continue;
                }
                bool skyMove = chasing && !creatorActive && !disco && !fleeTrain && !toySeated && !vacuumRoot &&
                    sheep != king && !follows && !sheep.MustSeparate && sheep.JumpDuration <= 0 &&
                    Round.FlockGiftAge < SkyChargeSeconds && sheep.SkyCharger &&
                    sheep.CloseAttacker && actionTime >= sheep.RecoverUntil && preyClonePositions.Count == 0;
                bool changeRoute = skyMove != sheep.SkyMoving || (newSkyGift && skyMove);
                sheep.SkyMoving = skyMove;
                if ((sheep != king || phase == Ram.Follow) && (changeRoute || flipped || cloneTargetsChanged || Time.time >= sheep.NextPathUpdate))
                {
                    // Keep a stable slot even after synchronized resets or a slow frame.
                    float interval = wolf
                        ? (sheep.CloseAttacker ? .08f : offset.sqrMagnitude < 100f ? .15f : .25f)
                        : follows ? .12f : .25f;
                    if (sheep.FromCreator && !follows && !sheep.Pursuing && !sheep.Boosted &&
                        !dodgeBall && offset.sqrMagnitude > 144f && offset.sqrMagnitude > AlertDistance * AlertDistance)
                        interval = .5f;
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
                    else UpdateSheepPath(sheep, sheepPosition, danger, followTarget, wolf, leaderPadding, dodgeBall);
                }

                AnimateSheep(sheep, wolf, feet);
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
            if (catchPhase && followers > MaxFollowers)
                TrimFlock(MaxFollowers, followersOnly: true);
            RefreshFollowerOrder();
            if (!frozen && !disco && flockFlight <= 0) SeparateGroundedSheep();
            UpdateConversation(feet);
            TickCatchLift();
            previousPlayerFeet = feet;

            if (view != null && !usingClaw)
            {
                float hitPulse = Mathf.Clamp01(1f - (Time.time - FeedbackTime) / .22f);
                float fov = BaseFov;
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
            bool night = Round.Side == Polarity.Chase;
            float minimum = night ? wolfAvoidanceRadius * 2f : (animatedSheepModel != null ? .66f : .65f) * WhiteScale;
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
                spacingActive[i] = !sheep.ParcelFrozen && !sheep.RestingOutside && sheep.Trap == null && sheep.JumpDuration <= 0f && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink;
                if (!spacingActive[i]) continue;
                spacingPositions[i] = sheep.Agent.transform.position;
                spacingOffsets[i] = Vector3.zero;
            }

            // Each cell spans the old 2 m cutoff. Insert after querying so every
            // pair is processed once, with the original index order for exact overlaps.
            System.Array.Fill(spacingHeads, -1);
            for (int j = 0; j < count; j++)
            {
                if (!spacingActive[j]) continue;
                int x = Mathf.FloorToInt(spacingPositions[j].x * .5f);
                int z = Mathf.FloorToInt(spacingPositions[j].z * .5f);
                int bucket = SpacingBucket(x, z);
                spacingNext[j] = spacingHeads[bucket];
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    int head = spacingHeads[SpacingBucket(x + dx, z + dz)];
                    for (int i = head; i >= 0; i = spacingNext[i])
                    {
                        Vector3 offset = spacingPositions[i] - spacingPositions[j];
                        if (Mathf.Abs(offset.y) >= .45f)
                            continue;
                        offset.y = 0f;
                        float distanceSquared = offset.sqrMagnitude;
                        if (distanceSquared >= 4f) continue;
                        float separation = minimum + FollowerPadding(flock[i]) + FollowerPadding(flock[j]);
                        if (distanceSquared >= separation * separation)
                            continue;

                        float distance = offset.magnitude;
                        Vector3 direction = distance > .001f ? offset / distance :
                            ((i + j) % 2 == 0 ? Vector3.right : Vector3.forward);
                        Vector3 correction = direction * ((separation - distance) * .5f);
                        spacingOffsets[i] += correction;
                        spacingOffsets[j] -= correction;
                    }
                }
                spacingHeads[bucket] = j;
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
                if (spacingActive[i] && flock[i].StraightRun == Vector3.zero &&
                    spacingOffsets[i].sqrMagnitude > .000001f && (!night || flock[i].Pursuing))
                    flock[i].Agent.Move(Vector3.ClampMagnitude(spacingOffsets[i], night ? .55f * Time.deltaTime : .2f));
            }
        }

        private readonly List<(Sheep animal, float distance)> surplus = new();

        private void TrimChaseFlock(int limit) => TrimFlock(limit, followersOnly: false);

        private void TrimFlock(int limit, bool followersOnly, bool wildOnly = false, bool nightOnly = false)
        {
            // Retain nearby sheep and active gifts. Retry protected sheep after the effect ends.
            var feet = player.FootPosition;
            foreach (var sheep in flock)
            {
                if (marchFrame && sheep.LargeWolf) continue;
                if (sheep.NightWhite != nightOnly || (wildOnly && !CanGraze(sheep))) continue;
                if (nightOnly && (!sheep.NaturalNightWhite || !CanGraze(sheep) || sheep.ParcelFrozen)) continue;
                if (sheep.Boosted || (!followersOnly && sheep.FromCreator) || (followersOnly && !sheep.Follows))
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
                if ((followersOnly ? followers : wildOnly ? WildCount : flock.Count) <= limit) break;
                RemoveGiftSheep(entry.animal);
            }
            surplus.Clear();
        }

        private long queuedAnimals;
        private sealed class CommentDrop
        {
            public float Height;
            public Sheep Animal;
            public Vector3 Ground;
            public float Age;
            public Collider[] Colliders;
            public bool Bonk;
            public bool OnBall;
            public float BallRadius;
            public int Side;
            public Vector3 Launch;
        }
        private readonly List<CommentDrop> commentDrops = new();

        internal bool QueueCommentAnimals(int count)
        {
            if (Round.Status != RoundStatus.Playing || count < 1) return false;
            queuedAnimals += count;
            pendingBonk = true;
            return true;
        }

        private void ClearCommentDrops()
        {
            queuedAnimals = 0;
            ResetCommentBonks();
            foreach (var drop in commentDrops)
                if (drop.Animal.Agent) Destroy(drop.Animal.Agent.gameObject);
            commentDrops.Clear();
        }

        private bool SafeDrop(Vector3 ground, float height)
        {
            Vector3 flat = Vector3.ProjectOnPlane(ground - player.FootPosition, Vector3.up);
            if (flat.sqrMagnitude < 4f) return false;
            if (ball && ball.gameObject.activeSelf &&
                Vector3.ProjectOnPlane(ground - flockCenter, Vector3.up).magnitude < radius + 1.25f) return false;
            Vector3 top = ground + Vector3.up * (height + 1.1f);
            Vector3 low = ground + Vector3.up * .18f;
            for (int i = 0; i < 2; i++)
            {
                var point = i == 0 ? low : top;
                Vector3 p = view.WorldToViewportPoint(point);
                if (p.z < view.nearClipPlane || p.z > view.farClipPlane ||
                    p.x < .12f || p.x > .88f || p.y < .1f || p.y > .94f ||
                    Physics.Linecast(view.transform.position, point, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) return false;
            }
            return !Physics.Linecast(low, top, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void CommentSparkles(Vector3 position, bool landed)
        {
            var spark = new ParticleSystem.EmitParams
            {
                position = position + Vector3.up * (landed ? .18f : .32f),
                startColor = Round.Side == Polarity.Chase ? new Color(1f, .47f, .16f) : new Color(1f, .89f, .24f),
                startLifetime = landed ? .52f : .35f,
                startSize = landed ? .19f : .15f
            };
            int count = landed ? 14 : 3;
            for (int j = 0; j < count; j++)
            {
                float angle = j * (2f * Mathf.PI / count) + Time.time * 8f;
                spark.velocity = new Vector3(Mathf.Cos(angle), landed ? .8f : .25f, Mathf.Sin(angle))
                    * (landed ? 2f : 1.35f);
                feedbackBurst.Emit(spark, 1);
            }
        }

        private void TickCommentDrops()
        {
            if (!view || Time.deltaTime <= 0) return;
            TickBonkStars();
            for (int i = commentDrops.Count - 1; i >= 0; --i)
            {
                var drop = commentDrops[i];
                var animal = drop.Animal;
                var agent = animal.Agent;
                drop.Age += Time.deltaTime;
                float t = drop.OnBall ? BallFlight(drop.Age) :
                    Mathf.Clamp01((drop.Age - (drop.Bonk ? BonkRelease : 0f)) / .56f);
                float y = drop.Height * (1f - t*t);
                if ((!drop.Bonk || t >= 1f) && !SafeDrop(drop.Ground, y))
                {
                    Destroy(agent.gameObject);
                    commentDrops.RemoveAt(i);
                    queuedAnimals++;
                    continue;
                }
                if (drop.OnBall && t < 1f) continue; // Pose after the rolling ball has moved.
                if (drop.Bonk) PoseCommentDrop(drop, t);
                else agent.transform.position = drop.Ground + Vector3.up * y;
                if (t < 1f && (!drop.Bonk || t > 0 || drop.Age < BonkHit) &&
                    Mathf.FloorToInt(drop.Age * 20f) != Mathf.FloorToInt((drop.Age - Time.deltaTime) * 20f))
                    CommentSparkles(agent.transform.position, false);
                if (t < 1f) continue;
                agent.enabled = true;
                commentDrops.RemoveAt(i);
                if (!agent.isOnNavMesh)
                {
                    Destroy(agent.gameObject);
                    queuedAnimals++;
                    continue;
                }
                foreach (var c in drop.Colliders) if (c) c.enabled = true;
                if (drop.Bonk && animal.Model) animal.Model.SetPropertyBlock(null);
                // Resolve the catchable role at landing, including a phase change in flight.
                animal.NightWhite = Round.Side == Polarity.Chase;
                flock.Add(animal);
                CommentSparkles(drop.Ground, true);
            }
            if (queuedAnimals == 0 || commentDrops.Count >= 8) return;
            bool bonk = pendingBonk && CanBonk;
            bool onBall = CanBonk && WorldGiftScale > 1f;
            if (onBall && actionTime < nextBonk) return;
            if (bonk && actionTime < nextBonk)
            {
                if (queuedAnimals == 1) return;
                bonk = false;
            }
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            for (int attempt = 0; attempt < 24; attempt++)
            {
                // Prefer the foreground beside the shepherd, then search the full safe area.
                bool near = attempt < 12;
                float x = !near ? Random.Range(.16f, .84f) :
                    onBall ? Random.Range(.19f, .29f) : Random.Range(.25f, .42f);
                if (near && attempt % 2 == 0) x = 1f - x;
                var ray = view.ViewportPointToRay(new Vector3(x, near ? Random.Range(.29f, .46f) : Random.Range(.16f, .58f), 0));
                if (!Physics.Raycast(ray, out var hit, 35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .7f || !NavMesh.SamplePosition(hit.point, out var nav, .5f, filter)) continue;
                var ground = nav.position;
                float height = 2.6f;
                while (height > 1.2f && view.WorldToViewportPoint(ground + Vector3.up * (height + 1.1f)).y > .94f)
                    height -= .4f;
                if (OnStationTop(ground) || !SafeDrop(ground, height) ||
                    commentDrops.Exists(d => (d.Ground-ground).sqrMagnitude < 1f)) continue;
                var animal = CreateSheep(ground, register: false, nightWhite: true);
                var agent = animal.Agent;
                agent.enabled = false;
                var colliders = System.Array.FindAll(agent.GetComponentsInChildren<Collider>(), c => c.enabled);
                foreach (var c in colliders) c.enabled = false;
                agent.transform.position = ground + Vector3.up * height;
                var drop = new CommentDrop { Animal = animal, Ground = ground, Height = height, Colliders = colliders };
                drop.OnBall = onBall;
                if (bonk || onBall) BeginCommentBonk(drop);
                commentDrops.Add(drop);
                queuedAnimals--;
                if (queuedAnimals == 0) pendingBonk = false;
                break;
            }
        }

        private static float DistanceOnGround(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x*x + z*z;
        }

        private bool LocalGrazing => islandShore && (Round.Side == Polarity.Catch || ForestActive) &&
            Round.SwitchRemaining <= 0 && !usingClaw && !disco && !creatorActive &&
            !ParcelFreezesFlock && !vacuumRoot && !RocketViewActive && flockFlight <= 0;

        private bool CanGraze(Sheep s) => !s.Follows && !s.FromCreator && !s.Boosted && !s.NameTag &&
            !s.SkyMoving && !s.BubbleBouncing && !s.MagnetPull && !s.StarReserved &&
            !s.HammerReserved && s.Trap == null && s.JumpDuration <= 0 && s != king &&
            s.Agent.isOnNavMesh && !s.Agent.isOnOffMeshLink && !driftingFlock.ContainsKey(s) &&
            !clawLocks.Contains(s) && s.Visual.gameObject.activeSelf;

        private bool openingGrazing;
        private int grazingCount;
        private float nextGrazingCheck;
        private int previousDayPopulation;
        private int grazingTarget;
        private bool FillNearby => grazingCount < grazingTarget;
        private void UpdateGrazing(Vector3 feet, bool local, bool night, int whites)
        {
            grazingCount = 0;
            // Scale the nearby white flock with the field density. Wolves never graze.
            grazingTarget = night ? Mathf.Max(1, Mathf.RoundToInt((float)NearbyTarget * NightWhiteCount / DayPopulation)) : NearbyTarget;
            bool full = night ? whites >= NightWhiteCount : WildCount >= DayPopulation;
            if (night || !local || full) openingGrazing = false;
            bool refill = local && actionTime >= nextGrazingCheck;
            if (refill) nextGrazingCheck = actionTime + .14f;
            float r2 = grazingRadius * grazingRadius;
            int moved = 0;
            foreach (var s in flock)
            {
                bool graze = local && (!night || s.NightWhite);
                if (!graze && !s.RestingOutside) continue;
                var agent = s.Agent;
                var p = agent.transform.position;
                float d = DistanceOnGround(feet, p);
                bool outside = graze && d > r2 && !s.ParcelFrozen && CanGraze(s);
                if (outside != s.RestingOutside)
                {
                    s.RestingOutside = outside;
                    if (agent.isOnNavMesh && !agent.isOnOffMeshLink && !SheepMovementHeld(s) && !s.ParcelFrozen)
                    {
                        agent.isStopped = outside;
                        if (outside) agent.ResetPath();
                    }
                    s.NextPathUpdate = 0;
                    s.Roaming = s.WasFleeing = s.Teasing = false;
                    s.RestUntil = 0;
                    s.PreviousPosition = p;
                    if (outside)
                    {
                        if (s.Animator) s.Animator.speed = 0;
                        s.Visual.localPosition = Vector3.zero;
                        ApplySheepAppearance(s, false, false);
                    }
                }
                if (graze && d <= r2 && !s.Follows && !s.FromCreator) grazingCount++;
            }
            if (!refill || !full) return;
            // A gift can gather the full island population at the pond. Gradually
            // return the off-camera surplus to the wider island after the show.
            if (grazingCount > grazingTarget + 12)
            {
                foreach (var s in flock)
                {
                    var p = s.Agent.transform.position;
                    if ((night && !s.NightWhite) || s.RestingOutside || !CanGraze(s) || DistanceOnGround(p, feet) < r2 * .35f ||
                        !IsHiddenSpawn(p)) continue;
                    if (!TryChooseRoomSpawn(feet, false, out var far) || DistanceOnGround(far, feet) <= r2) break;
                    if (!s.Agent.Warp(far)) continue;
                    s.PreviousPosition = far;
                    s.NextPathUpdate = 0;
                    if (++moved >= 4) break;
                }
                return;
            }
            if (!FillNearby) return;
            // Reuse off-screen animals. Never move a named sheep, a gift target, or a sheep in view.
            foreach (var s in flock)
            {
                if (!s.RestingOutside || DistanceOnGround(s.Agent.transform.position,feet) < r2*1.45f ||
                    !IsHiddenSpawn(s.Agent.transform.position)) continue;
                if (!TryLocalSite(feet, true, out var point)) break;
                if (!s.Agent.Warp(point)) continue;
                s.PreviousPosition = point;
                s.RestingOutside = false;
                s.Agent.isStopped = false;
                s.NextPathUpdate = 0;
                grazingCount++;
                if (++moved >= 6 || !FillNearby) break;
            }
        }

        private bool TryLocalSite(Vector3 feet, bool refill, out Vector3 position)
        {
            // Use a ring for replacement sheep so they never materialize under the rolling flock.
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            float inner = refill ? grazingRadius * .68f : Mathf.Max(5.5f, radius + 2f);
            for (int i = 0; i < 12; i++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float range = Mathf.Sqrt(Random.Range(inner * inner, grazingRadius * grazingRadius));
                var p = new Vector3(feet.x + Mathf.Cos(angle)*range, roomFloorY.Value, feet.z + Mathf.Sin(angle)*range);
                if (!NavMesh.SamplePosition(p, out var hit, .35f, filter) ||
                    MarchScorched(hit.position) || DistanceOnGround(hit.position, feet) > grazingRadius*grazingRadius ||
                    (!openingGrazing && range < grazingRadius*.85f && !IsHiddenSpawn(hit.position)) ||
                    SpawnClearance(hit.position, feet) < 2.25f) continue;
                position = hit.position;
                return true;
            }
            position = default;
            return false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!islandShore || !player) return;
            UnityEditor.Handles.color = new Color(.45f, 1f, .56f, .85f);
            UnityEditor.Handles.DrawWireDisc(player.transform.position + Vector3.up*.05f, Vector3.up, grazingRadius);
        }
#endif

        private void SpawnSheep(bool nightWhite = false)
        {
            if (!burntField && LocalGrazing && (nightWhite || Round.Side == Polarity.Catch) && FillNearby &&
                TryLocalSite(player.FootPosition, false, out var point))
            {
                CreateSheep(point, nightWhite: nightWhite).NaturalNightWhite = nightWhite;
                grazingCount++;
                return;
            }
            TrySpawnSheep(player.FootPosition, ViewForward(), (spawnSector++ % 4) * 90f, nightWhite);
        }

        private void CacheRoomSpawnSites(NavMeshQueryFilter filter)
        {
            var path = new NavMeshPath();
            if (ForestActive)
            {
                // The open meadow has very large triangles. Sample by area, not by vertex density.
                for (float z = roomBounds.min.z + 1f; z < roomBounds.max.z; z += 2f)
                for (float x = roomBounds.min.x + 1f; x < roomBounds.max.x; x += 2f)
                {
                    var sample = new Vector3(x, roomFloorY.Value, z);
                    if (NavMesh.SamplePosition(sample, out var site, .25f, filter) &&
                        NavMesh.CalculatePath(playerStart, site.position, filter, path) &&
                        path.status == NavMeshPathStatus.PathComplete)
                        groundSpawnSites.Add(site.position);
                }
                return;
            }
            var mesh = NavMesh.CalculateTriangulation();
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
                if (clearance <= best || (ForestActive && !openingGrazing && !IsHiddenSpawn(candidate)))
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
                ProtectionSeconds > 0 || BubbleFlightSeconds > 0 || dryerModel || player.StarBoostActive ||
                actionTime < starGuardUntil || preyClonePositions.Count > 0 || tornadoes.Count > 0)
                return true;
            foreach (var gift in spectacle)
                if (gift.Slot == 9 || gift.Slot == 13) return true;
            return false;
        }

        // Reserve a walkable exit. Prefer steering input over knockback velocity.
        private const int SectorCount = 20;
        private readonly float[] lanePressure = new float[SectorCount];
        private Vector3 escapeHeading;
        private PlayerInputReader movementInput;

        // Use the visible ball radius, including the scene size multiplier.
        private static bool InEscapeLane(Vector3 offset, Vector3 heading, float ballRadius, float relief)
        {
            if (ballRadius <= 1.5f || relief <= 0f) return false;
            float opening = relief * Mathf.InverseLerp(1.5f, 4f, ballRadius);
            // Even a narrow opening must reach beyond the wool.
            float range = Mathf.Lerp(ballRadius + 1f, 10f, opening);
            float distanceSq = offset.x * offset.x + offset.z * offset.z;
            if (distanceSq > range * range) return false;
            float ahead = Vector3.Dot(offset, heading);
            // Widen to 120 degrees at full protection (cos 60 = 0.5).
            float minCos = 1f - .5f * opening;
            return ahead > 0f && ahead * ahead >= minCos * minCos * distanceSq;
        }

        private void YieldEscapeLane(Sheep sheep, Vector3 position, Vector3 offset)
        {
            var agent = sheep.Agent;
            var side = Vector3.Cross(Vector3.up, escapeHeading);
            float lateral = Vector3.Dot(offset, side);
            if (lateral < -.01f || (Mathf.Abs(lateral) <= .01f && sheep.PathPhase < .5f)) side = -side;
            sheep.Roaming = false;
            agent.speed = SheepSpeed;
            agent.autoBraking = false;
            agent.stoppingDistance = .05f;
            // Slide outward, falling back along the wall if the flank is blocked.
            Vector3 target = position + side * 3f - escapeHeading * 1.5f;
            if (agent.Raycast(target, out var edge))
            {
                target = edge.position;
                if (edge.distance < .6f)
                {
                    target = position - escapeHeading * 3f;
                    if (agent.Raycast(target, out edge)) target = edge.position;
                }
            }
            if ((target - position).sqrMagnitude < .04f || !agent.SetDestination(target))
                RestWolf(agent);
        }

        private void PlanPursuit(Vector3 feet)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = PursuitType, areaMask = sheepPrefab.areaMask };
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
                    if (sheep.NightWhite || sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing) continue;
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
        }

        // Keep a stable pursuit group, rotating out blocked agents.
        private void SelectAttackers(Vector3 feet)
        {
            nextAttackSelection = actionTime + .12f;
            int closeLimit = Round.CloseWolfLimit;
            selectedCloseLimit = closeLimit;
            if (preyClonePositions.Count == 0) PlanPursuit(feet);
            int count = 0;
            foreach (var sheep in flock)
            {
                if (sheep.NightWhite || sheep == king || sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing ||
                    actionTime < sheep.RecoverUntil || !sheep.Agent.isOnNavMesh) continue;
                Vector3 delta = sheep.Agent.transform.position - feet;
                float distance = delta.sqrMagnitude;
                if (preyClonePositions.Count == 0 && InEscapeLane(delta, escapeHeading, radius, Round.EscapeLaneRelief)) continue;
                // Keep existing runners slightly longer to avoid swapping at the boundary.
                float range = sheep.Pursuing ? SleepRange : WakeRange;
                if (!sheep.LargeWolf && distance > range * range) continue;
                // Keep large wolves pursuing without teleporting or adding close attack slots.
                if (sheep.LargeWolf) distance = Mathf.Min(distance * .5f, 16f);
                if (sheep.Pursuing) distance *= .85f;
                if (sheep.CloseAttacker) distance *= .85f;
                if (sheep.CloseAttacker && actionTime - sheep.ChaseSampleTime >= 1f)
                {
                    var point = sheep.Agent.transform.position;
                    if (distance > 4f && (point - sheep.ChaseSample).sqrMagnitude < .09f &&
                        sheep.JumpDuration <= 0 && !sheep.Agent.isOnOffMeshLink)
                        sheep.BlockedUntil = actionTime + .45f;
                    sheep.ChaseSampleTime = actionTime;
                    sheep.ChaseSample = point;
                }
                // A short stall in a crowd shouldn't send a nearby sheep behind distant attackers in the queue.
                if (actionTime < sheep.BlockedUntil && distance > 4f) distance += 9f;
                else if (sheep.CloseAttacker && distance > 25f) distance = 25f + (distance - 25f) * .8f;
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
            if (preyClonePositions.Count == 0 && count > closeLimit)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = PursuitType, areaMask = sheepPrefab.areaMask };
                if (NavMesh.SamplePosition(feet, out var goal, 2f, filter))
                {
                    pursuitPath ??= new NavMeshPath();
                    int reachable = 0;
                    for (int i = 0; i < Mathf.Min(count, Mathf.Max(12, closeLimit + 4)) && reachable < closeLimit; i++)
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
            foreach (var sheep in flock)
            {
                int rank = System.Array.IndexOf(attackers, sheep, 0, Mathf.Min(count, PackLimit));
                bool active = rank >= 0;
                bool close = active && rank < closeLimit;
                if (close != sheep.CloseAttacker || active != sheep.Pursuing)
                {
                    sheep.NextPathUpdate = 0;
                    sheep.ChaseSampleTime = actionTime;
                    sheep.ChaseSample = sheep.Agent.transform.position;
                }
                if (active != sheep.Pursuing) sheep.Roaming = false;
                sheep.Pursuing = active;
                sheep.CloseAttacker = close;
            }
        }

        private bool TrySpawnSheep(Vector3 feet, Vector3 forward, float sectorAngle, bool nightWhite = false)
        {
            float angle = sectorAngle + Random.Range(-37f, 37f);
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            Vector3 center = new Vector3(feet.x, sheepSpawnCenter.y, feet.z);
            float radius = Random.Range(5.5f, 13f);
            Vector3 candidate = center + direction * radius;
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            Vector3 spawnPosition;
            bool useUpperFloor = !ForestActive && spawnSector % 4 == 0;
            if (!TryChooseRoomSpawn(feet, useUpperFloor, out spawnPosition))
            {
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, sheepSpawnSampleDistance, filter) ||
                    (roomFloorY.HasValue && Mathf.Abs(hit.position.y - roomFloorY.Value) > .6f) ||
                    Vector3.ProjectOnPlane(hit.position - feet, Vector3.up).sqrMagnitude < 25f ||
                    SpawnClearance(hit.position, feet) < .78f * .78f)
                    return false;
                spawnPosition = hit.position;
            }
            if ((!burntField && MarchScorched(spawnPosition)) || OnStationTop(spawnPosition) || (!openingGrazing && !IsHiddenSpawn(spawnPosition)))
                return false;
            CreateSheep(spawnPosition, nightWhite: nightWhite).NaturalNightWhite = nightWhite;
            return true;
        }


        private Sheep CreateSheep(Vector3 spawnPosition, bool register = true, bool nightWhite = false)
        {
            NavMeshAgent agent = Instantiate(sheepPrefab, spawnPosition, Quaternion.identity, transform);
            agent.transform.localScale *= .65f * ForestScale;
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
                    animator.Play(WalkState, 0, 0f);
                    animator.speed = 0f;
                }
                if (model != null)
                {
                    Bounds bounds = model.bounds;
                    // The chibi sheep has a big head, so size it a little shorter than the old block sheep.
                    float scale = NormalSheepDepth / bounds.size.z;
                    imported.transform.localScale *= scale;
                    Vector3 pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    imported.transform.localPosition = (visual.position - pivot) * scale;
                    model.sharedMaterial = !nightWhite && Round.Side == Polarity.Chase && !disco ? chaseModelMaterial : wildModelMaterial;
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
            agent.autoBraking = nightWhite || Round.Side != Polarity.Chase;
            agent.speed = SheepSpeed * (nightWhite || Round.Side == Polarity.Catch ? WhiteSheepSpeedScale : 1f);
            agent.acceleration = 30f;
            var created = new Sheep
            {
                ChristmasRoot = (model as SkinnedMeshRenderer)?.rootBone,
                NightWhite = nightWhite,
                Traversal = agent.gameObject.AddComponent<NavMeshLinkTraversal>(),
#if UNITY_EDITOR
                LabArena = this,
#endif
                Agent = agent, Eyes = eyes, Model = model, Visual = visual, PreviousPosition = spawnPosition,
                PreyScaleBonus = baseHeight > .001f ? targetHeight / baseHeight - 1f : 0f,
                Animator = animator, AnimState = WalkState,
                // Odd stride spreads consecutive spawns across all 256 time slots.
                PathPhase = ((pathSequence++ * 157) & 255) / 256f,
                NextPathUpdate = Time.time + Random.Range(0f, 0.25f)
            };
            created.ApplyRoleScale(nightWhite ? 0f : preyScaleWeight, 0f);
            UpdatePreyHorns(created);
            if (register) flock.Add(created);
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
            float reach = radius + sheepPrefab.radius * sheep.Size + (!sheep.NightWhite && Round.Side == Polarity.Chase ? contactPadding : .08f);
            // Leave space for the front row to reach the same player without overlapping.
            if (!sheep.NightWhite && ForestActive && Round.Side == Polarity.Chase && sheep != king)
                reach = Mathf.Max(reach, BiteReach);
            if ((start + travel * t).sqrMagnitude > reach * reach) return false;

            Vector3 sheepAtContact = Vector3.Lerp(sheep.PreviousPosition, sheepPosition, t);
            float quiltOffset = QuiltOffset(sheep, sheepAtContact);
            sheepAtContact.y += quiltOffset;
            float separation = Mathf.Lerp(previous.y, current.y, t) - quiltOffset;
            bool islandBite = wolfNavigation.valid && !sheep.NightWhite && Round.Side == Polarity.Chase && !DiscoEncore;
            if (separation + height < .05f || (separation > sheep.Agent.height * sheep.Size + .06f &&
                !(islandBite && StandingOnScenery(feet))))
                return false;
            Vector3 feetAtContact = Vector3.Lerp(previousPlayerFeet, feet, t);
            float contactY = Mathf.Clamp(sheepAtContact.y + .35f, feetAtContact.y + .05f,
                feetAtContact.y + height - .05f);
            Vector3 origin = new Vector3(feetAtContact.x, contactY, feetAtContact.z);
            if (islandBite) return WolfContactClear(origin, sheepAtContact + Vector3.up * .35f);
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

        private void WanderWolf(Sheep sheep, Vector3 position)
        {
            var agent = sheep.Agent;
            if (!sheep.Roaming)
            {
                RestWolf(agent);
                sheep.Roaming = true;
                sheep.RestUntil = Time.time + sheep.PathPhase;
            }
            if (agent.pathPending || Time.time < sheep.RestUntil) return;
            if (agent.hasPath && agent.remainingDistance > .25f) return;
            agent.autoBraking = true;
            agent.stoppingDistance = .12f;
            agent.speed = .85f * player.ArenaSpeedScale;
            sheep.RestUntil = Time.time + Random.Range(2.5f, 4f);
            Vector3 direction = Quaternion.AngleAxis(Random.Range(0,360), Vector3.up) * Vector3.forward;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (NavMesh.SamplePosition(position + direction * Random.Range(1.5f, 3f), out var goal, .45f, filter)
                && !NavMesh.Raycast(position, goal.position, out _, filter))
                agent.SetDestination(goal.position);
        }

        private static void RestWolf(NavMeshAgent agent)
        {
            if (!agent.isOnNavMesh || agent.isOnOffMeshLink) return;
            if (agent.hasPath || agent.pathPending) agent.ResetPath();
            agent.speed = 0;
        }

        private void UpdateSheepPath(Sheep sheep, Vector3 position, Vector3 feet, Vector3 leader, bool chasing, float leaderPadding, bool dodgeBall = false)
        {
            NavMeshAgent agent = sheep.Agent;
            if (!agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.JumpDuration > 0f)
                return;

            if (chasing && actionTime < sheep.RecoverUntil && !creatorActive)
            {
                if (IsRetreating(sheep))
                {
                    if (!agent.hasPath && !agent.pathPending && (position-feet).sqrMagnitude < 16)
                        RetreatWithSheep(sheep,feet);
                }
                else WanderWolf(sheep,position);
                return;
            }
            if (sheep.SkyMoving)
            {
                // Use normal navigation and contact checks. A wolf commits to the original aim point.
                var goal = skyChargeTarget;
                var route = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (NavMesh.SamplePosition(goal, out var landing, 1.5f, route))
                {
                    sheep.Roaming = sheep.WasFleeing = sheep.Teasing = false;
                    agent.autoBraking = true;
                    agent.stoppingDistance = .05f;
                    float chargeLimit = player.ArenaRunSpeed;
                    if (!sheep.LargeWolf && sheep != king && Round.Balance.StrictPursuit)
                        chargeLimit *= Round.PursuitScale;
                    agent.speed = Mathf.Min(chargeLimit, player.SprintSpeed * 1.65f * ActionGiftSpeed(sheep));
                    if ((!agent.hasPath && !agent.pathPending) || (agent.destination-landing.position).sqrMagnitude > .04f)
                    {
                        // The short charge must not sit behind the whole flock's queued routes.
                        pursuitPath ??= new NavMeshPath();
                        if (agent.CalculatePath(landing.position, pursuitPath) &&
                            pursuitPath.status == NavMeshPathStatus.PathComplete && agent.SetPath(pursuitPath))
                            return;
                        agent.SetDestination(landing.position);
                    }
                    return;
                }
            }

            if (chasing && creatorActive)
            {
                WanderWolf(sheep, position);
                return;
            }
            if (chasing && sheep != king && preyClonePositions.Count == 0 &&
                InEscapeLane(position - feet, escapeHeading, radius, Round.EscapeLaneRelief))
            {
                YieldEscapeLane(sheep, position, position - feet);
                return;
            }
            if (chasing && sheep != king && preyClonePositions.Count == 0 &&
                !sheep.Pursuing)
            {
                if ((position-feet).sqrMagnitude > 36f)
                    WanderWolf(sheep,position);
                else
                {
                    sheep.Roaming = false;
                    RestWolf(agent);
                }
                return;
            }
            bool following = sheep.Follows && !chasing;
            if (chasing) feet = CloneLure(position, feet);
            Vector3 target = following ? leader : feet;
            bool near = Vector3.ProjectOnPlane(position - feet, Vector3.up).sqrMagnitude <=
                AlertDistance * AlertDistance;
            if (chasing || following || near)
            {
                sheep.Roaming = sheep.Teasing = false;
                sheep.RestUntil = 0f;
            }
            float baseSpeed = (following || near ? SheepRunSpeed : SheepWalkSpeed * .36f) * WhiteSheepSpeedScale;
            if (chasing)
            {
                baseSpeed = SheepSpeed;
                // Ease off within dodging distance.
                if (sheep != king && preyClonePositions.Count == 0)
                {
                    float gap = Vector3.ProjectOnPlane(position - feet, Vector3.up).magnitude;
                    float catchUp = Mathf.InverseLerp(3f, 9f, gap);
                    // Match actual island movement, including the travel multiplier, even from a standstill.
                    baseSpeed = player.ArenaRunSpeed * (Round.Balance.StrictPursuit
                        ? 1f : Mathf.Lerp(.98f, 1f, catchUp));
                }
                if (Round.Enraged) baseSpeed *= 1.1f;
            }
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (chasing && sheep != king && sheep.CloseAttacker && preyClonePositions.Count == 0)
                DirectFront(sheep, position, feet, filter, ref baseSpeed, ref target);
            float speed = baseSpeed * ActionGiftSpeed(sheep) * (sheep.Boosted && !following ? .65f : 1f);
            if (chasing)
            {
                float limit = player.ArenaRunSpeed;
                speed = Mathf.Min(speed, limit);
                if (sheep != king)
                    speed *= sheep.LargeWolf ? Mathf.Min(1f, GameBalance.LargeWolfSpeed * Round.PursuitScale) : Round.PursuitScale;
            }
            else if (!following && near) speed *= Round.FleeScale;
            agent.speed = speed;
            agent.autoBraking = !chasing;
            agent.stoppingDistance = following ? .78f + leaderPadding + FollowerPadding(sheep) : .05f;

            if (!following && !chasing)
            {
                if (sheep.Boosted || !TryStartRoamingJump(sheep, position, feet))
                    UpdateEscapeRoute(sheep, position, feet, filter, dodgeBall);
                return;
            }

            sheep.WasFleeing = false;
            if (chasing && sheep != king && !sheep.CloseAttacker && preyClonePositions.Count == 0)
            {
                agent.autoBraking = true;
                agent.stoppingDistance = BiteReach + .15f + sheep.PathPhase * 1.25f;
            }
            else if (chasing && ForestActive && sheep != king && preyClonePositions.Count == 0)
            {
                // Stay in contact without trying to pass through the shepherdess.
                agent.stoppingDistance = BiteReach * .65f;
            }
            else if (chasing && !sheep.Boosted && TryStartPursuitJump(sheep, position, feet, filter))
                return;

            bool found = NavMesh.SamplePosition(target, out NavMeshHit hit, chasing ? 2f : following ? 4f : .6f, filter);
            if (!found && chasing && target.y > position.y)
            {
                // Track the ground below the shepherdess during knockback.
                target.y = position.y;
                found = NavMesh.SamplePosition(target, out hit, 2f, filter);
            }
            if (found && (following || !sheep.Boosted || Mathf.Abs(hit.position.y - position.y) < .6f))
            {
                float error = (agent.destination - hit.position).sqrMagnitude;
                // A large flock can queue hundreds of asynchronous requests. Refresh stale
                // short routes immediately so the closest sheep don't run to an old location.
                if (chasing && sheep.CloseAttacker && error > 1f && (position - feet).sqrMagnitude < 36f)
                {
                    pursuitPath ??= new NavMeshPath();
                    if (agent.CalculatePath(hit.position, pursuitPath) &&
                        pursuitPath.status == NavMeshPathStatus.PathComplete && agent.SetPath(pursuitPath))
                        return;
                }
                if ((!agent.hasPath && !agent.pathPending) || error > .04f)
                    agent.SetDestination(hit.position);
            }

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
                // A higher recovery jump still has to clear the whole stack.
                bool clear = JumpArcIsClear(position, landing.position, lift);
                if (!clear && lostFor >= .8f)
                {
                    lift = Vector3.up * Mathf.Max(1.6f, travel.y + 1.6f);
                    clear = JumpArcIsClear(position, landing.position, lift);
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
                Vector3 lift = Vector3.up * Mathf.Max(1.3f, travel.y + 1.2f);
                if (!JumpArcIsClear(position, near.position, lift)) continue;
                BeginSheepJump(sheep, position, near.position, direction.normalized,
                    Mathf.Clamp(distance / 7f, .45f, .9f), lift);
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
                Vector3 lift = Vector3.up * Mathf.Max(1.6f, travel.y + 1.4f);
                if (!JumpArcIsClear(position, hop.position, lift)) continue;
                BeginSheepJump(sheep, position, hop.position, Vector3.ProjectOnPlane(travel, Vector3.up).normalized,
                    Mathf.Clamp(distance / 8f, .45f, 1f), lift);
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
            float gap = away.magnitude - AlertDistance;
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
                        AlertDistance * AlertDistance ||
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

        private Vector3 EscapeForward()
        {
            Vector3 travel = Vector3.ProjectOnPlane(player.PlanarVelocity, Vector3.up);
            return travel.sqrMagnitude > .01f ? travel.normalized : player.transform.forward;
        }

        private bool TryEscapeHop(Sheep sheep, Vector3 direction, float speed)
        {
            if (!ForestActive || sheep.Boosted || sheep.MagnetPull || sheep.Trap != null ||
                jumpChecksRemaining <= 0 || Time.time < sheep.NextJumpCheck || speed < 1f) return false;
            bool forward = Vector3.Dot(direction, EscapeForward()) > .5f;
            // Straight runs may never use a side hop. Keep forward hops available.
            if (!forward && (ForwardHopsPerSideHop <= 0 || forwardHopCredit < ForwardHopsPerSideHop))
                return false;
            sheep.NextJumpCheck = Time.time + Random.Range(GameBalance.HopCheckMin, GameBalance.HopCheckMax);
            if (Random.value >= EscapeHopChance) return false;
            jumpChecksRemaining--;
            var agent = sheep.Agent;
            var start = agent.nextPosition;
            const float flight = GameBalance.HopSeconds;
            var lift = Vector3.up * GameBalance.HopHeight;
            var target = start + direction * (speed * flight);
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(target, out var end, .4f, filter) ||
                agent.Raycast(end.position, out _) || !HasLandingSpace(sheep, end.position) ||
                !JumpArcIsClear(start, end.position, lift)) return false;
            BeginSheepJump(sheep, start, end.position, direction, flight, lift);
            forwardHopCredit = forward ? Mathf.Min(forwardHopCredit + 1, 2 * ForwardHopsPerSideHop)
                : forwardHopCredit - ForwardHopsPerSideHop;
            sheep.NextJumpCheck = Time.time + GameBalance.HopCooldown;
            return true;
        }

        private bool RunStraightWhenClose(Sheep sheep, Vector3 offset, Vector3 previousRun)
        {
            if (Mathf.Abs(offset.y) > .8f) return false;
            offset.y = 0f;
            // Keep the heading through small changes in distance at the edge of the catch approach.
            bool entering = previousRun == Vector3.zero;
            float range = entering ? AlertDistance : AlertDistance + .5f;
            if (offset.sqrMagnitude > range * range || offset.sqrMagnitude < .0001f) return false;

            var agent = sheep.Agent;
            if (entering)
            {
                agent.ResetPath();
                sheep.Roaming = sheep.Teasing = sheep.WasFleeing = false;
                sheep.FleeStallTime = 0f;
            }
            Vector3 heading = previousRun;
            if (entering)
            {
                // Keep the approach direction unless it would send the sheep back toward the player.
                Vector3 travel = EscapeForward();
                heading = Vector3.Dot(travel, offset) >= 0f ? travel : offset.normalized;
            }
            sheep.StraightRun = heading;
            sheep.NextPathUpdate = Time.time;
            float speed = SheepRunSpeed * WhiteSheepSpeedScale * Round.FleeScale *
                ActionGiftSpeed(sheep) * (sheep.Boosted ? .65f : 1f);
            if (TryEscapeHop(sheep, heading, speed)) return true;
            Vector3 ahead = agent.nextPosition + heading * (speed * Time.deltaTime + .1f);
            if (agent.Raycast(ahead, out _))
            {
                // Let the existing path planner find a detour at the edge of the mesh.
                sheep.NextPathUpdate = 0;
                return false;
            }
            agent.velocity = heading * speed;
            return true;
        }

        private void UpdateEscapeRoute(Sheep sheep, Vector3 position, Vector3 feet, NavMeshQueryFilter filter, bool dodgeBall = false)
        {
            NavMeshAgent agent = sheep.Agent;
            Vector3 away = Vector3.ProjectOnPlane(position - feet, Vector3.up);
            bool threatened = away.sqrMagnitude <= AlertDistance * AlertDistance;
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
            // Favor the nearer side of the rolling path while keeping both exits available.
            Vector3 lateral = Vector3.zero;
            if (dodgeBall && Vector3.Dot(escape, flockTravel) > .5f)
            {
                lateral = Vector3.Cross(Vector3.up, flockTravel);
                if (Vector3.Dot(lateral, escape) < 0f) lateral = -lateral;
            }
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
                float side = Vector3.Dot(direction, lateral);
                score += Mathf.Abs(side) + .25f * side;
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

            if (dodgeBall && best != position && TryEscapeHop(sheep,
                Vector3.ProjectOnPlane(best - position, Vector3.up).normalized, agent.speed)) return;
            if (best != position && (!agent.hasPath || (agent.destination - best).sqrMagnitude > .16f))
                agent.SetDestination(best);
        }

        // Snapshot once on the first query. Contacts can remove flock members mid-tick,
        // so bucket links refer to the snapshot, never to mutable flock indices.
        readonly Dictionary<(int,int),int> crowdHeads = new(512);
        readonly List<(Sheep animal, Vector3 point, int next)> crowdSamples = new(640);
        int crowdFrame = -1;

        private float SheepCrowding(Sheep sheep, Vector3 position, out Vector3 spread)
        {
            const float radius = 2f;
            float crowding = 0f;
            spread = Vector3.zero;
            if (crowdFrame != Time.frameCount)
            {
                crowdFrame = Time.frameCount;
                crowdHeads.Clear();
                crowdSamples.Clear();
                foreach (var animal in flock)
                {
                    if (animal.Follows || animal.JumpDuration > 0f) continue;
                    var point = animal.Agent.transform.position;
                    var key = (Mathf.FloorToInt(point.x / radius), Mathf.FloorToInt(point.z / radius));
                    int next = crowdHeads.TryGetValue(key, out int head) ? head : -1;
                    crowdHeads[key] = crowdSamples.Count;
                    crowdSamples.Add((animal, point, next));
                }
            }
            int x = Mathf.FloorToInt(position.x / radius), z = Mathf.FloorToInt(position.z / radius);
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!crowdHeads.TryGetValue((x+dx,z+dz),out int first)) continue;
                for (int i = first; i >= 0; i = crowdSamples[i].next)
                {
                    var sample = crowdSamples[i];
                    var neighbor = sample.animal;
                    if (neighbor == sheep || neighbor.Follows || neighbor.JumpDuration > 0f)
                        continue;

                    Vector3 offset = position - sample.point;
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

        private bool TryStartRoamingJump(Sheep sheep, Vector3 start, Vector3 playerFeet)
        {
            if (upperSpawnSites.Count == 0 || jumpChecksRemaining <= 0 || Time.time < sheep.NextJumpCheck ||
                (Mathf.Abs(start.y - playerFeet.y) <= .8f &&
                 Vector3.ProjectOnPlane(start - playerFeet, Vector3.up).sqrMagnitude <= 9f))
                return false;

            sheep.NextJumpCheck = Time.time + Random.Range(1.25f, 2.25f);
            jumpChecksRemaining--;
            Vector3 landing = start;
            float bestScore = float.NegativeInfinity;
            bool fleeing = (start - playerFeet).sqrMagnitude < AlertDistance * AlertDistance;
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
                Mathf.Clamp(Vector3.Distance(start, landing) / Mathf.Max(.01f, RoamingJumpSpeed), .42f, .85f) / WhiteSheepSpeedScale);
            sheep.NextJumpCheck = Time.time + 3f;
            return true;
        }

        private bool TryStartPursuitJump(Sheep sheep, Vector3 start, Vector3 target, NavMeshQueryFilter filter)
        {
            Vector3 offset = Vector3.ProjectOnPlane(target - start, Vector3.up);
            float rise = target.y - start.y;
            // Keep ordinary pursuit grounded, including connected ramps.
            if (rise < .3f || (sheep.Agent.hasPath && !sheep.Agent.pathPending &&
                sheep.Agent.pathStatus == NavMeshPathStatus.PathComplete &&
                (sheep.Agent.destination - target).sqrMagnitude < 1f)) return false;
            if (jumpChecksRemaining <= 0 || Time.time < sheep.NextJumpCheck ||
                offset.sqrMagnitude > 25f || rise > 4f)
            {
                if (jumpChecksRemaining <= 0 && Time.time >= sheep.NextJumpCheck &&
                    offset.sqrMagnitude <= 25f && rise >= .3f && rise <= 4f)
                    sheep.NextPathUpdate = Time.time;
                return false;
            }

            sheep.NextJumpCheck = Time.time + .35f;
            jumpChecksRemaining--;
            Vector3 toward = offset.sqrMagnitude > .09f ? offset.normalized : ViewForward();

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
            Vector3 bodyOffset = Vector3.up * (WildRadius + .02f);
            Vector3 previous = start + bodyOffset;
            for (int step = 1; step <= 8; step++)
            {
                Vector3 next = JumpPosition(start, end, step / 8f, lift ?? Vector3.up * 1.25f) + bodyOffset;
                Vector3 travel = next - previous;
                int count = Physics.SphereCastNonAlloc(previous, WildRadius, travel.normalized, floorHits,
                    travel.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (SolidForFlock(floorHits[i].collider)) return false;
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

        private void AnimateSheep(Sheep sheep, bool chasing, Vector3 playerFeet)
        {
            if (sheep.Animator)
            {
                if (!sheep.Animator.isActiveAndEnabled) return;
                if (sheep.AnimState != WalkState)
                {
                    sheep.Animator.Play(WalkState, 0, 0f);
                    sheep.AnimState = WalkState;
                }
                sheep.Animator.speed = 0f;
                Vector3 moved = Vector3.ProjectOnPlane(sheep.Agent.transform.position - sheep.PreviousPosition, Vector3.up);
                float dt = Mathf.Max(Time.deltaTime, .0001f);
                float movedSpeed = moved.magnitude / dt;
                // Caught sheep in the line keep their face on the shepherd;
                // everyone else faces the way they actually move (the agent's own rotation lags).
                Vector3 look = sheep.Follows && !chasing
                    ? Vector3.ProjectOnPlane(playerFeet - sheep.Agent.transform.position, Vector3.up)
                    : movedSpeed > (chasing ? .65f : .25f) ? moved : Vector3.ProjectOnPlane(sheep.Visual.forward, Vector3.up);
                Quaternion current = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(sheep.Visual.forward, Vector3.up).sqrMagnitude > .0001f
                        ? Vector3.ProjectOnPlane(sheep.Visual.forward, Vector3.up) : Vector3.forward, Vector3.up);
                sheep.Visual.rotation = look.sqrMagnitude > .0001f
                    ? Quaternion.RotateTowards(current, Quaternion.LookRotation(look, Vector3.up), (chasing ? 260f : 720f) * dt)
                    : current;
            }
            else sheep.Visual.localRotation = Quaternion.identity;
            sheep.Visual.localScale = Vector3.one * sheep.VisualSize;
            sheep.Visual.localPosition = Vector3.zero;
            float quiltOffset = QuiltOffset(sheep, sheep.Agent.transform.position);
            if (quiltOffset != 0f) sheep.Visual.position += Vector3.up * quiltOffset;
            if (!chasing && Round.RenewalSide == Polarity.Catch && Round.FlockGiftAge < .48f && sheep.JumpDuration <= 0)
            {
                float t = Round.FlockGiftAge / .48f;
                sheep.Visual.position += Vector3.up * (4f*t*(1f-t)*.52f);
                sheep.SkyHop = true;
            }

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
            if (islandShore) return; // The floor mesh and shore colliders follow the river.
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
            biteSound = Resources.Load<AudioClip>("ToyDash/WolfBite");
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

        private void ShowWolfBite(Vector3 origin, bool sponsored = false)
        {
            suppressWolfBurst = true;
            PlayContactFeedback(false, origin, false, wolfBite: true);
            if (LastDamage > 0) woolVelocity = LastDamage > 1 ? 7f : 5f;
            ShowContactFlash(origin, LastDamage, sponsored: sponsored, wolfBite: true);
        }

        private void PlayContactFeedback(bool caught, Vector3 position, bool emitBurst = true, float pitch = 1f, bool wolfBite = false)
        {
            LastContactWasCatch = caught;
            FeedbackTime = Time.time;
            feedbackBurst.transform.position = position + Vector3.up * .38f;
            var main = feedbackBurst.main;
            main.startColor = caught ? new Color(.60f, 1f, .33f) : new Color(1f, .27f, .13f);
            main.startSpeed = caught ? 2.6f : 4.2f;
            if (emitBurst) feedbackBurst.Emit(caught ? 12 : 20);
            if (!caught)
                feedbackAudio.PlayHit(wolfBite ? biteSound : hitSound, pitch);
            else PlayCatchSound();
        }

        private void PlayCatchSound()
        {
            if (Time.time >= nextFeedbackSound)
            {
                feedbackAudio.PlayOneShot(catchSound, .34f, 0);
                nextFeedbackSound = Time.time + .09f;
            }
        }

        private void RefreshMovement()
        {
            bool playing = Round.Status == RoundStatus.Playing;
            if (!playing) LeaveToyStation();
            if (!playing && Round.Status != RoundStatus.Paused && marchFrame) ResetSpectacleGifts(clearQueue:false);
            if (!playing && Round.Status != RoundStatus.Paused) { feedbackAudio.Reset(); ReleaseOwnerFoot(); EndRocketView(); }
            if (contactFlash) contactFlash.gameObject.SetActive(false);
            if (orbit) orbit.ContactTilt = Vector2.zero;
            ResetConversation();
            PauseDryer(!playing);
            if (!playing && Round.Status != RoundStatus.Paused) ClearDryer(keepProgress: true);
            if (!playing && Round.Status != RoundStatus.Paused) { ResetVacuum(keepWaiting: true); ClearParcels(keepWaiting: true); }
            if (!playing && Round.Status != RoundStatus.Paused) ClearCommentDrops();
            if (!playing && Round.Status != RoundStatus.Paused) ExitClaw();
            PauseVacuumAudio(!playing);
            if (Round.Status == RoundStatus.Paused) PauseDisco(true);
            else if (!playing) StopDisco();
            if (!playing && Round.Status != RoundStatus.Paused) { EndCreator(); ClearCreatorRain(); }
            player.enabled = playing && !usingClaw;
            if (orbit != null)
                orbit.enabled = playing && !usingClaw;
            if (!playing)
            {
                SetImmunityVisual(false);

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
                    sheep.Agent.isStopped = !playing || sheep.RestingOutside || ParcelFreezesFlock || SheepMovementHeld(sheep);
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
            foreach (var photo in viewerPhotos.Values)
                if (photo.Texture) Destroy(photo.Texture);
            viewerPhotos.Clear();
            if (wolfNavigation.valid) wolfNavigation.Remove();
            ReleaseBonkOutline();
            if (bonkInk) Destroy(bonkInk);
            if (diceCoat) DisposeCourierObject(diceCoat);
            ClearBananaPortraits();
            if (shellMesh) Destroy(shellMesh);
            if (slotPortal) Destroy(slotPortal);
            if (shellMaterial) Destroy(shellMaterial);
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
            if (vacuumRoot || trailRoot || gainBadge) ResetVacuum();
            foreach (var sheep in namedSheep)
                if (sheep.Portrait) Destroy(sheep.Portrait);
            if (bubbleRibbon) Destroy(bubbleRibbon);
            if (bubbleBadge) Destroy(bubbleBadge);
            if (pearlMaterial) Destroy(pearlMaterial);
            if (waterMaterial) Destroy(waterMaterial);
            if (reefMaterial) Destroy(reefMaterial);
            if (wolfPill) { Destroy(wolfPill.texture); Destroy(wolfPill); }
            foreach (var wolf in namedSheep) if (wolf.Plate) Destroy(wolf.Plate.gameObject);
            Destroy(wolfFireInk); Destroy(wolfBoltInk); Destroy(wolfDuskInk);
            DestroyNamedLooks();
            EndCreator();
            ClearCouriers(true);
            DisposeSlamFlash();
            starVfx?.Dispose();
            foreach (var costume in starCostumes.Values) Destroy(costume);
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
            ReleaseChristmas();
            Destroy(wolfMesh); Destroy(wolfMaterial); Destroy(wolfFrames);
            Destroy(hornMesh); Destroy(hornInk); Destroy(royalHornInk);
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
            Destroy(commentBoing);
            if (contactFlash) Destroy(contactFlash.gameObject);
            if (catchRing) Destroy(catchRing);
            if (feedbackGlint) Destroy(feedbackGlint);
            if (moteAtlas) Destroy(moteAtlas);
            if (hitRays) Destroy(hitRays);
        }
    }
}



