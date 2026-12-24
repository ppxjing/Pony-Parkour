using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    internal sealed partial class DiscoStage : MonoBehaviour
    {
        private readonly List<Material> materials = new();
        private readonly Transform[] arms = new Transform[2], shoes = new Transform[2], beams = new Transform[2];
        private readonly Material[] tiles = new Material[4];
        private SheepArena arena;
        private Shader concert;
        private readonly Material[] panels = new Material[2];
        private Transform finale;
        private Material finaleGlow;
        private Terrain danceGround;
        private Material originalGround, danceTiles;
        private Vector4 floorBeats = Vector4.one * -10f;
        private Transform ledWall;
        private Material wallLights;
        private Material mirrorFloor, mirrorWall;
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
        internal Vector4 SkyCue => new Vector4(1, age, hit, 0);
        internal bool Encore => age >= ShowSeconds;
        internal float CameraProgress => Mathf.SmoothStep(0f, 1f, age / ShowSeconds);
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

        internal void Begin(SheepArena owner, GameObject model, Material constellation)
        {
            ambient = RenderSettings.ambientLight;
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
            arena = owner;
            if (owner && owner.ForestActive) BeginDanceFloor();
            concert = Resources.Load<Shader>("ToyDash/Concert");
            BuildLights();
            BuildClubWall();
            BuildMirrorSpots();
            BuildFollowSpot();
            BuildShow();
            BuildParty();
            song = gameObject.AddComponent<AudioSource>();
            song.clip = Resources.Load<AudioClip>("ToyDash/SixSevenChorus") ?? Resources.Load<AudioClip>("ToyDash/WakeOwner");
            song.volume = .76f * HunterOrPrey.HunterSettings.Music;
            song.priority = 32;
            song.loop = true;
            song.Play();
            AnimateStage();
        }

        private void BuildClubWall()
        {
            var shader = Resources.Load<Shader>("ToyDash/ClubWall");
            if (!shader || !shader.isSupported) return;
            wallLights = Paint(Color.white, 0, shader);
            // One opaque panel behind the dancers, only during the fixed camera shot.
            // Allow for the oblique forest camera and the longer portrait camera distance.
            var size = new Vector3(520, 200, 1);
            wallLights.SetVector("_PanelSize", size);
            ledWall = Part(platform, PrimitiveType.Quad, wallLights, new(0, size.y/2 - 2, 13), size);
        }

        private void BuildMirrorSpots()
        {
            var shader = Resources.Load<Shader>("ToyDash/MirrorSpots");
            if (!shader || !shader.isSupported) return;
            // Keep the light just above both the terrain and the raised runway tiles.
            mirrorFloor = Paint(Color.white, 0, shader);
            var floor = Part(platform, PrimitiveType.Quad, mirrorFloor,
                new(0, .065f, ball.localPosition.z), new(180, 180, 1));
            floor.localRotation = Quaternion.Euler(90, 0, 0);
            if (!ledWall) return;
            mirrorWall = Paint(Color.white, 0, shader);
            mirrorWall.SetFloat("_Wall", 1);
            // Inherit the wall's visibility when the camera releases for the encore.
            Part(ledWall, PrimitiveType.Quad, mirrorWall, Vector3.back * .08f, Vector3.one);
            mirrorWall.SetVector("_PanelSize", ledWall.localScale);
        }

        private void BeginDanceFloor()
        {
            var ground = Terrain.activeTerrain;
            if (!ground || !ground.drawHeightmap || ground.gameObject.scene != arena.gameObject.scene) return;
            var shader = Resources.Load<Shader>("ToyDash/DiscoFloor");
            if (!shader || !shader.isSupported) return;
            danceGround = ground;
            originalGround = ground.materialTemplate;
            danceTiles = new Material(shader);
            materials.Add(danceTiles);
            ground.materialTemplate = danceTiles;
        }

        internal Vector3 HeadAnchor => body.TransformPoint(new Vector3(0, 2.25f, 0));
        internal bool LeaderVisible => body && body.gameObject.activeInHierarchy && platform.localScale.y > .5f;

        private void BuildLeader()
        {
            var leader = Pivot(platform, "Leader", new(0,-.96f * LeaderBoost,0));
            leader.localScale = Vector3.one * LeaderScale;
            body = Pivot(leader, "Six Seven", new(0,BodyHeight,0));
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

        // The sole is .475 leader units above its pivot before the leader offset.
        private const float LeaderScale = OriginalScale * LeaderBoost;
        private const float BodyHeight = 2.8f;
        // Aim at the resting center of 67 so dancing doesn't shake the camera.
        internal const float LeaderCenter = BodyHeight * LeaderScale - .96f * LeaderBoost;
        private const float DeckTop = .475f * LeaderScale - .96f * LeaderBoost;
        private const float DeckRadius = 2.05f * LeaderScale;
        internal const float DanceMark = DeckRadius + 1.5f;

        private void BuildFloor()
        {
            Material[] palette = { pink, gold, blue, ice };
            Part(platform,PrimitiveType.Cylinder,dark,new(0,DeckTop/2,0),new(DeckRadius*2,DeckTop/2,DeckRadius*2));
            const int segments = 32;
            float width = 2 * DeckRadius * Mathf.Tan(Mathf.PI / segments);
            for (int i=0;i<segments;i++)
            {
                var brick = Pivot(platform,"Brick",Vector3.zero);
                brick.localRotation = Quaternion.Euler(0,i*360f/segments,0);
                Part(brick,PrimitiveType.Cube,palette[i%4],new(0,DeckTop/2,DeckRadius),new(width,DeckTop,.9f));
                Part(brick,PrimitiveType.Cylinder,palette[i%4],new(0,DeckTop+.08f,DeckRadius),new(.72f,.08f,.72f));
            }
            // Tuck the inner rows under the curved rim. Keep the walkable tiles at ground level.
            for (int i=0;i<4;i++) tiles[i] = Paint(palette[i].color * .075f, 0);
            const float pitch = 1.65f;
            for (int row=0;row<5;row++)
                for (int col=-4;col<=4;col++)
                {
                    var tile=Part(platform,PrimitiveType.Cube,tiles[(row+col+4)%4],
                        new(col*pitch,.015f,-DanceMark-(row-2)*pitch),new(pitch-.06f,.035f,pitch-.06f));
                    if (col>=-1 && row>1) risers.Add((tile,(row+col+4)%4));
                }
        }

        private Transform followSpot, shaftPlane;
        private Light keyLight;
        private Material shaft, pool;

        private void BuildFollowSpot()
        {
            followSpot = Pivot(transform, "Shepherdess spotlight", Vector3.zero);
            // The stage scales to fit the room. Keep the light in player units.
            keyLight = Pivot(followSpot, "Warm key", Vector3.up * 7).gameObject.AddComponent<Light>();
            keyLight.type = LightType.Spot;
            keyLight.renderMode = LightRenderMode.ForcePixel;
            keyLight.transform.localRotation = Quaternion.Euler(90, 0, 0);
            keyLight.color = new Color(1, .89f, .65f);
            keyLight.range = 14;
            var shader = Resources.Load<Shader>("ToyDash/DiscoBeam");
            shaft = Paint(Color.white, 0, shader);
            pool = Paint(Color.white, 0, shader);
            shaft.SetFloat("_Focus", 1);
            pool.SetFloat("_Focus", 2);
            // Bring the shaft in from stage left, clear of 67 during the opening arc.
            shaftPlane = Part(followSpot, PrimitiveType.Quad, shaft, Vector3.zero, Vector3.one);
            Part(followSpot, PrimitiveType.Quad, pool, new(0, .045f, 0), new(2, 2, 1))
                .localRotation = Quaternion.Euler(90, 0, 0);
        }

        private void LateUpdate()
        {
            if (!followSpot || !arena || paused) return;
            float radius = arena.ConcertRadius;
            if (footRing)
            {
                footRing.position = arena.ConcertFeet + Vector3.up * .11f;
                footRing.localScale = Vector3.one * ((4.5f + .36f*hit) * radius / transform.localScale.x);
            }
            if (Encore) { if (followSpot.gameObject.activeSelf) followSpot.gameObject.SetActive(false); return; }
            followSpot.position = arena.ConcertFeet;
            followSpot.localScale = new Vector3(radius, 1, radius) / transform.localScale.x;
            // Compensate for the changing pool width so the shaft stays anchored at the feet.
            Vector3 shaftAxis = new(-21f / radius, 24f, 0);
            shaftPlane.localPosition = shaftAxis * .5f;
            shaftPlane.localRotation = Quaternion.FromToRotation(Vector3.up, shaftAxis);
            shaftPlane.localScale = new Vector3(2, shaftAxis.magnitude, 1);
            keyLight.spotAngle = 2 * Mathf.Atan(radius / 7) * Mathf.Rad2Deg;
            float fade = Mathf.Clamp01((ShowSeconds - age) * 3);
            keyLight.intensity = 6 * fade;
            shaft.color = new Color(1, .78f, .35f) * fade;
            pool.color = new Color(1, .68f, .19f) * fade;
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
            ball = Oval(platform,white,new(0,37,9),Vector3.one*15f);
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
        private readonly Transform[] speakers = new Transform[2];
        private const int FloorBeams = 16;
        private readonly (Transform shaft, Transform spot, Vector3 offset, float width)[] rays = new (Transform, Transform, Vector3, float)[36];
        private readonly Transform[] notes = new Transform[24];
        private readonly float[] born = new float[24];
        private const int Count = 60;
        private int nextCue, nextNote, landed;
        private Color flashTint;
        private float hit;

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

        private void BuildShow()
        {
            var shader = Resources.Load<Shader>("ToyDash/DiscoBeam");
            if (shader)
            {
                Color[] spectrum = {
                    new(1,.04f,.27f), new(.04f,.85f,1), new(1,.55f,.035f), new(.42f,.12f,1),
                    new(.05f,1,.45f), new(1,.04f,.85f), new(.1f,.32f,1), new(.86f,1,.09f)
                };
                for (int c=0;c<spectrum.Length;c++)
                {
                    var light = Paint(spectrum[c],0,shader);
                    var sky = Paint(spectrum[c]*1.25f,0,shader);
                    var spot = Paint(spectrum[c],0,shader);
                    light.SetFloat("_Focus",3);
                    spot.SetFloat("_Focus",4);
                    sky.SetFloat("_Focus",5);
                    for (int i=c;i<rays.Length;i+=spectrum.Length)
                    {
                        bool ground = i < FloorBeams;
                        // Stagger the upper latitudes so the beams fan out between the floor sweeps.
                        int j = i-FloorBeams;
                        float azimuth = ground ? i*360f/FloorBeams : j*137.508f;
                        float elevation = ground ? 0 : Mathf.Lerp(-24,72,j/(float)(rays.Length-FloorBeams-1));
                        Vector3 offset = Quaternion.Euler(-elevation,azimuth,0)*Vector3.forward;
                        Transform pool = null;
                        if (ground)
                        {
                            offset *= 18+9*(i%3);
                            offset.y = .08f-ball.localPosition.y;
                            pool = Part(platform,PrimitiveType.Quad,spot,Vector3.zero,Vector3.one);
                            pool.localRotation = Quaternion.Euler(90,0,0);
                        }
                        else offset *= 58;
                        var shaft = Part(platform,PrimitiveType.Quad,ground ? light : sky,Vector3.zero,Vector3.one);
                        rays[i] = (shaft,pool,offset,offset.magnitude*(.24f+.045f*(i%3)));
                    }
                }
            }
            Material[] inks = { ice, pink, gold };
            for (int i=0;i<notes.Length;i++)
            {
                notes[i]=BuildNote(inks[i%6>=4 ? 2 : i%2]);
                born[i]=-2;
                notes[i].gameObject.SetActive(false);
            }
            finaleGlow=Neon(ice.color,2);
            finale=Part(transform,PrimitiveType.Quad,finaleGlow,new(0,10,-6),Vector3.zero);
        }

        private const float BatchSeconds = .15f;
        private const int AirborneBatches = 6;
        private const float FlightSeconds = AirborneBatches * BatchSeconds;
        private static float Impact(int index) => 1.65f + index*BatchSeconds;
        internal bool Streaming => age >= Impact(0)-FlightSeconds && age <= Impact(Count-1);
        private readonly Transform[] flyingSheep = new Transform[2*AirborneBatches];

        // One pair represents each batch. Sample the moving drivers and the live flock
        // after both have moved, using the very same arrival times as TickRewards.
        internal void DrawSpeakerSheep(Vector3 center, float radius)
        {
            for (int slot=0;slot<AirborneBatches;slot++)
            {
                int batch=landed+slot;
                float t=1-(Impact(batch)-age)/FlightSeconds;
                for (int side=0;side<2;side++)
                {
                    int index=2*(batch%AirborneBatches)+side;
                    var sheep=flyingSheep[index];
                    if (batch>=Count || t<=0 || t>=1)
                    {
                        if (sheep && sheep.gameObject.activeSelf) sheep.gameObject.SetActive(false);
                        continue;
                    }
                    if (!sheep) sheep=flyingSheep[index]=arena.SpeakerSheep(transform);
                    if (!sheep.gameObject.activeSelf) sheep.gameObject.SetActive(true);
                    int sign=side*2-1;
                    // Only the two floating cabinets emit sheep, from their lower woofers.
                    var mouth=flyingStacks[side].TransformPoint(0,-3.03f,-2.05f);
                    Vector3 rim=center+transform.TransformDirection(new Vector3(sign*.56f,.68f,-.36f))*radius*.84f;
                    Vector3 a=mouth+transform.TransformVector(new Vector3(sign*1.4f,-9,-12));
                    Vector3 b=rim+transform.TransformVector(new Vector3(sign*14,8,-4));
                    float s=1-t;
                    sheep.position=s*s*s*mouth+3*s*s*t*a+3*s*t*t*b+t*t*t*rim;
                    sheep.rotation=transform.rotation*Quaternion.Euler(12-32*t,180+sign*38*t,sign*22*Mathf.Sin(t*Mathf.PI*2));
                    float size=3.3f*Mathf.SmoothStep(.22f,1,t*7)*Mathf.SmoothStep(.08f,1,s*5);
                    sheep.localScale=Vector3.one*size;
                }
            }
        }

        private void AnimateShow()
        {
            float offset = Encore ? ShowSeconds : 0;
            while (nextCue<cues.Length && age>=offset+cues[nextCue])
            {
                bool six = nextCue%2==0;
                flashTint = six ? ice.color : pink.color;
                float time = offset+cues[nextCue++];
                floorBeats = new Vector4(time, floorBeats.x, floorBeats.y, floorBeats.z);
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
            for (int k=0;k<notes.Length;k++)
            {
                var note = notes[k];
                if (!note.gameObject.activeSelf) continue;
                float t = (age-born[k])/1.95f;
                if (t>=1) { note.gameObject.SetActive(false); continue; }
                int side=k%2, lane=k%6/2;
                float sign=side*2-1;
                float u=Mathf.Clamp01(t);
                note.localPosition=speakers[side].localPosition+new Vector3(
                    sign*(u*13+(lane-1)*5*Mathf.Sin(u*2.2f)),9+u*(28+lane*3),-2.15f+u*4);
                note.localRotation=Quaternion.Euler(0,35*Mathf.Sin(u*7+lane),sign*(15+18*Mathf.Sin(u*5+lane)));
                note.localScale=Vector3.one*(lane==1?3.3f:2.5f)*Mathf.Sin(Mathf.PI*u);
            }
            for (int i=0;i<panels.Length;i++)
            {
                panels[i].SetFloat("_Beat",hit);
                panels[i].SetFloat("_Clock",age);
            }
            TickRewards();
        }

        private void TickRewards()
        {
            while (landed < Count && age >= Impact(landed))
            {
                int points = (landed+1)*ToyGiftQueue.OwnerPrice/Count - landed*ToyGiftQueue.OwnerPrice/Count;
                arena.Round.ApplyGiftDelta(ToyGiftQueue.WakeSlot, ToyGiftQueue.Share(ToyGiftQueue.OwnerSheep, landed, Count));
                arena.Round.ApplyAudienceFrame(0, points, 0, 0);
                arena.SignalFlockGift(false);
                landed++;
            }
        }

        internal void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (paused) { song.Pause(); confetti.Pause(); if (streamers) streamers.Pause(); }
            else { song.UnPause(); confetti.Play(); if (streamers) streamers.Play(); }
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
            if (danceTiles)
            {
                // Terrain caches copies of the template. Publish the live clock to all patches.
                Vector4 centerTime = transform.position;
                centerTime.w = age;
                Shader.SetGlobalVector("_ToyDashFloorCenterTime", centerTime);
                Shader.SetGlobalVector("_ToyDashFloorBeats", floorBeats);
            }
            if (ledWall && ledWall.gameObject.activeSelf)
            {
                if (Encore) ledWall.gameObject.SetActive(false);
                else wallLights.SetVector("_Cue", SkyCue);
            }
            float showWeight = Mathf.Clamp01((Duration-age)*2.5f);
            RenderSettings.ambientLight = ambient + flashTint * (hit * .32f * showWeight);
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
            Lift = Mathf.SmoothStep(0,1,(age-1.5f)*2) * showWeight;
            float phase = age*Mathf.PI*2;
            float pulse = Mathf.Abs(Mathf.Sin(phase));
            Sway = Mathf.Sin(phase) * Lift;
            Hop = (pulse+.28f*hit) * Lift * (age >= 8 && !Encore ? 1.55f : .7f);
            body.localPosition = new(.22f*Sway,BodyHeight+.22f*Hop,0);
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
            ball.localRotation = Quaternion.Euler(0,age*78,0);
            AnimateParty();
            if (mirrorFloor)
            {
                Vector3 facing = ball.localRotation * Vector3.forward;
                var spin = new Vector4(facing.x, facing.z, ball.localEulerAngles.y/360f, hit);
                mirrorFloor.SetVector("_Spin", spin);
                if (mirrorWall && !Encore) mirrorWall.SetVector("_Spin", spin);
            }
            // Rotate the floor pattern with the mirrors. Keep each ribbon facing the concert camera.
            Vector3 origin = ball.localPosition;
            Vector3 eye = new(0,17,-40);
            foreach (var ray in rays)
            {
                if (!ray.shaft) continue;
                Vector3 end = origin + ball.localRotation*ray.offset;

                Vector3 axis = end-origin;
                float width = ray.width*(1+.12f*hit);
                ray.shaft.localPosition = (origin+end)*.5f;
                ray.shaft.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(eye-origin,axis),axis);
                ray.shaft.localScale = new(width,axis.magnitude,1);
                if (!ray.spot) continue;
                ray.spot.localPosition = end;
                ray.spot.localScale = new(width,width,1);
            }

            // Chase diagonally across the small runway, including indoor stages.
            for (int i=0;i<tiles.Length;i++)
            {
                float light = Mathf.Max(hit, Mathf.Pow(.5f+.5f*Mathf.Cos(phase*2-i*1.57f), 3));
                tiles[i].SetColor("_EmissionColor", tiles[i].color*(.4f+18f*light));
            }
            if (!burst && age >= 8) { confetti.Emit(220); burst = true; }
        }

        internal void Restore()
        {
            if (restored) return;
            restored = true;
            ClearPartyWear();
            if (danceGround && danceGround.materialTemplate == danceTiles)
                danceGround.materialTemplate = originalGround;
            RenderSettings.ambientLight = ambient;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Restore();
            foreach (var material in materials) Destroy(material);
        }
    }
}
