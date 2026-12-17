using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        internal bool RocketViewActive => orbit && orbit.RocketView;
        private readonly List<Renderer> hiddenShepherd = new();
        private float originalNear;
        private readonly RaycastHit[] sightHits = new RaycastHit[64];

        private void BeginRocketView(Vector3 feet)
        {
            if (!orbit.RocketView)
            {
                originalNear = view.nearClipPlane;
                view.nearClipPlane = .035f;
                orbit.RocketView = true;
                foreach (var renderer in player.RocketVisuals.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.forceRenderingOff) continue;
                    renderer.forceRenderingOff = true;
                    hiddenShepherd.Add(renderer);
                }
            }
            view.transform.position = feet + Vector3.up * (playerCapsule.bounds.size.y * .9f);
            // The gift can take over while the shepherdess is still standing inside the station.
            if (toyModel)
            {
                var offset = view.transform.position - (toyBase.position + Vector3.up * .63f);
                bool visible = !toySeated && offset.sqrMagnitude > 1.15f * 1.15f;
                if (toyModel.gameObject.activeSelf != visible) toyModel.gameObject.SetActive(visible);
            }
        }

        private void EndRocketView()
        {
            RocketPunch = 0;
            if (player)
            {
                player.RocketEquipped = false;
                player.RocketKick = 0;
            }
            foreach (var renderer in hiddenShepherd)
                if (renderer) renderer.forceRenderingOff = false;
            hiddenShepherd.Clear();
            if (!RocketViewActive) return;
            orbit.RocketView = false;
            if (toyModel) toyModel.gameObject.SetActive(true);
            view.nearClipPlane = originalNear;
            if (orbit.enabled) orbit.SnapToTarget();
        }

        private static Vector3 RocketSheepCenter(Sheep sheep) =>
            sheep.Visual.position + Vector3.up * (.34f * sheep.Size);

        private Vector3 RocketAim()
        {
            Ray ray = view.ViewportPointToRay(new Vector3(.5f,.5f,0));
            float distance = 32;
            int count = Physics.RaycastNonAlloc(ray,sightHits,distance,view.cullingMask,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i];
                if (hit.collider == playerCapsule || hit.transform.IsChildOf(player.transform)) continue;
                distance = Mathf.Min(distance,hit.distance);
            }
            // Animated sheep use navigation agents and may have no physics collider.
            foreach (var sheep in flock)
            {
                if (sheep.Follows || sheep.Trap != null || sheep == king) continue;
                Vector3 center = RocketSheepCenter(sheep);
                float along = Vector3.Dot(center-ray.origin,ray.direction);
                if (along <= 0 || along >= distance) continue;
                if ((ray.GetPoint(along)-center).sqrMagnitude <= .19f*sheep.Size*sheep.Size)
                    distance = along;
            }
            return ray.GetPoint(distance);
        }
    }
}
