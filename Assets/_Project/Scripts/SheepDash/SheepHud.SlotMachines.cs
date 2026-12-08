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
            internal bool Dark, Paid;
            internal float Age;
        }

        private readonly Queue<SlotMachine> waitingMachines = new();
        private readonly SlotMachine[] machines = new SlotMachine[3];
        private readonly Text[] machineLabels = new Text[3];
        private readonly Image[] machinePlates = new Image[3];
        private static readonly string[] ReelFaces = { "STAR", "GEM", "BELL", "CROWN", "7" };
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
                var label = Instantiate(sideLabel, plate.transform);
                Place(label.rectTransform, 0, 0, 207, 98);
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

        private void QueueSlotMachine(string name, string avatar, string viewerId) =>
            waitingMachines.Enqueue(new SlotMachine { Name = name, Avatar = avatar, ViewerId = viewerId });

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
            string controls = slot == 13 ? "   ·   Hold LMB" : "";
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
            blasterReticle.gameObject.SetActive(armed);
            if (armed) blasterReadout.text = $"TOY BLASTER  ·  {ammo:000} / 100  ·  {seconds:0.0}s  ·  Hold LMB";
            long points = 0;
            string name = null, avatar = null;
            bool wasKing = round.King;
            for (int i = 0; i < machines.Length; i++)
            {
                var machine = machines[i];
                if (machine == null && waitingMachines.Count > 0)
                {
                    machine = machines[i] = waitingMachines.Dequeue();
                    if (machine.Points == 0)
                    {
                        int roll = Random.Range(0, 100);
                        machine.Points = roll < 70 ? 600 : roll < 90 ? 900 : 1800;
                        machine.Dark = Random.value < .5f;
                    }
                }
                if (machine == null) continue;
                machine.Age += Time.deltaTime;
                if (!machine.Paid && machine.Age >= 1.95f)
                {
                    machine.Paid = true;
                    points += machine.Dark ? machine.Points : -machine.Points;
                    arena.Gifts.RecordContribution(machine.ViewerId ?? machine.Name, machine.Name,
                        machine.Dark ? Polarity.Chase : Polarity.Catch, machine.Points);
                    if (machine.Dark) { name = machine.Name; avatar = machine.Avatar; }
#if UNITY_EDITOR
                    executed[14]++;
#endif
                }

                var plate = machinePlates[i];
                plate.gameObject.SetActive(true);
                var label = machineLabels[i];
                int tick = (int)(machine.Age * 18f);
                string winning = machine.Points == 1800 ? "7" : machine.Points == 900 ? "BELL" : "STAR";
                string reels = machine.Paid ? $"{winning}  {winning}  {winning}" :
                    $"{ReelFaces[(tick + i) % 5]}   {ReelFaces[(tick * 2 + 1) % 5]}   {ReelFaces[(tick * 3 + 2) % 5]}";
                label.text = $"{AudienceName(machine.Name)}\n{reels}\n" + (machine.Paid
                    ? $"{(machine.Dark ? "BLACKEN +" : "PURIFY −")}{machine.Points}"
                    : waitingMachines.Count > 0 ? $"QUEUED ×{waitingMachines.Count}" : "");
                float pulse = machine.Paid ? Mathf.Sin(Mathf.Clamp01((machine.Age - 1.95f) * 2f) * Mathf.PI) : 0f;
                plate.rectTransform.localScale = Vector3.one * (1f + pulse * .10f);
                plate.color = Color.Lerp(new Color(.14f, .075f, .27f, .98f),
                    machine.Dark ? new Color(.68f, .10f, .40f, 1f) : new Color(.05f, .57f, .49f, 1f), machine.Paid ? .45f + pulse * .4f : 0f);
                if (machine.Age < 3.15f) continue;
                plate.gameObject.SetActive(false);
                machines[i] = null;
            }
            round.ApplyExactAudiencePoints(points);
            if (points != 0) CreditKing(wasKing, round, name, avatar);
        }
    }
}

