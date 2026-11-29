using UnityEngine;

namespace ToyDash
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ToyDashColorGrade : MonoBehaviour
    {
        private Material material;

        private void Awake()
        {
            var shader = Resources.Load<Shader>("ToyDash/ColorGrade");
            if (shader != null && shader.isSupported)
            {
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                material.SetFloat("_Saturation", 1.14f);
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null)
                Graphics.Blit(source, destination);
            else
                Graphics.Blit(source, destination, material);
        }

        private void OnDestroy()
        {
            if (material != null)
                Destroy(material);
        }
    }
}
