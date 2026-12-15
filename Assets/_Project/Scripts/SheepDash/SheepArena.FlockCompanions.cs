using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Each tier and combo expires independently. A weak refresh cannot extend a stronger buff.
        private readonly float[,] flockTimes = new float[6, ToyGiftQueue.FlockL];
        private readonly FlockPower[] powers = new FlockPower[2];
        private float nextFlockTrail;
        private float nextFlockNova;
        private struct FlockPower
        {
            public int Tier, Combo;
            public float Strength;
            public int Stage => Combo >= ToyGiftQueue.FlockL ? 3 : Combo >= ToyGiftQueue.FlockIntermediate ? 2 : Combo >= ToyGiftQueue.FlockM ? 1 : 0;
        }

        internal void QueueFlockPose(int lane, float seconds, int combo)
        {
            int index = Mathf.Clamp(combo, 1, ToyGiftQueue.FlockL) - 1;
            flockTimes[lane,index] = Mathf.Max(seconds, flockTimes[lane,index]);
            dropNext = lane % 2 != 0;
        }

        private void TickFlockPower()
        {
            powers[0] = powers[1] = default;
            rideRemaining = dropRemaining = 0;
            for (int lane = 0; lane < 6; lane++)
            for (int i = 0; i < ToyGiftQueue.FlockL; i++)
            {
                float left = flockTimes[lane,i];
                if (left <= 0) continue;
                flockTimes[lane,i] = Mathf.Max(0, left - Time.deltaTime);
                int side = lane % 2;
                if (side == 0) rideRemaining = Mathf.Max(rideRemaining,left);
                else dropRemaining = Mathf.Max(dropRemaining,left);
                float strength = (.20f + .14f * (lane / 2) + .52f * i / (ToyGiftQueue.FlockL - 1f));
                if (strength > powers[side].Strength)
                    powers[side] = new FlockPower { Tier = lane / 2, Combo = i + 1, Strength = strength };
            }
            player.FlockPace = 1 + .25f * (powers[0].Strength - powers[1].Strength);
        }

        private void FlockTrail(Vector3 feet, Quaternion facing, float height, FlockPower power, bool dark)
        {
            if (!feedbackBurst || Time.time < nextFlockTrail || power.Combo == 0) return;
            nextFlockTrail = Time.time + .095f - .05f * power.Strength;
            int layers = power.Tier + power.Stage;
            Color tint = dark ? new Color(1,.09f,.35f) : new Color(.1f,1,.87f);
            Color accent = dark ? new Color(.73f,.28f,1) : new Color(1,.8f,.15f);
            // A full chain traces a five-point star around the player.
            if (power.Stage == 3 && Time.time >= nextFlockNova)
            {
                nextFlockNova = Time.time + .8f;
                for (int n = 0; n < 40; n++)
                {
                    float angle = n * Mathf.PI / 20;
                    Vector3 ray = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    float radius = .74f + .3f * Mathf.Cos(5 * angle);
                    feedbackBurst.Emit(new ParticleSystem.EmitParams {
                        position = feet + height * (Vector3.up * (dark ? .85f : .09f) + ray * radius),
                        velocity = height * (dark ? -1 : 1) * (Vector3.up * 1.45f + ray * radius),
                        startSize = height * (n % 8 == 0 ? .15f : .075f),
                        startLifetime = .42f, startColor = n % 8 == 0 ? Color.white : accent
                    }, 1);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            for (int j = 0; j <= layers; j++)
            {
                float u = j / (layers + 1f);
                float phase = Time.time * 6 + u * Mathf.PI;
                // Paired hoof trails, revolving ribbons, then a fan of wing tips.
                Vector3 local = power.Tier switch
                {
                    0 => new Vector3(side * (.16f + u*.32f), .08f, -.25f - u*.4f),
                    1 => new Vector3(side * Mathf.Cos(phase)*.53f, .12f + u*.82f, side * Mathf.Sin(phase)*.53f),
                    _ => new Vector3(side * (.23f + u*.8f), .55f + u*(.9f + .19f*Mathf.Sin(phase)), -.32f)
                };
                if (dark) local.y = 1.15f - local.y;
                feedbackBurst.Emit(new ParticleSystem.EmitParams {
                    position = feet + facing * local * height,
                    velocity = facing * new Vector3(side*.34f, dark ? -1.45f : .82f, -1.25f) * height,
                    startSize = height * (.045f + .044f * power.Strength),
                    startLifetime = .22f + .16f * power.Strength,
                    startColor = j % 2 == 0 ? tint : accent
                }, 1);
            }
        }
    }
}
