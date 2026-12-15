using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly Transform[] crownSheep = new Transform[6];
        private Transform riderHips, riderHead;
        private float crownRemaining;
        private int rideCombo, crownCombo;

        private void QueueCrownSheep()
        {
            if (!sheepModel || !player || !player.GiftVisuals) return;
            if (!riderHead || !riderHips)
            {
                foreach (var bone in player.GiftVisuals.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == "mixamorig_Head") riderHead = bone;
                    if (bone.name == "mixamorig_Hips") riderHips = bone;
                }
            }
            crownRemaining = dropRemaining;
            if (crownCombo >= crownSheep.Length) return;
            var root = new GameObject("Black sheep crown").transform;
            var model = Instantiate(sheepModel, root, false);
            var wool = model.GetComponentInChildren<Renderer>();
            if (!wool)
            {
                Destroy(root.gameObject);
                return;
            }
            wool.sharedMaterial = chaseModelMaterial;
            var bounds = wool.bounds;
            float scale = 1f / Mathf.Max(.001f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            var animator = model.GetComponentInChildren<Animator>();
            if (animator) animator.enabled = false;
            root.gameObject.SetActive(false);
            crownSheep[crownCombo++] = root;
        }

        private void TickCrown(float height)
        {
            if (crownCombo == 0) return;
            if (!FlockPoseBlocked && (crownRemaining -= Time.deltaTime) <= 0)
            {
                EndCrown();
                return;
            }
            // Leave room for the falling sheep until it bounces off the shepherd.
            bool visible = !FlockPoseBlocked && player.GiftVisuals.gameObject.activeInHierarchy &&
                !(poseDark && poseSheep && poseSheep.activeSelf && poseAge < .72f);
            var facing = Quaternion.Euler(0, player.GiftFacing.eulerAngles.y, 0);
            Vector3 top = riderHead && riderHips
                ? riderHead.position + (riderHead.position - riderHips.position).normalized * (.19f * height)
                : player.FootPosition + Vector3.up * (height + springLift);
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

        private void EndCrown()
        {
            for (int i = 0; i < crownCombo; i++)
            {
                if (crownSheep[i]) Destroy(crownSheep[i].gameObject);
                crownSheep[i] = null;
            }
            crownRemaining = crownCombo = 0;
        }
    }
}
