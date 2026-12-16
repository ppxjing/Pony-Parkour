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
        private Camera lensView;
        private Shader concert;
        private readonly Material[] panels = new Material[2];
        private readonly Transform[] rings = new Transform[4];
        private readonly Material[] halos = new Material[4];
        private Transform finale;
        private Material finaleGlow;
        private bool exploded;
        private Material Neon(Color color, int mode)
        {
            var mat = Paint(color,0,concert);
            mat.SetFloat("_Mode",mode);
            return mat;
        }
        private Transform platform, body, ball;
        private Material blue, gold, pink, ice, white, dark, red;
        private AudioSource song;
        private ParticleSystem confetti;
        private Color ambient;
        private const float ShowSeconds = 12f, Duration = ShowSeconds * 2;
        private const float OriginalScale = 3.94f, LeaderBoost = 1.5f;
        private readonly Transform[] dancers = new Transform[2];
        private readonly List<(Transform hoof, Quaternion rest, int sign)> hooves = new();
        private float age;
        internal bool Encore => age >= ShowSeconds;
        private bool paused, restored, burst;
        public float Sway { get; private set; }
        public float Hop { get; private set; }
        public float Lift { get; private set; }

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

        internal void Begin(Camera lens, GameObject model, Material wool, Material constellation, SheepHud hud)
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
            if (model && constellation) BuildDancers(model, constellation);
            lensView = lens;
            concert = Resources.Load<Shader>("ToyDash/Concert");
            BuildLights();
            BuildShow(model, wool, hud);
            song = gameObject.AddComponent<AudioSource>();
            song.clip = Resources.Load<AudioClip>("ToyDash/SixSevenChorus") ?? Resources.Load<AudioClip>("ToyDash/WakeOwner");
            song.volume = .76f * HunterOrPrey.HunterSettings.Music;
            song.priority = 32;
            song.loop = true;
            song.Play();
            AnimateStage();
        }

        internal Vector3 HeadAnchor => body.TransformPoint(new Vector3(0, 2.25f, 0));
        internal bool LeaderVisible => body && body.gameObject.activeInHierarchy && platform.localScale.y > .5f;

        private void BuildLeader()
        {
            var leader = Pivot(platform, "Leader", new(0,-.96f * LeaderBoost,0));
            leader.localScale = Vector3.one * (OriginalScale * LeaderBoost);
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
                var tower = Pivot(platform,"Speaker",new(side*15.5f,0,2));
                tower.localScale = Vector3.one*2.32f;
                speakers[i] = tower;
                tower.localRotation = Quaternion.Euler(0,side*13,0);
                Part(tower,PrimitiveType.Cube,dark,new(0,2,0),new(1.84f,4.1f,1.3f));
                panels[i] = Neon(tint.color,0);
                Part(tower,PrimitiveType.Quad,panels[i],new(0,2,-.66f),new(1.82f,4.08f,1));
                Part(tower,PrimitiveType.Cube,dark,new(0,4.36f,0),new(1.8f,.52f,1.18f));
                for (int j=-1;j<=1;j+=2)
                    Rod(tower,tint,new(-.86f,4.36f+j*.24f,-.61f),new(.86f,4.36f+j*.24f,-.61f),.028f);
                var sign = Pivot(tower,"Marquee",new(0,4.36f,-.62f)).gameObject.AddComponent<TextMesh>();
                sign.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                sign.GetComponent<MeshRenderer>().sharedMaterial = sign.font.material;
                sign.fontSize = 96;
                sign.characterSize = .047f;
                sign.fontStyle = FontStyle.BoldAndItalic;
                sign.anchor = TextAnchor.MiddleCenter;
                sign.text = i==0 ? "SIX" : "SEVEN";
                sign.color = Color.Lerp(tint.color,Color.white,.55f);
                beams[i] = Pivot(tower,"Sweep",new(0,4,0));
                if (shader)
                    Part(beams[i],PrimitiveType.Quad,Paint(tint.color,0,shader),new(0,5,0),new(4,10,1));
                var lamp = Pivot(tower,"Wash",new(-side,3,-3)).gameObject.AddComponent<Light>();
                lamp.color = tint.color;
                lamp.range = 4;
                lamp.intensity = 1.25f;
            }
            ball = Oval(platform,white,new(-18,26,4),Vector3.one*6.5f);
            for (int j=0;j<7;j++)
                for (int k=0;k<16;k++)
                {
                    var tile = Pivot(ball,"Mirror",Vector3.zero);
                    tile.localRotation = Quaternion.Euler(j*20-60,k*22.5f,0);
                    Part(tile,PrimitiveType.Cube,(j+k)%3==0 ? ice : (j+k)%3==1 ? blue : pink,new(0,0,.5f),new(.18f*Mathf.Cos((j*20-60)*Mathf.Deg2Rad),.154f,.036f));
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
            renderer.sharedMaterial = Neon(Color.white,3);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            confetti.Play();
        }

        // Vocal attacks in SixSevenChorus.wav, in seconds on the playback clock.
        private static readonly float[] cues = {
            .12f,.52f,1.22f,1.73f,2.24f,2.74f,3.22f,3.46f,3.85f,4.21f,
            5.05f,5.85f,6.2f,6.5f,7.48f,7.84f,8.35f,8.66f,9.15f,9.39f,
            9.7f,10.2f,10.4f,10.67f,11.16f,11.39f,11.7f };
        private readonly Transform[] speakers = new Transform[2], rays = new Transform[18];
        private readonly Transform[] drops = new Transform[10];
        private readonly Transform[] notes = new Transform[24];
        private readonly float[] born = new float[24];
        private const int Count = 60;
        private SheepHud meter;
        private int nextCue, nextNote, landed;
        private Color flashTint;
        private float hit;
        internal float Kick => hit * Mathf.Sin(age*57)*.42f;

        private static Renderer PlaceSheep(Transform seat, GameObject model, Material wool, float height)
        {
            var sheep = Instantiate(model, seat, false);
            var animator = sheep.GetComponentInChildren<Animator>();
            if (animator) animator.enabled = false;
            var renderer = sheep.GetComponentInChildren<Renderer>();
            renderer.sharedMaterial = wool;
            var box = renderer.bounds;
            float scale = height * seat.lossyScale.y / Mathf.Max(.001f, box.size.y);
            var foot = new Vector3(box.center.x, box.min.y, box.center.z);
            sheep.transform.localPosition = seat.InverseTransformVector(sheep.transform.position - foot) * scale;
            sheep.transform.localScale *= scale;
            return renderer;
        }

        private void BuildDancers(GameObject model, Material wool)
        {
            // Original standing height of 67, from the soles to the top stroke.
            const float height = (2.8f + 2.14f - .475f) * OriginalScale;
            for (int i = 0; i < dancers.Length; i++)
            {
                var seat = dancers[i] = Pivot(platform, "Constellation dancer", Vector3.zero);
                if (PlaceSheep(seat, model, wool, height) is not SkinnedMeshRenderer skin) continue;
                foreach (var bone in skin.bones)
                {
                    if (!bone || (bone.name != "Front_L" && bone.name != "Front_R")) continue;
                    hooves.Add((bone, bone.localRotation, bone.name == "Front_L" ? 1 : -1));
                }
            }
        }

        private void BuildShow(GameObject model, Material wool, SheepHud hud)
        {
            meter = hud;
            var shader = Resources.Load<Shader>("ToyDash/DiscoBeam");
            if (shader)
            {
                Material[] colors = { Paint(ice.color*2.5f,0,shader), Paint(pink.color*2.5f,0,shader),
                    Paint(new Color(1.35f,.65f,3),0,shader) };
                for (int i=0;i<rays.Length;i++)
                {
                    rays[i] = Pivot(platform,"Prism",ball.localPosition);
                    float length = i%3==0 ? 38 : 30;
                    Part(rays[i],PrimitiveType.Quad,colors[i%3],new(0,length/2,0),
                        new(i%2==0 ? 9 : 2.2f,length,1));
                }
            }
            Material[] inks = { Neon(ice.color,1), Neon(pink.color,1), Neon(new Color(1,.68f,.12f),1) };
            for (int i=0;i<notes.Length;i++)
            {
                notes[i]=Part(platform,PrimitiveType.Quad,inks[i%6>=4 ? 2 : i%2],Vector3.zero,Vector3.one);
                born[i]=-2;
                notes[i].gameObject.SetActive(false);
            }
            for (int i=0;i<rings.Length;i++)
            {
                halos[i]=Neon(gold.color,2);
                rings[i]=Part(transform,PrimitiveType.Quad,halos[i],Vector3.zero,Vector3.one);
                rings[i].gameObject.SetActive(false);
            }
            finaleGlow=Neon(ice.color,2);
            finale=Part(transform,PrimitiveType.Quad,finaleGlow,new(0,10,-6),Vector3.zero);
            if (wool && wool.HasProperty("_EmissionColor"))
            {
                wool = new Material(wool);
                materials.Add(wool);
                wool.EnableKeyword("_EMISSION");
                wool.SetTexture("_EmissionMap", wool.mainTexture);
                wool.SetColor("_EmissionColor", Color.white*.68f);
            }
            for (int i=0;i<drops.Length;i++)
            {
                var seat = drops[i] = Pivot(transform,"White sheep",Vector3.zero);
                if (model && wool) PlaceSheep(seat, model, wool, 2.15f);
                seat.gameObject.SetActive(false);
            }
        }

        private static float Impact(int index) => 1.65f + index*.15f;
        private static Vector3 Landing(int index) => new(
            ((index*7)%17-8)*1.22f,.1f,-4.7f-index%3*.55f);

        private void AnimateShow()
        {
            float offset = Encore ? ShowSeconds : 0;
            while (nextCue<cues.Length && age>=offset+cues[nextCue])
            {
                bool six = nextCue%2==0;
                flashTint = six ? ice.color : pink.color;
                float time = offset+cues[nextCue++];
                for (int j=0;j<6;j++)
                {
                    int k = nextNote++%notes.Length;
                    born[k] = time;
                    var note = notes[k];
                    note.gameObject.SetActive(true);
                }
            }
            float elapsed = nextCue==0 ? 1 : age-offset-cues[nextCue-1];
            hit = Mathf.Exp(-elapsed*12);
            for (int i=0;i<rays.Length;i++)
            {
                if (!rays[i]) continue;
                float angle = i*20 + (i%2==0 ? 1 : -1)*age*34;
                rays[i].localRotation = Quaternion.Euler(0,0,angle)*Quaternion.Euler(-16+14*Mathf.Sin(age*3+i),0,0);
                rays[i].localScale = new(1+hit*.85f,1,1);
            }
            for (int k=0;k<notes.Length;k++)
            {
                var note = notes[k];
                if (!note.gameObject.activeSelf) continue;
                float t = (age-born[k])/.85f;
                if (t>=1) { note.gameObject.SetActive(false); continue; }
                int side=k%2, lane=k%6/2;
                float sign=side*2-1;
                float u=Mathf.Clamp01(t*1.2f);
                note.localPosition=speakers[side].localPosition+new Vector3(
                    sign*(.5f+(lane-1)*3.3f*Mathf.Sin(u*2.2f)),7.4f+u*(7+lane*1.45f),-2.15f);
                note.localRotation=Quaternion.Euler(0,0,sign*(15+18*Mathf.Sin(u*5+lane)));
                note.localScale=Vector3.one*(lane==1?2.25f:1.55f)*Mathf.Sin(Mathf.PI*u);
            }
            for (int i=0;i<panels.Length;i++)
            {
                panels[i].SetFloat("_Beat",hit);
                panels[i].SetFloat("_Clock",age);
            }
            // Drain every missed impact after a long frame, even on the last tick.
            while (landed<Count && age>=Impact(landed))
            {
                int points = (landed+1)*ToyGiftQueue.OwnerPrice/Count - landed*ToyGiftQueue.OwnerPrice/Count;
                var foot = Landing(landed);
                var point = transform.TransformPoint(foot+Vector3.up*.65f);
                int sheep = (landed+1)*ToyGiftQueue.OwnerSheep/Count - landed*ToyGiftQueue.OwnerSheep/Count;
                if (meter) meter.LandDiscoSheep(lensView.WorldToScreenPoint(point),points,sheep);
                landed++;
            }
            for (int i=0;i<rings.Length;i++)
            {
                int n = landed-1-i;
                float t = (age-Impact(n))/.38f;
                rings[i].gameObject.SetActive(n>=0 && t<1);
                if (!rings[i].gameObject.activeSelf) continue;
                rings[i].localPosition = Landing(n)+new Vector3(0,.68f,-.3f);
                rings[i].localScale = Vector3.one*(2.1f+4.9f*Mathf.Sqrt(t));
                halos[i].color = new Color(1,.79f,.14f,Mathf.Clamp01((1-t)*2));
            }
            for (int k=0;k<drops.Length;k++)
            {
                int index = landed + (k-landed%drops.Length+drops.Length)%drops.Length;
                float t = 1-(Impact(index)-age)/1.27f;
                var seat = drops[k];
                seat.gameObject.SetActive(index<Count && t>=0);
                if (!seat.gameObject.activeSelf) continue;
                float fall = Mathf.Clamp01(t/.82f);
                seat.localPosition = Landing(index)+new Vector3(1.3f*Mathf.Sin(index+t*4)*(1-fall),21*(1-fall*fall),0);
                seat.localRotation = Quaternion.Euler(12*Mathf.Sin(t*6),160+46*Mathf.Sin(index*7),24*Mathf.Sin(t*6+index));
                float squash = Mathf.InverseLerp(.82f,.96f,t);
                seat.localScale = new Vector3(1+.32f*squash,1-.65f*squash,1)*Mathf.Clamp01(t*6)*Mathf.Clamp01((1-t)*20);
            }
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
            bool wasEncore = Encore;
            age += Time.deltaTime;
            if (song.isPlaying && song.time > 0 && Mathf.Abs(song.time-age) < .25f)
                age = song.time;
            // Replay the music cues only. Landings and rewards are once per gift.
            if (!wasEncore && Encore) nextCue = 0;
            AnimateShow();
            if (age >= Duration) return false;
            AnimateStage();
            return true;
        }

        private void AnimateStage()
        {
            float night = Mathf.Clamp01((Duration-age)*2.5f);
            RenderSettings.ambientLight = Color.Lerp(ambient,new Color(.045f,.02f,.16f) + flashTint * (hit*.32f),night);
            foreach (var (lamp,color) in daylight)
                if (lamp) lamp.color = Color.Lerp(color,new Color(.13f,.06f,.36f) + flashTint * (hit*.58f),night);
            float exit = Mathf.SmoothStep(0,1,(age-Duration+.4f)/.4f);
            float blast = Mathf.Clamp01((age-Duration+.42f)/.42f);
            platform.localScale = Vector3.one*(1-exit);
            platform.localPosition = Vector3.up*10*exit;
            body.parent.localRotation = Quaternion.Euler(0,360*exit,0);
            platform.localRotation = Quaternion.Euler(0,0,42*exit*exit);
            platform.gameObject.SetActive(exit<.999f);
            finale.localScale = Vector3.one*(exit*8+blast*26);
            finaleGlow.color = new Color(.45f,1,1,1-blast);
            if (!exploded && age>=Duration-.52f)
            {
                exploded = true;
                confetti.transform.SetParent(transform,false);
                confetti.transform.localPosition = new(0,10,-3);
                var main=confetti.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(10,32);
                main.startRotation = new ParticleSystem.MinMaxCurve(0,6.28f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(.28f,.52f);
                var spin = confetti.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-10,10);
                main.startSize = new ParticleSystem.MinMaxCurve(.14f,.36f);
                confetti.Emit(340);
            }
            Lift = Mathf.SmoothStep(0,1,(age-1.5f)*2) * night;
            float phase = age*Mathf.PI*2;
            float pulse = Mathf.Abs(Mathf.Sin(phase));
            Sway = Mathf.Sin(phase) * Lift;
            Hop = pulse * Lift * (age >= 8 && !Encore ? 1.55f : .7f);
            body.localPosition = new(.22f*Sway,2.8f+.22f*Hop,0);
            body.localRotation = Quaternion.Euler(0,12*Sway,-8*Sway);
            for (int i=0;i<2;i++)
            {
                int side = i*2-1;
                if (dancers[i])
                {
                    dancers[i].localPosition = new(side * 30.5f + Sway, 2 * Lift + 3 * Hop, 5);
                    dancers[i].localRotation = Quaternion.Euler(-24 * Lift, 180 + side * 16 + 12 * Sway, 14 * Sway);
                }
                arms[i].localRotation = Quaternion.Euler(0,0,39*Sway+side*8);
                shoes[i].localPosition = new(side*1.17f,.62f+.23f*Mathf.Max(0,Sway*side),0);
                beams[i].localRotation = Quaternion.Euler(0,0,side*(35+23*Mathf.Sin(age*2.1f)));
            }
            foreach (var (hoof, rest, sign) in hooves)
                hoof.localRotation = Quaternion.Euler(0, 0, sign * 48 * Sway) * rest;
            ball.localRotation = Quaternion.Euler(0,age*105,0);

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
