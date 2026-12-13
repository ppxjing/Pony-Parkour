using UnityEngine;

namespace ToyDash
{
    internal sealed class StarGiftVfx
    {
        private readonly Transform root;
        private readonly Material silk, light, stars;
        private readonly LineRenderer[] orbits = new LineRenderer[2];
        private readonly TrailRenderer[] ribbons = new TrailRenderer[2];
        private readonly LineRenderer wave;
        private readonly ParticleSystem sparks;
        private float nextSpark;
        private static readonly Color Gold = new Color(1f, .72f, .18f);

        public StarGiftVfx(Transform parent)
        {
            root = new GameObject("Star Gift VFX").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("ToyDash/GiftStar/StarSilk");
            silk = new Material(shader);
            light = new Material(shader);
            light.SetFloat("_Shape", 1);
            stars = new Material(shader);
            stars.SetFloat("_Shape", 2);
            for (int i = 0; i < 2; i++)
            {
                orbits[i] = Line("Orbit", 48);
                var trail = Child<TrailRenderer>("Rainbow Silk");
                trail.emitting = false;
                trail.sharedMaterial = silk;
                trail.time = .72f;
                trail.minVertexDistance = .055f;
                trail.numCornerVertices = 0;
                trail.startWidth = .48f;
                trail.endWidth = .09f;
                trail.startColor = Color.white;
                trail.endColor = Color.clear;
                ribbons[i] = trail;
            }
            wave = Line("Impact ring", 80);
            wave.loop = true;
            sparks = Child<ParticleSystem>("Candy sparks");
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0;
            main.maxParticles = 96;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,1,1,0));
            sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = stars;
        }

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(root, false);
            return child.AddComponent<T>();
        }

        private LineRenderer Line(string name, int points)
        {
            var line = Child<LineRenderer>(name);
            line.sharedMaterial = light;
            line.positionCount = points;
            line.useWorldSpace = true;
            line.enabled = false;
            return line;
        }

        private void Spark(Vector3 point, Vector3 velocity, float size, Color color, float lifetime)
        {
            sparks.Emit(new ParticleSystem.EmitParams {
                position = point, velocity = velocity, startColor = color,
                startSize = size, startLifetime = lifetime
            }, 1);
        }

        public void Charge(Vector3 center, Quaternion facing, float elapsed, float scale)
        {
            for (int i = 0; i < 2; i++)
            {
                var line = orbits[i];
                line.enabled = true;
                line.widthMultiplier = .16f * scale;
                line.startColor = new Color(1,.6f,.18f,.18f);
                line.endColor = Gold;
                var tilt = facing * Quaternion.Euler(0, 0, i == 0 ? 22 : -22);
                for (int j = 0; j < line.positionCount; j++)
                {
                    float a = elapsed * 9 + i * Mathf.PI + j * .105f;
                    var offset = new Vector3(.82f * Mathf.Cos(a), .16f * Mathf.Sin(a), .62f * Mathf.Sin(a));
                    line.SetPosition(j, center + tilt * offset * scale);
                }
            }
            if (elapsed < nextSpark) return;
            nextSpark = elapsed + .075f;
            Spark(orbits[0].GetPosition(47), Vector3.up * .3f, .36f, Gold, .32f);
        }

        public void Impact(Bounds bounds)
        {
            foreach (var line in orbits) line.enabled = false;
            nextSpark = 0;
            var center = bounds.center + Vector3.up * bounds.extents.y * .5f;
            Spark(center, Vector3.zero, 2.1f, Color.white, .16f);
            for (int i = 0; i < 18; i++)
            {
                float a = i * 2.4f;
                var direction = new Vector3(Mathf.Cos(a), .15f + (i%5)*.32f, Mathf.Sin(a));
                Spark(center, direction * 3.6f, .28f + .09f*(i%3), Gold, .36f + .04f*(i%4));
            }
            wave.enabled = true;
            wave.transform.position = new Vector3(center.x, bounds.min.y + .08f, center.z);
        }

        public void Sprint(Bounds bounds, Quaternion facing, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / .38f);
            wave.enabled = t < 1;
            if (wave.enabled)
            {
                wave.widthMultiplier = .38f * (1-t);
                wave.startColor = wave.endColor = new Color(1,.76f,.28f,1-t*t);
                float radius = .2f + 2.5f * (1-(1-t)*(1-t));
                for (int i = 0; i < wave.positionCount; i++)
                {
                    float a = i * 2 * Mathf.PI / wave.positionCount;
                    wave.SetPosition(i, wave.transform.position + new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)) * radius);
                }
            }
            for (int i = 0; i < ribbons.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                float a = elapsed * 14;
                var offset = new Vector3(side * (.24f + .14f*Mathf.Sin(a)), side*.16f*Mathf.Cos(a), -.3f);
                var ribbon = ribbons[i];
                ribbon.transform.position = bounds.center + facing * offset;
                if (!ribbon.emitting)
                {
                    ribbon.Clear();
                    ribbon.emitting = true;
                    ribbon.AddPosition(ribbon.transform.position);
                }
            }
            if (elapsed < nextSpark) return;
            nextSpark = elapsed + .04f;
            Spark(bounds.center + facing * new Vector3(.46f*Mathf.Sin(elapsed*33),0,-.5f),
                Vector3.up*.55f, .34f, Gold, .55f);
        }

        public void Stop(bool clear)
        {
            nextSpark = 0;
            wave.enabled = false;
            foreach (var line in orbits) line.enabled = false;
            foreach (var ribbon in ribbons)
            {
                ribbon.emitting = false;
                if (clear) ribbon.Clear();
            }
            if (clear) sparks.Clear();
        }

        public void Dispose()
        {
            Object.Destroy(silk);
            Object.Destroy(light);
            Object.Destroy(stars);
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
