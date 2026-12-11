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
            internal int Points;
            internal int A, B, C;
            internal bool Triple => A == B && B == C;
            internal bool Dark => Points > 0;
            internal bool Paid;
            internal float Age;
        }

        private readonly Queue<SlotMachine> waitingMachines = new();
        private readonly SlotMachine[] machines = new SlotMachine[3];
        private readonly Text[] machineLabels = new Text[3];
        private readonly Image[] machinePlates = new Image[3];
        private static readonly int[] ReelFaces = { -600, -300, -200, 200, 300, 600 };
        private static int RollFace() => ReelFaces[Random.Range(0, ReelFaces.Length)];
        private readonly RenderTexture[] cabinetFrames = new RenderTexture[3];
        private readonly Transform[] reelPivots = new Transform[3];
        private readonly Renderer[,] reelSymbols = new Renderer[3, 6];
        private Transform leverPivot;
        private Camera cabinetCamera;
        private GameObject cabinetModel;
        private Material cabinetPaint, reelPaint;
        private const float PullTime = .45f;
        private static float ReelStop(int reel) => 1.55f + .45f * reel;

        private void BuildCabinetPreview()
        {
            const string path = "ToyDash/SlotMachine/";
            var asset = Resources.Load<GameObject>(path + "source/pachinko");
            if (!asset) return;
            var model = Instantiate(asset, Vector3.down * 4000f, Quaternion.identity);
            cabinetModel = model;
            var parts = model.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) { Destroy(model); return; }
            var paint = new Material(Shader.Find("Unlit/Texture"));
            cabinetPaint = paint;
            paint.mainTexture = Resources.Load<Texture2D>(path + "textures/pachinnko_02");
            Bounds bounds = parts[0].bounds;
            foreach (var part in parts)
            {
                bounds.Encapsulate(part.bounds);
                part.gameObject.layer = DicePreviewLayer;
                var materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = paint;
                part.sharedMaterials = materials;
            }
            var cam = new GameObject("Slot cabinet preview").AddComponent<Camera>();
            cam.enabled = false;
            float radius = Mathf.Max(.01f, bounds.extents.magnitude);
            cam.transform.position = bounds.center + Vector3.back * radius * 3f;
            cam.transform.LookAt(bounds.center);
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.05f;
            cam.nearClipPlane = radius * .1f;
            cam.farClipPlane = radius * 5f;
            cam.backgroundColor = Color.clear;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = 1 << DicePreviewLayer;
            cabinetCamera = cam;
            cam.transform.position += Vector3.left * radius * .7f + Vector3.up * radius * .22f;
            cam.transform.LookAt(bounds.center);
            cam.orthographicSize *= 1.2f;
            reelPaint = new Material(Shader.Find("Unlit/Color")) { color = new Color(.19f,.12f,.28f) };
            var rolls = new List<Renderer>();
            foreach (var part in parts)
            {
                if (part.name.StartsWith("Roll")) rolls.Add(part);
                if (part.name == "handle")
                {
                    Vector3 hinge = part.bounds.center;
                    hinge.y = part.bounds.min.y + part.bounds.size.y * .08f;
                    leverPivot = CreateCabinetPivot(part, hinge);
                }
            }
            rolls.Sort((left, right) => left.bounds.center.x.CompareTo(right.bounds.center.x));
            for (int i = 0; i < Mathf.Min(3, rolls.Count); i++)
            {
                var roll = rolls[i];
                var dimensions = roll.bounds;
                var pivot = reelPivots[i] = CreateCabinetPivot(roll, dimensions.center);
                roll.sharedMaterial = reelPaint;
                for (int face = 0; face < ReelFaces.Length; face++)
                {
                    var glyph = new GameObject("Signed symbol").AddComponent<TextMesh>();
                    glyph.gameObject.layer = DicePreviewLayer;
                    glyph.transform.SetParent(pivot, false);
                    glyph.transform.localRotation = Quaternion.Euler(face * 60f, 0, 0);
                    glyph.transform.localPosition = glyph.transform.localRotation * Vector3.back * dimensions.extents.z * 1.05f;
                    glyph.anchor = TextAnchor.MiddleCenter;
                    glyph.alignment = TextAlignment.Center;
                    glyph.fontSize = 64;
                    glyph.text = ReelFaces[face].ToString("+0;-0;0");
                    var symbol = reelSymbols[i, face] = glyph.GetComponent<Renderer>();
                    float width = symbol.bounds.size.x;
                    glyph.transform.localScale *= dimensions.size.x * .91f / Mathf.Max(.001f, width);
                }
            }
            foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            for (int i = 0; i < cabinetFrames.Length; i++)
                cabinetFrames[i] = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32);
            model.SetActive(false);
        }

        private Transform CreateCabinetPivot(Renderer part, Vector3 center)
        {
            var pivot = new GameObject(part.name + " pivot").transform;
            pivot.position = center;
            pivot.SetParent(cabinetModel.transform, true);
            part.transform.SetParent(pivot, true);
            return pivot;
        }

        private void DrawCabinet(int slot, SlotMachine machine)
        {
            if (!cabinetCamera) return;
            cabinetModel.SetActive(true);
            float age = machine.Age;
            float pull = age < PullTime ? age / PullTime : 1f - Mathf.Clamp01((age - PullTime) / .28f);
            if (leverPivot) leverPivot.rotation = Quaternion.Euler(-82f * Mathf.SmoothStep(0, 1, pull), 0, 0);
            for (int i = 0; i < reelPivots.Length; i++)
            {
                if (!reelPivots[i]) continue;
                int face = System.Array.IndexOf(ReelFaces, i == 0 ? machine.A : i == 1 ? machine.B : machine.C);
                float t = Mathf.InverseLerp(PullTime, ReelStop(i), age);
                float travel = (3 + i) * 360f - face * 60f;
                float angle = travel * Mathf.SmoothStep(0, 1, t);
                reelPivots[i].rotation = Quaternion.Euler(angle, 0, 0);
                for (int j = 0; j < ReelFaces.Length; j++)
                    reelSymbols[i, j].enabled = Mathf.Abs(Mathf.DeltaAngle(0, angle + j * 60f)) < 53f;
            }
            cabinetCamera.targetTexture = cabinetFrames[slot];
            cabinetCamera.Render();
            cabinetCamera.targetTexture = null;
            cabinetModel.SetActive(false);
        }

        private void DestroyCabinet()
        {
            foreach (var frame in cabinetFrames)
                if (frame) { frame.Release(); Destroy(frame); }
            if (cabinetModel) Destroy(cabinetModel);
            if (cabinetCamera) Destroy(cabinetCamera.gameObject);
            if (cabinetPaint) Destroy(cabinetPaint);
            if (reelPaint) Destroy(reelPaint);
        }
        private Text spectacleToast, blasterReadout, blasterReticle;
        private float spectacleToastUntil;
        private int lastSpectacleSlot = -1, spectacleCombo;
        private string lastSpectacleSender;

        private int PendingSlotMachines => waitingMachines.Count;

        private void BuildSlotMachines()
        {
            spectacleToast = Instantiate(sideLabel, gameplay.transform);
            Place(spectacleToast.rectTransform, 0, 150, 600, 32);
            spectacleToast.supportRichText = false;
            spectacleToast.raycastTarget = false;
            spectacleToast.gameObject.SetActive(false);
            blasterReadout = Instantiate(spectacleToast, gameplay.transform);
            blasterReadout.color = new Color(.76f, .98f, 1f);
            AddGiftTextOutline(blasterReadout);
            Place(blasterReadout.rectTransform, 0, -248, 450, 30);
            blasterReticle = Instantiate(spectacleToast, gameplay.transform);
            Place(blasterReticle.rectTransform, 0, 0, 50, 46);
            blasterReticle.text = "+";
            blasterReticle.fontSize = 29;
            blasterReticle.color = new Color(.35f, 1f, .91f);
            BuildCabinetPreview();
            for (int i = 0; i < machineLabels.Length; i++)
            {
                var plate = new GameObject("Toy Slot Machine", typeof(RectTransform), typeof(Image), typeof(Outline));
                plate.transform.SetParent(gameplay.transform, false);
                Place((RectTransform)plate.transform, (i - 1) * 232, -84, 218, 108);
                var outline = plate.GetComponent<Outline>();
                outline.effectColor = new Color(1f, .66f, .15f, 1f);
                outline.effectDistance = new Vector2(3f, -3f);
                machinePlates[i] = plate.GetComponent<Image>();
                machinePlates[i].raycastTarget = false;
                if (cabinetFrames[i])
                {
                    var cabinet = Artwork(plate.transform, null, "Pachinko cabinet");
                    Place(cabinet.rectTransform, 0, 18, 205, 205);
                    cabinet.texture = cabinetFrames[i];
                }
                var label = Instantiate(sideLabel, plate.transform);
                Place(label.rectTransform, 0, -94, 222, 56);
                label.resizeTextForBestFit = false;
                label.fontSize = 19;
                label.color = new Color(1f, .92f, .69f);
                AddGiftTextOutline(label);
                label.supportRichText = false;
                label.raycastTarget = false;
                machineLabels[i] = label;
                plate.SetActive(false);
            }
            arena.GiantGiftLanded += OnGiantGiftLanded;
            arena.SpectacleStarted += ShowSpectacleToast;
        }

        private static void AddGiftTextOutline(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.10f, .04f, .18f, .95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private void QueueSlotMachine(string name, string avatar, string viewerId)
        {
            var machine = new SlotMachine { Name = name, Avatar = avatar, ViewerId = viewerId,
                A = RollFace(), B = RollFace(), C = RollFace() };
            machine.Points = (machine.A + machine.B + machine.C) * (machine.Triple ? 2 : 1);
            waitingMachines.Enqueue(machine);
        }

        private void ResetSlotMachines(bool keepWaiting = false)
        {
            if (!keepWaiting) waitingMachines.Clear();
            var carry = keepWaiting ? new List<SlotMachine>() : null;
            for (int i = 0; i < machines.Length; i++)
            {
                if (keepWaiting && machines[i] != null && !machines[i].Paid)
                {
                    machines[i].Age = 0f;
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
            if (blasterReadout) blasterReadout.gameObject.SetActive(false);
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
            string controls = slot == 13 ? "   ·   Click LMB" : "";
            string combo = spectacleCombo > 1 ? $"  ×{spectacleCombo}" : "";
            spectacleToast.text = $"{AudienceName(name)}  ·  {ToyGiftQueue.Effects[slot]}{combo}{controls}";
            spectacleToast.color = new Color(1f, .83f, .38f);
            spectacleToast.gameObject.SetActive(true);
        }

        private void OnGiantGiftLanded(int slot, string name, string avatar)
        {
            change = slot == 18 ? "GIANT HAND  •  PURIFIED" : "GIANT STOMP  •  SUPER RAGE";
            flash = 1.6f;
            CreditKing(kingDisplayed, arena.Round, name, avatar);
        }

        private void UpdateSlotMachines(SheepRound round)
        {
            if (spectacleToastUntil <= Time.time) spectacleToast.gameObject.SetActive(false);
            bool armed = arena.TryGetBlasterState(out int ammo, out float seconds);
            blasterReadout.gameObject.SetActive(armed);
            blasterReticle.gameObject.SetActive(false);
            if (armed) blasterReadout.text = $"ROCKET SUPPORT  ·  {ammo} / 6  ·  {seconds:0.0}s  ·  Click LMB";
            long points = 0;
            string name = null, avatar = null;
            bool wasKing = round.King;
            for (int i = 0; i < machines.Length; i++)
            {
                var machine = machines[i];
                if (machine == null && waitingMachines.Count > 0)
                {
                    machine = machines[i] = waitingMachines.Dequeue();
                }
                if (machine == null) continue;
                machine.Age += Time.deltaTime;
                if (!machine.Paid && machine.Age >= ReelStop(2))
                {
                    machine.Paid = true;
                    points += machine.Points;
                    if (machine.Points != 0) arena.Gifts.RecordContribution(machine.ViewerId ?? machine.Name, machine.Name,
                        machine.Dark ? Polarity.Chase : Polarity.Catch, Mathf.Abs(machine.Points));
                    if (machine.Dark) { name = machine.Name; avatar = machine.Avatar; }
#if UNITY_EDITOR
                    executed[14]++;
#endif
                }

                var plate = machinePlates[i];
                plate.gameObject.SetActive(true);
                var label = machineLabels[i];
                DrawCabinet(i, machine);
                label.text = AudienceName(machine.Name) + (machine.Paid
                    ? $"\n{(machine.Triple ? "×2   " : "")}{machine.Points:+0;-0;0}"
                    : waitingMachines.Count > 0 ? $"   +{waitingMachines.Count}" : "");
                float pulse = machine.Paid ? Mathf.Sin(Mathf.Clamp01((machine.Age - ReelStop(2)) * 2f) * Mathf.PI) : 0f;
                plate.rectTransform.localScale = Vector3.one * (1f + pulse * .10f);
                plate.color = Color.clear;
                if (machine.Age < ReelStop(2) + 1.2f) continue;
                plate.gameObject.SetActive(false);
                machines[i] = null;
            }
            round.ApplyExactAudiencePoints(points);
            if (points != 0) CreditKing(wasKing, round, name, avatar);
        }
    }
}

