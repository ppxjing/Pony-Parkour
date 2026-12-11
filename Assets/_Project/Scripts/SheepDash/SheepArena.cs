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
        [SerializeField] private NavMeshAgent sheepPrefab;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform arenaFloor;
        [SerializeField] private float fleeNoticeDistance = 13f;
        [SerializeField] private float contactPadding = 0.20f;
        [Header("Animated sheep (Assets/ToyDashSheep)")]
        [SerializeField] private GameObject animatedSheepModel;
        [SerializeField] private RuntimeAnimatorController sheepAnimator;
        [SerializeField] private Material normalSheepMaterial;
        [SerializeField] private Material evilSheepMaterial;

        private static readonly int WalkState = Animator.StringToHash("Walk");
        private static readonly int RunState = Animator.StringToHash("Run");
        private static readonly int ShakeState = Animator.StringToHash("Shake");
        private const float ShakeDuration = .27f;

        private sealed partial class Sheep
        {
            public NavMeshAgent Agent;
            public bool Follows, MustSeparate;
            public float Size = 1;
            public TrailRenderer Trail;
            public Transform Mask;
            public float NextPathUpdate;
            public Vector3 LastFleePosition;
            public float FleeStallTime;
            public bool WasFleeing;
            public Renderer[] Eyes;
            public Renderer Model;
            public Vector3 PreviousPosition;
            public Transform Visual;
            public float CatchTime = float.NegativeInfinity;
            public Vector3 JumpStart, JumpEnd, JumpLift;
            public float JumpElapsed, JumpDuration, NextJumpCheck;
            public bool MagnetPull;
            public Animator Animator;
            public int AnimState;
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
        private int followers;
        private static readonly float[] FleeAngles = { 0f, 35f, -35f, 70f, -70f, 105f, -105f };
        private NavMeshPath escapePath;
        private static readonly float[] CornerEscapeAngles = { 70f, -70f, 105f, -105f, 145f, -145f, 0f, 35f, -35f };
        private int escapeChecksRemaining;
        private float SheepSpeed => Mathf.Max(0f, player.MoveSpeed - .01f);
        [Tooltip("Fleeing (near the player) run speed as a fraction of the player's Shift sprint speed.")]
        [SerializeField, Range(.5f, 1f)] private float runSpeedOfPlayerSprint = .9f;
        // Far from the player: same speed as the player's normal move. Near: a bit slower than the sprint.
        private float SheepWalkSpeed => player.MoveSpeed;
        private float SheepRunSpeed => Mathf.Max(SheepWalkSpeed, player.SprintSpeed * runSpeedOfPlayerSprint);
        private static readonly float[] PounceDistances = { 1.2f, 2f, 3f };
        private static readonly float[] JumpAngles = { 0f, 25f, -25f };
        private int jumpChecksRemaining;
        private int spawnSector;
        private const float FrontReinforcementInterval = .625f;
        private bool reinforceSides;
        private float nextPursuitReposition;
        private float shockwaveGrace;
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
        private Quaternion playerFacing;
        private ThirdPersonOrbitCamera orbit;
        private Camera view;
        private readonly Plane[] spawnViewPlanes = new Plane[6];
        private float baseFov;
        private AudioSource feedbackAudio;
        private AudioClip catchSound, hitSound;
        private ParticleSystem feedbackBurst;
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

        private void Awake()
        {
            playerStart = player.transform.position;
            sheepSpawnCenter = spawnPoint.position;
            playerFacing = player.transform.rotation;
            player.ArenaControls = true;
            player.UnlimitedSprint = true; // hold Shift to sprint, no duration or cooldown
            playerCapsule = player.GetComponent<CharacterController>();
            orbit = player.transform.root.GetComponentInChildren<ThirdPersonOrbitCamera>(true);
            if (orbit != null)
            {
                orbit.DirectLook = true;
                orbit.DistanceOverride = 8.5f;
                view = orbit.GetComponent<Camera>();
                baseFov = view.fieldOfView;
                view.gameObject.AddComponent<ToyDashColorGrade>();
            }
            SealFloorGaps();
            // Sprint trail: colourful glow from the feet instead of behind the waist.
            player.SprintEffectOffset = new Vector3(0f, .06f, -.15f);

            Shader standard = Shader.Find("Standard");
            normalEye = new Material(standard) { color = new Color(.12f, .07f, .06f) };
            redEye = new Material(standard) { color = Color.red };
            redEye.EnableKeyword("_EMISSION");
            redEye.SetColor("_EmissionColor", new Color(1.5f, .02f, .02f));
            teamEye = new Material(standard) { color = new Color(.04f, .36f, .26f) };
            teamWool = new Material(standard) { color = new Color(.72f, .94f, .77f) };
            if (animatedSheepModel != null && normalSheepMaterial != null && evilSheepMaterial != null)
            {
                // Animated kind/evil sheep share one skeleton: swap materials instead of models.
                sheepModel = animatedSheepModel;
                wildModelMaterial = new Material(normalSheepMaterial);
                // Faint sky-blue tint on the textured wool marks the sheep the shepherd has caught.
                teamModelMaterial = new Material(normalSheepMaterial) { color = new Color(.70f, .70f, 1f) };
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
        private float roomPitch;
        private void Start()
        {
            var music = FindFirstObjectByType<LevelBackgroundMusic>();
            if (music && music.TryGetComponent(out roomMusic)) roomPitch = roomMusic.pitch;
            // The selected player model (the shepherdess here) is swapped in on sceneLoaded, which runs
            // after Awake, so cache the visible renderers now.
            ponyRenderers = System.Array.FindAll(
                player.transform.root.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.enabled);
            originalMaterials = new Material[ponyRenderers.Length][];
            immunityMaterials = new Material[ponyRenderers.Length][];
            for (int i = 0; i < ponyRenderers.Length; i++)
            {
                originalMaterials[i] = ponyRenderers[i].sharedMaterials;
                immunityMaterials[i] = System.Array.ConvertAll(originalMaterials[i], MakeTransparent);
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
            ResetActionGifts(resetCounts: false);
            ResetProtectionBubble();
            ResetSpectacleGifts(clearQueue: false);
            ResetNamedSheep(clearQueue: false);
            seenPurifications = LastDamage = 0;
            flock.Clear();
            followers = 0;
            spawnSector = 0;
            reinforceSides = true;
            nextPursuitReposition = Time.time + 1.25f;
            shockwaveGrace = 0f;
            Gifts.Reset();
            player.TeleportAndReset(playerStart, playerFacing);
            ResetLikeChest();
            magnetUntil = 0f;
            previousPlayerFeet = player.FootPosition;
            previousSide = Round.Side;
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

        public void EndRound()
        {
            if (Round.TryEnd())
                RefreshMovement();
        }

        private void LateUpdate()
        {
#if UNITY_EDITOR
            // Zero delta time alone would still allow spawning, contacts and gift emissions.
            if (SheepHud.GiftPanelOpen) return;
#endif
            if (roomMusic)
            {
                float tempo = Round.Status != RoundStatus.Playing || Round.Side == Polarity.Catch ? 1 :
                    Round.King ? 1.17f : Round.Enraged ? 1.12f : 1.05f;
                roomMusic.pitch = Mathf.MoveTowards(roomMusic.pitch,roomPitch*tempo,Time.unscaledDeltaTime*.23f);
            }
            if (Round.Status != RoundStatus.Playing)
                return;

            Round.ChasePercent = chasePercent;
            Round.Tick(Time.deltaTime);
            TickSpectacleGifts(player.FootPosition);
            if (seenPurifications != Round.Purifications)
            {
                seenPurifications = Round.Purifications;
                followers = 0;
                foreach (var animal in flock)
                {
                    animal.Follows = false;
                    animal.MustSeparate = true;
                    animal.NextPathUpdate = 0;
                }
            }
            shockwaveGrace = Mathf.Max(0f, shockwaveGrace - Time.deltaTime);
            bool flipped = previousSide != Round.Side;
            previousSide = Round.Side;
            SetImmunityVisual(Round.ImmunityRemaining > 0);
            if (!view) view = Camera.main;
            if (view) GeometryUtility.CalculateFrustumPlanes(view, spawnViewPlanes);
            int needed = SheepRound.WildSheepCount - (flock.Count - followers);
            for (int i = 0; i < Mathf.Min(needed, 8); i++)
                SpawnSheep();

            Vector3 feet = player.FootPosition;
            float capsuleHeight = playerCapsule.bounds.size.y;
            float capsuleRadius = playerCapsule.bounds.extents.x;
            TickActionGifts(feet);
            TickProtectionBubble();
            TickNamedSheep();
            Vector3 followTarget = feet;
            bool chasing = Round.Side == Polarity.Chase;
            jumpChecksRemaining = 3;
            escapeChecksRemaining = 3;
            if (flipped)
            {
                reinforceSides = true;
                nextPursuitReposition = Time.time + 1.25f;
                if (chasing)
                    ReleaseFlipShockwave(feet);
                foreach (Sheep sheep in flock)
                {
                    if (sheep.Animator == null)
                        continue;
                    sheep.Animator.speed = 1f;
                    sheep.Animator.Play(ShakeState, 0, 0f);
                    sheep.AnimState = ShakeState;
                    sheep.ShakeUntil = Time.time + ShakeDuration;
                }
            }
            UpdateKing(feet);
            if (chasing && needed <= 0 && Time.time >= nextPursuitReposition)
            {
                nextPursuitReposition = Time.time + FrontReinforcementInterval;
                RepositionTrailingSheep(feet, reinforceSides);
                reinforceSides = !reinforceSides;
            }
            for (int i = 0; i < flock.Count && Round.Status == RoundStatus.Playing; i++)
            {
                Sheep sheep = flock[i];
                UpdateRageLook(sheep);
                UpdatePursuitJump(sheep);
                if (sheep.MagnetPull) continue;
                Vector3 sheepPosition = sheep.Agent.transform.position;
                Vector3 offset = sheepPosition - feet;
                bool follows = sheep.Follows;
                Material eye = chasing ? redEye : follows ? teamEye : normalEye;
                foreach (Renderer renderer in sheep.Eyes)
                    if (renderer.sharedMaterial != eye) renderer.sharedMaterial = eye;
                if (sheep.Model != null)
                {
                    Material appearance = chasing ? chaseModelMaterial : follows ? teamModelMaterial : wildModelMaterial;
                    if (sheep.Model.sharedMaterial != appearance)
                        sheep.Model.sharedMaterial = appearance;
                }

                if (sheep.MustSeparate && !IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius))
                    sheep.MustSeparate = false;
                bool eligible = chasing
                    ? shockwaveGrace <= 0f && player.CanReceiveRacerImpact && Round.ImmunityRemaining <= 0 && (sheep != king || phase == Ram.Dash)
                    : !follows && !sheep.MustSeparate;
                bool touching = eligible && IsTouching(sheep, sheepPosition, feet, capsuleHeight, capsuleRadius);
                bool magnetCatch = eligible && !touching && !chasing && Time.time < magnetUntil &&
                    IsInMagnetRange(sheepPosition, sheep.Size);
                if (touching || magnetCatch)
                {
                    if (chasing && ProtectionSeconds > 0f)
                    {
                        if (sheep == king) FinishDash(false);
                        if (bubbleHitCooldown <= 0f)
                        {
                            EmitActionBurst(sheepPosition + Vector3.up * .45f, new Color(.65f, .86f, 1f), 8, Vector3.up);
                            bubbleHitCooldown = .25f;
                        }
                    }
                    else if (chasing && Round.TryTakeHit(sheep == king ? 5 : 1))
                    {
                        Vector3 direction = Vector3.ProjectOnPlane(sheepPosition - sheep.PreviousPosition, Vector3.up).normalized;
                        if (sheep.JumpDuration <= 0f || direction == Vector3.zero)
                            direction = Vector3.ProjectOnPlane(-offset, Vector3.up).normalized;
                        if (direction == Vector3.zero)
                            direction = player.transform.forward;
                        float force = Mathf.Min(18f, 5f + 2f * Round.Combo);
                        LastDamage = sheep == king ? 5 : 1;
                        if (sheep == king) { direction = aim; force = 24; FinishDash(true); }
                        else if (Round.Enraged) force *= 1.3f;
                        player.TryReceiveRacerImpact(direction * force + Vector3.up * (sheep == king ? 8f : 4.3f), 0.25f, 0f);
                        PlayContactFeedback(false, sheepPosition);
                    }
                    else if (!chasing && !follows && Round.TryCatch())
                    {
                        if (sheep.NameTag)
                        {
                            PlayContactFeedback(true, sheepPosition);
                            RemoveGiftSheep(sheep);
                            i--;
                            continue;
                        }
                        sheep.Follows = true;
                        sheep.CatchTime = Time.time;
                        sheep.NextPathUpdate = 0f;
                        sheep.PreviousPosition = sheepPosition;
                        if (sheep.Model != null)
                            sheep.Model.sharedMaterial = teamModelMaterial;
                        else
                            sheep.Visual.Find("Wool").GetComponent<Renderer>().sharedMaterial = teamWool;
                        followers++;
                        if (magnetCatch && Round.Status == RoundStatus.Playing && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink)
                            BeginMagnetPull(sheep, sheepPosition, feet);
                        else
                            PlayContactFeedback(true, sheepPosition);
                        // Move the new follower after the existing chain.
                        flock.RemoveAt(i);
                        flock.Add(sheep);
                        i--;
                        continue;
                    }
                }

                if ((sheep != king || phase == Ram.Follow) && (flipped || Time.time >= sheep.NextPathUpdate))
                {
                    sheep.NextPathUpdate = Time.time + (follows && !chasing ? 0.12f : 0.25f);
                    UpdateSheepPath(sheep, sheepPosition, feet, followTarget, chasing);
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
                    followTarget = sheepPosition;
            }
            SeparateGroundedSheep();
            UpdateConversation(feet);
            previousPlayerFeet = feet;

            if (view != null)
            {
                float hitPulse = Mathf.Clamp01(1f - (Time.time - FeedbackTime) / .22f);
                float fov = baseFov + (player.IsSprinting ? 6f : 0f) +
                    hitPulse * (LastContactWasCatch ? 1.5f : -4f);
                view.fieldOfView = Mathf.Lerp(view.fieldOfView, fov, 1f - Mathf.Exp(-22f * Time.deltaTime));
            }

            if (Round.Status != RoundStatus.Playing)
                RefreshMovement();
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
            }

            for (int i = 0; i < count; i++)
            {
                Sheep sheep = flock[i];
                spacingActive[i] = sheep.JumpDuration <= 0f && sheep.Agent.isOnNavMesh && !sheep.Agent.isOnOffMeshLink;
                spacingPositions[i] = sheep.Agent.transform.position;
                spacingOffsets[i] = Vector3.zero;
            }

            for (int i = 0; i < count; i++)
            {
                if (!spacingActive[i])
                    continue;
                for (int j = i + 1; j < count; j++)
                {
                    if (!spacingActive[j])
                        continue;

                    Vector3 offset = spacingPositions[i] - spacingPositions[j];
                    if (Mathf.Abs(offset.y) >= .45f)
                        continue;
                    offset.y = 0f;
                    if (offset.sqrMagnitude >= minimum * minimum)
                        continue;

                    float distance = offset.magnitude;
                    Vector3 direction = distance > .001f ? offset / distance :
                        ((i + j) % 2 == 0 ? Vector3.right : Vector3.forward);
                    Vector3 correction = direction * ((minimum - distance) * .5f);
                    spacingOffsets[i] += correction;
                    spacingOffsets[j] -= correction;
                }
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
                    if (distance >= keepOut)
                        continue;
                    Vector3 direction = distance > .001f ? away / distance : -player.transform.forward;
                    spacingOffsets[i] += direction * (keepOut - distance);
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (spacingOffsets[i].sqrMagnitude > .000001f)
                    flock[i].Agent.Move(Vector3.ClampMagnitude(spacingOffsets[i], .2f));
            }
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
                    if (sheep == king || sheep.NameTag || sheep.Follows || sheep.JumpDuration > 0f || !sheep.Agent.isOnNavMesh || sheep.Agent.isOnOffMeshLink)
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
            if (!IsHiddenSpawn(spawnPosition))
                return false;
            if (recycled != null)
            {
                Vector3 offset = Vector3.ProjectOnPlane(spawnPosition - feet, Vector3.up);
                if (Vector3.Dot(direction, offset.normalized) < .8f || !recycled.Agent.Warp(spawnPosition))
                    return false;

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
                    // Only 5 bones per sheep: always animate so off-bounds culling can't freeze legs mid-walk.
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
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
                    model.sharedMaterial = Round.Side == Polarity.Chase ? chaseModelMaterial : wildModelMaterial;
                    for (int i = 0; i < visual.childCount - 1; i++)
                        visual.GetChild(i).gameObject.SetActive(false);
                }
                else
                    Destroy(imported);
            }
            var eyes = model == null ? new[] { CreateEye(visual, -.067f), CreateEye(visual, .067f) } :
                System.Array.Empty<Renderer>();
            agent.radius = .39f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            agent.autoBraking = Round.Side != Polarity.Chase;
            agent.speed = SheepSpeed;
            agent.acceleration = 30f;
            agent.gameObject.AddComponent<NavMeshLinkTraversal>();
            var created = new Sheep
            {
                Agent = agent, Eyes = eyes, Model = model, Visual = visual, PreviousPosition = spawnPosition,
                Animator = animator, AnimState = WalkState,
                NextPathUpdate = Time.time + Random.Range(0f, 0.25f)
            };
            flock.Add(created);
            return created;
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
            float separation = Mathf.Lerp(previous.y, current.y, t);
            if ((start + travel * t).sqrMagnitude > reach * reach ||
                separation > sheep.Agent.height * sheep.Size + .06f || separation + height < .05f)
                return false;

            Vector3 sheepAtContact = Vector3.Lerp(sheep.PreviousPosition, sheepPosition, t);
            Vector3 feetAtContact = Vector3.Lerp(previousPlayerFeet, feet, t);
            float contactY = Mathf.Clamp(sheepAtContact.y + .35f, feetAtContact.y + .05f,
                feetAtContact.y + height - .05f);
            Vector3 origin = new Vector3(feetAtContact.x, contactY, feetAtContact.z);
            return !Physics.Linecast(origin, sheepAtContact + Vector3.up * .35f, out RaycastHit obstruction,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                obstruction.collider.transform.IsChildOf(player.transform);
        }

        private void UpdateSheepPath(Sheep sheep, Vector3 position, Vector3 feet, Vector3 leader, bool chasing)
        {
            NavMeshAgent agent = sheep.Agent;
            if (!agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.JumpDuration > 0f)
                return;

            bool following = sheep.Follows && !chasing;
            if (chasing && sheep != king) feet = CloneLure(position, feet);
            Vector3 target = following ? leader : feet;
            bool near = Vector3.ProjectOnPlane(position - feet, Vector3.up).sqrMagnitude <=
                fleeNoticeDistance * fleeNoticeDistance;
            // Wild sheep walk at the player's pace when far and run (a bit under the sprint) when the
            // player gets close; followers run so the line keeps up; the chase pack keeps its old pace.
            float baseSpeed = chasing ? SheepSpeed * (Round.Enraged ? 1.1f : 1f) : following || near ? SheepRunSpeed : SheepWalkSpeed;
            agent.speed = baseSpeed * ActionGiftSpeed(sheep) * (sheep.NameTag ? .65f : 1f);
            agent.autoBraking = !chasing;
            agent.stoppingDistance = following ? .78f : .05f;

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!following && !chasing)
            {
                if (sheep.NameTag || (!TryStartDodgeJump(sheep, position, feet, filter) &&
                    !TryStartRoamingJump(sheep, position, feet)))
                    UpdateEscapeRoute(sheep, position, feet, filter);
                return;
            }

            sheep.WasFleeing = false;
            if (chasing && !sheep.NameTag && TryStartPursuitJump(sheep, position, feet, filter))
                return;

            // Spread approach points around the player within contact range.
            if (chasing)
            {
                Vector3 bearing = Vector3.ProjectOnPlane(position - feet, Vector3.up);
                if (bearing.sqrMagnitude > .001f)
                    target += bearing.normalized * .38f;
            }

            // A missing projection is common while the target is airborne. Keep the previous route.
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, following || chasing ? 4f : .6f, filter) &&
                (!sheep.NameTag || Mathf.Abs(hit.position.y - position.y) < .6f) &&
                (!agent.hasPath || (agent.destination - hit.position).sqrMagnitude > .04f))
                agent.SetDestination(hit.position);

            if (following && !sheep.NameTag)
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
                        Mathf.Clamp(distance / 7f, .45f, .9f), lift);
                    sheep.LostSince = -1f;
                    return;
                }
                // No clear arc for a while: move it up quietly while nobody can see it.
                if (lostFor > 2.5f && IsHiddenSpawn(position) && IsHiddenSpawn(landing.position) &&
                    agent.Warp(landing.position))
                {
                    agent.ResetPath();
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
                if (agent.pathPending || agent.hasPath)
                    return;

                float currentCrowding = SheepCrowding(sheep, position, out Vector3 spread);
                if (currentCrowding < .2f)
                    return;
                Vector3 direction = spread.sqrMagnitude >= .01f ? spread.normalized : agent.transform.forward;
                foreach (float angle in CornerEscapeAngles)
                {
                    Vector3 candidate = position + Quaternion.AngleAxis(angle, Vector3.up) * direction * 2.5f;
                    if (Vector3.Dot(candidate - position, direction) < 0f ||
                        NavMesh.Raycast(position, candidate, out _, filter) ||
                        (candidate - feet).sqrMagnitude < fleeNoticeDistance * fleeNoticeDistance ||
                        SheepCrowding(sheep, candidate, out _) >= currentCrowding - .1f)
                        continue;

                    agent.SetDestination(candidate);
                    break;
                }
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
                Mathf.Clamp(Vector3.Distance(start, landing) / Mathf.Max(.01f, SheepSpeed), .42f, .85f));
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
            for (int i = 0; i < 48; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(i * 7.5f, Vector3.up) * Vector3.forward;
                var particle = new ParticleSystem.EmitParams
                {
                    position = feet + Vector3.up * .45f,
                    velocity = direction * 16f + Vector3.up * 1.5f,
                    startLifetime = .55f,
                    startSize = .23f,
                    startColor = new Color(1f, .82f, .42f)
                };
                feedbackBurst.Emit(particle, 1);
            }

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

        private static void BeginSheepJump(Sheep sheep, Vector3 start, Vector3 end, Vector3 direction, float duration, Vector3? lift = null)
        {
            if (sheep.NameTag || sheep.MagnetPull) return;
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
            sheep.JumpDuration = 0f;
            sheep.NextPathUpdate = 0f;
        }

        private static void AnimateSheep(Sheep sheep, bool canTaunt, bool chasing, bool nearPlayer, float walkSpeed,
            Vector3 playerFeet)
        {
            float speed = sheep.Agent.velocity.magnitude;
            if (sheep.Animator != null)
            {
                Vector3 moved = Vector3.ProjectOnPlane(sheep.Agent.transform.position - sheep.PreviousPosition, Vector3.up);
                float dt = Mathf.Max(Time.deltaTime, .0001f);
                float movedSpeed = moved.magnitude / dt;
                // Yaw only, always upright. Caught sheep in the line keep their face on the pony;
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
                speed = Mathf.Min(speed, movedSpeed);

                if (Time.time >= sheep.ShakeUntil)
                {
                    // Near the player (or on the chase side): Run. Far away: Walk. Standing still: hold the pose.
                    bool moving = movedSpeed > .25f;
                    bool run = sheep.JumpDuration > 0f || (moving && (chasing || nearPlayer));
                    int state = run ? RunState : WalkState;
                    if (sheep.AnimState != state)
                    {
                        sheep.Animator.CrossFadeInFixedTime(state, .12f);
                        sheep.AnimState = state;
                    }
                    sheep.Animator.speed = !moving && sheep.JumpDuration <= 0f ? 0f :
                        run ? Mathf.Clamp(movedSpeed / Mathf.Max(.1f, walkSpeed), .9f, 1.6f)
                            : Mathf.Clamp(movedSpeed / Mathf.Max(.1f, walkSpeed) * 1.3f, .5f, 1.4f);
                }
                else
                    sheep.Animator.speed = 1f;
            }
            float gait = Mathf.Clamp01(speed / 2.6f);
            float hop = Mathf.Abs(Mathf.Sin(Time.time * (10f + speed * .7f) + sheep.Agent.GetInstanceID()));
            float elapsed = Time.time - sheep.CatchTime;
            float pop = elapsed < .32f ? Mathf.Sin(elapsed / .32f * Mathf.PI) : 0f;
            float idleHop = 0f;
            if (canTaunt && speed < .15f && sheep.JumpDuration <= 0f && !sheep.Agent.pathPending)
            {
                float beat = Mathf.Repeat(Time.time + (sheep.Agent.GetInstanceID() & 31) * .13f, 3.2f);
                if (beat < .9f)
                    idleHop = .26f * Mathf.Abs(Mathf.Sin(beat * Mathf.PI / .45f));
            }
            if (sheep.Animator != null)
                hop = 0f; // the Run/Walk clips already bounce
            sheep.Visual.localPosition = Vector3.up * (hop * .11f * gait + pop * .38f + idleHop);
            sheep.Visual.localScale = sheep.Size * new Vector3(1f + pop * .12f, 1f + pop * .32f, 1f + pop * .12f);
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
            feedbackAudio = gameObject.AddComponent<AudioSource>();
            feedbackAudio.playOnAwake = false;
            catchSound = MakeContactSound("Sheep caught", 520f, 900f, .14f);
            hitSound = MakeContactSound("Player hit", 170f, 65f, .19f);
            var effects = new GameObject("Contact burst");
            effects.transform.SetParent(transform, false);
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

        private void PlayContactFeedback(bool caught, Vector3 position)
        {
            LastContactWasCatch = caught;
            FeedbackTime = Time.time;
            feedbackBurst.transform.position = position + Vector3.up * .38f;
            var main = feedbackBurst.main;
            main.startColor = caught ? new Color(.60f, 1f, .33f) : new Color(1f, .27f, .13f);
            main.startSpeed = caught ? 2.6f : 4.2f;
            feedbackBurst.Emit(caught ? 12 : 20);
            if (Time.time >= nextFeedbackSound)
            {
                feedbackAudio.PlayOneShot(caught ? catchSound : hitSound, caught ? .34f : .48f);
                nextFeedbackSound = Time.time + .09f;
            }
        }

        private void RefreshMovement()
        {
            bool playing = Round.Status == RoundStatus.Playing;
            ResetConversation();
            player.enabled = playing;
            if (orbit != null)
                orbit.enabled = playing;
            if (!playing)
            {
                SetImmunityVisual(false);
                if (protectionShell) protectionShell.gameObject.SetActive(false);
                if (Round.Status != RoundStatus.Paused)
                {
                    ResetProtectionBubble();
                    ResetLikeChest();
                }
                if (view != null) view.fieldOfView = baseFov;
            }
            foreach (Sheep sheep in flock)
            {
                if (sheep.Agent.isOnNavMesh)
                    sheep.Agent.isStopped = !playing || sheep.JumpDuration > 0 || (sheep == king && phase != Ram.Follow);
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

        private static Material MakeTransparent(Material original)
        {
            if (original == null || !original.HasProperty("_Color"))
                return original;

            var transparent = new Material(original);
            Color color = transparent.color;
            color.a *= .48f;
            transparent.color = color;
            transparent.SetOverrideTag("RenderType", "Transparent");
            transparent.SetFloat("_Mode", 2f);
            transparent.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            transparent.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            transparent.SetInt("_ZWrite", 0);
            transparent.DisableKeyword("_ALPHATEST_ON");
            transparent.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            transparent.EnableKeyword("_ALPHABLEND_ON");
            transparent.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return transparent;
        }

        private void SetImmunityVisual(bool visible)
        {
            if (immunityVisible == visible)
                return;
            immunityVisible = visible;
            for (int i = 0; i < ponyRenderers.Length; i++)
                ponyRenderers[i].sharedMaterials = visible ? immunityMaterials[i] : originalMaterials[i];
        }

        private void OnDestroy()
        {
            foreach (var sheep in namedSheep.Values)
                if (sheep.Portrait) Destroy(sheep.Portrait);
            DestroyActionGiftMaterials();
            DestroySpectacleMaterials();
            if (magnetRangeMaterial) Destroy(magnetRangeMaterial);
            SetImmunityVisual(false);
            if (immunityMaterials != null)
                for (int i = 0; i < immunityMaterials.Length; i++)
                    for (int j = 0; j < immunityMaterials[i].Length; j++)
                        if (immunityMaterials[i][j] != originalMaterials[i][j])
                            Destroy(immunityMaterials[i][j]);
            if (roomMusic) roomMusic.pitch = roomPitch;
            Destroy(hornMesh); Destroy(rageInk); Destroy(kingInk); Destroy(hornInk);
            Destroy(normalEye);
            Destroy(redEye);
            Destroy(teamEye);
            Destroy(teamWool);
            Destroy(wildModelMaterial);
            Destroy(teamModelMaterial);
            Destroy(chaseModelMaterial);
            Destroy(catchSound);
            Destroy(hitSound);
        }
    }
}



