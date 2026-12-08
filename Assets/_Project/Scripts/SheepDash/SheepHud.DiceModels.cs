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
        private Camera diceCamera;
        private RenderTexture diceTarget;
        private Material diceSurface;
        private GameObject paleDiceModel, redDiceModel;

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
            redDiceModel = Resources.Load<GameObject>("ToyDash/GiftDice/DieLeft");
            var surface = Resources.Load<Material>("ToyDash/GiftDice/DicePreview");
            var albedo = Resources.Load<Texture2D>("ToyDash/GiftDice/DiceAlbedo");
            if (!paleDiceModel || !redDiceModel || !surface || !albedo || !surface.shader.isSupported) return false;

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
                var model = Instantiate(dark ? redDiceModel : paleDiceModel, root);
                foreach (var node in model.GetComponentsInChildren<Transform>()) node.gameObject.layer = DicePreviewLayer;
                var meshRenderer = model.GetComponentInChildren<MeshRenderer>();
                if (!meshRenderer || !meshRenderer.TryGetComponent(out MeshFilter body))
                {
                    Destroy(root.gameObject);
                    continue;
                }
                meshRenderer.sharedMaterial = diceSurface;
                if (diceFaces[variant] == null)
                    diceFaces[variant] = ReadDieFaces(body, root);
                var target = diceFaces[variant][diceRolls[i].face];
                if (target == Vector3.zero)
                {
                    Destroy(root.gameObject);
                    continue;
                }
                diceSettledPose[i] = Quaternion.AngleAxis(26f + (i % 3) * 14f, Vector3.up) *
                    Quaternion.FromToRotation(target, Vector3.up);
                diceModels[i] = root;
            }
        }

        private static Vector3[] ReadDieFaces(MeshFilter body, Transform root)
        {
            // The source has recessed pips. Sample each face's nine candidate pip positions.
            var result = new Vector3[6];
            var collider = body.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = body.sharedMesh;
            Physics.SyncTransforms();
            Bounds bounds = body.sharedMesh.bounds;
            float width = bounds.size.x;
            foreach (Vector3 normal in DiceDirections)
            {
                Vector3 sideways = Vector3.Cross(normal, Mathf.Abs(normal.y) > .5f ? Vector3.forward : Vector3.up);
                Vector3 vertical = Vector3.Cross(normal, sideways);
                int pips = 0;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                {
                    Vector3 local = bounds.center + normal * (width * .72f) +
                        (sideways * x + vertical * y) * (width * .26f);
                    var ray = new Ray(body.transform.TransformPoint(local), -body.transform.TransformDirection(normal));
                    if (collider.Raycast(ray, out RaycastHit hit, body.transform.TransformVector(normal * width).magnitude) &&
                        Vector3.Dot(body.transform.InverseTransformPoint(hit.point) - bounds.center, normal) < width * .483f)
                        pips++;
                }
                if (pips >= 1 && pips <= 6)
                    result[pips - 1] = root.InverseTransformDirection(body.transform.TransformDirection(normal));
            }
            collider.enabled = false;
            Destroy(collider);
            return result;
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
                float t = Mathf.Clamp01(diceAge / .85f);
                float spin = (1f - Mathf.SmoothStep(0f, 1f, t)) * (670f + i % 3 * 95f);
                model.rotation = Quaternion.AngleAxis(spin, new Vector3(.7f, .29f, .68f)) * diceSettledPose[i];
                Vector3 position = model.localPosition;
                position.y = (.5f - i / 5) * DiceCellSize + .32f * (1f - t) * Mathf.Abs(Mathf.Cos(t * 8f));
                model.localPosition = position;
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
                    Vector3.up) < .995f) return false;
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

