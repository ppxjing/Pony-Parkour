using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private Transform likeChest, likeLid, revealedPrize, magnetRange;
        private Material magnetRangeMaterial;
        private float MagnetRadius => playerCapsule.bounds.extents.x + 2f;
        private readonly Transform[] equippedPrizes = new Transform[2];
        private readonly float[] prizeUntil = new float[2];
        private Vector3 chestLanding;
        private float chestAge;
        private readonly LineRenderer[] springSpeedLines = new LineRenderer[8];
        private readonly Transform[] shoeFeet = new Transform[2];
        private readonly Transform[] shoeToes = new Transform[2];
        private int chestPrize;
        private int nextPairedPrize = -1;

        internal bool LikeChestPlaying => likeChest;
        internal string LikeChestMessage => chestAge < .85f ? "Like Mystery Box" :
            chestPrize == 0 ? "Magnet!" : "Spring Shoes!";

        internal void StartLikeChest()
        {
            EnsureGiftMaterials();
            if (nextPairedPrize < 0)
            {
                chestPrize = Random.Range(0, 2);
                nextPairedPrize = 1 - chestPrize;
            }
            else
            {
                chestPrize = nextPairedPrize;
                nextPairedPrize = -1;
            }
            chestAge = 0;
            Vector3 feet = player.FootPosition;
            Vector3 ahead = feet + ViewForward() * 2.4f;
            chestLanding = Physics.Raycast(ahead + Vector3.up * .45f, Vector3.down, out var floor, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? floor.point : feet;
            likeChest = GiftRoot("Like Mystery Chest");
            likeChest.position = chestLanding + Vector3.up * 3.5f;
            Mark(likeChest, PrimitiveType.Cube, Vector3.up * .28f, new Vector3(1f, .53f, .72f), giftViolet);
            likeLid = new GameObject("Chest Lid").transform;
            likeLid.SetParent(likeChest, false);
            likeLid.localPosition = new Vector3(0, .54f, .35f);
            Mark(likeLid, PrimitiveType.Cube, new Vector3(0, .075f, -.35f), new Vector3(1.08f, .16f, .78f), giftPink);
            foreach (float x in new[] { -.32f, .32f })
            {
                Mark(likeChest, PrimitiveType.Cube, new Vector3(x, .28f, -.365f), new Vector3(.11f, .52f, .04f), giftGold);
                Mark(likeLid, PrimitiveType.Cube, new Vector3(x, .16f, -.35f), new Vector3(.11f, .03f, .77f), giftGold);
            }
            Mark(likeChest, PrimitiveType.Cube, new Vector3(0, .45f, -.39f), new Vector3(.19f, .2f, .08f), giftGold);
        }

        internal void TickLikeChest()
        {
            UpdateMagnetRange();
            UpdateSpringSpeedLines();
            Vector3 head = playerCapsule.bounds.center + Vector3.up * (playerCapsule.bounds.extents.y + .46f);
            for (int i = 0; i < equippedPrizes.Length; i++)
            {
                var item = equippedPrizes[i];
                if (!item) continue;
                if (Time.time >= prizeUntil[i])
                {
                    Destroy(item.gameObject);
                    equippedPrizes[i] = null;
                    continue;
                }
                if (i == 1)
                {
                    FitSpringShoes(item, 1f);
                    continue;
                }
                item.position = head + Vector3.up * (.045f * Mathf.Sin(Time.time * 5f + i));
                item.rotation = Quaternion.LookRotation(ViewForward()) * Quaternion.Euler(0, 15f * Mathf.Sin(Time.time * 3f), 0);
            }

            if (!likeChest) return;
            chestAge += Time.deltaTime;
            float fall = Mathf.Clamp01(chestAge / .64f);
            likeChest.position = chestLanding + Vector3.up * (3.5f * (1f - fall * fall));
            likeChest.rotation = Quaternion.LookRotation(-ViewForward());
            if (chestAge < .85f) return;
            likeLid.localRotation = Quaternion.Euler(Mathf.SmoothStep(0f, 110f, (chestAge - .85f) / .32f), 0, 0);
            if (!revealedPrize)
            {
                revealedPrize = MakeLikePrize(chestPrize);
                if (chestPrize == 1) FindShoeBones();
                EmitActionBurst(chestLanding + Vector3.up * .7f, new Color(1f, .79f, .26f), 23, Vector3.up * 3f);
            }

            Vector3 showcase = chestLanding + Vector3.up * Mathf.SmoothStep(.55f, 1.65f, (chestAge - .85f) / .38f);
            float travel = Mathf.SmoothStep(0f, 1f, (chestAge - 2f) / .48f);
            Vector3 destination = chestPrize == 0 ? head : player.FootPosition;
            revealedPrize.position = Vector3.Lerp(showcase, destination, travel) + Vector3.up * Mathf.Sin(travel * Mathf.PI) * .58f;
            revealedPrize.rotation = Quaternion.LookRotation(ViewForward()) * Quaternion.Euler(0, (chestAge - .85f) * 105f, 0);
            revealedPrize.localScale = Vector3.one * Mathf.Lerp(.52f, 1f, Mathf.Clamp01((chestAge - .85f) / .25f)) *
                Mathf.Lerp(1f, .7f, travel);
            if (chestPrize == 1) FitSpringShoes(revealedPrize, travel);
            if (chestAge < 2.48f) return;

            if (equippedPrizes[chestPrize]) Destroy(equippedPrizes[chestPrize].gameObject);
            equippedPrizes[chestPrize] = revealedPrize;
            revealedPrize = null;
            if (chestPrize == 0)
                prizeUntil[0] = magnetUntil = Mathf.Max(Time.time, magnetUntil) + 6f;
            else
                prizeUntil[1] = player.ExtendSpringShoes(8f);
            EmitActionBurst(destination, Color.cyan, 10, Vector3.up);
            Destroy(likeChest.gameObject);
            likeChest = null;
        }

        private Transform MakeLikePrize(int prize)
        {
            var model = GiftRoot(prize == 0 ? "Like Prize Magnet" : "Like Prize Spring Shoes");
            if (prize == 0)
            {
                for (int i = 0; i <= 8; i++)
                {
                    float angle = Mathf.PI * i / 8;
                    Mark(model, PrimitiveType.Sphere, new Vector3(.25f * Mathf.Cos(angle), -.25f * Mathf.Sin(angle), 0),
                        Vector3.one * .20f, giftPink);
                }
                foreach (float x in new[] { -.25f, .25f })
                {
                    Mark(model, PrimitiveType.Cube, new Vector3(x, .09f, 0), new Vector3(.2f, .25f, .2f), giftPink);
                    Mark(model, PrimitiveType.Cube, new Vector3(x, .23f, 0), new Vector3(.21f, .12f, .21f), giftCyan);
                }
            }
            else
            {
                foreach (float x in new[] { -.16f, .16f })
                {
                    var shoe = new GameObject(x < 0 ? "Left Spring Shoe" : "Right Spring Shoe").transform;
                    shoe.SetParent(model, false);
                    shoe.localPosition = Vector3.right * x;
                    Mark(shoe, PrimitiveType.Sphere, new Vector3(0, .12f, .06f), new Vector3(.28f, .24f, .57f), giftCyan);
                    Mark(shoe, PrimitiveType.Sphere, new Vector3(0, .22f, -.08f), new Vector3(.24f, .31f, .32f), giftViolet);
                    Mark(shoe, PrimitiveType.Cube, new Vector3(0, .035f, .055f), new Vector3(.26f, .07f, .49f), giftGold);
                    Vector3 last = new(.08f, .01f, 0);
                    for (int i = 1; i <= 16; i++)
                    {
                        float angle = i * Mathf.PI / 4f;
                        Vector3 next = new(.08f * Mathf.Cos(angle), .01f - i * .016f, .08f * Mathf.Sin(angle));
                        var wire = Mark(shoe, PrimitiveType.Cylinder, (last + next) * .5f,
                            new Vector3(.037f, Vector3.Distance(last, next) * .5f, .037f), giftGold);
                        wire.localRotation = Quaternion.FromToRotation(Vector3.up, next - last);
                        last = next;
                    }
                }
            }
            return model;
        }

        private void FindShoeBones()
        {
            System.Array.Clear(shoeFeet, 0, shoeFeet.Length);
            System.Array.Clear(shoeToes, 0, shoeToes.Length);
            foreach (var bone in player.GetComponentsInChildren<Transform>())
            {
                if (bone.name.EndsWith("LeftFoot", System.StringComparison.OrdinalIgnoreCase)) shoeFeet[0] = bone;
                if (bone.name.EndsWith("RightFoot", System.StringComparison.OrdinalIgnoreCase)) shoeFeet[1] = bone;
                if (bone.name.EndsWith("LeftToeBase", System.StringComparison.OrdinalIgnoreCase)) shoeToes[0] = bone;
                if (bone.name.EndsWith("RightToeBase", System.StringComparison.OrdinalIgnoreCase)) shoeToes[1] = bone;
            }
        }

        private void FitSpringShoes(Transform pair, float blend)
        {
            for (int i = 0; i < 2; i++)
            {
                var shoe = pair.GetChild(i);
                Vector3 spread = Vector3.right * (i == 0 ? -.16f : .16f);
                Quaternion facing = player.GiftFacing;
                Vector3 fallback = player.FootPosition + facing * spread;
                Vector3 foot = shoeFeet[i] ? shoeFeet[i].position : fallback;
                Vector3 forward = shoeFeet[i] && shoeToes[i]
                    ? shoeToes[i].position - foot : facing * Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Quaternion pose = right.sqrMagnitude > .00001f
                    ? Quaternion.LookRotation(forward, Vector3.Cross(forward, right)) : facing;
                Vector3 fitted = foot + pose * new Vector3(0f, -.09f, .035f);
                shoe.SetPositionAndRotation(Vector3.Lerp(pair.TransformPoint(spread), fitted, blend),
                    Quaternion.Slerp(pair.rotation, pose, blend));
            }
        }

        private void BeginMagnetPull(Sheep sheep, Vector3 start, Vector3 feet)
        {
            sheep.MagnetPull = true;
            sheep.JumpStart = start;
            sheep.JumpEnd = sheep.Agent.nextPosition;
            sheep.JumpElapsed = 0f;
            sheep.JumpDuration = Mathf.Clamp(Vector3.Distance(start, feet) / 15f, .075f, .22f);
            sheep.Agent.isStopped = true;
            sheep.Agent.updatePosition = false;
        }

        private void UpdateMagnetPull(Sheep sheep)
        {
            var agent = sheep.Agent;
            sheep.JumpElapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(sheep.JumpElapsed / sheep.JumpDuration);
            bool cancelled = Round.Side != Polarity.Catch || !sheep.Follows;
            Vector3 feet = player.FootPosition;
            if (!cancelled && progress < 1f)
            {
                agent.transform.position = JumpPosition(sheep.JumpStart, feet, progress, Vector3.up * .23f);
                return;
            }

            var filter = new UnityEngine.AI.NavMeshQueryFilter
            {
                agentTypeID = agent.agentTypeID,
                areaMask = agent.areaMask
            };
            bool landed = !cancelled && UnityEngine.AI.NavMesh.SamplePosition(feet, out var landing, 1.15f, filter) &&
                agent.Warp(landing.position);
            if (!landed) agent.Warp(sheep.JumpEnd);
            agent.updatePosition = true;
            if (agent.isOnNavMesh)
            {
                agent.transform.position = agent.nextPosition;
                agent.ResetPath();
                agent.isStopped = false;
            }
            sheep.MagnetPull = false;
            sheep.JumpDuration = 0f;
            sheep.NextPathUpdate = 0f;
            sheep.PreviousPosition = agent.transform.position;
            if (!cancelled) PlayContactFeedback(true, agent.transform.position);
        }

        private bool IsInMagnetRange(Vector3 sheepPosition, float sheepSize)
        {
            Vector3 center = playerCapsule.bounds.center;
            Vector3 target = sheepPosition + Vector3.up * (.35f * sheepSize);
            float radius = MagnetRadius;
            return (target - center).sqrMagnitude <= radius * radius &&
                (!Physics.Linecast(center, target, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                 hit.collider.transform.IsChildOf(player.transform));
        }

        private void UpdateMagnetRange()
        {
            bool active = Round.Side == Polarity.Catch && Time.time < magnetUntil;
            if (active && !magnetRange)
            {
                var shader = Resources.Load<Shader>("ToyDash/MagnetRange");
                if (!shader) return;
                magnetRangeMaterial = new Material(shader);
                magnetRange = Mark(transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one, magnetRangeMaterial);
                magnetRange.name = "Magnet Catch Range";
                magnetRange.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!magnetRange) return;
            magnetRange.gameObject.SetActive(active);
            if (!active) return;
            magnetRange.position = playerCapsule.bounds.center;
            magnetRange.localScale = Vector3.one * (MagnetRadius * 2f);
        }

        private void UpdateSpringSpeedLines()
        {
            float speed = player.SpringJumpSpeed;
            bool visible = Mathf.Abs(speed) > 2.8f;
            Vector3 center = playerCapsule.bounds.center;
            float direction = Mathf.Sign(speed);
            float length = Mathf.Clamp(Mathf.Abs(speed) * .065f, .25f, 1.6f);
            for (int i = 0; i < springSpeedLines.Length; i++)
            {
                var line = springSpeedLines[i];
                if (!line && visible)
                {
                    EnsureGiftMaterials();
                    line = GiftRoot("Spring Jump Speed Line").gameObject.AddComponent<LineRenderer>();
                    line.sharedMaterial = lightImpact;
                    line.startWidth = .055f;
                    line.endWidth = 0f;
                    line.positionCount = 2;
                    springSpeedLines[i] = line;
                }
                if (!line) continue;
                line.enabled = visible;
                if (!visible) continue;
                float angle = i * Mathf.PI * 2f / springSpeedLines.Length;
                float phase = Mathf.Repeat(Time.time * (3.5f + i % 3) + i * .39f, 1f);
                float radius = playerCapsule.bounds.extents.x + .24f + phase * .18f;
                Vector3 start = center + new Vector3(Mathf.Cos(angle) * radius,
                    direction * (.75f - 1.35f * phase), Mathf.Sin(angle) * radius);
                line.SetPosition(0, start);
                line.SetPosition(1, start - Vector3.up * (direction * length));
            }
        }

        internal void ResetLikeChest()
        {
            if (likeChest) Destroy(likeChest.gameObject);
            if (revealedPrize) Destroy(revealedPrize.gameObject);
            likeChest = revealedPrize = null;
            if (magnetRange) magnetRange.gameObject.SetActive(false);
            foreach (var line in springSpeedLines)
                if (line) line.enabled = false;
            for (int i = 0; i < equippedPrizes.Length; i++)
            {
                if (equippedPrizes[i]) Destroy(equippedPrizes[i].gameObject);
                equippedPrizes[i] = null;
                prizeUntil[i] = 0f;
            }
        }
    }
}

