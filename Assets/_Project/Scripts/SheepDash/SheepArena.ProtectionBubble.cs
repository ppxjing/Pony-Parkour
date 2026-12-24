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

        private const float OceanLandingSeconds = 1.1f;

        private void DriftSheep(Sheep sheep, float dt, float schoolHeight, Vector3 center)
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
                drift.TargetHeight = DriftRange(-2.3f, 2.3f);
                drift.TurnIn = DriftRange(1.4f, 3.3f);
            }
            float landing = Mathf.SmoothStep(0, 1, flockFlight / OceanLandingSeconds);
            // NavMesh offsets are relative to the local ground, including sloping terrain.
            float baseline = agent.transform.position.y - (agent.baseOffset - drift.Ground);
            Vector3 toPlayer = Vector3.ProjectOnPlane(center - agent.transform.position, Vector3.up);
            float distance = toPlayer.magnitude;
            // Two depth bands: drifting sheep near the ball and a current that passes the shepherdess.
            bool current = distance < 24f && CanBubbleHit(sheep);
            float level = current ? Mathf.Lerp(center.y, schoolHeight, Mathf.InverseLerp(3f, 10f, distance)) : schoolHeight;
            float targetLift = Mathf.Max(0, level + drift.TargetHeight - baseline - .45f);
            drift.Height = Mathf.SmoothDamp(drift.Height, targetLift, ref drift.HeightSpeed, .24f, 20f, dt);
            agent.baseOffset = drift.Ground + drift.Height * landing;
            if (disco) return;
            if (!agent.isStopped)
            {
                agent.isStopped = true;
                drift.TookControl = true;
            }
            var flow = drift.TargetVelocity;
            if (current && distance > 1f)
                flow = flow * .55f + toPlayer * (Mathf.Min(7f, distance * 1.4f) / distance);
            drift.Velocity = Vector3.Lerp(drift.Velocity, flow, 1 - Mathf.Exp(-2.4f * dt));
            agent.Move(drift.Velocity * (dt * landing));
        }
        private Transform lambFilmPrefab;
        private ParticleSystem pearls;
        private Material pearlMaterial;
        private float lambElapsed;
        private Transform protectionShell;
        private Renderer shellRenderer;
        private MaterialPropertyBlock shellProperties;
        private Material waterMaterial;
        private GameObject waterLight;
        private Vector3 dentDirection;
        private float dentTime, bubbleBirth, nextPearl;
        private float oceanDuration;
        internal float DeepSeaBlend => Mathf.SmoothStep(0, 1,
            Mathf.Min((oceanDuration - flockFlight) / .65f, flockFlight / .9f));

        private Material reefMaterial;
        private const int SchoolCount = 24, FishPerSchool = 9;
        private readonly Mesh[] reefMeshes = new Mesh[6];
        private Vector3 reefOrigin;
        private readonly Transform[] reefFish = new Transform[SchoolCount * FishPerSchool];
        private GameObject reefSchool;
        internal Vector3 OceanCenter => ball && ball.gameObject.activeSelf ? ball.position : playerCapsule.bounds.center;

        // Elliptical currents are anchored once per gift. Neither the camera nor the
        // rolling flock is a parent of the schools.
        private void DrawReefFish()
        {
            if (DeepSeaBlend <= 0)
            {
                if (reefSchool) reefSchool.SetActive(false);
                return;
            }
            if (!reefMaterial)
            {
                reefMaterial = new Material(Resources.Load<Shader>("ToyDash/ReefFish")) { enableInstancing = true };
                reefSchool = new GameObject("Reef fish");
                reefSchool.transform.SetParent(transform, false);
                for (int i = 0; i < reefMeshes.Length; i++) reefMeshes[i] = ReefFishMesh.Build(i);
                for (int i = 0; i < reefFish.Length; i++)
                {
                    var fish = new GameObject("Reef swimmer", typeof(MeshFilter), typeof(MeshRenderer));
                    reefFish[i] = fish.transform;
                    fish.transform.SetParent(reefSchool.transform, false);
                    fish.GetComponent<MeshFilter>().sharedMesh = reefMeshes[(i / FishPerSchool) % reefMeshes.Length];
                    var renderer = fish.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = reefMaterial;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }
            reefSchool.SetActive(true);
            float time = oceanDuration - flockFlight;
            reefMaterial.SetFloat("_SwimTime", time);
            float blend = DeepSeaBlend;
            for (int school = 0; school < SchoolCount; school++)
            {
                float seed = school * 2.39996f;
                float orbitRadius = 5.2f + (school % 4) * 4.1f;
                float rate = (school % 3 == 0 ? -1 : 1) * (2.2f + .31f * (school % 5)) / orbitRadius;
                float phase = seed + time * rate;
                float yaw = seed * .61f;
                Vector3 axis = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                Vector3 across = Vector3.Cross(Vector3.up, axis);
                float depth = orbitRadius * (.62f + .21f * Mathf.Cos(seed));
                float level = ((school * 7) % 13 - 6) * 1.04f;
                var origin = reefOrigin + axis * (Mathf.Sin(seed * 4) * 3.5f)
                    + Vector3.up * (level + 1.7f * Mathf.Sin(time * .63f + seed));
                float size = .68f + .115f * (school % 5) + orbitRadius * .024f;
                for (int i = 0; i < FishPerSchool; i++)
                {
                    int index = school * FishPerSchool + i;
                    float row = (i + 1) / 2;
                    float side = i % 2 == 0 ? 1 : -1;
                    float angle = phase - Mathf.Sign(rate) * row * size * 1.36f / orbitRadius;
                    float sway = index * 1.73f + time * 2.2f;
                    float spread = size * (.51f * side * row + .25f * Mathf.Cos(sway));
                    float rx = orbitRadius + spread, rz = depth + spread;
                    float u = Mathf.Cos(angle), v = Mathf.Sin(angle);
                    Vector3 pos = origin + axis * (rx * u) + across * (rz * v)
                        + Vector3.up * size * (.65f * Mathf.Sin(index * 2.4f) + .19f * Mathf.Sin(sway));
                    Vector3 tangent = (across * (rz * u) - axis * (rx * v)) * rate
                        + Vector3.up * (1.071f * Mathf.Cos(time * .63f + seed) + .418f * size * Mathf.Cos(sway));
                    var fish = reefFish[index];
                    fish.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent, Vector3.up)
                        * Quaternion.Euler(0, 0, Mathf.Sign(rate) * 9 + 5 * Mathf.Sin(sway)));
                    fish.localScale = Vector3.one * (size * (.87f + .14f * Mathf.Cos(index)) * blend);
                }
            }
        }

        private void CreateBubbleEffects()
        {
            var shader = Resources.Load<Shader>("ToyDash/BubbleLight");
            var ribbon = Resources.Load<Shader>("ToyDash/BubbleRibbon");
            bubbleRibbon = new Material(ribbon);
            bubbleBadge = new Material(ribbon);
            bubbleBadge.SetFloat("_Badge", 1);
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            medallion = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            medallion.name = "Bubble sponsor";
            medallion.SetParent(transform, false);
            medallion.GetComponent<Collider>().enabled = false;
            medallion.GetComponent<MeshRenderer>().sharedMaterial = bubbleBadge;
            medallion.gameObject.SetActive(false);
            pearlMaterial = new Material(shader);
            var source = new GameObject("Floating soap pearls");
            source.transform.SetParent(transform, false);
            pearls = source.AddComponent<ParticleSystem>();
            pearls.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pearls.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 480;
            main.playOnAwake = false;
            var emission = pearls.emission;
            emission.enabled = false;
            var shape = pearls.shape;
            shape.enabled = false;
            var size = pearls.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,1,1,0));
            source.GetComponent<ParticleSystemRenderer>().sharedMaterial = pearlMaterial;
        }

        private void EmitPearl(Vector3 origin, Vector3 velocity, float size, float life, float hue = -1)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = origin, velocity = velocity, startSize = size, startLifetime = life,
                startColor = hue < 0 ? Color.white : Color.HSVToRGB(hue, .65f, .84f)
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
                float height = (i + Mathf.Repeat(Time.time * 1.7f, 1)) * .5f - 1;
                var radial = offset.normalized * Mathf.Sqrt(1 - height * height) + Vector3.up * height;
                EmitPearl(oceanSphere.position + radial * OceanCatchRadius, -radial * 4.2f,
                    .12f + .04f * i, .82f, .52f);
            }
        }
        private float bubbleMaxDiameter, flockFlight;
        private const float OceanCatchRadius = 3f;
        private Transform oceanSphere;
        private const float WaveRadius = OceanCatchRadius, WaveDuration = .55f;
        private MeshRenderer bubbleWave;
        private MaterialPropertyBlock waveProperties;
        private float waveStart, waveRadius, waveInner;
        public float ProtectionSeconds { get; private set; }
        public float BubbleFlightSeconds { get; private set; }
        internal bool ManualBubbleFlight => player && player.ManualBubbleFlight;
        public int BubbleCombo { get; private set; }
        internal string BubbleSender, BubbleAvatar;
#if UNITY_EDITOR
        public string ActiveBubbleSender => BubbleSender;
        public bool LabOceanActive => flockFlight > 0;
        public void LabSwim(bool up)
        {
            orbit.LabSwimPitch(up ? -58 : 14);
            player.TutorialMove = up ? Vector2.up : (Vector2?)null;
        }
        public int LabFishVisible => System.Array.FindAll(reefFish, fish =>
        {
            if (!fish || !fish.gameObject.activeInHierarchy) return false;
            Vector3 p = view.WorldToViewportPoint(fish.position);
            return p.z > 1 && p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1;
        }).Length;
        public int LabAtBallHeight()
        {
            int count = 0;
            foreach (var sheep in driftingFlock.Keys)
                if (sheep.Agent && Mathf.Abs(sheep.Agent.transform.position.y + .45f - OceanCenter.y) < 3) count++;
            return count;
        }
#endif
        internal const int MaxBubbleCombo = ToyGiftQueue.MaxBubbleCombo;
        internal void QueueBounceBubble(int count, string name, string avatar) =>
            bubbleQueue.Enqueue((Mathf.Min(count, MaxBubbleCombo), name, avatar));

        readonly Transform[] lambFilms = new Transform[6];
        readonly Transform[] bubbleLambs = new Transform[6];
        readonly int[] lambStages = new int[6];
        float lambImpact = float.NegativeInfinity, lambStrength;
        int lambBatch;

        readonly TrailRenderer[] lambTrails = new TrailRenderer[6];
        Material bubbleRibbon, bubbleBadge;
        Transform medallion;
        GiftPortrait bubblePortrait;
        int rainIndex;

        void HideBubbleSponsor()
        {
            if (medallion) medallion.gameObject.SetActive(false);
            if (bubblePortrait == null) return;
            giftPortraits.Remove(bubblePortrait);
            if (bubblePortrait.Portrait) Destroy(bubblePortrait.Portrait);
            bubblePortrait = null;
        }

        void BubbleRain(float age, Vector3 target, float size)
        {
            if (!view || lambBatch < MaxBubbleCombo) return;
            var cam = view.transform;
            float depth = Mathf.Max(view.nearClipPlane * 3, Vector3.Dot(target - cam.position, cam.forward) * .72f);
            // Camera-space drops use a fixed sequence independent of gameplay randomness.
            while (rainIndex < 96 && age >= .28f + rainIndex * .033f)
            {
                int k = rainIndex++;
                float x = Mathf.Repeat(k * .618034f, 1);
                var top = view.ViewportToWorldPoint(new Vector3(x, 1.04f, depth));
                var bottom = view.ViewportToWorldPoint(new Vector3(x, -.05f, depth));
                float life = 1.05f + .11f * (k % 5);
                EmitPearl(top, (bottom - top) / life + cam.right * (Mathf.Sin(k) * size),
                    size * (.18f + .065f * (k % 4)), life, Mathf.Repeat(k * .37f, 1));
            }
        }

        void ClearLambFilms()
        {
            HideBubbleSponsor();
            rainIndex = 0;
            lambBatch = 0;
            lambImpact = float.NegativeInfinity;
            for (int i = 0; i < lambFilms.Length; i++)
            {
                lambStages[i] = 0;
                if (lambTrails[i]) lambTrails[i].Clear();
                if (lambFilms[i]) lambFilms[i].gameObject.SetActive(false);
            }
        }

        readonly RaycastHit[] lambSightHits = new RaycastHit[16];

        // A gap beside a shelf should never send the bounce down to the room floor.
        static Vector3 LambBounceBase(Vector3 ground, float footY, float size)
        {
            ground.y = footY;
            float step = Mathf.Min(.25f, .24f * size);
            if (UnityEngine.AI.NavMesh.SamplePosition(ground, out var hit, step, UnityEngine.AI.NavMesh.AllAreas))
                ground.y = hit.position.y;
            return ground;
        }

        void PlaceLambFilm(Transform film, Vector3 position, float arc)
        {
            if (!view) { film.position = position; return; }
            var point = view.WorldToViewportPoint(position);
            float depth = Mathf.Max(point.z, view.nearClipPlane * 2);
            float span = view.orthographic ? 2 * view.orthographicSize :
                2 * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            // Limit the widest squash in close cameras and portrait views.
            float limit = span * Mathf.Min(.48f, .72f * view.aspect);
            float extent = Mathf.Max(film.localScale.x, film.localScale.y);
            if (extent > limit) film.localScale *= limit / extent;
            float diameter = Mathf.Min(extent, limit);
            float pad = Mathf.Min(.24f, .52f * diameter / span);
            float edge = Mathf.Min(.36f, .04f + pad / view.aspect);
            // Release framing near impact so the endpoint stays on the moving flock.
            float release = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, arc));
            position = Vector3.Lerp(view.ViewportToWorldPoint(new Vector3(
                Mathf.Clamp(point.x, edge, 1 - edge), Mathf.Clamp(point.y, .09f + pad, .94f - pad), depth)),
                position, release);
            var eye = view.transform.position;
            var line = position - eye;
            float distance = line.magnitude;
            float visible = distance;
            int count = Physics.RaycastNonAlloc(eye, line.normalized, lambSightHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int j = 0; j < count; j++)
            {
                var hit = lambSightHits[j];
                if (SolidForFlock(hit.collider))
                    visible = Mathf.Min(visible, hit.distance - diameter * .55f);
            }
            if (visible < distance && distance > .001f)
            {
                // Pull in front of furniture without changing the apparent size.
                float fraction = Mathf.Clamp01(Mathf.Max(visible / distance, view.nearClipPlane * 2 / depth));
                position = eye + line * fraction;
                if (!view.orthographic) film.localScale *= fraction;
            }
            film.position = position;
        }

        void TickLambFilms(float age)
        {
            if (lambBatch == 0 || !shellMesh) return;
            var forward = Vector3.ProjectOnPlane(player.RocketVisuals.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var away = view ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized : forward;
            if (away.sqrMagnitude < .01f) away = forward;
            var across = Vector3.Cross(Vector3.up, away);
            var target = radius > 0 ? ball.position : player.FootPosition + forward * unitSize + Vector3.up * unitSize * .5f;
            float size = Mathf.Max(unitSize * 1.45f, playerCapsule.bounds.size.y * .39f, radius * .38f);
            BubbleRain(age, target, size);
            for (int i = 0; i < lambFilms.Length; i++)
            {
                bool last = i == lambFilms.Length - 1;
                float t = age - i * .19f;
                if (t < 0 || lambStages[i] == 4) continue;
                if (!lambFilms[i])
                {
                    lambFilms[i] = Instantiate(lambFilmPrefab, transform);
                    lambFilms[i].gameObject.SetActive(false);
                    var wake = lambTrails[i] = lambFilms[i].gameObject.AddComponent<TrailRenderer>();
                    wake.sharedMaterial = bubbleRibbon;
                    wake.emitting = false;
                    wake.time = .32f;
                    wake.numCornerVertices = 4;
                    wake.minVertexDistance = .025f;
                    wake.startColor = new Color(1,1,1,.9f);
                    wake.endColor = Color.clear;
                    wake.endWidth = 0;
                    wake.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bubbleLambs[i] = ShellPart(lambFilms[i]);
                    bubbleLambs[i].localScale = Vector3.one * .76f;
                }
                var film = lambFilms[i];
                if (!film.gameObject.activeSelf)
                {
                    var properties = new MaterialPropertyBlock();
                    properties.SetFloat("_Prism", lambBatch >= 5 ? 1 : 0);
                    film.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
                }
                float d = size * (last ? 1.65f : i == 0 ? 1.45f : .92f + .065f * (i % 3));
                bool giant = last || i == 0;
                float side = i % 2 == 0 ? -1 : 1;
                float hop = Mathf.Clamp01((t - .84f) / .58f);
                float arc = Mathf.Clamp01((t - 1.68f) / (last ? 1.02f : .74f));
                float yScale = 1 - .38f * Mathf.Clamp01(1 - Mathf.Abs(t - .78f) / .09f)
                    - .63f * Mathf.Clamp01(1 - Mathf.Abs(t - 1.55f) / .14f)
                    + .22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(arc * 4));
                // Keep the incoming bubbles huge until the final dive, then fit the flock.
                float approach = Mathf.Clamp01(t / 1.68f);
                float scale = Mathf.Lerp(giant ? 3.8f : 1.9f, 1, Mathf.SmoothStep(0, 1, arc));
                float incomingDiameter = d * scale;
                float width = incomingDiameter / Mathf.Sqrt(yScale);
                film.localScale = new Vector3(width, incomingDiameter * yScale, width);
                // Enter beside the top-center gift banner, then converge on the flock.
                float remaining = 1 - approach;
                float lane = (giant ? 3.4f + 9 * remaining * remaining : 1.3f + .65f * (i / 2)) + 4 * remaining;
                var ground = target + across * (side * (radius + lane * size))
                    + away * size * (2 + 22 * remaining);
                ground = LambBounceBase(ground, player.FootPosition.y, size);
                float fall = Mathf.Clamp01(t / .72f);
                var start = ground + Vector3.up * (incomingDiameter * yScale * .5f +
                    size * (7 * (1 - fall * fall) + (giant ? 4.5f : 2.6f) * 4 * hop * (1 - hop)));
                var normal = last ? Vector3.up : (Vector3.up + right * side).normalized;
                var contact = target + normal * radius;
                var position = Vector3.Lerp(start, contact, arc) +
                    Vector3.up * (4 * arc * (1 - arc) * (size * (last ? 3.2f : 1.8f) + radius * .48f));
                PlaceLambFilm(film, position, arc);
                bubbleLambs[i].rotation = Quaternion.LookRotation(-away) *
                    Quaternion.Euler(0, side * 24, side * (35 * Mathf.Sin(5 * t) + 720 * arc));
                int stage = arc >= 1 ? 4 : t >= 1.68f ? 3 : t >= 1.42f ? 2 : t >= .72f ? 1 : 0;
                film.gameObject.SetActive(stage < 4);
                var trail = lambTrails[i];
                trail.startWidth = film.localScale.x * (lambBatch >= 5 ? .62f : .4f);
                trail.emitting = stage == 3;
                if (i == 0 && view && bubblePortrait != null)
                {
                    if (stage == 4) HideBubbleSponsor();
                    else
                    {
                        bubbleBadge.mainTexture = bubblePortrait.Portrait ? bubblePortrait.Portrait : defaultViewerPortrait;
                        var cam = view.transform;
                        // Keep the badge on the inner edge, below the timer and clear of the left ranks.
                        var point = view.WorldToViewportPoint(film.position);
                        float span = view.orthographic ? 2 * view.orthographicSize :
                            2 * point.z / view.projectionMatrix.m11;
                        float viewportDiameter = film.localScale.x / Mathf.Max(.001f, span);
                        float badge = Mathf.Clamp(viewportDiameter * .38f, .064f, .115f);
                        float margin = .015f + badge * .5f / view.aspect;
                        point.x = Mathf.Clamp(point.x + viewportDiameter * .33f / view.aspect,
                            Mathf.Max(margin, .32f), 1 - margin);
                        point.y = Mathf.Clamp(point.y - film.localScale.y * .29f / span, .1f, .71f);
                        float depth = point.z;
                        point.z = Mathf.Max(view.nearClipPlane * 1.1f, depth - film.localScale.x * .55f);
                        medallion.SetPositionAndRotation(view.ViewportToWorldPoint(point), cam.rotation);
                        medallion.localScale = Vector3.one * (badge * span * (view.orthographic ? 1 : point.z / depth));
                        medallion.gameObject.SetActive(true);
                    }
                }
                if (stage == lambStages[i]) continue;
                lambStages[i] = stage;
                if (stage < 4)
                {
                    feedbackAudio.PlayOneShot(catchSound, .09f, 0, stage == 2 ? .75f : stage == 3 ? 1.4f : 1.1f);
                    continue;
                }
                feedbackAudio.PlayOneShot(catchSound, last ? .48f : .26f, 1, last ? .78f : 1 + .08f * i);
                for (int j = 0; j < (last ? 28 : 9); j++)
                {
                    var ray = Quaternion.AngleAxis(j * 137.5f, Vector3.up) * Vector3.forward;
                    EmitPearl(film.position, (ray + Vector3.up * (.3f + j % 4 * .25f)) * d * 3, d * .17f, .48f);
                }
                int ring = last ? 22 : 14;
                for (int j = 0; j < ring; j++)
                {
                    float hue = (float)j / ring;
                    var ray = Quaternion.AngleAxis(360 * hue, Vector3.up) * Vector3.forward;
                    EmitPearl(film.position + ray * (d * .34f), (ray + Vector3.up * .18f) * d * 3.6f,
                        d * .23f, .62f, hue);
                }
                lambImpact = actionTime;
                lambStrength = last ? .29f : .105f;
                Round.ApplyGiftDelta(ToyGiftQueue.BubbleSlot, lambBatch * ToyGiftQueue.Share(ToyGiftQueue.BubblePrice, i, lambFilms.Length));
                if (last) lambBatch = 0;
            }
        }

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
            ClearLambFilms();
            LiveMetrics.Current?.Done(ToyGiftQueue.BubbleSlot, BubbleCombo, interrupted: true);
            BubbleSender = BubbleAvatar = null;
            if (!keepWaiting) bubbleQueue.Clear();
            ClearOceanPulls();
            if (pearls) pearls.Clear();
            lambElapsed = 0;
            EndOcean();
            BubbleCombo = 0;
        }

        private void EndOcean()
        {
            if (oceanSphere) oceanSphere.gameObject.SetActive(false);
            if (waterLight) waterLight.SetActive(false);
            if (bubbleWave) bubbleWave.enabled = false;
            if (reefSchool) reefSchool.SetActive(false);
            if (protectionShell) protectionShell.gameObject.SetActive(false);
            LandBubbleFlock();
            ProtectionSeconds = BubbleFlightSeconds = flockFlight = 0;
            if (orbit) orbit.OceanView = false;
            if (player) player.SetBubbleFlight(false);
        }

        private void TickProtectionBubble()
        {
            if (BubbleCombo > 0)
            {
                lambElapsed += Time.deltaTime;
                TickLambFilms(lambElapsed);
                if (lambElapsed < SheepProtectionBubble.BubbleSeconds) return;
                LiveMetrics.Current?.Done(ToyGiftQueue.BubbleSlot, BubbleCombo);
                BubbleCombo = 0;
                BubbleSender = BubbleAvatar = null;
            }
            if (bubbleQueue.Count > 0)
            {
                var gift = bubbleQueue.Dequeue();
                GiftStarted?.Invoke(ToyGiftQueue.BubbleSlot, gift.Count);
                GiftCue(ToyGiftQueue.BubbleSlot);
                BubbleCombo = gift.Count;
                ClearLambFilms();
                lambBatch = gift.Count;
#if UNITY_EDITOR
                LabApplied[ToyGiftQueue.BubbleSlot] += gift.Count;
#endif
                BubbleSender = gift.Name;
                BubbleAvatar = gift.Avatar;
                lambElapsed = 0;
                EnsureBubbleEffects();
                bubblePortrait = CreateGiftPortrait(gift.Avatar, gift.Name);
                TickLambFilms(0);
            }
        }

        private void EnsureBubbleEffects()
        {
            if (lambFilmPrefab) return;
            lambFilmPrefab = Resources.Load<GameObject>("ToyDash/ProtectionBubble").transform;
            CreateBubbleEffects();
        }

        // Keep the visual flights outside the timed gift root. Only TickVacuum awards points.
        private sealed class OceanPull
        {
            public Transform Lamb;
            public TrailRenderer Wake;
            public Vector3 Start, Bow;
            public Transform SceneVisual;
            public MeshRenderer StandIn;
            public float Progress, Duration, Size, Angle;
            public bool Effect;
        }

        private readonly System.Collections.Generic.List<OceanPull> oceanPulls = new(128);
        private readonly System.Collections.Generic.Stack<OceanPull> oceanPool = new(128);
        private int oceanTarget, oceanDue, oceanSequence;
#if UNITY_EDITOR
        public int LabOceanPulls => oceanPulls.Count;
        public int LabOceanArrivals { get; private set; }
        public int LabScenePulls { get; private set; }
        public bool LabOceanEffectsOnly;
        public bool LabOceanWorldSpace()
        {
            var camera = view.transform;
            var saved = new Pose(camera.position, camera.rotation);
            var fish = System.Array.ConvertAll(reefFish, f => new Pose(f.position, f.rotation));
            var paths = oceanPulls.ConvertAll(p => OceanPullPosition(p, playerCapsule.bounds.center));
            try
            {
                camera.RotateAround(playerCapsule.bounds.center, Vector3.up, 93);
                DrawReefFish();
                for (int i = 0; i < reefFish.Length; i++)
                    if ((fish[i].position - reefFish[i].position).sqrMagnitude > .00001f ||
                        Quaternion.Angle(fish[i].rotation, reefFish[i].rotation) > .1f) return false;
                for (int i = 0; i < oceanPulls.Count; i++)
                    if ((paths[i] - OceanPullPosition(oceanPulls[i], playerCapsule.bounds.center)).sqrMagnitude > .00001f)
                        return false;
                return true;
            }
            finally { camera.SetPositionAndRotation(saved.position, saved.rotation); }
        }
#endif

        private void StartOceanPull(Vector3 start, Transform visual, bool effect = false)
        {
            OceanPull pull;
            if (oceanPool.Count > 0) pull = oceanPool.Pop();
            else
            {
                var lamb = ShellPart(transform);
                lamb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var trail = lamb.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial = bubbleRibbon;
                var water = new MaterialPropertyBlock();
                water.SetFloat("_Current", 1);
                trail.SetPropertyBlock(water);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.minVertexDistance = .045f;
                trail.endWidth = 0;
                trail.startColor = new Color(.42f, 1, 1, .9f);
                trail.endColor = new Color(.16f, .48f, 1, 0);
                pull = new OceanPull { Lamb = lamb, Wake = trail, StandIn = lamb.GetComponent<MeshRenderer>() };
            }
            pull.Progress = 0;
            pull.Effect = effect;
            int i = oceanSequence++ % 997;
            pull.Angle = i * 2.39996f;
            pull.Size = portalSheepSize;
            pull.Duration = .36f + .045f * (i % 4);
            Vector3 radial = new Vector3(Mathf.Cos(pull.Angle), 0, Mathf.Sin(pull.Angle));
            // Persist the launch point in the world. Only the destination tracks the player.
            pull.Start = start;
            pull.Bow = Vector3.up * .68f + radial * .38f;
            if (effect)
            {
                // Swim in from beyond the flock, including when the rolling ball is large.
                pull.Start += radial * (Mathf.Max(3f, radius) + 3f + i % 3)
                    + Vector3.up * (1.5f + 2f * Mathf.Sin(pull.Angle * 1.7f));
                pull.Bow += Vector3.Cross(Vector3.up, radial) * 1.2f;
                pull.Duration = .72f;
            }
            pull.Lamb.SetPositionAndRotation(pull.Start, Quaternion.identity);
            pull.Lamb.localScale = Vector3.one;
            pull.SceneVisual = visual;
            pull.StandIn.enabled = !visual;
            if (visual)
            {
                // Detach the original model before its NavMesh agent is retired.
                visual.SetParent(pull.Lamb, true);
                pull.Size = 1;
            }
            else pull.Lamb.localScale = Vector3.zero;
            pull.Lamb.gameObject.SetActive(true);
            pull.Wake.emitting = false;
            pull.Wake.Clear();
            pull.Wake.time = .18f;
            pull.Wake.startWidth = Mathf.Clamp(pull.Size * .38f, .12f, .31f);
            oceanPulls.Add(pull);
        }

        private void RecycleOceanPull(OceanPull pull)
        {
            pull.Wake.emitting = false;
            pull.Wake.Clear();
            if (pull.SceneVisual)
            {
                Destroy(pull.SceneVisual.gameObject);
                pull.SceneVisual = null;
            }
            pull.Lamb.gameObject.SetActive(false);
            oceanPool.Push(pull);
        }

        private void ClearOceanPulls()
        {
            foreach (var pull in oceanPulls) RecycleOceanPull(pull);
            oceanPulls.Clear();
        }

        private static Vector3 OceanPullPosition(OceanPull pull, Vector3 destination)
        {
            float t = pull.Progress;
            float travel = t * (.55f + .45f * t);
            return Vector3.Lerp(pull.Start, destination, travel) + pull.Bow * (4 * t * (1 - t));
        }

        private void TickOceanPulls(float dt)
        {
            if (oceanPulls.Count == 0 || dt <= 0) return;
            var center = playerCapsule.bounds.center;
            for (int i = oceanPulls.Count - 1; i >= 0; i--)
            {
                var pull = oceanPulls[i];
                pull.Progress += dt / pull.Duration;
                float t = pull.Progress;
                if (t >= 1)
                {
                    Vector3 spark = new Vector3(Mathf.Cos(pull.Angle), .5f, Mathf.Sin(pull.Angle));
                    EmitPearl(center + spark * .28f, spark * 2, .19f, .23f, .51f);
#if UNITY_EDITOR
                    LabOceanArrivals++;
#endif
                    RecycleOceanPull(pull);
                    oceanPulls.RemoveAt(i);
                    continue;
                }

                Vector3 position = OceanPullPosition(pull, center);
                float fade = Mathf.Clamp01((1 - t) * 9);
                if (pull.Effect) fade *= Mathf.Clamp01(t * 6);
                Vector3 inward = center - position;
                Quaternion heading = inward.sqrMagnitude > .00001f ? Quaternion.LookRotation(inward) : Quaternion.identity;
                if (pull.SceneVisual)
                    heading = Quaternion.Slerp(pull.Lamb.rotation, heading, 1 - Mathf.Exp(-9 * dt));
                pull.Lamb.SetPositionAndRotation(position, heading);
                pull.Lamb.localScale = Vector3.one * (pull.Size * fade);
                pull.Wake.emitting = fade > .05f;
            }
        }

        private void TickOcean(float dt)
        {
            if (!protectionShell)
            {
                protectionShell = Instantiate(lambFilmPrefab, transform);
                shellProperties = new MaterialPropertyBlock();
                shellRenderer = protectionShell.GetComponent<Renderer>();
                waterMaterial = new Material(Resources.Load<Shader>("ToyDash/BubbleLight"));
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
                var floor = arenaFloor ? arenaFloor.GetComponentsInChildren<Collider>() : System.Array.Empty<Collider>();
                if (floor.Length > 0)
                {
                    Bounds room = floor[0].bounds;
                    for (int i = 1; i < floor.Length; i++) room.Encapsulate(floor[i].bounds);
                    bubbleMaxDiameter = Mathf.Min(room.size.x, room.size.z) * .8f;
                }
            }

            var capsule = playerCapsule.bounds;
            if (!oceanSphere)
            {
                var sphere = new GameObject("Ocean catch sphere", typeof(MeshFilter), typeof(MeshRenderer));
                oceanSphere = sphere.transform;
                oceanSphere.SetParent(transform, true);
                sphere.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                var renderer = sphere.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = waterMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var properties = new MaterialPropertyBlock();
                properties.SetFloat("_CatchRadius", OceanCatchRadius);
                renderer.SetPropertyBlock(properties);
                oceanSphere.localScale *= 2 * OceanCatchRadius;
            }
            oceanSphere.position = capsule.center;
            oceanSphere.gameObject.SetActive(true);
            TickWaterLight();
            DrawReefFish();
            float schoolHeight = OceanCenter.y;
            foreach (var sheep in flock) DriftSheep(sheep, dt, schoolHeight, capsule.center);
            if (bubbleWave && bubbleWave.enabled) AdvanceBubbleWave();
            float baseDiameter = Mathf.Max(capsule.size.y, capsule.size.x, capsule.size.z) * 1.25f;
            float maxDiameter = bubbleMaxDiameter > 0f ? Mathf.Min(bubbleMaxDiameter, baseDiameter * 4f) : baseDiameter * 3f;
            float Diameter(int layers)
            {
                float growth = 1f - 1f / (1f + .06f * Mathf.Max(0, layers - 1));
                float original = Mathf.Lerp(Mathf.Min(baseDiameter, maxDiameter), maxDiameter, growth);
                float scaled = Mathf.Max(original * .5f, capsule.size.y * (1.05f + growth * .35f));
                return Mathf.Max(Mathf.Min(capsule.size.y, maxDiameter), scaled);
            }
            float diameter = Diameter(10);

            vacuumCount += CollectOceanSheep(oceanDue - vacuumCount, diameter);
            protectionShell.position = capsule.center;
            float age = Time.time - bubbleBirth;
            float impact = Mathf.Clamp01(1 - (Time.time - dentTime) / .32f);
            float pulse = 1 - .22f * Mathf.Exp(-age * 9) * Mathf.Cos(age * 22);
            protectionShell.localScale = Vector3.one * (diameter * pulse);
            shellProperties.SetVector("_Dent", new Vector4(dentDirection.x, dentDirection.y, dentDirection.z, impact * .13f));
            shellRenderer.SetPropertyBlock(shellProperties);
            protectionShell.gameObject.SetActive(true);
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
        }

        private void AdvanceBubbleWave()
        {
            float progress = Mathf.Clamp01((Time.time - waveStart) / WaveDuration);
            // The surge is visual only. Direct catches always use the live sphere center.
            waveRadius = Mathf.Lerp(waveInner, WaveRadius, progress);
            bubbleWave.transform.position = playerCapsule.bounds.center;
            bubbleWave.transform.localScale = Vector3.one * (2f * (waveRadius + .5f));
            waveProperties.SetVector("_Surge", new Vector4(waveRadius, progress, 0, 0));
            bubbleWave.SetPropertyBlock(waveProperties);
            bubbleWave.enabled = progress < 1;
        }

        // Hostile sheep retain Follows until purification.
        private bool CanBubbleHit(Sheep sheep) =>
            !(sheep.Follows && Round.Side == Polarity.Catch) && sheep.Agent && sheep.Agent.isOnNavMesh
            && !sheep.BubbleBouncing && !sheep.HammerReserved && !sheep.StarReserved
            && !sheep.MagnetPull && sheep.Trap == null;

        private int CollectOceanSheep(int limit, float diameter = 0)
        {
#if UNITY_EDITOR
            if (LabOceanEffectsOnly) return 0;
#endif
            if (limit <= 0 || flock.Count == 0 || OnStationTop(player.FootPosition)) return 0;
            var capsule = playerCapsule.bounds;
            int caught = 0;
            for (int i = flock.Count - 1; caught < limit && i >= 0; i--)
            {
                var sheep = flock[i];
                if (!CanBubbleHit(sheep)) continue;
                Vector3 center = sheep.Agent.transform.position + Vector3.up * .45f;
                if ((center - capsule.center).sqrMagnitude > OceanCatchRadius * OceanCatchRadius) continue;
                CatchBubbleSheep(sheep, center);
                caught++;
                if (diameter <= 0) continue;
                Vector3 contact = (center - capsule.center).normalized;
                BurstFilm(center, contact);
                if (!bubbleWave || !bubbleWave.enabled) StartBubbleWave(capsule.center, diameter * .5f);
            }
            return caught;
        }

        private void CatchBubbleSheep(Sheep sheep, Vector3 center)
        {
            // Wolves return as wool, while day sheep keep their own mesh and pose.
            bool wolf = Round.Side == Polarity.Chase && !sheep.NightWhite;
            StartOceanPull(center, wolf ? null : sheep.Visual);
#if UNITY_EDITOR
            LabScenePulls++;
#endif
            driftingFlock.Remove(sheep);
            SpawnCatchPop(sheep, amountOnly: true);
            RemoveGiftSheep(sheep);
        }

        private void BounceSheep(Sheep sheep, Vector3 start, Vector3 direction, float height = 2.5f, float distance = 4f)
        {
            Vector3 end = start + direction * distance;
            if (sheep.Agent.Raycast(end, out var edge)) end = edge.position;
            BeginSheepJump(sheep, start, end, direction, .75f, Vector3.up * height, true);
            sheep.BubbleBouncing = true;
        }
    }
}
