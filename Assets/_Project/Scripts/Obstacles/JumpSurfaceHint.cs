using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Adventure.Obstacles
{
    [DisallowMultipleComponent]
    public sealed class JumpSurfaceHint : MonoBehaviour
    {
        [SerializeField] private Behaviour interaction;
        private static readonly List<JumpSurfaceHint> active = new();
        private static readonly int Opacity = Shader.PropertyToID("_HintOpacity");
        private Collider surface;
        private MeshRenderer visual;
        private MeshFilter filter;

        private void Awake()
        {
            surface = interaction.GetComponent<Collider>();
            visual = GetComponentInChildren<MeshRenderer>();
            filter = visual.GetComponent<MeshFilter>();
        }

        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        internal static void Draw(Vector3 feet, ref Material material, ref MaterialPropertyBlock properties)
        {
            foreach (var hint in active)
            {
                if (!hint.interaction.isActiveAndEnabled || !hint.surface.enabled || hint.surface.isTrigger ||
                    !hint.visual.enabled || !hint.visual.gameObject.activeInHierarchy) continue;

                // Pillow meshes are non-convex, so Collider.ClosestPoint is only valid for the bed.
                float distance = hint.surface is BoxCollider box
                    ? Vector3.Distance(feet, box.ClosestPoint(feet))
                    : Mathf.Sqrt(hint.surface.bounds.SqrDistance(feet));
                if (distance >= 4f) continue;

                if (!material)
                {
                    var shader = Resources.Load<Shader>("ToyDash/JumpSurfaceHint");
                    if (!shader || !shader.isSupported) return;
                    material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }

                properties ??= new MaterialPropertyBlock();
                properties.SetFloat(Opacity, Mathf.SmoothStep(1f, 0f, (distance - 2f) / 2f));
                var parameters = new RenderParams(material)
                {
                    layer = hint.visual.gameObject.layer,
                    worldBounds = hint.visual.bounds,
                    matProps = properties,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off
                };
                Graphics.RenderMesh(parameters, hint.filter.sharedMesh, 0, hint.filter.transform.localToWorldMatrix);
            }
        }
    }
}
