using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class SlotMachine
        {
            internal string Name, Avatar, ViewerId;
            internal int Slot = 14;
            internal int Revealed;
            internal long Points, Subtotal;
            internal long A, B, C;
            internal bool Triple => A != 0 && A == B && B == C;
            internal static bool Darkens(long points) => points > 0;
            internal bool ResultShown;
            public bool Announced;
            internal long Count = 1, Started = 1;
            internal float Age;
        }

        private readonly Queue<SlotMachine> waitingMachines = new();
        private readonly SlotMachine[] machines = new SlotMachine[3];
        private readonly RawImage[] finalScores = new RawImage[3];
        private readonly Receipt[] machineCards = new Receipt[3];
        private readonly Image[] machinePlates = new Image[3];
        private static void RollSlot(SlotMachine machine, SheepRound round)
        {
            if (machine.Slot is ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin)
            {
                // Cabinet points use the opposite sign to the sheep counter.
                int sign = machine.Slot == ToyGiftQueue.GainSpin ? -1 : 1;
                // Keep the one-in-three double. Generate valid faces before revealing them.
                if (Random.Range(0, 3) == 0)
                {
                    machine.A = machine.B = machine.C = sign * 10 * Random.Range(5, 9);
                }
                else
                {
                    int total = Random.Range(30, 51);
                    int spread = Random.Range(1, 4);
                    machine.A = sign * 10 * (total / 3 - spread);
                    machine.B = sign * 10 * (total / 3 + spread);
                    machine.C = sign * 10 * (total - 2 * (total / 3));
                }
                machine.Points = (machine.A + machine.B + machine.C) * (machine.Triple ? 2 : 1);
                return;
            }
            int direction = round.Side == Polarity.Chase ? -1 : 1;
            machine.A = machine.B = machine.C = direction * 1000;
            machine.Points = direction * SheepRound.PointerLimit;
        }

        private readonly RenderTexture[] cabinetFrames = new RenderTexture[3];
        private readonly Transform[] lambs = new Transform[3];
        private readonly GameObject[,] coats = new GameObject[3,2];
        private readonly GameObject[] crowns = new GameObject[3];
        private readonly Renderer[] signs = new Renderer[3];
        private MaterialPropertyBlock signProperties;
        private readonly Transform[,] barnDoors = new Transform[3,2];
        private Transform musicKey, pinwheel;
        private Camera cabinetCamera;
        private GameObject cabinetModel;
        private Material cabinetPaint;
        private Material badgePaint;
        private Transform slotStage;
        private Light slotSpot;
        private readonly Transform[] flyingToys = new Transform[26];
        private const float StageAspect = 1.5f;
        private readonly Transform[] streamers = new Transform[24];
        private readonly RawImage[,] silk = new RawImage[3,2];

        private readonly RawImage[,] glints = new RawImage[3,12];
        private readonly List<Material> stagePaints = new();
        private Image slotShade;
        private readonly RawImage[] followSpots = new RawImage[3];
        private readonly Vector4[] spotPoses = new Vector4[3];
        private readonly Vector3[] slotCanvasCorners = new Vector3[4];

        private void CoverSlotCanvas(RectTransform layer)
        {
            // Include all four corners even during the non-uniform squash and rotation.
            var parent = layer.parent;
            Vector2 min = parent.InverseTransformPoint(slotCanvasCorners[0]);
            Vector2 max = min;
            for (int k = 1; k < 4; k++)
            {
                Vector2 p = parent.InverseTransformPoint(slotCanvasCorners[k]);
                min = Vector2.Min(min,p);
                max = Vector2.Max(max,p);
            }
            layer.localPosition = (min+max)*.5f;
            layer.sizeDelta = max-min+Vector2.one*8;
        }

        private void LightSpin(int slot, SlotMachine machine, Vector2 screen, Vector2 center, float result, bool sheepSpin, int active)
        {
            var plate = machinePlates[slot].rectTransform;
            float age = machine.Age;
            float fade = Mathf.Clamp01(age*4)*Mathf.Clamp01((2.58f-result)*7);
            float shortSide = Mathf.Min(screen.x,screen.y);
            var lights = followSpots[slot];
            lights.enabled = sheepSpin && fade > .01f && plate.localScale.x > .01f;
            if (!lights.enabled) return;
            Vector2 Local(float x,float y) => plate.InverseTransformPoint(
                gameplay.transform.TransformPoint(center+new Vector2(x,y)));
            var rect = lights.rectTransform;
            CoverSlotCanvas(rect);
            var material = lights.material;
            // Overlay canvases batch vertices in canvas space. UVs stay local to our quad.
            material.SetVector("_CabinetRect",new Vector4(rect.localPosition.x,rect.localPosition.y,
                rect.rect.width,rect.rect.height));
            material.SetVector("_Show",new Vector4(fade,active==1 ? .4f : .08f,
                machine.Slot == ToyGiftQueue.GainSpin ? 1 : 0,Mathf.Clamp01((result+.1f)*5)));
            for (int j = 0; j < 3; j++)
            {
                bool locked = j < machine.Revealed;
                float beat = age-ReelStop(j);
                float phase = age*3.85f + j*2.0944f;
                Vector2 sweep = Local(.4f*screen.x*Mathf.Sin(phase),
                    .32f*screen.y*Mathf.Sin(phase*1.36f+.6f*j));
                Vector2 end = sweep;
                float radius = shortSide*.125f/plate.localScale.x;
                if (locked)
                {
                    // Use this cabinet's pose before the next render reuses the lamb models.
                    var uv = cabinetCamera.WorldToViewportPoint(lambs[j].TransformPoint(0,.025f,-.16f));
                    end = new Vector2((uv.x-.5f)*StageAspect,uv.y-.5f)*458;
                    var portal = Local((j-1)*SheepArena.SpinSpacing*shortSide,(SheepArena.SpinHeight-.5f)*screen.y);
                    float handoff = Mathf.SmoothStep(0,1,(result-2.32f)/.21f);
                    end = Vector2.Lerp(end,portal,handoff);
                    radius = Mathf.Lerp(42+6*Pulse(beat,.24f),radius*.62f,handoff);
                }
                else if (beat > -.12f)
                {
                    var door = cabinetCamera.WorldToViewportPoint(cabinetModel.transform.TransformPoint((j-1)*.76f,0,-.7f));
                    float travel = Mathf.SmoothStep(0,1,1+beat/.12f);
                    end = Vector2.Lerp(sweep,new Vector2((door.x-.5f)*StageAspect,door.y-.5f)*458,travel);
                    radius = Mathf.Lerp(radius,42,travel);
                }
                spotPoses[j] = new Vector4(end.x,end.y,radius,locked ? Mathf.Clamp01(1-beat/.24f) : -1);
            }
            material.SetVectorArray("_Spots",spotPoses);
        }
        private Texture2D burstTexture;
        private Texture2D beamTexture;
        private readonly RawImage[,] stageBeams = new RawImage[3,4];

        private static Texture2D CreateBeam()
        {
            var texture = new Texture2D(96, 192, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[96 * 192];
            for (int y = 0; y < 192; y++)
            for (int x = 0; x < 96; x++)
            {
                float height = y / 191f;
                float distance = Mathf.Abs(x - 47.5f) / (4 + 43 * height);
                float alpha = Mathf.Exp(-distance * distance * 3) * (1 - height);
                pixels[y * 96 + x] = new Color(1,.85f,.45f,alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
        private readonly RawImage[] bursts = new RawImage[3];
        private readonly RawImage[] rainbows = new RawImage[3], banners = new RawImage[3];
        private readonly Text[] multipliers = new Text[3];
        private Texture2D rainbowTexture, bannerTexture;
        private readonly RawImage[] doubleStamps = new RawImage[3];
        private const float DoubleBeat = .86f;

        private void AnimateDoubleStamp(int slot, float time, bool triple)
        {
            var stamp = doubleStamps[slot];
            stamp.enabled = triple && time >= -.77f && time < .08f;
            if (!stamp.enabled) return;
            var rect = stamp.rectTransform;
            var target = finalScores[slot].rectTransform.anchoredPosition;
            float rise = Mathf.SmoothStep(0,1,(time+.77f)/.23f);
            float fall = Mathf.Clamp01(1 + time/.205f);
            float drop = fall*fall*fall;
            float pop = Pulse(time+.65f,.28f);
            float crush = Mathf.SmoothStep(0,1,time/.08f);
            float size = rise * (1+.27f*pop-.52f*drop) * (1-crush);
            rect.anchoredPosition = target + new Vector2(-21,173) * (rise-drop)
                + Vector2.up * (15*pop + 12*Pulse(time+.34f,.16f));
            rect.localRotation = Quaternion.Euler(0,0,(-28+37*rise)*(1-drop));
            rect.localScale = new Vector3(1+.36f*crush,1+.31f*Pulse(time+.14f,.14f)-.75f*crush,1)*size;
            stamp.material.SetFloat("_Glint",(time+.38f)*5);
        }

        // Shared by all boxes. The arch rises behind the roof, the folded ribbon sits below the score.
        private static Texture2D CreateCelebrationArt(bool arch)
        {
            const int width = 768;
            int height = arch ? 384 : 192;
            var texture = new Texture2D(width,height,TextureFormat.RGBA32,true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width*height];
            Color[] bands = { new Color(.66f,.45f,1), new Color(.32f,.77f,1), new Color(.27f,.93f,.74f),
                new Color(1,.88f,.34f), new Color(1,.55f,.22f), new Color(1,.33f,.51f) };
            for (int j = 0; j < height; j++)
            for (int i = 0; i < width; i++)
            {
                float x = Mathf.Abs((i+.5f)*2/width-1);
                float y = (j+.5f)/height;
                Color color;
                if (arch)
                {
                    float r = Mathf.Sqrt(x*x + (y-.05f)*(y-.05f));
                    float stripe = (r-.687f)*25;
                    float edge = Mathf.Min(stripe,6-stripe);
                    if (edge < -1.5f) continue;
                    color = Color.Lerp(bands[Mathf.Clamp((int)stripe,0,5)], Color.white,
                        edge < .055f ? .87f : .24f*Mathf.Repeat(stripe,1));
                    color.a = Mathf.Clamp01(y*6) * (edge < 0 ? .6f*Mathf.Exp(edge*3) : .94f);
                }
                else
                {
                    bool front = x < .733f;
                    float h = y - (front ? .57f-.18f*x*x : .34f);
                    float edge = front ? Mathf.Min(.365f-Mathf.Abs(h),(.733f-x)*4)
                        : Mathf.Min(.31f-Mathf.Abs(h),.89f+Mathf.Abs(h)*.34f-x);
                    if (edge < 0) continue;
                    color = Color.Lerp(new Color(.42f,.06f,.38f),new Color(1,.22f,.43f),.53f+h);
                    if (!front) color *= .71f;
                    if (edge < .036f || (edge > .072f && edge < .083f)) color = new Color(1,.81f,.35f);
                    color.a = 1;
                }
                pixels[j*width+i] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        private static Texture2D CreateSlotBurst()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2(x - 127.5f, y - 127.5f) / 128;
                float angle = Mathf.Atan2(point.y, point.x);
                float radius = point.magnitude;
                float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(13 * angle + Mathf.Sin(5 * angle))), 9);
                float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, 1, radius));
                float ring = Mathf.Exp(-Mathf.Abs(radius - .62f) * 95);
                pixels[y * size + x] = new Color(1,.72f,.21f, fade * (.23f + .68f * ray) + .48f * ring);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
        // Show purification as a gain for the shepherdess. Settlement uses the original darkening delta.
        private static string FormatSlotPoints(long delta) =>
            (-delta).ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture);

        private struct JackpotDigits
        {
            private Vector4 first, middle, last;
            private int count;

            public JackpotDigits(long? points)
            {
                first = middle = last = default;
                string digits = points.HasValue ? FormatSlotPoints(points.Value) : "...";
                count = System.Math.Min(12, digits.Length);
                for (int i = 0; i < count; i++)
                {
                    int glyph = digits[i] switch { '+' => 10, '-' => 11, '.' => 12, _ => digits[i] - '0' };
                    if (i < 4) first[i] = glyph;
                    else if (i < 8) middle[i - 4] = glyph;
                    else last[i - 8] = glyph;
                }
            }

            public void Apply(MaterialPropertyBlock block)
            {
                block.SetVector("_First", first);
                block.SetVector("_Middle", middle);
                block.SetVector("_Last", last);
                block.SetFloat("_Count", count);
            }

            public void Apply(Material paint)
            {
                paint.SetVector("_First", first);
                paint.SetVector("_Middle", middle);
                paint.SetVector("_Last", last);
                paint.SetFloat("_Count", count);
            }
        }
        private Material StagePaint(Color color, float metal, float glow)
        {
            var material = new Material(cabinetPaint.shader) { color = color };
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Glossiness", .65f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * glow);
            stagePaints.Add(material);
            return material;
        }

        private Transform StagePart(string title, PrimitiveType shape, Material paint, Vector3 position, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = title;
            part.layer = DicePreviewLayer;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
            part.transform.SetParent(slotStage, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = paint;
            return part.transform;
        }

        private Light StageLight(string title, Vector3 offset, Color color, float power)
        {
            var lamp = new GameObject(title).AddComponent<Light>();
            lamp.transform.SetParent(slotStage, false);
            lamp.transform.localPosition = offset;
            lamp.transform.LookAt(slotStage.position);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 65;
            lamp.range = slotStage.localScale.x * 6;
            lamp.color = color;
            lamp.intensity = power;
            lamp.cullingMask = 1 << DicePreviewLayer;
            lamp.renderMode = LightRenderMode.ForcePixel;
            return lamp;
        }

        private void BuildSlotStage(Dictionary<string, Transform> parts)
        {
            slotStage = new GameObject("Meadow celebration").transform;
            slotStage.position = cabinetModel.transform.position;
            string[] toys = { "Star", "Berry", "Star", "Sea", "Lilac" };
            for (int j = 0; j < toys.Length; j++) parts[toys[j]].gameObject.SetActive(false);
            for (int j = 0; j < flyingToys.Length; j++)
                flyingToys[j] = Instantiate(parts[toys[j % toys.Length]], slotStage, false);
            Material[] colors = { StagePaint(new Color(1,.7f,.15f),0,.4f), StagePaint(new Color(1,.28f,.22f),0,.4f),
                StagePaint(new Color(.09f,.86f,.76f),0,.4f), StagePaint(new Color(.95f,.12f,.55f),0,.55f) };
            for (int j = 0; j < streamers.Length; j++)
                streamers[j] = StagePart("Foil", PrimitiveType.Cube, colors[j % colors.Length], Vector3.zero, Vector3.one);
            StageLight("Softbox", new Vector3(-1.5f,2,-2.6f), new Color(1,.87f,.7f), 3);
            StageLight("Edge", new Vector3(1,1.5f,1.7f), new Color(.68f,.75f,1), 4);
            slotSpot = StageLight("Sweep", new Vector3(0,2,-1.6f), new Color(1,.72f,.32f), 3);
            slotSpot.spotAngle = 38;
            slotStage.gameObject.SetActive(false);
        }

        private void PoseSlotStage(SlotMachine machine, bool wide)
        {
            slotStage.gameObject.SetActive(true);
            float age = machine.Age;
            float elapsed = age - ReelStop(2) - (machine.Triple ? DoubleBeat : 0);
            const float floor = -.87f;
            float flash = machine.ResultShown ? Mathf.Exp(-elapsed * 5) : 0;
            slotSpot.intensity = 2 + flash * 9;
            slotSpot.transform.LookAt(slotStage.TransformPoint(new Vector3(.72f * Mathf.Sin(age * 5),0,0)));
            for (int j = 0; j < flyingToys.Length; j++)
            {
                var toy = flyingToys[j];
                int lane = j / 2;
                bool outer = lane >= 6;
                float delay = .033f * (lane % 6) + (outer ? .07f : 0) + (machine.Triple && outer ? .23f : 0);
                float t = elapsed - delay;
                toy.gameObject.SetActive(t >= 0 && t < 1.9f && (wide || lane < 9));
                if (!toy.gameObject.activeSelf) continue;
                float height = 1.46f + .16f * ((lane * 3 + j % 2) % 6) + (outer ? .49f : 0);
                float phase = t / Mathf.Sqrt(height * .44f);
                float bounce = Mathf.Max(0, phase - 1);
                float y = phase < 1 ? 4 * phase * (1 - phase) * height
                    : .33f * Mathf.Abs(Mathf.Sin(bounce * 9)) * Mathf.Exp(-bounce * 4);
                float spread = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase));
                float reach = wide ? (outer ? 2.05f : 1.38f) + .094f * (lane % 6) : 1.28f + .04f * (lane % 5);
                float lateral = Mathf.Lerp(.86f + .09f * (lane % 5), reach, Mathf.Min(1, phase * 3.8f));
                lateral += .08f * spread;
                toy.localPosition = new Vector3((j % 2 == 0 ? -1 : 1) * lateral, floor + y, -.76f + .05f * (j % 6));
                toy.localRotation = Quaternion.Euler(26 * Mathf.Sin(t * 8), 35 * Mathf.Sin(j + 6*t), j * 43 + 275 * t);
                float closeUp = j % 4 == 0 ? .68f : .16f;
                toy.localScale = Vector3.one * .201f * ((1 + spread * closeUp) * Mathf.Clamp01((1.9f - t) * 4));
            }
            for (int j = 0; j < streamers.Length; j++)
            {
                var foil = streamers[j];
                bool encore = machine.Triple && j >= 16;
                float t = (elapsed - (encore ? .29f : .024f * (j % 8))) / 1.62f;
                foil.gameObject.SetActive(t >= 0 && t < 1);
                if (!foil.gameObject.activeSelf) continue;
                float side = j % 2 == 0 ? -1 : 1;
                float x = side * (1.13f + (.64f - .027f * (j / 2)) * Mathf.Sin(t * 2.8f));
                float y = .1f + ( .5f + .105f * (j % 11)) * Mathf.Sin(t * Mathf.PI) - .85f * t;
                foil.localPosition = new Vector3(x, y, Mathf.Cos(j * 4) * .65f);
                foil.localRotation = Quaternion.Euler(360 * t + j * 11, j * 31, side * (60 + t * 310));
                foil.localScale = new Vector3(.04f, j % 3 == 0 || encore ? .29f : .09f, .012f) * Mathf.Clamp01((1-t)*5);
            }
        }

        private Canvas slotCanvas;
        private readonly Image[,] slotBits = new Image[3, 8];
        private const float PullTime = .45f;
        private static float ReelStop(int reel) => 1.55f + .45f * reel;

        private static float Pulse(float time, float duration)
        {
            return time > 0 && time < duration ? Mathf.Sin(Mathf.PI * time / duration) : 0;
        }

        private static float WindUp(float age)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ReelStop(2) - .33f, ReelStop(2), age))
                * (1 - Mathf.SmoothStep(0, 1, (age - ReelStop(2)) / .09f));
        }

        private void BuildCabinetPreview()
        {
            signProperties = new MaterialPropertyBlock();
            const string path = "ToyDash/SlotMachine/";
            var type = Resources.Load<Texture2D>(path + "JackpotType");
            var jackpot = Resources.Load<Shader>(path + "Jackpot");
            badgePaint = new Material(jackpot) { mainTexture = type };
            var asset = Resources.Load<GameObject>(path + "Meadow");
            if (!asset) return;
            var model = cabinetModel = Instantiate(asset, Vector3.down * 4000, Quaternion.identity);
            cabinetPaint = new Material(Shader.Find("Standard"));
            var paint = new Material(Resources.Load<Shader>(path + "Meadow"))
                { mainTexture = Resources.Load<Texture2D>(path + "MeadowPalette") };
            stagePaints.Add(paint);
            var parts = new Dictionary<string, Transform>();
            foreach (var part in model.GetComponentsInChildren<Renderer>())
            {
                part.gameObject.layer = DicePreviewLayer;
                part.sharedMaterial = paint;
                parts.Add(part.name, part.transform);
            }
            BuildSlotStage(parts);
            musicKey = parts["Key"];
            musicKey.localPosition = new Vector3(1.50f,-.47f,-.34f);
            pinwheel = parts["Pinwheel"];
            pinwheel.localPosition = new Vector3(.96f,1.27f,-.65f);
            foreach (string part in new[] { "Snow", "Soot", "Crown", "LeftDoor", "RightDoor" }) parts[part].gameObject.SetActive(false);
            for (int i = 0; i < lambs.Length; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    var door = barnDoors[i,j] = Instantiate(parts[j == 0 ? "LeftDoor" : "RightDoor"], model.transform, false);
                    door.localPosition = new Vector3((i-1)*.76f + (j*2-1)*.316f,0,-.565f);
                    door.gameObject.SetActive(true);
                }
                var pivot = lambs[i] = new GameObject("Lamb " + i).transform;
                pivot.SetParent(model.transform, false);
                coats[i,0] = Instantiate(parts["Snow"].gameObject, pivot, false);
                coats[i,1] = Instantiate(parts["Soot"].gameObject, pivot, false);
                crowns[i] = Instantiate(parts["Crown"].gameObject, pivot, false);
                crowns[i].transform.localPosition = new Vector3(0,.34f,-.16f);
                var sign = StagePart("Points", PrimitiveType.Quad, badgePaint,
                    new Vector3(0,-.187f,-.243f), new Vector3(.67f,.185f,1));
                sign.SetParent(pivot,false);
                signs[i] = sign.GetComponent<Renderer>();
            }
            var cam = cabinetCamera = new GameObject("Meadow camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.aspect = StageAspect;
            cam.orthographicSize = 1.93f;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 12;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.cullingMask = 1 << DicePreviewLayer;
            for (int i = 0; i < cabinetFrames.Length; i++)
                cabinetFrames[i] = new RenderTexture((int)(768 * StageAspect), 768, 24, RenderTextureFormat.ARGB32);
            model.SetActive(false);
        }

        private void DrawCabinet(int slot, SlotMachine machine, bool wide)
        {
            if (!cabinetCamera) return;
            cabinetModel.SetActive(true);
            float age = machine.Age;
            float sincePull = age - PullTime;
            float sinceWin = age - ReelStop(2);
            float windUp = WindUp(age);
            float encore = machine.Triple ? Pulse(sinceWin - DoubleBeat,.42f) : 0;
            float jump = machine.Triple ? .38f * Pulse(sinceWin, .28f) + encore : Pulse(sinceWin,.32f);
            float yaw = Mathf.Lerp(-57, 0, Mathf.SmoothStep(0,1,age / .47f));
            yaw += 10 * Pulse(sincePull, .3f) + Mathf.Sin(age * 2.6f) * 3.5f;
            float pitch = 4 + 8 * Pulse(sincePull, .22f) - 6 * jump;
            var view = Quaternion.Euler(pitch, yaw, 0);
            cabinetCamera.transform.SetPositionAndRotation(slotStage.position + view * Vector3.back * 5, view);
            // The cabinet springs off the deck. The floor and the flyingToys stay in stage space.
            float lift = .21f * Pulse(age, .32f) + .1f * Pulse(sincePull - .06f, .24f);
            lift += .22f * jump + .045f * Pulse(sinceWin - .32f, .15f);
            if (machine.Triple) lift -= .104f * Pulse(sinceWin - DoubleBeat + .21f,.21f);
            cabinetModel.transform.position = slotStage.position + Vector3.up * lift;
            // The key shank runs along local X. Keep its socket fixed as the bow turns.
            float wind = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.29f, 0, sincePull));
            float unwind = Mathf.Clamp01(sincePull / (ReelStop(2) - PullTime));
            musicKey.localRotation = Quaternion.Euler(0, 31, 0)
                * Quaternion.AngleAxis(360 * (wind - unwind), Vector3.right);
            pinwheel.localRotation = Quaternion.Euler(0, 0, -age * 63 - 580 * Mathf.SmoothStep(0,1,sincePull / 2.4f));
            for (int i = 0; i < lambs.Length; i++)
            {
                float beat = age - ReelStop(i);
                float open = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.18f,0,beat));
                float knock = Mathf.Clamp01(sincePull * 6) * (1 - open) * (1 + Mathf.Sin(19*age+i*2));
                for (int j = 0; j < 2; j++)
                {
                    var door = barnDoors[i,j];
                    door.localRotation = Quaternion.Euler(0,(1-2*j)*(95*open + knock*5),0);
                    door.localScale = Vector3.one * (1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.57f,1,open)));
                    door.gameObject.SetActive(open < 1);
                }
                bool revealed = i < machine.Revealed;
                long value = i == 0 ? machine.A : i == 1 ? machine.B : machine.C;
                bool dark = SlotMachine.Darkens(value);
                var lamb = lambs[i];
                lamb.gameObject.SetActive(revealed);
                if (!revealed) continue;
                coats[i,0].SetActive(!dark);
                coats[i,1].SetActive(dark);
                float crownAge = sinceWin - .055f * i;
                crowns[i].SetActive(machine.Revealed == 3 && machine.Triple && crownAge >= 0);
                if (crowns[i].activeSelf)
                {
                    var crown = crowns[i].transform;
                    float drop = 1 - Mathf.SmoothStep(0,1,crownAge / .26f);
                    crown.localPosition = new Vector3(0,.34f+.39f*drop+.044f*Pulse(crownAge-.26f,.13f),-.16f);
                    crown.localScale = Vector3.one * (1-drop+.34f*encore);
                    crown.localRotation = Quaternion.Euler(0,drop*270,8*(i-1));
                }
                float pop = Mathf.SmoothStep(0,1,beat / .12f);
                float scale = .64f + .36f * pop + .14f * Pulse(beat,.22f);
                lamb.localScale = Vector3.one * scale;
                lamb.localPosition = new Vector3((i-1)*.76f,-.21f + .292f*scale + .048f*Pulse(beat,.23f)
                    + .058f*jump + .04f*encore + .009f*Mathf.Sin(age*6+i), -.54f - .056f*scale);
                lamb.localRotation = Quaternion.Euler(0,0, (i-1)*-4 + 7*Mathf.Sin(8*age+i)* (1-pop) + (i-1)*9*jump);
                new JackpotDigits(value).Apply(signProperties);
                signProperties.SetFloat("_Sweep", beat * 3.6f - .2f);
                signs[i].SetPropertyBlock(signProperties);
            }
            PoseSlotStage(machine, wide);
            cabinetCamera.targetTexture = cabinetFrames[slot];
            cabinetCamera.Render();
            cabinetCamera.targetTexture = null;
            slotStage.gameObject.SetActive(false);
            cabinetModel.SetActive(false);
        }

        private void DestroyCabinet()
        {
            if (badgePaint) Destroy(badgePaint);

            if (burstTexture) Destroy(burstTexture);
            if (rainbowTexture) Destroy(rainbowTexture);
            if (bannerTexture) Destroy(bannerTexture);
            if (beamTexture) Destroy(beamTexture);
            foreach (var frame in cabinetFrames)
                if (frame) { frame.Release(); Destroy(frame); }
            if (slotStage) Destroy(slotStage.gameObject);
            foreach (var paint in stagePaints) Destroy(paint);
            if (cabinetModel) Destroy(cabinetModel);
            if (cabinetCamera) Destroy(cabinetCamera.gameObject);

            if (cabinetPaint) Destroy(cabinetPaint);

        }
        private Text spectacleToast, blasterReticle;
        private float spectacleToastUntil;
        private int lastSpectacleSlot = -1, spectacleCombo;
        private string lastSpectacleSender;

        private int PendingSlotMachines => waitingMachines.Count;

        private void BuildSpectacleToast()
        {
            spectacleToast = Instantiate(sideLabel, gameplay.transform);
            Place(spectacleToast.rectTransform, 0, 150, 510, 32);
            spectacleToast.alignment = TextAnchor.MiddleCenter;
            spectacleToast.supportRichText = false;
            spectacleToast.resizeTextForBestFit = true;
            spectacleToast.resizeTextMinSize = 12;
            spectacleToast.resizeTextMaxSize = 24;
            spectacleToast.raycastTarget = false;
            spectacleToast.gameObject.SetActive(false);
        }

        private void BuildSlotMachines()
        {
            if (!spectacleToast) BuildSpectacleToast();
            blasterReticle = Instantiate(spectacleToast, gameplay.transform);
            Place(blasterReticle.rectTransform, 0, 0, 50, 46);
            blasterReticle.text = "+";
            blasterReticle.fontSize = 29;
            blasterReticle.color = new Color(.35f, 1f, .91f);
            slotCanvas = gameplay.GetComponentInParent<Canvas>().rootCanvas;
            slotShade = new GameObject("Show lighting", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            slotShade.transform.SetParent(gameplay.transform, false);
            slotShade.raycastTarget = false;
            slotShade.enabled = false;
            slotShade.transform.SetAsFirstSibling();
            burstTexture = CreateSlotBurst();
            rainbowTexture = CreateCelebrationArt(true);
            bannerTexture = CreateCelebrationArt(false);
            beamTexture = CreateBeam();
            BuildCabinetPreview();
            for (int i = 0; i < machineCards.Length; i++)
            {
                var plate = new GameObject("Toy Slot Machine", typeof(RectTransform), typeof(Image), typeof(Outline));
                plate.transform.SetParent(gameplay.transform, false);
                Place((RectTransform)plate.transform, (i - 1) * 232, -84, 218, 108);
                var outline = plate.GetComponent<Outline>();
                outline.effectColor = new Color(1f, .66f, .15f, 1f);
                outline.effectDistance = new Vector2(3f, -3f);
                machinePlates[i] = plate.GetComponent<Image>();
                machinePlates[i].raycastTarget = false;
                for (int j = 0; j < 4; j++)
                {
                    var beam = stageBeams[i,j] = Artwork(plate.transform, beamTexture, "Sweeping spotlight");
                    Place(beam.rectTransform, j % 2 == 0 ? -154 : 154, -82, 108, 306);
                    beam.rectTransform.pivot = new Vector2(.5f,0);
                }
                bursts[i] = Artwork(plate.transform, burstTexture, "Golden rays");
                Place(bursts[i].rectTransform, 0, 16, 382, 382);
                rainbows[i] = Artwork(plate.transform,rainbowTexture,"Rainbow arch");
                if (cabinetFrames[i])
                {
                    var cabinet = Artwork(plate.transform, null, "Meadow music box");
                    Place(cabinet.rectTransform, 0, 0, 458 * StageAspect, 458);
                    cabinet.texture = cabinetFrames[i];
                }
                var spots = followSpots[i] = Artwork(plate.transform,Texture2D.whiteTexture,"Theatre followspots");
                spots.material = new Material(Resources.Load<Shader>("ToyDash/SpinLights"));
                stagePaints.Add(spots.material);
                spots.enabled = false;
                for (int side = 0; side < 2; side++)
                {
                    var ribbon = silk[i,side] = Artwork(plate.transform, Resources.Load<Texture2D>("ToyDash/SlotMachine/Silk"), "Silk streamer");
                    ribbon.transform.SetSiblingIndex(1);
                    ribbon.rectTransform.pivot = new Vector2(0,0);
                }
                var sparkle = Resources.Load<Texture2D>("ToyDash/SlotMachine/Glint");
                for (int j = 0; j < 12; j++)
                    glints[i,j] = Artwork(plate.transform, sparkle, "Golden flare");
                var banner = banners[i] = Artwork(plate.transform,bannerTexture,"Double ribbon");
                Place(banner.rectTransform,0,-125,200,50);
                var label = multipliers[i] = Instantiate(sideLabel,banner.transform);
                Place(label.rectTransform,0,3,136,30);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 11;
                label.resizeTextMaxSize = 26;
                label.fontSize = 26;
                label.alignment = TextAnchor.MiddleCenter;
                label.fontStyle = FontStyle.Bold;
                label.color = new Color(1,.97f,.68f);
                AddGiftTextOutline(label);
                label.supportRichText = false;
                label.raycastTarget = false;
                var score = finalScores[i] = Artwork(plate.transform, (Texture2D)badgePaint.mainTexture, "Flock total");
                score.material = new Material(badgePaint);
                stagePaints.Add(score.material);
                Place(score.rectTransform, 0, -86, 131, 40);
                score.gameObject.SetActive(false);
                var stamp = doubleStamps[i] = Artwork(plate.transform, Texture2D.whiteTexture, "Double impact");
                stamp.material = new Material(Resources.Load<Shader>("ToyDash/SlotMachine/MeadowDouble"));
                stagePaints.Add(stamp.material);
                Place(stamp.rectTransform,0,0,158,101);
                stamp.enabled = false;
                for (int j = 0; j < slotBits.GetLength(1); j++)
                {
                    var bit = new GameObject("Ribbon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    bit.transform.SetParent(plate.transform, false);
                    bit.rectTransform.sizeDelta = new Vector2(3 + j % 3, 7 + j % 7);
                    bit.raycastTarget = false;
                    slotBits[i,j] = bit;
                }
                plate.SetActive(false);
            }
            arena.OwnerFootImpact += OnOwnerFootImpact;
            arena.OuterFootImpact += LandOwnerPoints;
            arena.GiantGiftLanded += OnGiantGiftLanded;
            arena.SpectacleStarted += ShowSpectacleToast;
        }

        private static void AddGiftTextOutline(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.10f, .04f, .18f, .95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private void QueueSlotMachine(string name, string avatar, string viewerId, int slot = 14)
        {
            waitingMachines.Enqueue(new SlotMachine { Slot = slot, Name = name, Avatar = avatar, ViewerId = viewerId });
        }

        private void ResetSlotMachines(bool keepWaiting = false)
        {
            if (slotShade) slotShade.enabled = false;
            if (!keepWaiting) waitingMachines.Clear();
            var carry = keepWaiting ? new List<SlotMachine>() : null;
            for (int i = 0; i < machines.Length; i++)
            {
                if (keepWaiting && machines[i] != null)
                {
                    if (machines[i].Revealed == 0) machines[i].Age = 0f;
                    carry.Add(machines[i]);
                }
                machines[i] = null;
                if (machinePlates[i]) machinePlates[i].gameObject.SetActive(false);
            }
            if (carry != null && carry.Count > 0)
            {
                carry.AddRange(waitingMachines);
                waitingMachines.Clear();
                foreach (var machine in carry) waitingMachines.Enqueue(machine);
            }
            if (spectacleToast) spectacleToast.gameObject.SetActive(false);
            if (blasterReticle) blasterReticle.gameObject.SetActive(false);
            spectacleCombo = 0;
            lastSpectacleSlot = -1;
        }

        private void ShowSpectacleToast(int slot, string name)
        {
            spectacleCombo = slot == lastSpectacleSlot && name == lastSpectacleSender && spectacleToastUntil > Time.time
                ? spectacleCombo + 1 : 1;
            lastSpectacleSlot = slot;
            lastSpectacleSender = name;
            spectacleToastUntil = Time.time + 2.2f;
            string controls = slot == 13 ? "   ·   "+GameLanguage.T("Dodge the bombs!") : "";
            string combo = spectacleCombo > 1 ? $"  ×{spectacleCombo}" : "";
            spectacleToast.text = $"{AudienceName(name)}  ·  {GameLanguage.T(ToyGiftQueue.Effects[slot])}{combo}{controls}";
            spectacleToast.color = new Color(1f, .83f, .38f);
            spectacleToast.gameObject.SetActive(true);
        }

        private void OnOwnerFootImpact(int streak, Vector3 screen, int points, string sender, string avatar)
        {
            LandOwnerPoints(screen, points, sender, avatar);
            change = $"{(SheepArena.IsOwnerKick(streak) ? "Flying Kick" : "Stomp")} ×{streak}! -{points}";
            flash = .8f;
        }

        private void OnGiantGiftLanded(int slot, string name, string avatar)
        {
            if (slot == 19) return; // Each impact already sent its share.
            change = "GIANT HAND  •  PURIFIED";
            flash = 1.6f;
            CreditKing(kingDisplayed, arena.Round, name, avatar);
        }

        private void AnimateSlotBits(int slot, float elapsed, SlotMachine machine)
        {
            bool hit = machine.ResultShown && machine.Triple;
            if (machine.ResultShown && !hit)
            {
                for (int j = 0; j < slotBits.GetLength(1); j++) slotBits[slot,j].enabled = false;
                return;
            }
            float t = (hit ? elapsed - DoubleBeat : elapsed) / .32f;
            for (int j = 0; j < slotBits.GetLength(1); j++)
            {
                var bit = slotBits[slot,j];
                bit.enabled = t >= 0 && t < 1;
                if (!bit.enabled) continue;
                float angle = j * Mathf.PI / 4;
                float x = machine.Revealed == 0 ? 161 : (machine.Revealed - 2) * 86;
                var origin = hit ? finalScores[slot].rectTransform.anchoredPosition : new Vector2(x,-9);
                bit.rectTransform.anchoredPosition = origin + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * (hit ? 35 + 75*t : 43*t);
                bit.rectTransform.localScale = Vector3.one * (hit ? 2.3f*(1-t) : 1);
                bit.rectTransform.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg - 90);
                bit.color = new Color(1,.83f,.32f,1-t);
            }
        }

        private void BindSlotReceipt(int i, SlotMachine machine)
        {
            if (!machine.Announced)
            {
                var notice = playback[machine.Slot]?.First?.Value;
                LiveMetrics.Current?.Started(machine.Slot);
                AdvanceReceipt(machine.Slot, 1);
                machine.Announced = true;
                if (notice != null)
                {
                    machine.Count = notice.count;
                    machine.Started = notice.started;
                }
            }
            var card = machineCards[i] ??= CreateVideoReceipt(machinePlates[i].rectTransform);
            card.root.name = "Slot sender";
            card.root.anchorMin = card.root.anchorMax = card.root.pivot = new Vector2(.5f,.5f);
            card.root.localScale = Vector3.one * .8f;
            ShowReceipt(card, machine.Slot, machine.Count, machine.Name, 0, machine.Started);
        }

        private void UpdateSlotMachines(SheepRound round)
        {
            if (spectacleToastUntil <= Time.time) spectacleToast.gameObject.SetActive(false);
            blasterReticle.gameObject.SetActive(arena.RocketViewActive && arena.TryGetBlasterState(out _, out _));
            Vector2 screen = slotCanvas.pixelRect.size / slotCanvas.scaleFactor;
            int active = arena.HoldFieldStarts ? 0 : waitingMachines.Count;
            foreach (var running in machines) if (running != null) active++;
            active = Mathf.Min(3, active);
            slotShade.enabled = active > 0;
            if (active == 0) return;
            float shade = 0;
            int order = 0;
            // Reserve the bottom HUD lane for the corruption title and direction pulses.
            // Keep the outer sender cards clear of the side HUD in landscape.
            float availableWidth = screen.x >= screen.y ? screen.x - 480f : screen.x;
            float scale = Mathf.Min(screen.x / 565f, (screen.y - 96f) / 460f, availableWidth / (active * 395f));
            // Keep three simultaneous cabinets, their ribbons and names inside the side HUD columns.
            if (active == 3) scale = Mathf.Min(scale, (screen.x - 480f) / (3f * 381f));
            Vector2 center = gameplay.transform.InverseTransformPoint(slotCanvas.transform.TransformPoint(((RectTransform)slotCanvas.transform).rect.center));
            ((RectTransform)slotCanvas.transform).GetWorldCorners(slotCanvasCorners);
            CoverSlotCanvas(slotShade.rectTransform);
            for (int i = 0; i < machines.Length; i++)
            {
                var machine = machines[i];
                if (!arena.HoldFieldStarts && machine == null && waitingMachines.Count > 0)
                {
                    machine = machines[i] = waitingMachines.Dequeue();
                    BindSlotReceipt(i, machine);
                    arena.GiftCue(14);
                    if (machine.A == 0) RollSlot(machine, round);
                }
                if (machine == null) continue;
                machine.Age += Time.deltaTime;
                float extra = machine.Triple ? DoubleBeat : 0;
                float revealTime = machine.Age - ReelStop(2) - extra;
                while (machine.Revealed < 3 && machine.Age >= ReelStop(machine.Revealed))
                {
                    long next = machine.Revealed == 0 ? machine.A : machine.Revealed == 1 ? machine.B : machine.C;
                    machine.Subtotal += next;
                    machine.Revealed++;
                }
                machine.ResultShown = machine.Revealed == 3 && revealTime >= 0;

                var plate = machinePlates[i];
                plate.gameObject.SetActive(true);
                var card = machineCards[i];
                DrawCabinet(i, machine, active == 1);
                card.root.gameObject.SetActive(machine.Age >= .65f);
                Vector2 Window(float height, float depth)
                {
                    var pos = cabinetModel.transform.TransformPoint(0, height, depth);
                    Vector3 uv = cabinetCamera.WorldToViewportPoint(pos);
                    return new Vector2((uv.x - .5f) * StageAspect, uv.y - .5f) * 458;
                }
                finalScores[i].rectTransform.anchoredPosition = Window(-.523f,-.684f);
                bool celebration = machine.Revealed == 3 && machine.Triple;
                bool doubled = machine.ResultShown && machine.Triple;
                // Leave room for the expanding double ribbon below the cabinet.
                float ribbonSpace = celebration ? Mathf.SmoothStep(0, 1, (revealTime + .2f) / .2f) : 0;
                card.root.anchoredPosition = new Vector2(0, -138 - 40 * ribbonSpace);
                AnimateDoubleStamp(i,revealTime,celebration);
                rainbows[i].enabled = doubled;
                banners[i].gameObject.SetActive(doubled);
                if (doubled)
                {
                    float unfold = Mathf.SmoothStep(0,1,revealTime/.25f);
                    float bounce = Pulse(revealTime,.39f);
                    multipliers[i].text = $"{FormatSlotPoints(machine.Subtotal)}  ×2";
                    banners[i].rectTransform.localScale = Vector3.one * (unfold + .22f*bounce);
                    float rise = Mathf.SmoothStep(0,1,revealTime/.32f);
                    var arch = rainbows[i].rectTransform;
                    Place(arch,0,47,active == 1 ? 586 : 400,280);
                    arch.localScale = new Vector3(.53f+.47f*rise,rise,1);
                    rainbows[i].color = new Color(1,1,1,.84f+.13f*Mathf.Sin(revealTime*8));
                }
                var scorePaint = finalScores[i].material;
                new JackpotDigits(machine.Revealed == 0 ? null : machine.ResultShown && revealTime >= 0 ? machine.Points : machine.Subtotal).Apply(scorePaint);
                scorePaint.SetFloat("_Sweep", machine.ResultShown ? revealTime * 2 - .5f : -1);
                finalScores[i].gameObject.SetActive(machine.Age >= .65f);
                float beat = machine.Revealed > 0 ? ReelStop(machine.Revealed - 1) : machine.Age >= PullTime ? PullTime : 0f;
                float elapsed = machine.Age - beat;
                float windUp = WindUp(machine.Age);
                float winPulse = machine.ResultShown ? Pulse(revealTime, .31f) : 0;
                float impact = Pulse(elapsed, .17f);
                for (int side = 0; side < 2; side++)
                {
                    var ribbon = silk[i,side];
                    ribbon.enabled = machine.ResultShown && revealTime >= 0 && revealTime < 1.55f;
                    if (!ribbon.enabled) continue;
                    float sign = side == 0 ? -1 : 1;
                    float phase = revealTime / 1.55f;
                    float extension = Mathf.SmoothStep(0,1,phase * 5);
                    var rect = ribbon.rectTransform;
                    rect.anchoredPosition = new Vector2(sign * 104, -24 - 98 * phase * phase);
                    rect.sizeDelta = new Vector2(Mathf.Max(75, screen.x / (6 * scale) - 104), 135 + 45 * Mathf.Sin(phase * Mathf.PI));
                    rect.localScale = new Vector3(sign * extension, extension, 1);
                    rect.localRotation = Quaternion.Euler(0,0,sign * (24 - 49 * phase + 8 * Mathf.Sin(phase * 12)));
                    ribbon.color = new Color(1,1,1,Mathf.Clamp01((1-phase)*3));
                }
                float glow = machine.ResultShown ? Mathf.Exp(-Mathf.Abs(revealTime) * (celebration ? .53f : .86f)) :
                    .65f * Mathf.Exp(-elapsed * 6) + .35f * windUp;
                bool sheepSpin = machine.Slot is ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin;
                for (int j = 0; j < 4; j++)
                {
                    stageBeams[i,j].enabled = !sheepSpin;
                    if (sheepSpin) continue;
                    float sweep = Mathf.Sin(machine.Age * 3.1f + j / 2 * 2.3f);
                    float tilt = (j % 2 == 0 ? -1 : 1) * (Mathf.Lerp(16 + 25 * sweep, 36, windUp) - 48 * winPulse);
                    stageBeams[i,j].rectTransform.localRotation = Quaternion.Euler(0,0,tilt);
                    stageBeams[i,j].rectTransform.localScale = Vector3.one * (1 + (active == 1 ? .67f : .19f) * glow);
                    stageBeams[i,j].color = new Color(1,1,1,.44f + glow * .54f);
                }
                for (int j = 0; j < 12; j++)
                {
                    float phase = Mathf.Repeat(machine.Age * 1.3f + j * .618f, 1);
                    float angle = j * 2.4f;
                    float size = (machine.ResultShown ? 23 + 19 * winPulse : 12) * Mathf.Sin(phase * Mathf.PI);
                    float radius = 114 + phase * (machine.ResultShown ? (active == 1 ? 188 : 93) : 24);
                    float sparkX = radius * Mathf.Cos(angle);
                    float sparkY = radius * Mathf.Sin(angle) * .78f;
                    glints[i,j].enabled = Mathf.Abs(sparkY) > 60 && Mathf.Abs(sparkX) > 70;
                    Place(glints[i,j].rectTransform, 16 + sparkX, sparkY, size, size);
                }
                bursts[i].color = new Color(1,1,1,glow * (sheepSpin ? .56f : 1));
                bursts[i].rectTransform.localRotation = Quaternion.Euler(0,0,machine.Age * 18);
                float rayScale = Mathf.Lerp(.72f,1.25f,Mathf.Clamp01(elapsed * 4)) + .42f * winPulse - .32f * windUp;
                float fan = machine.ResultShown && active == 1 ? Mathf.SmoothStep(0, 1, elapsed / .18f) : 0;
                bursts[i].rectTransform.localScale = new Vector3(1 + .83f * fan, 1 + .36f * fan, 1) * rayScale;
                float entry = Mathf.SmoothStep(0,1,machine.Age / .26f);
                float exit = Mathf.SmoothStep(0,1,(revealTime - 2.32f) / .26f);
                float slam = Pulse(machine.Age - PullTime + .08f, .16f);
                float tiltKick = machine.Revealed == 1 ? 1 : -1;
                float rock = tiltKick * Mathf.Sin(elapsed * 32) * Mathf.Clamp01(1 - elapsed / .32f);
                float roll = 19 * (1-entry) - 9 * slam + 8 * rock + 2 * windUp * Mathf.Sin(machine.Age * 67);
                float room = active == 1 ? 1 : .36f;
                plate.rectTransform.localRotation = Quaternion.Euler(0, 0, room * (roll - 16 * exit));
                shade = Mathf.Max(shade, entry * (1 - exit) * (1 + .45f * windUp + .22f * winPulse));
                float zoom = .11f * Pulse(machine.Age - .12f,.24f) + .075f * impact - .13f * windUp;
                zoom += (machine.Triple ? .125f : .14f) * winPulse;
                if (celebration) zoom -= .13f * Pulse(revealTime+.24f,.24f);
                // Clear the middle spotlight above the roof before the last reel lands.
                float settle = sheepSpin && active == 1 ? Mathf.SmoothStep(0,1,(machine.Age-ReelStop(1)+.3f)/.42f) : 0;
                float sizeFactor = scale * entry * (1 - exit) * (1 + room * zoom) * (1-.13f*settle);
                plate.rectTransform.localScale = new Vector3(1 + .065f * slam * room, 1 - .16f * slam, 1) * sizeFactor;
                float x = (order++ - (active - 1) * .5f) * 381f * scale;
                float y = 48f - (screen.y - 96f) * .075f + scale * (-93 * (1-entry) - 18 * slam - 8 * windUp
                    + 14 * Pulse(machine.Age - .09f, .28f) + 6 * impact - 72 * exit
                    - (doubled ? 14 * Pulse(revealTime,.42f) : 0));
                plate.rectTransform.anchoredPosition = center + new Vector2(x,y-screen.y*.062f*settle);
                LightSpin(i,machine,screen,center,revealTime,sheepSpin,active);
                float scoreScale = celebration && !doubled ? .65f + .14f*Pulse(elapsed,.31f) : machine.ResultShown
                    ? 1 - (doubled ? .35f : .67f) * Mathf.Clamp01(1 - revealTime / .09f) + (doubled ? .32f : .19f) * Pulse(revealTime - .06f,.18f)
                    : (1 + .55f * impact) / 3f;
                float squash = doubled ? Pulse(revealTime,.105f) : 0;
                finalScores[i].rectTransform.localScale = new Vector3(1+.26f*squash,1-.5f*squash,1) * scoreScale;
                AnimateSlotBits(i, elapsed, machine);
                plate.color = Color.clear;
                if (revealTime < 2.58f) continue;
                plate.gameObject.SetActive(false);
                machines[i] = null;
                // Keep each cabinet's score separate until it reaches the bar.
                if (machine.Slot is ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin)
                {
                    int before = round.SheepCount;
                    round.ApplyGiftSheep((int)-machine.Points);
                    arena.FlySlotSheep(round.SheepCount - before, i);
                }
                else if (machine.Points != 0)
                {
                    int side = machine.Points > 0 ? 1 : 0;
                    var flight = flights[side, SlotFlightStart + i];
                    flight.PopupOrigin = flight.Label.transform.parent.InverseTransformPoint(plate.rectTransform.position);
                    StartFlight(flight, machine.Points, machine.Name, machine.Avatar, false);
                    flight.Label.gameObject.SetActive(true);
                    DrawFlight(flight, side);
                }
                LiveMetrics.Current?.Done(machine.Slot, points: machine.Points);
#if UNITY_EDITOR
                executed[machine.Slot]++;
#endif
            }
            slotShade.color = new Color(.07f,.025f,.12f,.33f * shade);
        }
    }
}

