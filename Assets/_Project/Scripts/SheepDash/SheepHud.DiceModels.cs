using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private const int DicePreviewLayer = 29;
        private const float DiceCellSize = 2.4f;
        private static readonly Vector3[] DiceDirections =
            { Vector3.right, Vector3.up, Vector3.forward, Vector3.back, Vector3.down, Vector3.left };
        private readonly Transform[] diceModels = new Transform[DiceCells];
        private readonly RawImage[] dicePreviews = new RawImage[DiceCells];
        private readonly Vector3[][] diceFaces = new Vector3[2][];
        private readonly Quaternion[] diceSettledPose = new Quaternion[DiceCells];
        private struct DiceThrow
        {
            public bool resolved, triple;
            public float scoreAge, exit, finishedAge;
            public float age, delay, duration, height, drift, spin, tilt, size;
            public Vector3 axis;
            public Vector2 landing;
        }

        private readonly DiceThrow[] diceThrows = new DiceThrow[DiceCells];
        private readonly CanvasGroup[] diceGroups = new CanvasGroup[DiceCells];
        private readonly Material[] diceGlows = new Material[DiceCells];
        private Camera diceCamera;
        private RenderTexture diceTarget;
        private Material diceSurface;
        private GameObject paleDiceModel, blackDiceModel;

        private void BuildDicePreview(Transform parent, int index)
        {
            var shader = Resources.Load<Shader>("ToyDash/GiftDice/DiceAura");
            if (shader && shader.isSupported)
            {
                var aura = Artwork(parent, Texture2D.whiteTexture, "Dice sparks");
                Place(aura.rectTransform, 0, 0, 320, 320);
                aura.material = diceGlows[index] = new Material(shader);
            }
            RawImage preview = Artwork(parent, null, "Rolling 3D Die");
            Place(preview.rectTransform, 0, 0, 176, 176);
            preview.uvRect = new Rect(index % DiceColumns / (float)DiceColumns, (1 - index / DiceColumns) / 2f, 1f/DiceColumns, .5f);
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
            diceTarget = new RenderTexture(DiceColumns*256, 512, 24, RenderTextureFormat.ARGB32)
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
            diceCamera.aspect = DiceColumns*.5f;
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

        // Reserve space for the side HUD, the outer die and its nameplate.
        private Vector2 DiceLanding(int index)
        {
            bool top=index%DiceColumns<DicePerGift;
            float half=hudRect.rect.width*.5f;
            float x=top ? Mathf.Clamp(half-478,152,330) : Mathf.Clamp(half-328,228,410);
            return new Vector2((index<DiceColumns ? -x : x)+(index%DicePerGift-1)*81,top ? 78 : -110);
        }

        private void StartDiceModel(int i)
        {
            float side = i < DiceColumns ? -1f : 1f;
            var offset = DiceLanding(i);
            var plate = (RectTransform)diceGroups[i].transform;
            Place(plate, 0, 0, 176, 176);
            if (diceGlows[i]) diceGlows[i].SetFloat("_Dark", diceRolls[i].slot == 8 ? 1 : 0);
            var motion = new DiceThrow
            {
                delay = Random.Range(0f, .34f),
                duration = Random.Range(.9f, 1.48f),
                height = Random.Range(170f, 310f),
                drift = side * Random.Range(180f, 400f),
                landing = offset,
                size = .64f,
                axis = Random.onUnitSphere,
                spin = Random.Range(420f, 820f),
                tilt = Random.Range(-12f, 12f)
            };
            diceThrows[i] = motion;
            plate.SetAsLastSibling();
            if (!EnsureDiceRenderer()) return;
            var anchor = diceCamera.transform;
            Vector3 center = anchor.position + anchor.forward * Mathf.Sqrt(89f);
            bool dark = diceRolls[i].slot == 8;
            int variant = dark ? 1 : 0;
            if (diceModels[i])
            {
                diceModels[i].gameObject.SetActive(false);
                Destroy(diceModels[i].gameObject);
                diceModels[i] = null;
            }
            var root = new GameObject(dark ? "Blacken Die" : "Purify Die").transform;
            root.SetParent(diceCamera.transform, false);
            root.SetPositionAndRotation(center + anchor.right * ((i % DiceColumns - (DiceColumns-1)*.5f) * DiceCellSize) +
                anchor.up * ((.5f - i / DiceColumns) * DiceCellSize), Quaternion.identity);
            root.localScale = Vector3.one * 1.32f;
            var model = Instantiate(dark ? blackDiceModel : paleDiceModel, root);
            foreach (var node in model.GetComponentsInChildren<Transform>()) node.gameObject.layer = DicePreviewLayer;
            var meshRenderer = model.GetComponentInChildren<MeshRenderer>();
            if (!meshRenderer || !meshRenderer.TryGetComponent(out MeshFilter body))
            {
                Destroy(root.gameObject);
                return;
            }
            meshRenderer.sharedMaterial = diceSurface;
            if (diceFaces[variant] == null)
                diceFaces[variant] = GetDieFaces(body, root);
            var target = diceFaces[variant][diceRolls[i].face];
            if (target == Vector3.zero)
            {
                Destroy(root.gameObject);
                return;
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

        private void OutlineDie(int index, Color color)
        {
            if (!diceModels[index]) return;
            var renderer = diceModels[index].GetComponentInChildren<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetColor("_ComboOutline", color);
            properties.SetVector("_ComboFace", DiceDirections[diceRolls[index].face]);
            renderer.SetPropertyBlock(properties);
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
            if (diceCamera) diceCamera.enabled = diceCount > 0 && gameplay.activeInHierarchy;
            for (int i = 0; i < diceModels.Length; i++)
            {
                Transform model = diceModels[i];
                bool visible = diceThrows[i].duration > 0f && model;
                dicePreviews[i].enabled = visible;
                if (model) model.gameObject.SetActive(visible);
                if (diceThrows[i].duration <= 0f) continue;
                var motion = diceThrows[i];
                float t = Mathf.Clamp01((motion.age - motion.delay) / motion.duration);
                float remaining = 1f - t;
                if (model)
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
                float scored = motion.scoreAge;
                float exit = motion.exit;
                float flash = Mathf.Clamp01(1f - Mathf.Abs(t - .52f) * 9f);
                float reveal = motion.resolved ? Mathf.Clamp01(1f - scored * 4f) : 0f;
                if (motion.resolved)
                {
                    float pop = Mathf.Clamp01(scored / .18f);
                    dicePreviews[i].rectTransform.anchoredPosition = Vector2.up * (8 * Mathf.Sin(pop * Mathf.PI));
                }
                var plate = (RectTransform)diceGroups[i].transform;
                float approach = Mathf.Max(0, 1 - t / .52f);
                plate.anchoredPosition = motion.landing +
                    new Vector2(motion.drift * approach * approach, height * motion.height + 32f * exit);
                plate.localScale = Vector3.one * motion.size * (1f - .25f * remaining + .1f * reveal - .28f * exit);
                if (motion.triple)
                {
                    float impact=Mathf.Sin(Mathf.Clamp01(scored/.34f)*Mathf.PI);
                    plate.localScale*=1.12f+.19f*impact;
                    plate.anchoredPosition+=Vector2.right*((i%DicePerGift-1)*(7+13*impact));
                    dicePreviews[i].rectTransform.anchoredPosition=Vector2.up*3*impact;
                }
                diceGroups[i].alpha = Mathf.Clamp01((motion.age - motion.delay) * 7f) * (1f - exit);
                if (diceGlows[i])
                    diceGlows[i].SetVector("_Motion", new Vector4(motion.age - motion.delay, flash + reveal, remaining, i));
            }
        }

        // One independent effect per row. The three models stay above the light rays.
        readonly RawImage[] tripleBursts = new RawImage[DiceCells/DicePerGift];
        readonly Text[] tripleLabels = new Text[DiceCells/DicePerGift];

        void ShowTripleBurst(int first,Text template,string amount)
        {
            int row=first/DicePerGift;
            var burst=tripleBursts[row];
            if(!burst)
            {
                burst=tripleBursts[row]=Artwork(gameplay.transform,Texture2D.whiteTexture,"Triple burst");
                Place(burst.rectTransform,0,0,416,304);
                burst.material=new Material(Resources.Load<Shader>("ToyDash/GiftDice/TripleBurst"));
                burst.material.SetFloat("_Dark",first<DiceColumns ? 0 : 1);
                var label=tripleLabels[row]=Instantiate(template,burst.transform);
                Place(label.rectTransform,0,68,200,74);
                label.rectTransform.localRotation=Quaternion.Euler(0,0,2.65f);
                if(GameLanguage.Font) label.font=GameLanguage.Font;
                label.fontSize=41;
                label.alignment=TextAnchor.MiddleCenter;
                label.color=new Color32(255,237,102,255);
                label.supportRichText=true;
                var outline=label.GetComponent<Outline>();
                outline.effectColor=new Color32(63,15,4,255);
                outline.effectDistance=new Vector2(2,-3);
                label.gameObject.SetActive(true);
            }
            tripleLabels[row].text=string.Format(GameLanguage.T("×{0}  {1}"),TripleMultiplier,
                "<color=#FFFFFF><size=33>"+amount+"</size></color>");
            burst.gameObject.SetActive(true);
            burst.transform.SetAsLastSibling();
            for(int j=first;j<first+DicePerGift;j++) diceGroups[j].transform.SetAsLastSibling();
        }

        void AnimateTripleBurst(int first,float age,float exit)
        {
            var burst=tripleBursts[first/DicePerGift];
            burst.material.SetFloat("_Age",age);
            burst.rectTransform.anchoredPosition=diceThrows[first+1].landing+Vector2.up*(12+exit*19);
            float pop=Mathf.SmoothStep(.9f,1,age/.09f)+.11f*Mathf.Sin(Mathf.Clamp01(age/.32f)*Mathf.PI);
            burst.rectTransform.localScale=Vector3.one*pop;
            burst.color=new Color(1,1,1,1-exit);
            tripleLabels[first/DicePerGift].canvasRenderer.SetAlpha(1-exit);
            if(exit>=1) burst.gameObject.SetActive(false);
        }

        private void ClearDiceModels()
        {
            foreach(var burst in tripleBursts) if(burst) burst.gameObject.SetActive(false);
            if (diceCamera) diceCamera.enabled = false;
            foreach (var preview in dicePreviews)
                if (preview) preview.enabled = false;
            for (int i = 0; i < diceModels.Length; i++)
            {
                if (!diceModels[i]) continue;
                diceModels[i].gameObject.SetActive(false);
                Destroy(diceModels[i].gameObject);
                diceModels[i] = null;
            }
        }

#if UNITY_EDITOR
        public bool LabDiceReady => diceFaces[0] != null && diceFaces[1] != null &&
            System.Array.TrueForAll(diceFaces[0], face => face.sqrMagnitude > .99f) &&
            System.Array.TrueForAll(diceFaces[1], face => face.sqrMagnitude > .99f);

        public bool LabDiceLanded()
        {
            if (!LabDiceReady) return false;
            bool landed = false;
            for (int i = 0; i < diceThrows.Length; i++)
            {
                if (!diceThrows[i].resolved) continue;
                landed = true;
                var roll = diceRolls[i];
                if (!diceModels[i] || Vector3.Dot(diceModels[i].TransformDirection(diceFaces[roll.slot == 8 ? 1 : 0][roll.face]),
                    -diceCamera.transform.forward) < .995f) return false;
            }
            return landed;
        }
#endif

        private void DestroyDiceRenderer()
        {
            ClearDiceModels();
            if (diceCamera) diceCamera.targetTexture = null;
            if (diceTarget) { diceTarget.Release(); Destroy(diceTarget); }
            if (diceCamera) Destroy(diceCamera.gameObject);
            if (diceSurface) Destroy(diceSurface);

            foreach(var burst in tripleBursts) if(burst) Destroy(burst.material);
            foreach (var glow in diceGlows)
                if (glow) Destroy(glow);
        }
    }
}

