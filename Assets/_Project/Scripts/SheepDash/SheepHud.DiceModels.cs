using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private const int DicePreviewLayer = 29;
        private const float DiceCellSize = 2.4f;
        private static readonly Vector3[] DiceDirections =
            { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private readonly Transform[] diceModels = new Transform[10];
        private readonly RawImage[] dicePreviews = new RawImage[10];
        private readonly Vector3[][] diceFaces = new Vector3[2][];
        private readonly Quaternion[] diceSettledPose = new Quaternion[10];
        private struct DiceThrow
        {
            public float delay, duration, height, drift, spin, tilt;
            public Vector3 axis;
            public Vector2 landing;
        }

        private readonly DiceThrow[] diceThrows = new DiceThrow[10];
        private float diceBatchLanding;

        private Camera diceCamera;
        private RenderTexture diceTarget;
        private Material diceSurface;
        private GameObject paleDiceModel, blackDiceModel;

        private void BuildDicePreview(Transform parent, int index)
        {
            RawImage preview = Artwork(parent, null, "Rolling 3D Die");
            Place(preview.rectTransform, 0, 19, 79, 79);
            preview.uvRect = new Rect(index % 5 / 5f, (1 - index / 5) / 2f, .2f, .5f);
            dicePreviews[index] = preview;
            preview.enabled = false;
        }

        private bool EnsureDiceRenderer()
        {
            if (diceCamera) return true;
            paleDiceModel = Resources.Load<GameObject>("ToyDash/GiftDice/DieRight");
            blackDiceModel = Resources.Load<GameObject>("ToyDash/GiftDice/DieLeft");
            var surface = Resources.Load<Material>("ToyDash/GiftDice/DicePreview");
            var albedo = Resources.Load<Texture2D>("ToyDash/GiftDice/DiceScores");
            if (!paleDiceModel || !blackDiceModel || !surface || !albedo || !surface.shader.isSupported) return false;

            diceSurface = new Material(surface) { mainTexture = albedo };
            diceTarget = new RenderTexture(800, 320, 24, RenderTextureFormat.ARGB32)
            {
                name = "Rolling Dice Atlas",
                antiAliasing = 2
            };
            diceTarget.Create();
            var cameraObject = new GameObject("Gift Dice Preview Camera", typeof(Camera));
            diceCamera = cameraObject.GetComponent<Camera>();
            Vector3 center = new(0, -3000, 0);
            diceCamera.transform.position = center + new Vector3(0f, 8f, -5f);
            diceCamera.transform.LookAt(center);
            diceCamera.orthographic = true;
            diceCamera.orthographicSize = DiceCellSize;
            diceCamera.aspect = 2.5f;
            diceCamera.nearClipPlane = .1f;
            diceCamera.farClipPlane = 25f;
            diceCamera.clearFlags = CameraClearFlags.SolidColor;
            diceCamera.backgroundColor = Color.clear;
            diceCamera.cullingMask = 1 << DicePreviewLayer;
            diceCamera.allowHDR = false;
            diceCamera.targetTexture = diceTarget;
            diceCamera.depth = -100;
            diceCamera.enabled = false;
            foreach (var image in dicePreviews) image.texture = diceTarget;
            return true;
        }

        private void StartDiceModels()
        {
            diceBatchLanding = 0f;
            for (int i = 0; i < diceCount; i++)
            {
                var motion = new DiceThrow
                {
                    delay = Random.Range(0f, .24f),
                    duration = Random.Range(.62f, 1.12f),
                    height = Random.Range(32f, 58f),
                    drift = Random.Range(-25f, 25f),
                    landing = new Vector2(Random.Range(-8f, 8f), Random.Range(-4f, 4f)),
                    axis = Random.onUnitSphere,
                    spin = Random.Range(420f, 820f),
                    tilt = Random.Range(-12f, 12f)
                };
                diceThrows[i] = motion;
                diceBatchLanding = Mathf.Max(diceBatchLanding, motion.delay + motion.duration);
            }
            if (!EnsureDiceRenderer()) return;
            var anchor = diceCamera.transform;
            Vector3 center = anchor.position + anchor.forward * Mathf.Sqrt(89f);
            for (int i = 0; i < diceCount; i++)
            {
                bool dark = diceRolls[i].slot == 8;
                int variant = dark ? 1 : 0;
                if (diceModels[i]) Destroy(diceModels[i].gameObject);
                var root = new GameObject(dark ? "Blacken Die" : "Purify Die").transform;
                root.SetParent(diceCamera.transform, false);
                root.SetPositionAndRotation(center + anchor.right * ((i % 5 - 2) * DiceCellSize) +
                    anchor.up * ((.5f - i / 5) * DiceCellSize), Quaternion.identity);
                root.localScale = Vector3.one * 1.32f;
                var model = Instantiate(dark ? blackDiceModel : paleDiceModel, root);
                foreach (var node in model.GetComponentsInChildren<Transform>()) node.gameObject.layer = DicePreviewLayer;
                var meshRenderer = model.GetComponentInChildren<MeshRenderer>();
                if (!meshRenderer || !meshRenderer.TryGetComponent(out MeshFilter body))
                {
                    Destroy(root.gameObject);
                    continue;
                }
                meshRenderer.sharedMaterial = diceSurface;
                if (diceFaces[variant] == null)
                    diceFaces[variant] = GetDieFaces(body, root);
                var target = diceFaces[variant][diceRolls[i].face];
                if (target == Vector3.zero)
                {
                    Destroy(root.gameObject);
                    continue;
                }
                var bounds = body.sharedMesh.bounds;
                var properties = new MaterialPropertyBlock();
                properties.SetVector("_FaceCenter", bounds.center);
                properties.SetVector("_FaceSize", bounds.size);
                properties.SetFloat("_Dark", dark ? 1f : 0f);
                meshRenderer.SetPropertyBlock(properties);
                var faceUp = Mathf.Abs(DiceDirections[diceRolls[i].face].y) > .5f ? Vector3.forward : Vector3.up;
                var up = root.InverseTransformDirection(body.transform.TransformDirection(faceUp));
                diceSettledPose[i] = anchor.rotation * Quaternion.AngleAxis(diceThrows[i].tilt, Vector3.forward) * Quaternion.Inverse(Quaternion.LookRotation(-target, up));
                diceModels[i] = root;
            }
        }

        private static Vector3[] GetDieFaces(MeshFilter body, Transform root)
        {
            var faces = new Vector3[DiceDirections.Length];
            for (int i = 0; i < faces.Length; i++)
                faces[i] = root.InverseTransformDirection(body.transform.TransformDirection(DiceDirections[i]));
            return faces;
        }
        private void DrawDiceModels()
        {
            if (!diceCamera) return;
            diceCamera.enabled = diceCount > 0 && gameplay.activeInHierarchy;
            for (int i = 0; i < diceModels.Length; i++)
            {
                Transform model = diceModels[i];
                bool visible = i < diceCount && model;
                dicePreviews[i].enabled = visible;
                if (!model) continue;
                model.gameObject.SetActive(visible);
                if (!visible) continue;
                var motion = diceThrows[i];
                dicePreviews[i].enabled = diceAge >= motion.delay;
                float t = Mathf.Clamp01((diceAge - motion.delay) / motion.duration);
                float remaining = 1f - t;
                model.rotation = Quaternion.AngleAxis(motion.spin * remaining * remaining, motion.axis) * diceSettledPose[i];

                // Animate the HUD image so a high toss never crosses into a neighboring atlas cell.
                float height;
                if (t < .52f)
                {
                    float fall = t / .52f;
                    height = 1f - fall * fall;
                }
                else
                {
                    bool firstBounce = t < .84f;
                    float bounce = firstBounce ? (t - .52f) / .32f : (t - .84f) / .16f;
                    height = 4f * bounce * (1f - bounce) * (firstBounce ? .25f : .06f);
                }
                dicePreviews[i].rectTransform.anchoredPosition = motion.landing +
                    new Vector2(motion.drift * remaining, 19f + height * motion.height);
            }
        }

        private void ClearDiceModels()
        {
            if (diceCamera) diceCamera.enabled = false;
            foreach (var preview in dicePreviews)
                if (preview) preview.enabled = false;
            for (int i = 0; i < diceModels.Length; i++)
            {
                if (diceModels[i]) Destroy(diceModels[i].gameObject);
                diceModels[i] = null;
            }
        }

#if UNITY_EDITOR
        public bool LabDiceReady => diceFaces[0] != null && diceFaces[1] != null &&
            System.Array.TrueForAll(diceFaces[0], face => face.sqrMagnitude > .99f) &&
            System.Array.TrueForAll(diceFaces[1], face => face.sqrMagnitude > .99f);

        public bool LabDiceLanded()
        {
            if (!LabDiceReady || !diceResolved || diceCount == 0) return false;
            for (int i = 0; i < diceCount; i++)
            {
                var roll = diceRolls[i];
                if (!diceModels[i] || Vector3.Dot(diceModels[i].TransformDirection(diceFaces[roll.slot == 8 ? 1 : 0][roll.face]),
                    -diceCamera.transform.forward) < .995f) return false;
            }
            return true;
        }
#endif

        private void DestroyDiceRenderer()
        {
            ClearDiceModels();
            if (diceCamera) diceCamera.targetTexture = null;
            if (diceTarget) { diceTarget.Release(); Destroy(diceTarget); }
            if (diceCamera) Destroy(diceCamera.gameObject);
            if (diceSurface) Destroy(diceSurface);
        }
    }
}

