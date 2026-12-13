using UnityEngine;

namespace ToyDash
{
    [DisallowMultipleComponent]
    public sealed class GameplayLighting : MonoBehaviour
    {
        [SerializeField] private Light sun;

        [Header("局内光影 · 运行时在 Game 窗口预览")]
        [InspectorName("画面曝光"), Tooltip("1 为原始亮度。降低此值会同时压暗亮部和暗部。")]
        [Range(.4f, 1.5f)] public float exposure = .92f;
        [InspectorName("阳光强度"), Tooltip("窗边、地板和白羊过亮时优先降低此值。原值 1.6。")]
        [Range(0, 3)] public float sunIntensity = 1.2f;
        [InspectorName("阴影强度"), Tooltip("数值越小，阳光投射的阴影越浅。原值 0.8。")]
        [Range(0, 1)] public float shadowStrength = .8f;
        [InspectorName("暗部补光"), Tooltip("1 为原始补光。提高此值可提亮背光区域。")]
        [Range(0, 2)] public float shadowLift = 1f;

        private float originalIntensity, originalShadow;

#if UNITY_EDITOR
        public static event System.Action<GameplayLighting> TogglePanel;

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current?.f4Key.wasPressedThisFrame == true)
                TogglePanel?.Invoke(this);
        }
#endif

        private void OnEnable()
        {
            if (!sun) return;
            originalIntensity = sun.intensity;
            originalShadow = sun.shadowStrength;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (!sun) return;
            if (sun.intensity != sunIntensity) sun.intensity = sunIntensity;
            if (sun.shadowStrength != shadowStrength) sun.shadowStrength = shadowStrength;
        }

        private void OnDisable()
        {
            if (!sun) return;
            sun.intensity = originalIntensity;
            sun.shadowStrength = originalShadow;
        }
    }
}
