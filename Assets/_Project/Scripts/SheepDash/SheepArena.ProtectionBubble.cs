using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly System.Collections.Generic.Queue<(int Count, string Name, string Avatar)> bubbleQueue = new();
        private sealed class BubbleDrift
        {
            public float Ground, Height, TargetHeight, HeightSpeed, TurnIn;
            public Vector3 Velocity, TargetVelocity;
            public bool TookControl;
        }

        private readonly System.Collections.Generic.Dictionary<Sheep, BubbleDrift> driftingFlock = new();
        private readonly System.Random driftRandom = new();

        private float DriftRange(float low, float high) => Mathf.Lerp(low, high, (float)driftRandom.NextDouble());

        private void DriftSheep(Sheep sheep, float dt)
        {
            var agent = sheep.Agent;
            if (!agent || !agent.isOnNavMesh || agent.isOnOffMeshLink || sheep.Trap != null || sheep.MagnetPull) return;
            if (!driftingFlock.TryGetValue(sheep, out var drift))
            {
                drift = new BubbleDrift { Ground = agent.baseOffset };
                driftingFlock.Add(sheep, drift);
            }
            if (sheep.JumpDuration > 0) return;
            drift.TurnIn -= dt;
            if (drift.TurnIn <= 0)
            {
                float angle = DriftRange(0, 2 * Mathf.PI);
                drift.TargetVelocity = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * DriftRange(.65f, 2.1f);
                drift.TargetHeight = DriftRange(.6f, 5.5f);
                drift.TurnIn = DriftRange(1.4f, 3.3f);
            }
            float landing = Mathf.SmoothStep(0, 1, flockFlight / 1.1f);
            drift.Height = Mathf.SmoothDamp(drift.Height, drift.TargetHeight, ref drift.HeightSpeed,
                drift.Height < .5f ? .38f : .8f, 8f, dt);
            agent.baseOffset = drift.Ground + drift.Height * landing;
            if (disco) return;
            if (!agent.isStopped)
            {
                agent.isStopped = true;
                drift.TookControl = true;
            }
            drift.Velocity = Vector3.Lerp(drift.Velocity, drift.TargetVelocity, 1 - Mathf.Exp(-2.4f * dt));
            agent.Move(drift.Velocity * (dt * landing));
        }
        private Transform protectionShell;
        private Renderer shellRenderer;
        private MaterialPropertyBlock shellProperties;
        private ParticleSystem pearls;
        private Material pearlMaterial, waterMaterial;
        private GameObject waterLight;
        private Vector3 dentDirection;
        private float palmDentTime = float.NegativeInfinity;
        private float dentTime, bubbleBirth, nextPearl;
        private float oceanDuration;
        internal float DeepSeaBlend => Mathf.SmoothStep(0, 1,
            Mathf.Min((oceanDuration - flockFlight) / .65f, flockFlight / .9f));

        private Material reefMaterial;
        private readonly Transform[] reefFish = new Transform[24];
        private GameObject reefSchool;
        private Vector3 reefOrigin;

        private void DrawReefFish()
        {
            if (!view || DeepSeaBlend <= 0)
            {
                if (reefSchool) reefSchool.SetActive(false);
                return;
            }
            if (!reefMaterial)
            {
                reefMaterial = new Material(Resources.Load<Shader>("ToyDash/ReefFish"));
                reefSchool = new GameObject("Reef fish");
                reefSchool.transform.SetParent(transform, false);
                var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                for (int i = 0; i < reefFish.Length; i++)
                {
                    var fish = new GameObject("Reef fish", typeof(MeshFilter), typeof(MeshRenderer));
                    reefFish[i] = fish.transform;
                    reefFish[i].SetParent(reefSchool.transform, false);
                    fish.GetComponent<MeshFilter>().sharedMesh = quad;
                    var renderer = fish.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = reefMaterial;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }
            reefSchool.SetActive(true);
            reefMaterial.SetFloat("_Fade", DeepSeaBlend);
            float elapsed = oceanDuration - flockFlight;
            var cameraTransform = view.transform;
            for (int school = 0; school < 3; school++)
            {
                float heading = school == 1 ? -1 : 1;
                Vector3 travel = Quaternion.Euler(0, school * 54f, 0) * Vector3.right * heading;
                Vector3 center = reefOrigin + travel * (elapsed * 2.1f - 7f - school * 1.8f)
                    + Vector3.up * (1.4f + school * 1.55f);
                float flip = Vector3.Dot(cameraTransform.right, travel) < 0 ? -1 : 1;
                for (int i = 0; i < 8; i++)
                {
                    float phase = i * 2.4f + school;
                    Vector3 position = center - travel * (i * .57f)
                        + Vector3.up * (.55f * Mathf.Cos(phase) + .24f * Mathf.Sin(elapsed * 2 + phase))
                        + Vector3.Cross(travel, Vector3.up) * Mathf.Sin(phase);
                    var fish = reefFish[school * 8 + i];
                    float distance = Vector3.Dot(position - cameraTransform.position, cameraTransform.forward);
                    bool visible = distance > 2 && roomBounds.Contains(new Vector3(position.x, roomBounds.center.y, position.z));
                    fish.gameObject.SetActive(visible);
                    if (!visible) continue;
                    float size = (.67f + .12f * Mathf.Cos(phase)) * Mathf.SmoothStep(0,1,(distance-2)/2);
                    fish.SetPositionAndRotation(position, cameraTransform.rotation);
                    fish.localScale = new Vector3(flip * size, size * .56f, 1);
                }
            }
        }

        private void CreateBubbleEffects()
        {
            shellProperties = new MaterialPropertyBlock();
            shellRenderer = protectionShell.GetComponent<Renderer>();
            var shader = Resources.Load<Shader>("ToyDash/BubbleLight");
            pearlMaterial = new Material(shader);
            waterMaterial = new Material(shader);
            var source = new GameObject("Floating soap pearls");
            source.transform.SetParent(transform, false);
            pearls = source.AddComponent<ParticleSystem>();
            pearls.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pearls.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.playOnAwake = false;
            var emission = pearls.emission;
            emission.enabled = false;
            var shape = pearls.shape;
            shape.enabled = false;
            var size = pearls.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,1,1,0));
            source.GetComponent<ParticleSystemRenderer>().sharedMaterial = pearlMaterial;
            waterLight = new GameObject("Moving water light", typeof(MeshFilter), typeof(MeshRenderer));
            waterLight.transform.SetParent(transform, false);
            waterLight.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var surface = waterLight.GetComponent<MeshRenderer>();
            surface.sharedMaterial = waterMaterial;
            surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            waterLight.transform.SetPositionAndRotation(new Vector3(roomBounds.center.x, (roomFloorY ?? roomBounds.max.y) + .018f,
                roomBounds.center.z), Quaternion.Euler(90,0,0));
            waterLight.transform.localScale = new Vector3(roomBounds.size.x, roomBounds.size.z, 1);
            waterLight.SetActive(false);
        }

        private void EmitPearl(Vector3 origin, Vector3 velocity, float size, float life)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = origin, velocity = velocity, startSize = size, startLifetime = life,
                startColor = Color.white
            };
            pearls.Emit(particle, 1);
        }

        private void BurstFilm(Vector3 origin, Vector3 normal)
        {
            dentDirection = normal;
            dentTime = Time.time;
            var basis = Quaternion.FromToRotation(Vector3.forward, normal);
            for (int i = 0; i < 36; i++)
            {
                float angle = i * 2.39996f;
                var radial = basis * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                EmitPearl(origin, radial * (2f + i % 5) + normal * (i % 4), .08f + i % 6 * .045f, .32f + i % 5 * .06f);
            }
        }

        private void TickWaterLight()
        {
            if (!waterLight) return;
            waterLight.SetActive(flockFlight > 0);
            if (flockFlight <= 0) return;
            waterMaterial.SetFloat("_Ocean", Mathf.Clamp01(Mathf.Min(oceanDuration - flockFlight, flockFlight) * 2));
            if (Time.time < nextPearl) return;
            nextPearl = Time.time + .08f;
            for (int i = 0; i < 4; i++)
            {
                float angle = Time.time * 11 + i * 1.57f;
                var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (3 + i * 2);
                EmitPearl(player.FootPosition + offset - Vector3.up, Vector3.up * (1.2f + i * .4f), .24f + .14f * i, 3.6f);
            }
        }
        private float bubbleMaxDiameter, flockFlight, bubbleSizeScale;
        private const float SingleBurstRadius = 4f;
        private const float WaveRadius = 10f, WaveDuration = .55f;
        private MeshRenderer bubbleWave;
        private MaterialPropertyBlock waveProperties;
        private float waveStart, waveRadius, waveInner;
        private bool singleBubble;
        private readonly System.Collections.Generic.HashSet<Sheep> bubbleContacts = new();
        public float ProtectionSeconds { get; private set; }
        public float BubbleFlightSeconds { get; private set; }
        internal bool ManualBubbleFlight => player && player.ManualBubbleFlight;
        public int BubbleCombo { get; private set; }
        internal string BubbleSender, BubbleAvatar;
#if UNITY_EDITOR
        public string ActiveBubbleSender => BubbleSender;
        public bool LabOceanActive => flockFlight > 0;
#endif
        internal const int MaxBubbleCombo = ToyGiftQueue.MaxBubbleCombo;
        internal void QueueBounceBubble(int count, string name, string avatar) =>
            bubbleQueue.Enqueue((Mathf.Min(count, MaxBubbleCombo), name, avatar));

        private void LandBubbleFlock()
        {
            foreach (var pair in driftingFlock)
            {
                var sheep = pair.Key;
                var agent = sheep.Agent;
                if (!agent) continue;
                agent.baseOffset = pair.Value.Ground;
                sheep.NextPathUpdate = 0f;
                if (pair.Value.TookControl && agent.isOnNavMesh && sheep.JumpDuration <= 0 &&
                    sheep.Trap == null && !disco && Round.Status == RoundStatus.Playing)
                    agent.isStopped = false;
            }
            driftingFlock.Clear();
        }

        internal void ResetProtectionBubble(bool keepWaiting = false)
        {
            LiveMetrics.Current?.Done(ToyGiftQueue.BubbleSlot, BubbleCombo, interrupted: true);
            BubbleSender = BubbleAvatar = null;
            if (!keepWaiting) bubbleQueue.Clear();
            if (pearls) pearls.Clear();
            if (waterLight) waterLight.SetActive(false);
            if (bubbleWave) bubbleWave.enabled = false;
            if (reefSchool) reefSchool.SetActive(false);
            bubbleContacts.Clear();
            LandBubbleFlock();
            ProtectionSeconds = BubbleFlightSeconds = flockFlight = 0;
            BubbleCombo = 0;
            if (player) player.SetBubbleFlight(false);
            if (protectionShell) protectionShell.gameObject.SetActive(false);
        }

        private void TickProtectionBubble()
        {
            float dt = Time.deltaTime;
            ProtectionSeconds = Mathf.Max(0, ProtectionSeconds - dt);
            BubbleFlightSeconds = Mathf.Max(0, BubbleFlightSeconds - dt);
            flockFlight = Mathf.Max(0, flockFlight - dt);
            if (ProtectionSeconds <= 0 && BubbleCombo > 0) LiveMetrics.Current?.Done(ToyGiftQueue.BubbleSlot, BubbleCombo);
            bool startingBubble = ProtectionSeconds <= 0 && BubbleFlightSeconds <= 0 && bubbleQueue.Count > 0;
            if (startingBubble)
            {
                var gift = bubbleQueue.Dequeue();
                GiftStarted?.Invoke(ToyGiftQueue.BubbleSlot, gift.Count);
                GiftCue(ToyGiftQueue.BubbleSlot);
                BubbleCombo = gift.Count;
#if UNITY_EDITOR
                LabApplied[ToyGiftQueue.BubbleSlot] += gift.Count;
#endif
                singleBubble = gift.Count == 1;
                bubbleBirth = Time.time;
                dentTime = palmDentTime = float.NegativeInfinity;
                bool ocean = gift.Count >= SheepProtectionBubble.OceanThreshold;
                bubbleSizeScale = ocean ? .5f : 1f;
                BubbleSender = gift.Name;
                BubbleAvatar = gift.Avatar;
                BubbleFlightSeconds = SheepProtectionBubble.FlightDuration(gift.Count);
                ProtectionSeconds = Mathf.Max(BubbleFlightSeconds, Mathf.Min(10f, 2f + gift.Count));
                bubbleContacts.Clear();
                if (ocean)
                {
                    oceanDuration = flockFlight = BubbleFlightSeconds;
                    reefOrigin = player.FootPosition;
                }
            }
            player.SetBubbleFlight(BubbleFlightSeconds > 0, manual: flockFlight <= 0, startingBubble: startingBubble);
            TickWaterLight();
            if (flockFlight > 0 || (reefSchool && reefSchool.activeSelf)) DrawReefFish();
            if (flockFlight > 0)
            {
                foreach (var sheep in flock) DriftSheep(sheep, dt);
            }
            else if (driftingFlock.Count > 0) LandBubbleFlock();
            if (bubbleWave && bubbleWave.enabled) AdvanceBubbleWave();
            if (ProtectionSeconds <= 0f)
            {
                BubbleCombo = 0;
                if (protectionShell) protectionShell.gameObject.SetActive(false);
                return;
            }

            if (!protectionShell)
            {
                var prefab = Resources.Load<GameObject>("ToyDash/ProtectionBubble");
                if (!prefab) return;
                protectionShell = Instantiate(prefab, transform).transform;
                CreateBubbleEffects();
                var floor = arenaFloor ? arenaFloor.GetComponentsInChildren<Collider>() : System.Array.Empty<Collider>();
                if (floor.Length > 0)
                {
                    Bounds room = floor[0].bounds;
                    for (int i = 1; i < floor.Length; i++) room.Encapsulate(floor[i].bounds);
                    bubbleMaxDiameter = Mathf.Min(room.size.x, room.size.z) * .8f;
                }
            }

            var capsule = playerCapsule.bounds;
            float baseDiameter = Mathf.Max(capsule.size.y, capsule.size.x, capsule.size.z) * 1.25f;
            float maxDiameter = bubbleMaxDiameter > 0f ? Mathf.Min(bubbleMaxDiameter, baseDiameter * 4f) : baseDiameter * 3f;
            float Diameter(int layers)
            {
                float growth = 1f - 1f / (1f + .06f * Mathf.Max(0, layers - 1));
                float original = Mathf.Lerp(Mathf.Min(baseDiameter, maxDiameter), maxDiameter, growth);
                float scaled = Mathf.Max(original * bubbleSizeScale, capsule.size.y * (1.05f + growth * .35f));
                if (bubbleSizeScale == 1f)
                    scaled = Mathf.Lerp(baseDiameter, original, .58f);
                return Mathf.Max(Mathf.Min(capsule.size.y, maxDiameter), scaled);
            }
            float diameter = Diameter(BubbleCombo);
            bool protectedByStation = OnStationTop(player.FootPosition);
            foreach (var sheep in flock)
            {
                if (protectedByStation || !CanBubbleHit(sheep))
                {
                    bubbleContacts.Remove(sheep);
                    continue;
                }
                Vector3 start = sheep.Agent.transform.position;
                Vector3 center = start + Vector3.up * .45f;
                if (Vector3.Distance(capsule.center, center) > diameter * .5f + .3f * sheep.Size)
                {
                    bubbleContacts.Remove(sheep);
                    continue;
                }
                bool deep = flockFlight > 0;
                if (bubbleContacts.Contains(sheep) || (deep && (sheep.BubbleBouncing || (bubbleWave && bubbleWave.enabled)))) continue;
                Vector3 direction = BubbleOutward(start, capsule.center);
                if (!player.TryReceiveSheepImpact(-direction * 7f + Vector3.up * 5f, .2f, .12f, deep ? .45f : 1f)) continue;
                bubbleContacts.Add(sheep);
                BounceSheep(sheep, start, direction);
                if (deep) StartBubbleWave(capsule.center, diameter * .5f);
                else if (singleBubble)
                {
                    foreach (var other in flock)
                    {
                        if (other == sheep || !CanBubbleHit(other)) continue;
                        var pos = other.Agent.transform.position;
                        if ((pos + Vector3.up * .45f - capsule.center).sqrMagnitude <= SingleBurstRadius * SingleBurstRadius)
                            BounceSheep(other, pos, BubbleOutward(pos, capsule.center));
                    }
                    for (int i = 0; i < 36; i++)
                    {
                        var radial = Quaternion.Euler(0, i * 10f, 0) * Vector3.forward;
                        EmitPearl(capsule.center, radial * (SingleBurstRadius / .5f), .16f, .5f);
                    }
                }
                Vector3 contact = (center - capsule.center).normalized;
                BurstFilm(center, contact);
                break;
            }
            protectionShell.position = capsule.center;
            float age = Time.time - bubbleBirth;
            float impact = Mathf.Clamp01(1 - (Time.time - dentTime) / .32f);
            float pulse = 1 - .22f * Mathf.Exp(-age * 9) * Mathf.Cos(age * 22);
            float elapsed = Time.time - palmDentTime;
            float squash = elapsed < .32f ? .16f * Mathf.Exp(-elapsed * 10) * Mathf.Cos(elapsed * 25) : 0;
            protectionShell.localScale = new Vector3(1 - squash, 1 + squash, 1 - squash) * (diameter * pulse);
            shellProperties.SetVector("_Dent", new Vector4(dentDirection.x, dentDirection.y, dentDirection.z, impact * .13f));
            shellRenderer.SetPropertyBlock(shellProperties);
            if (flockFlight <= 0 && Time.time >= nextPearl)
            {
                nextPearl = Time.time + .09f;
                var drift = new Vector3(Mathf.Sin(age * 12), .8f, Mathf.Cos(age * 12));
                EmitPearl(capsule.center + drift * diameter * .33f, drift, .18f, .85f);
            }
            protectionShell.gameObject.SetActive(true);
        }

        private Vector3 BubbleOutward(Vector3 position, Vector3 origin)
        {
            var radial = Vector3.ProjectOnPlane(position - origin, Vector3.up).normalized;
            return radial == Vector3.zero ? player.transform.forward : radial;
        }

        private void StartBubbleWave(Vector3 origin, float radius)
        {
            if (!bubbleWave)
            {
                var ring = new GameObject("Bubble surge", typeof(MeshFilter), typeof(MeshRenderer));
                ring.transform.SetParent(transform, false);
                ring.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                bubbleWave = ring.GetComponent<MeshRenderer>();
                bubbleWave.sharedMaterial = waterMaterial;
                bubbleWave.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                waveProperties = new MaterialPropertyBlock();
            }
            waveStart = Time.time;
            waveInner = radius;
            waveRadius = 0;
            bubbleWave.transform.SetPositionAndRotation(origin, Quaternion.Euler(90, 0, 0));
            bubbleWave.enabled = true;
            for (int i = 0; i < 48; i++)
            {
                var radial = Quaternion.Euler(0, i * 7.5f, 0) * Vector3.forward;
                EmitPearl(origin + radial * radius, radial * ((WaveRadius - radius) / WaveDuration)
                    + Vector3.up * (i % 5 * .65f), .12f + .055f * (i % 4), WaveDuration);
            }
            AdvanceBubbleWave();
        }

        private void AdvanceBubbleWave()
        {
            float progress = Mathf.Clamp01((Time.time - waveStart) / WaveDuration);
            // Allow for inward drift between frames without missing a crossing.
            float previous = Mathf.Max(0, waveRadius - 2.1f * Time.deltaTime);
            waveRadius = Mathf.Lerp(waveInner, WaveRadius, progress);
            var origin = bubbleWave.transform.position;
            // Sweep the distance travelled this frame, including the last frame at 10 m.
            foreach (var sheep in flock)
            {
                if (sheep.BubbleBouncing || !CanBubbleHit(sheep)) continue;
                var pos = sheep.Agent.transform.position;
                float distance = (pos + Vector3.up * .45f - origin).sqrMagnitude;
                if (distance < previous * previous || distance > waveRadius * waveRadius) continue;
                var outward = BubbleOutward(pos, origin);
                BounceSheep(sheep, pos, outward);
                EmitPearl(pos + Vector3.up * .45f, outward * 3f + Vector3.up * 5f, .27f, .38f);
            }
            bubbleWave.transform.localScale = Vector3.one * (2f * (waveRadius + .5f));
            waveProperties.SetVector("_Surge", new Vector4(waveRadius, progress, 0, 0));
            bubbleWave.SetPropertyBlock(waveProperties);
            bubbleWave.enabled = progress < 1;
        }

        // Hostile sheep retain Follows until purification.
        private bool CanBubbleHit(Sheep sheep) =>
            !(sheep.Follows && Round.Side == Polarity.Catch) && sheep.Agent && sheep.Agent.isOnNavMesh
            && !sheep.MagnetPull && sheep.Trap == null;

        private void BounceSheep(Sheep sheep, Vector3 start, Vector3 direction, float height = 2.5f)
        {
            Vector3 end = start + direction * 4f;
            if (sheep.Agent.Raycast(end, out var edge)) end = edge.position;
            BeginSheepJump(sheep, start, end, direction, .75f, Vector3.up * height, true);
            sheep.BubbleBouncing = true;
        }
    }
}
