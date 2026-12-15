using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float RideSeconds = 5f, CrownSeconds = 5f;
        private readonly Transform[] crownSheep = new Transform[6];
        private Transform rideSheep, riderHips, riderHead;
        private readonly Transform[] thighs = new Transform[2], knees = new Transform[2], ankles = new Transform[2];
        private Animator rideAnimator;
        private float rideRemaining, crownRemaining, rideLift;
        private int rideCombo, crownCombo;

        // Count gifts when their wing starts, independently of meter pulses and side switches.
        internal void StartFlockCompanion(bool dark)
        {
            if (!sheepModel || !player || !player.GiftVisuals) return;
            if (!riderHead || !riderHips)
            {
                foreach (var bone in player.GiftVisuals.GetComponentsInChildren<Transform>(true))
                {
                    switch (bone.name)
                    {
                        case "mixamorig_Head": riderHead = bone; break;
                        case "mixamorig_Hips": riderHips = bone; break;
                        case "mixamorig_LeftUpLeg": thighs[0] = bone; break;
                        case "mixamorig_RightUpLeg": thighs[1] = bone; break;
                        case "mixamorig_LeftLeg": knees[0] = bone; break;
                        case "mixamorig_RightLeg": knees[1] = bone; break;
                        case "mixamorig_LeftFoot": ankles[0] = bone; break;
                        case "mixamorig_RightFoot": ankles[1] = bone; break;
                    }
                }
            }
            if (dark)
            {
                crownRemaining = CrownSeconds;
                crownCombo = Mathf.Min(crownCombo + 1, crownSheep.Length);
                for (int i = 0; i < crownCombo; i++)
                    if (!crownSheep[i]) crownSheep[i] = BuildCompanion(true);
            }
            else
            {
                rideRemaining += RideSeconds;
                rideCombo = Mathf.Min(rideCombo + 1, 6);
                if (!rideSheep) rideSheep = BuildCompanion(false);
            }
        }

        // Normalize a cosmetic copy to unit height without spawning a flock agent.
        private Transform BuildCompanion(bool dark)
        {
            var root = new GameObject(dark ? "Black sheep crown" : "Purify mount").transform;
            var model = Instantiate(sheepModel, root, false);
            var wool = model.GetComponentInChildren<Renderer>();
            if (!wool)
            {
                Destroy(root.gameObject);
                return null;
            }
            wool.sharedMaterial = dark ? chaseModelMaterial : wildModelMaterial;
            var bounds = wool.bounds;
            float scale = 1f / Mathf.Max(.001f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            var animator = model.GetComponentInChildren<Animator>();
            if (!dark && sheepAnimator)
            {
                rideAnimator = animator ? animator : model.AddComponent<Animator>();
                rideAnimator.runtimeAnimatorController = sheepAnimator;
                rideAnimator.applyRootMotion = false;
                rideAnimator.keepAnimatorStateOnDisable = true;
                rideAnimator.Play(RunState);
            }
            else if (animator) animator.enabled = false;
            root.gameObject.SetActive(false);
            return root;
        }

        private void SetRideLift(float lift)
        {
            // Preserve independent offsets such as the spring shoes.
            if (player && player.GiftVisuals && lift != rideLift)
                player.GiftVisuals.position += Vector3.up * (lift - rideLift);
            rideLift = lift;
        }

        private void TickFlockCompanions()
        {
            if (rideCombo == 0 && crownCombo == 0) return;
            if (rideCombo > 0 && (rideRemaining -= Time.deltaTime) <= 0) EndRide();
            if (crownCombo > 0 && (crownRemaining -= Time.deltaTime) <= 0) EndCrown();

            bool visible = !vacuumRoot && !usingClaw && !toySeated && player.GiftVisuals.gameObject.activeInHierarchy;
            var facing = Quaternion.Euler(0, player.GiftFacing.eulerAngles.y, 0);
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            var feet = player.FootPosition + Vector3.up * springLift;
            if (rideSheep)
            {
                rideSheep.gameObject.SetActive(visible);
                float size = height * (.92f + .095f * (rideCombo - 1));
                rideSheep.localScale = Vector3.one * size;
                rideSheep.SetPositionAndRotation(feet + facing * Vector3.forward * (.11f * size), facing);
                if (rideAnimator) rideAnimator.speed = Mathf.Clamp(player.PlanarVelocity.magnitude / Mathf.Max(.01f, player.MoveSpeed), 0, 2);
                SetRideLift(visible ? .7f * size - .47f * height : 0);
                if (visible && !disco && !player.IsSlipping && Time.deltaTime > 0)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        if (!thighs[i] || !knees[i] || !ankles[i]) continue;
                        float side = i == 0 ? -1 : 1;
                        AimRideBone(thighs[i], knees[i], facing * new Vector3(side * .9f, -.45f, .85f));
                        AimRideBone(knees[i], ankles[i], facing * new Vector3(side * .1f, -1, -.35f));
                    }
                }
            }
            if (crownCombo == 0) return;
            Vector3 top = riderHead && riderHips
                ? riderHead.position + (riderHead.position - riderHips.position).normalized * (.19f * height)
                : feet + Vector3.up * (height + rideLift);
            float width = height * (.27f + .025f * (crownCombo - 1));
            for (int i = 0; i < crownCombo; i++)
            {
                var sheep = crownSheep[i];
                if (!sheep) continue;
                sheep.gameObject.SetActive(visible);
                int row = i == 0 ? 0 : i < 3 ? 1 : 2;
                int start = row * (row + 1) / 2;
                float column = i - start - .5f * (Mathf.Min(row + 1, crownCombo - start) - 1);
                var offset = new Vector3(column * .91f, row * .72f - .07f, 0);
                sheep.localScale = new Vector3(1, .84f, 1) * width;
                sheep.SetPositionAndRotation(top + facing * offset * width, facing * Quaternion.Euler(-9, 180 + column * 15, 0));
            }
        }

        private static void AimRideBone(Transform bone, Transform child, Vector3 direction)
        {
            bone.rotation = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;
        }

        private void EndRide()
        {
            SetRideLift(0);
            if (rideSheep) Destroy(rideSheep.gameObject);
            rideSheep = null;
            rideAnimator = null;
            rideRemaining = rideCombo = 0;
        }

        private void EndCrown()
        {
            for (int i = 0; i < crownCombo; i++)
            {
                if (crownSheep[i]) Destroy(crownSheep[i].gameObject);
                crownSheep[i] = null;
            }
            crownRemaining = crownCombo = 0;
        }

        private void ClearFlockCompanions()
        {
            EndRide();
            EndCrown();
        }
    }
}
