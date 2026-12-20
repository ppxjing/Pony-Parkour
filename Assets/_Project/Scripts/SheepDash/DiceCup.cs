using UnityEngine;

namespace ToyDash
{
    // Each row owns one reusable model in the last two columns of the dice atlas.
    internal sealed class DiceCup : MonoBehaviour
    {
        Material enamel;
        RectTransform plate;

        public static DiceCup Create(GameObject prefab, Shader shader, Transform camera,
            Vector3 position, RectTransform plate, int layer, bool dark)
        {
            var pivot = new GameObject("Crown cup pivot").transform;
            var model = Instantiate(prefab, pivot, false);
            var body = model.GetComponentInChildren<MeshRenderer>();
            var bounds = body.bounds;
            // The ram relief projects from the front. Account for FBX forward-axis conversion.
            if (bounds.center.z > 0) model.transform.Rotate(Vector3.up, 180, Space.World);
            pivot.localScale = Vector3.one * (1.62f / bounds.size.y);
            pivot.SetParent(camera, false);
            pivot.localPosition = position;
            body.gameObject.layer = layer;
            body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            body.receiveShadows = false;
            var cup = pivot.gameObject.AddComponent<DiceCup>();
            cup.plate = plate;
            cup.enamel = new Material(shader);
            cup.enamel.SetFloat("_Dark", dark ? 1 : 0);
            body.sharedMaterial = cup.enamel;
            return cup;
        }

        public void Animate(Vector2 landing, float t, float pour, float kick, float exit)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!plate.gameObject.activeSelf) plate.gameObject.SetActive(true);
            plate.SetAsLastSibling();
            // Accelerate through four strokes, then tip and recoil at each release.
            float phase = Mathf.PI * (7*t + 2*t*t);
            float shake = Mathf.Sin(phase) * (1-pour);
            float roll = Mathf.Cos(phase) * (1-pour);
            transform.localRotation = Quaternion.Euler(-9 + 18*roll + 38*pour + 8*kick + 24*exit,
                31*shake, -34*shake + 7*roll + 9*exit);
            plate.anchoredPosition = landing + new Vector2(63*shake,
                84 + 22*shake*shake + 11*roll + 34*pour + 10*kick + 50*exit);
            plate.localScale = Vector3.one * Mathf.SmoothStep(.52f, 1, t*7) * (1-exit);
        }

        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            plate.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (enamel) Destroy(enamel);
        }
    }
}
