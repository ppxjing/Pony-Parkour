using UnityEngine;
using UnityEngine.AI;
using HunterOrPrey;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        enum Wave { Pursuit, Closing, Rush, Relief }
        Wave wave;
        readonly System.Random weather = new System.Random();
        float waveAge, waveDuration, stormAge, nextBolt, boltAge, boltPower;
        float pressure, beatWait, recentHits, sampleWait, packDensity;
        int frontCount;
        bool stormMuted;
        internal Vector4 StormLight { get; private set; } // night, flash, power cut, rush
        readonly Sheep[] front = new Sheep[8];
        readonly float[] gaps = new float[8];
        AudioSource rain, pack, drums, beat, howl, thunder;
        AudioSource[] stormSources;
        const float HowlInterval = 8f;
        float howlWait;
        bool nightHowling, howlPaused;

        // The clock belongs to the night, even when a gift temporarily replaces the weather.
        void TickNightHowl()
        {
            bool paused = Round.Status == RoundStatus.Paused || SheepHud.CinematicPlaying || Time.deltaTime <= 0;
            if (Round.Side != Polarity.Chase || (Round.Status != RoundStatus.Playing && Round.Status != RoundStatus.Paused))
            {
                if (nightHowling && howl) howl.Stop();
                nightHowling = howlPaused = false;
                return;
            }
            if (paused)
            {
                if (nightHowling && !howlPaused) { howl.Pause(); howlPaused = true; }
                return;
            }
            if (!howl) howl = StormSource("Howl",false);
            if (howlPaused) { howl.UnPause(); howlPaused = false; }
            howl.volume = HunterSettings.Effects * .47f;
            howlWait = nightHowling ? howlWait - Time.deltaTime : 0;
            nightHowling = true;
            if (howlWait > .0001f) return;
            howlWait += HowlInterval;
            if (howl.clip) howl.Play();
        }

        Light windowFlash, roomLamp, shepherdLight;
        LineRenderer[] forestBolts;
        float boltWidth;
        const float ForestBoltDuration = .44f;
        float lampIntensity, lampDip, nextNoise;
        AudioSource roomNoise;
        AudioClip clatter, slam;
        readonly System.Collections.Generic.List<Renderer> toys = new();
        readonly System.Collections.Generic.List<Renderer> windows = new();

        float RangeSeconds(float min, float max) => Mathf.Lerp(min,max,(float)weather.NextDouble());

        AudioSource StormSource(string clip, bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.clip = Resources.Load<AudioClip>("ToyDash/Storm/" + clip);
            source.volume = 0;
            source.priority = loop ? 165 : 110;
            return source;
        }

        void BeginStorm()
        {
            if (!windowFlash)
            {
                var lamp = new GameObject(ForestActive ? "Forest lightning" : "Lightning through bedroom window");
                lamp.transform.SetParent(transform,false);
                windowFlash = lamp.AddComponent<Light>();
                windowFlash.enabled = false;
                windowFlash.type = ForestActive ? LightType.Point : LightType.Spot;
                windowFlash.spotAngle = 105;
                windowFlash.color = new Color(.56f,.76f,1);
                windowFlash.shadows = ForestActive ? LightShadows.None : LightShadows.Hard;
                windowFlash.shadowStrength = .68f;
                windowFlash.shadowCustomResolution = 512;
                var fill = new GameObject("Shepherdess warm fill");
                fill.transform.SetParent(transform,false);
                shepherdLight = fill.AddComponent<Light>();
                shepherdLight.type = LightType.Point;
                shepherdLight.color = new Color(1,.72f,.42f);
                shepherdLight.intensity = 3.5f;
                shepherdLight.shadows = LightShadows.None;
                if (!ForestActive) foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    if (r.gameObject.scene != gameObject.scene) continue;
                    if (r.name == "Window_02") windows.Add(r);
                    else if (r.name.StartsWith("Wood_Toy_") || r.name.StartsWith("Book_")) toys.Add(r);
                }
                if (!ForestActive) foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.name == "Point light" && light.gameObject.scene == gameObject.scene)
                        roomLamp = light;
                var emitter = new GameObject("Storm room sounds");
                emitter.transform.SetParent(transform,false);
                roomNoise = emitter.AddComponent<AudioSource>();
                roomNoise.playOnAwake = false;
                roomNoise.spatialBlend = .78f;
                roomNoise.dopplerLevel = 0;
                roomNoise.rolloffMode = AudioRolloffMode.Linear;
                roomNoise.maxDistance = 32;
                clatter = Resources.Load<AudioClip>("ToyDash/Storm/Clatter");
                slam = Resources.Load<AudioClip>("ToyDash/Storm/Slam");
            }
            if (roomLamp) lampIntensity = roomLamp.intensity;
            lampDip = 0;
            nextNoise = RangeSeconds(6,9);
            if (stormSources == null)
                stormSources = new[] { rain = StormSource("Rain",true), pack = StormSource("Pack",true),
                    drums = StormSource("Drums",true), beat = StormSource("Beat",false),
                    thunder = StormSource("Thunder",false), roomNoise };
            foreach (var source in stormSources)
            {
                source.volume = 0;
                if (source.loop && source.clip) source.Play();
            }
            nextBolt = RangeSeconds(2,4);
            boltAge = 12;
            SetWave(Wave.Pursuit);
        }

        void EndStorm()
        {
            if (waveDuration <= 0) return;
            if (windowFlash) windowFlash.enabled = false;
            if (forestBolts != null) foreach (var arc in forestBolts) arc.enabled = false;
            if (shepherdLight) shepherdLight.enabled = false;
            if (roomLamp) roomLamp.intensity = lampIntensity;
            if (stormSources != null && waveDuration > 0)
                foreach (var source in stormSources) if (source) source.Stop();
            stormAge = waveDuration = waveAge = pressure = recentHits = packDensity = sampleWait = beatWait = 0;
            stormMuted = false;
            wave = Wave.Pursuit;
            frontCount = 0;
            System.Array.Clear(front,0,front.Length);
            StormLight = Vector4.zero;
            if (wolfMaterial)
            {
                wolfMaterial.SetFloat("_RushGlow",0);
                wolfMaterial.SetVector("_StormTarget",Vector4.zero);
            }
        }

        void SetWave(Wave next)
        {
            wave = next;
            waveAge = 0;
            waveDuration = next switch {
                Wave.Pursuit => RangeSeconds(8,15),
                Wave.Closing => RangeSeconds(4,7),
                Wave.Rush => RangeSeconds(3,5),
                _ => RangeSeconds(5,10)
            };
            if (wave == Wave.Rush && boltAge > 6) Strike(1);
            sampleWait = 0;
        }

        void Strike(float power)
        {
            Vector3 feet = player.FootPosition;
            if (ForestActive && view) PlaceForestBolt(feet);
            float best = float.PositiveInfinity;
            foreach (var pane in windows)
            {
                if (!pane || !pane.enabled) continue;
                var center = pane.bounds.center;
                float distance = Vector3.Distance(feet,center);
                if (distance >= best || distance < 1) continue;
                best = distance;
                windowFlash.transform.position = Vector3.MoveTowards(center,feet,.55f) + Vector3.up*.4f;
                windowFlash.transform.LookAt(feet);
                windowFlash.range = distance*1.65f+3;
            }
            boltPower = power;
            boltAge = 0;
            nextBolt = RangeSeconds(12,21);
        }

        // A single world-space strike at the edge of the view. Keep its shape fixed while fading.
        void PlaceForestBolt(Vector3 feet)
        {
            if (forestBolts == null)
            {
                EnsureBoltMaterial();
                forestBolts = new LineRenderer[3];
                for (int i=0; i<forestBolts.Length; i++)
                {
                    var arc = forestBolts[i] = new GameObject("Forest bolt").AddComponent<LineRenderer>();
                    arc.transform.SetParent(windowFlash.transform,false);
                    arc.sharedMaterial = wolfBoltInk;
                    arc.useWorldSpace = true;
                    arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    arc.receiveShadows = false;
                    arc.numCornerVertices = 2;
                    arc.positionCount = i == 0 ? 19 : 8;
                }
            }
            float x = RangeSeconds(.18f,.32f);
            if (weather.Next(2) == 0) x = 1-x;
            var ray = view.ViewportPointToRay(new Vector3(x,.73f,0));
            float distance = Mathf.Clamp((ray.origin.y-feet.y)/Mathf.Max(.01f,-ray.direction.y),14,34);
            var ground = ray.GetPoint(distance);
            ground.y = feet.y;
            var right = view.transform.right;
            var top = ground + (Vector3.up*.78f + right*RangeSeconds(-.19f,.19f))*distance;
            windowFlash.transform.position = ground + Vector3.up * 2.5f;
            windowFlash.range = 9;
            boltWidth = distance * .021f;
            for (int i=0; i<forestBolts.Length; i++)
            {
                var arc = forestBolts[i];
                var start = i == 0 ? top : forestBolts[0].GetPosition(i==1 ? 11 : 14);
                var end = i == 0 ? ground : start + ((i==1 ? right : -right)*.12f - Vector3.up*.14f)*distance;
                for (int j=0; j<arc.positionCount; j++)
                {
                    float t = j/(float)(arc.positionCount-1);
                    float jitter = j==0 || j==arc.positionCount-1 ? 0 : RangeSeconds(-1,1);
                    arc.SetPosition(j, Vector3.Lerp(start,end,t) + right * jitter * distance * (i==0 ? .037f : .016f));
                }
            }
        }

        void FadeForestBolt()
        {
            if (forestBolts == null || boltAge >= ForestBoltDuration && !forestBolts[0].enabled) return;
            float fade = Mathf.SmoothStep(1,0,boltAge/ForestBoltDuration);
            windowFlash.enabled = fade > 0;
            windowFlash.intensity = 5 * boltPower * fade;
            for (int i=0; i<forestBolts.Length; i++)
            {
                var arc = forestBolts[i];
                arc.enabled = fade > 0;
                arc.startWidth = boltWidth * fade * (i==0 ? 1 : .54f);
                arc.endWidth = arc.startWidth * (i==0 ? .68f : .1f);
            }
        }

        // Keep a short, distance-sorted list. Never redirect the king or agents in transit.
        void SampleFront(Vector3 feet)
        {
            frontCount = 0;
            int nearby = 0;
            foreach (var s in flock)
            {
                if (s == king || s.Trap != null || s.Boosted || s.MagnetPull || s.BubbleBouncing ||
                    s.JumpDuration > 0 || !s.CloseAttacker || actionTime < s.RecoverUntil ||
                    !s.Agent.isOnNavMesh || s.Agent.isOnOffMeshLink) continue;
                var delta = s.Agent.transform.position - feet;
                if (Mathf.Abs(delta.y) > 1.3f || delta.sqrMagnitude > 100) continue;
                float gap = delta.magnitude;
                if (gap < 5) nearby++;
                int i = frontCount;
                while (i > 0 && gaps[i-1] > gap)
                {
                    if (i < front.Length) { front[i] = front[i-1]; gaps[i] = gaps[i-1]; }
                    i--;
                }
                if (i == front.Length) continue;
                front[i] = s;
                gaps[i] = gap;
                frontCount = Mathf.Min(front.Length,frontCount+1);
            }
            packDensity = Mathf.Clamp01(nearby / 12f);
        }

        void DirectFront(Sheep s, Vector3 position, Vector3 feet, NavMeshQueryFilter filter,
            ref float speed, ref Vector3 target)
        {
            if (wave != Wave.Closing && wave != Wave.Rush) return;
            int i = System.Array.IndexOf(front,s,0,frontCount);
            if (i < 0 || s.Boosted || actionTime < s.RecoverUntil) return;
            float strength = StormLight.w;
            float gap = (feet-position).magnitude;
            speed *= 1 + strength * (i < 4 ? .15f : .08f) * Mathf.InverseLerp(.7f,2f,gap);
            if (i < 4 || gap < 2 || gap > 7 || escapeHeading == Vector3.zero) return;
            // Intercept on the shoulders of the escape lane. Leave the centre open.
            Vector3 side = Vector3.Cross(Vector3.up,escapeHeading);
            float sign = Vector3.Dot(position-feet,side) >= 0 ? 1 : -1;
            Vector3 flank = feet + (escapeHeading * .78f + side * sign * 1.3f) * strength;
            if (NavMesh.SamplePosition(flank,out var landing,.45f,filter) &&
                !NavMesh.Raycast(position,landing.position,out _,filter)) target = landing.position;
        }

        void TickStorm(Vector3 feet, bool blocked)
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (waveDuration == 0) BeginStorm();
            if (stormMuted) MuteStorm(false);
            stormAge += dt;
            waveAge += dt;
            recentHits = Mathf.Max(0,recentHits-dt);
            if ((blocked || recentHits > 2.1f) && wave != Wave.Relief) SetWave(Wave.Relief);
            if (waveAge >= waveDuration && !blocked)
                SetWave(wave == Wave.Relief ? Wave.Pursuit : (Wave)((int)wave + 1));
            sampleWait -= dt;
            if (sampleWait <= 0) { SampleFront(feet); sampleWait = .18f; }
            float surge = wave == Wave.Closing ? .55f * waveAge/waveDuration :
                wave == Wave.Rush ? Mathf.Lerp(.55f,1,Mathf.Clamp01(waveAge*3)) : 0;
            float near = frontCount == 0 ? 0 : Mathf.InverseLerp(4,.75f,gaps[0]);
            float risk = blocked ? 0 : Mathf.Clamp01(near*.54f + packDensity*.23f + recentHits*.15f + surge*.23f);
            pressure = Mathf.MoveTowards(pressure,risk,dt*(risk > pressure ? 2 : .45f));

            nextBolt -= dt;
            if (nextBolt <= 0 && wave != Wave.Closing) Strike(RangeSeconds(.42f,.86f));
            float delay = Mathf.Lerp(1.65f,.52f,boltPower);
            float fx = HunterSettings.Effects;
            if (boltAge < delay && boltAge+dt >= delay && thunder.clip)
            {
                thunder.volume = fx * boltPower * .73f;
                thunder.pitch = RangeSeconds(.87f,1.08f);
                thunder.Play();
            }
            boltAge += dt;
            float flash = .22f * boltPower * Mathf.Exp(-boltAge*4);
            if (ForestActive) FadeForestBolt();
            else
            {
                windowFlash.enabled = windows.Count > 0 && flash > .06f;
                windowFlash.intensity = flash*3.2f;
            }
            float outage = boltPower >= .8f ? .25f * Mathf.SmoothStep(0,1,(boltAge-.45f)*6) *
                Mathf.SmoothStep(1,0,(boltAge-1.55f)/.95f) : 0;
            nextNoise -= dt;
            if (nextNoise <= 0 && boltAge > 3 && nextBolt > 3 && pressure < .8f &&
                (wave == Wave.Pursuit || wave == Wave.Relief) && toys.Count > 0)
            {
                nextNoise = RangeSeconds(13,25);
                var prop = toys[weather.Next(toys.Count)];
                if (prop)
                {
                    lampDip = .6f;
                    roomNoise.transform.position = prop.bounds.center;
                    roomNoise.clip = weather.Next(3) == 0 ? slam : clatter;
                    roomNoise.volume = fx * .56f;
                    roomNoise.pitch = RangeSeconds(.83f,1.12f);
                    if (roomNoise.clip) roomNoise.Play();
                }
            }
            lampDip = Mathf.Max(0,lampDip-dt);
            if (roomLamp) roomLamp.intensity = lampIntensity*(1-outage)*(1-lampDip);
            StormLight = new Vector4(Mathf.Clamp01(stormAge),flash,outage,surge);
            float height = Mathf.Max(.1f,playerCapsule.bounds.size.y);
            Vector3 focus = feet + Vector3.up * (.68f*height);
            shepherdLight.enabled = true;
            shepherdLight.range = height*1.32f;
            shepherdLight.transform.position = focus + Vector3.up * (.32f*height)
                - (view ? view.transform.forward : player.transform.forward) * (.4f*height);
            if (wolfMaterial)
            {
                wolfMaterial.SetFloat("_RushGlow",surge);
                wolfMaterial.SetVector("_StormTarget",new Vector4(focus.x,focus.y,focus.z,height));
            }
            rain.volume = fx * StormLight.x * .33f;
            pack.volume = fx * (.09f + packDensity*.22f + pressure*.14f) * (frontCount>0 ? 1 : 0);
            drums.volume = Mathf.MoveTowards(drums.volume,HunterSettings.Music*(.24f*pressure + .38f*surge),dt*.5f);
            beatWait -= dt;
            if (pressure > .44f && beatWait <= 0 && beat.clip)
            {
                beat.volume = fx * .48f * Mathf.InverseLerp(.4f,1,pressure);
                beat.Play();
                beatWait = 60 / Mathf.Lerp(85,160,pressure);
            }
        }

        void MuteStorm(bool pause)
        {
            if (stormMuted == pause || waveDuration == 0) return;
            stormMuted = pause;
            foreach (var source in stormSources)
                if (pause) source.Pause(); else source.UnPause();
        }
    }
}
