using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    internal sealed class DiscoStage : MonoBehaviour
    {
        private readonly List<Material> materials = new();
        private readonly List<(Light lamp, Color color)> daylight = new();
        private readonly Transform[] arms = new Transform[2], shoes = new Transform[2], beams = new Transform[2];
        private readonly Material[] tiles = new Material[4];
        private readonly List<Transform> cones = new();
        private Transform platform, body, ball;
        private Material blue, gold, pink, ice, white, dark, red;
        private AudioSource song;
        private ParticleSystem confetti;
        private Color ambient;
        private float age;
        private bool paused, restored, burst;
        public float Sway { get; private set; }
        public float Hop { get; private set; }
        public float Lift { get; private set; }
        public float Framing { get; private set; }
        public bool Gathering => age < 2.4f;

        private Material Paint(Color color, float glow = .25f, Shader shader = null)
        {
            var material = new Material(shader ? shader : Shader.Find("Standard")) { color = color };
            if (!shader)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * glow);
                material.SetFloat("_Glossiness", .68f);
                material.enableInstancing = true;
            }
            materials.Add(material);
            return material;
        }

        private static Transform Pivot(Transform parent, string label, Vector3 point)
        {
            var node = new GameObject(label).transform;
            node.SetParent(parent, false);
            node.localPosition = point;
            return node;
        }

        private static Transform Part(Transform parent, PrimitiveType shape, Material paint, Vector3 point, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(shape);
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = point;
            part.transform.localScale = size;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part.transform;
        }

        private static Transform Oval(Transform parent, Material paint, Vector3 point, Vector3 size) =>
            Part(parent, PrimitiveType.Sphere, paint, point, size);

        private static Transform Rod(Transform parent, Material paint, Vector3 a, Vector3 b, float width)
        {
            var rod = Part(parent, PrimitiveType.Cylinder, paint, (a + b) / 2, new(width, (a-b).magnitude / 2, width));
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, b-a);
            return rod;
        }

        // Round extruded strokes keep the numerals legible when viewed from the side.
        private static void Stroke(Transform parent, Material paint, float width, params Vector3[] points)
        {
            for (int i = 0; i < points.Length; i++)
            {
                Oval(parent, paint, points[i], Vector3.one * width);
                if (i > 0) Rod(parent, paint, points[i-1], points[i], width);
            }
        }

        internal void Begin()
        {
            ambient = RenderSettings.ambientLight;
            foreach (var lamp in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (lamp.type == LightType.Directional) daylight.Add((lamp, lamp.color));

            blue = Paint(new Color(.035f,.31f,1), .62f);
            pink = Paint(new Color(1,.035f,.43f), 1.4f);
            ice = Paint(new Color(.03f,.83f,1), 1.4f);
            gold = Paint(new Color(1,.59f,.03f), .65f);
            dark = Paint(new Color(.035f,.029f,.09f));
            white = Paint(Color.white, .65f);
            red = Paint(new Color(.92f,.04f,.07f), .55f);
            platform = Pivot(transform, "Brick turntable", Vector3.zero);
            BuildLeader();
            BuildFloor();
            BuildLights();
            song = gameObject.AddComponent<AudioSource>();
            song.clip = Resources.Load<AudioClip>("ToyDash/SixSevenChorus") ?? Resources.Load<AudioClip>("ToyDash/WakeOwner");
            song.volume = .76f * PlayerPrefs.GetFloat("hunter-menu-music-volume", .65f);
            song.priority = 32;
            song.Play();
            AnimateStage();
        }

        internal Vector3 HeadAnchor => body.TransformPoint(new Vector3(0, 2.25f, 0));
        internal bool LeaderVisible => body && body.gameObject.activeInHierarchy && platform.localScale.y > .5f;

        private void BuildLeader()
        {
            var leader = Pivot(platform, "Leader", new(0,-.47f,0));
            leader.localScale = Vector3.one * 4f;
            body = Pivot(leader, "Six Seven", new(0,2.8f,0));
            var loop = new Vector3[17];
            for (int i = 0; i < loop.Length; i++)
            {
                float angle = i * Mathf.PI / 8;
                loop[i] = new(-.91f + .74f * Mathf.Cos(angle), -.42f + .7f * Mathf.Sin(angle), 0);
            }
            Stroke(body, blue, .59f, loop);
            Stroke(body, blue, .59f, new(-1.65f,-.42f,0), new(-1.57f,.26f,0), new(-1.25f,.79f,0), new(-.62f,1.26f,0));
            Stroke(body, blue, .61f, new(.08f,1.22f,0), new(1.77f,1.22f,0), new(.66f,-1.11f,0));
            Stroke(body, gold, .14f, new(-1.95f,.64f,.1f), new(-1.69f,1.52f,.1f), new(-.91f,1.95f,.1f),
                new(0,2.07f,.1f), new(.91f,1.95f,.1f), new(1.69f,1.52f,.1f), new(1.95f,.64f,.1f));
            Rod(body,dark,new(-.85f,.81f,-.39f),new(.85f,.81f,-.39f),.14f);
            Oval(body,dark,new(0,.28f,-.34f),new(.81f,.4f,.15f));
            Oval(body,white,new(0,.34f,-.41f),new(.65f,.19f,.06f));
            for (int i = 0; i < 2; i++)
            {
                int side = i*2-1;
                Oval(body,gold,new(side*1.94f,.68f,0),new(.55f,1,.82f));
                Oval(body,dark,new(side*.64f,.81f,-.44f),new(1.31f,.8f,.27f));
                Rod(body,ice,new(side*.64f-.27f,.83f,-.575f),new(side*.64f-.09f,1,-.575f),.05f);
                arms[i] = Pivot(body,"Palm up",new(side*1.32f,.02f,.14f));
                Stroke(arms[i],dark,.2f,Vector3.zero,new(side*.99f,-.46f,0),new(side*1.78f,.03f,-.38f));
                Oval(arms[i],white,new(side*1.9f,.09f,-.4f),new(.83f,.34f,.61f));
                for (int f = 0; f < 4; f++)
                    Oval(arms[i],white,new(side*2.26f,.17f,-.62f+f*.15f),new(.46f,.18f,.17f));
                Oval(arms[i],white,new(side*1.81f,.29f,-.58f),new(.23f,.43f,.21f));
                shoes[i] = Pivot(leader,"Sneaker",new(side*1.17f,.62f,0));
                Oval(shoes[i],white,new(0,0,-.13f),new(1.28f,.29f,1.36f));
                Oval(shoes[i],red,new(0,.19f,-.13f),new(1.24f,.62f,1.3f));
                for (int j=0;j<3;j++)
                    Rod(shoes[i],white,new(-.24f,.41f-j*.05f,-.37f-j*.12f),new(.24f,.41f-j*.05f,-.37f-j*.12f),.06f);
                Rod(body,dark,new(side*.85f,-1,0),new(side*1.17f,-2.06f,0),.28f);
            }
        }

        private void BuildFloor()
        {
            Material[] palette = { pink, gold, blue, ice };
            Part(platform,PrimitiveType.Cylinder,dark,new(0,.2f,0),new(5.9f,.2f,5.9f));
            for (int i=0;i<24;i++)
            {
                var brick = Pivot(platform,"Brick",Vector3.zero);
                brick.localRotation = Quaternion.Euler(0,i*15,0);
                Part(brick,PrimitiveType.Cube,palette[i%4],new(0,.22f,2.85f),new(.74f,.44f,.57f));
                Part(brick,PrimitiveType.Cylinder,palette[i%4],new(0,.47f,2.85f),new(.34f,.05f,.34f));
            }
            for (int i=0;i<4;i++) tiles[i] = Paint(palette[i].color);
            for (int row=0;row<8;row++)
                for (int col=-2;col<=2;col++)
                    Part(platform,PrimitiveType.Cube,tiles[(row+col+2)%4],new(col*.86f,.015f,-3.5f-row*.86f),new(.8f,.035f,.8f));
        }

        private void BuildLights()
        {
            var shader = Resources.Load<Shader>("ToyDash/DiscoBeam");
            for (int i=0;i<2;i++)
            {
                int side = i*2-1;
                var tint = i == 0 ? ice : pink;
                var tower = Pivot(platform,"Speaker",new(side*7.6f,0,1.7f));
                Part(tower,PrimitiveType.Cube,dark,new(0,2,0),new(1.74f,4,1.3f));
                for (int j=0;j<3;j++)
                {
                    Oval(tower,tint,new(0,.8f+j*1.23f,-.66f),new(1.2f,1.2f,.1f));
                    cones.Add(Oval(tower,dark,new(0,.8f+j*1.23f,-.72f),new(1,1,.23f)));
                }
                beams[i] = Pivot(tower,"Sweep",new(0,4,0));
                if (shader)
                    Part(beams[i],PrimitiveType.Quad,Paint(tint.color,0,shader),new(0,5,0),new(4,10,1));
                var lamp = Pivot(tower,"Wash",new(-side,3,-3)).gameObject.AddComponent<Light>();
                lamp.color = tint.color;
                lamp.range = 9;
                lamp.intensity = 3;
            }
            ball = Oval(platform,white,new(0,10.85f,0),Vector3.one*1.15f);
            for (int j=0;j<4;j++)
                for (int k=0;k<12;k++)
                {
                    var tile = Pivot(ball,"Mirror",Vector3.zero);
                    tile.localRotation = Quaternion.Euler(j*22-33,k*30,0);
                    Part(tile,PrimitiveType.Cube,(j+k)%2==0 ? ice : blue,new(0,0,.49f),new(.2f,.17f,.04f));
                }
            confetti = Pivot(platform,"Confetti",new(0,5,-.6f)).gameObject.AddComponent<ParticleSystem>();
            confetti.Stop();
            var main = confetti.main;
            main.startLifetime = 2.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1,4);
            main.startSize = new ParticleSystem.MinMaxCurve(.045f,.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(ice.color,pink.color);
            main.gravityModifier = .45f;
            var shape = confetti.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 2.4f;
            var emission = confetti.emission;
            emission.enabled = false;
            var renderer = confetti.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = gold;
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = platform.GetComponentInChildren<MeshFilter>().sharedMesh;
            confetti.Play();
        }

        internal void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (paused) { song.Pause(); confetti.Pause(); }
            else { song.UnPause(); confetti.Play(); }
        }

        internal bool Advance()
        {
            age += Time.deltaTime;
            if (song.isPlaying && song.time > 0 && Mathf.Abs(song.time-age) < .25f)
                age = song.time;
            if (age >= 12) return false;
            AnimateStage();
            return true;
        }

        private void AnimateStage()
        {
            float night = Mathf.SmoothStep(0,1,age*2) * Mathf.Clamp01(12-age);
            RenderSettings.ambientLight = Color.Lerp(ambient,new Color(.12f,.09f,.31f),night);
            foreach (var (lamp,color) in daylight)
                if (lamp) lamp.color = Color.Lerp(color,new Color(.26f,.19f,.55f),night);
            Framing = Mathf.SmoothStep(0,1,age / 1.1f) * Mathf.SmoothStep(0,1,(12-age)*1.4f);
            float reveal = Mathf.SmoothStep(0,1,(age-.65f)*1.2f) * Mathf.SmoothStep(0,1,12-age);
            platform.localScale = new(1,Mathf.Max(.001f,reveal),1);
            platform.gameObject.SetActive(reveal > .01f);
            Lift = Mathf.SmoothStep(0,1,(age-1.5f)*2) * night;
            float phase = Mathf.Min(age,10.25f)*Mathf.PI*2;
            float pulse = Mathf.Abs(Mathf.Sin(phase));
            Sway = Mathf.Sin(phase) * Lift;
            Hop = age < 10 ? pulse * Lift * (age >= 8 ? 1.55f : .7f) : 0;
            body.localPosition = new(.22f*Sway,2.8f+.22f*Hop,0);
            body.localRotation = Quaternion.Euler(0,12*Sway,-8*Sway);
            for (int i=0;i<2;i++)
            {
                int side = i*2-1;
                arms[i].localRotation = Quaternion.Euler(0,0,39*Sway+side*8);
                shoes[i].localPosition = new(side*1.17f,.62f+.23f*Mathf.Max(0,Sway*side),0);
                beams[i].localRotation = Quaternion.Euler(0,0,side*(35+23*Mathf.Sin(age*2.1f)));
            }
            ball.localRotation = Quaternion.Euler(0,age*105,0);
            foreach (var cone in cones) cone.localScale = new(1,1,.2f+pulse*.28f);
            for (int i=0;i<tiles.Length;i++)
                tiles[i].SetColor("_EmissionColor",tiles[i].color*(.6f+.56f*Mathf.Cos(phase*2+i*1.57f)));
            if (!burst && age >= 8) { confetti.Emit(220); burst = true; }
        }

        internal void Restore()
        {
            if (restored) return;
            restored = true;
            RenderSettings.ambientLight = ambient;
            foreach (var (lamp,color) in daylight) if (lamp) lamp.color = color;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Restore();
            foreach (var material in materials) Destroy(material);
        }
    }
}
