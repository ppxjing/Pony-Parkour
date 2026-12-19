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
        private Transform lambFilmPrefab;
        private ParticleSystem pearls;
        private Material pearlMaterial;
        private float lambElapsed;
        internal float DeepSeaBlend => 0f;

        private void CreateBubbleEffects()
        {
            var shader = Resources.Load<Shader>("ToyDash/BubbleLight");
            pearlMaterial = new Material(shader);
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

        private float flockFlight;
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

        readonly Transform[] lambFilms = new Transform[6];
        readonly Transform[] bubbleLambs = new Transform[6];
        readonly int[] lambStages = new int[6];
        float lambImpact = float.NegativeInfinity, lambStrength;
        int lambBatch;

        void ClearLambFilms()
        {
            lambBatch = 0;
            lambImpact = float.NegativeInfinity;
            for (int i = 0; i < lambFilms.Length; i++)
            {
                lambStages[i] = 0;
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

        void PlaceLambFilm(Transform film, Vector3 position, float diameter, float arc)
        {
            if (!view) { film.position = position; return; }
            var point = view.WorldToViewportPoint(position);
            float depth = Mathf.Max(point.z, view.nearClipPlane + diameter);
            float span = view.orthographic ? 2 * view.orthographicSize :
                2 * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            float pad = Mathf.Min(.22f, .55f * diameter / span);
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
            var target = radius > 0 ? ball.position : player.FootPosition + forward * unitSize + Vector3.up * unitSize * .5f;
            float size = Mathf.Max(unitSize * 1.45f, playerCapsule.bounds.size.y * .39f, radius * .38f);
            for (int i = 0; i < lambFilms.Length; i++)
            {
                bool last = i == lambFilms.Length - 1;
                float t = age - i * .19f;
                if (t < 0 || lambStages[i] == 4) continue;
                if (!lambFilms[i])
                {
                    lambFilms[i] = Instantiate(lambFilmPrefab, transform);
                    bubbleLambs[i] = ShellPart(lambFilms[i]);
                    bubbleLambs[i].localScale = Vector3.one * .76f;
                }
                var film = lambFilms[i];
                float d = size * (last ? 1.36f : .92f + .065f * (i % 3));
                float side = i % 2 == 0 ? -1 : 1;
                float hop = Mathf.Clamp01((t - .84f) / .58f);
                float arc = Mathf.Clamp01((t - 1.68f) / (last ? 1.02f : .74f));
                float yScale = 1 - .38f * Mathf.Clamp01(1 - Mathf.Abs(t - .78f) / .09f)
                    - .54f * Mathf.Clamp01(1 - Mathf.Abs(t - 1.55f) / .14f)
                    + .22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(arc * 4));
                float width = d / Mathf.Sqrt(yScale);
                film.localScale = new Vector3(width, d * yScale, width);
                float lane = 1.05f + .58f * (i / 2) + .58f * (1 - hop);
                var ground = target + right * (side * (radius + lane * size)) + forward * size * (1 - hop);
                ground = LambBounceBase(ground, player.FootPosition.y, size);
                float fall = Mathf.Clamp01(t / .72f);
                var start = ground + Vector3.up * (d * yScale * .5f + size * (3.6f * (1 - fall * fall) + 4 * hop * (1 - hop)));
                var normal = last ? Vector3.up : (Vector3.up + right * side).normalized;
                var contact = target + normal * radius;
                var position = Vector3.Lerp(start, contact, arc) +
                    Vector3.up * (4 * arc * (1 - arc) * (size * (last ? 3.2f : 1.8f) + radius * .48f));
                PlaceLambFilm(film, position, d, arc);
                bubbleLambs[i].rotation = Quaternion.LookRotation(-forward) *
                    Quaternion.Euler(0, side * 24, side * (35 * Mathf.Sin(5 * t) + 360 * arc));
                int stage = arc >= 1 ? 4 : t >= 1.68f ? 3 : t >= 1.42f ? 2 : t >= .72f ? 1 : 0;
                film.gameObject.SetActive(stage < 4);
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
                lambImpact = actionTime;
                lambStrength = last ? .29f : .105f;
                Round.ApplyGiftSheep(lambBatch);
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
            if (pearls) pearls.Clear();
            lambElapsed = 0;

            LandBubbleFlock();
            ProtectionSeconds = BubbleFlightSeconds = flockFlight = 0;
            BubbleCombo = 0;
            if (player) player.SetBubbleFlight(false);

        }

        private void TickProtectionBubble()
        {
            if (BubbleCombo > 0)
            {
                lambElapsed += Time.deltaTime;
                TickLambFilms(lambElapsed);
                if (lambElapsed < 4f) return;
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
                if (!lambFilmPrefab)
                {
                    // Only lambs instantiate the film. Never attach a shell to the player.
                    var prefab = Resources.Load<GameObject>("ToyDash/ProtectionBubble");
                    lambFilmPrefab = prefab.transform;
                    CreateBubbleEffects();
                }
                TickLambFilms(0);
            }
        }

        private void BounceSheep(Sheep sheep, Vector3 start, Vector3 direction, float height = 2.5f)
        {
            Vector3 end = start + direction * 4f;
            if (sheep.Agent.Raycast(end, out var edge)) end = edge.position;
            BeginSheepJump(sheep, start, end, direction, .75f, Vector3.up * height, true);
            sheep.BubbleBouncing = true;
        }
    }
}
