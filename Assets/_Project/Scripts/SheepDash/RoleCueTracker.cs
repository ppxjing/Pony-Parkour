using UnityEngine;

namespace ToyDash
{
    // Project after the orbit camera and SheepArena (order 100) finish moving.
    [DefaultExecutionOrder(200)]
    internal sealed class RoleCueTracker : MonoBehaviour
    {
        internal SheepHud Hud;

        private void LateUpdate()
        {
            if (Hud && Hud.isActiveAndEnabled) Hud.RefreshRoleCues();
        }
    }
}
