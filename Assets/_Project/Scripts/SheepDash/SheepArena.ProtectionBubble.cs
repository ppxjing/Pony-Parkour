using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly SheepProtectionBubble protectionBubble = new();
        private Transform protectionShell;
        private float bubbleHitCooldown;
        private float bubbleMaxDiameter;

        public float ProtectionSeconds => protectionBubble.ProtectionSeconds;
        public float BubbleFlightSeconds => protectionBubble.FlightSeconds;
        public int BubbleCombo => protectionBubble.Combo;

        internal void ReceiveProtectionBubble() => protectionBubble.AddGift();

        internal void ResetProtectionBubble()
        {
            protectionBubble.Reset();
            bubbleHitCooldown = 0f;
            if (player) player.SetBubbleFlight(false);
            if (protectionShell) protectionShell.gameObject.SetActive(false);
        }

        private void TickProtectionBubble()
        {
            protectionBubble.Tick(Time.deltaTime);
            player.SetBubbleFlight(BubbleFlightSeconds > 0f);
            bubbleHitCooldown = Mathf.Max(0f, bubbleHitCooldown - Time.deltaTime);
            if (ProtectionSeconds <= 0f)
            {
                if (protectionShell) protectionShell.gameObject.SetActive(false);
                return;
            }

            if (!protectionShell)
            {
                var prefab = Resources.Load<GameObject>("ToyDash/ProtectionBubble");
                if (!prefab) return;
                protectionShell = Instantiate(prefab, transform).transform;
                var floor = arenaFloor ? arenaFloor.GetComponentsInChildren<Collider>() : System.Array.Empty<Collider>();
                if (floor.Length > 0)
                {
                    Bounds room = floor[0].bounds;
                    for (int i = 1; i < floor.Length; i++) room.Encapsulate(floor[i].bounds);
                    bubbleMaxDiameter = Mathf.Min(room.size.x, room.size.z) * .8f;
                }
            }

            var capsule = playerCapsule.bounds;
            float baseDiameter = Mathf.Max(capsule.size.y, capsule.size.x, capsule.size.z) * 1.25f;
            float maxDiameter = bubbleMaxDiameter > 0f ? bubbleMaxDiameter : baseDiameter * 2.2f;
            float growth = Mathf.Min(1f, Mathf.Max(0, BubbleCombo - 1) / 19f);
            float diameter = Mathf.Min(maxDiameter, baseDiameter * (1f + 1.2f * growth));
            protectionShell.position = capsule.center;
            protectionShell.localScale = Vector3.one * diameter;
            protectionShell.gameObject.SetActive(true);
        }
    }
}

