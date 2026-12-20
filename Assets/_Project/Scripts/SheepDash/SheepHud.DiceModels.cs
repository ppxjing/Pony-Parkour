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
            public bool resolved, bonus;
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
            preview.uvRect = new Rect(index % DiceColumns / (float)AtlasColumns, (1 - index / DiceColumns) / 2f, 1f/AtlasColumns, .5f);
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
            diceTarget = new RenderTexture(AtlasColumns*256, 512, 24, RenderTextureFormat.ARGB32)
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
            diceCamera.aspect = AtlasColumns*.5f;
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
            float spacing=Mathf.Clamp((half-48)/5.5f,38,65);
            float x=Mathf.Clamp(half-(top ? 426 : 340),spacing*2.75f,390);
            return new Vector2((index<DiceColumns ? -x : x)+(index%DicePerGift-DiceMiddle)*spacing,top ? 78 : -110);
        }

        private void StartDiceModel(int i)
        {
            int column=i%DicePerGift;
            var offset = DiceLanding(i);
            var plate = (RectTransform)diceGroups[i].transform;
            Place(plate, 0, 0, 176, 176);
            if (diceGlows[i]) diceGlows[i].SetFloat("_Dark", diceRolls[i].slot == 8 ? 1 : 0);
            var motion = new DiceThrow
            {
                delay = ShakeTime + column*ReleaseInterval,
                duration = DieRollTime,
                height = 74f,
                drift = DiceLanding(i-column+DiceMiddle).x-offset.x,
                landing = offset,
                size = Mathf.Min(.56f,hudRect.rect.width/1240f),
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
            root.SetPositionAndRotation(center + anchor.right * ((i % DiceColumns - (AtlasColumns-1)*.5f) * DiceCellSize) +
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
            root.gameObject.SetActive(false);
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
        const int AtlasColumns = DiceColumns + DicePerSide;
        // At first contact the die has cleared the mouth. Bounce while the next die drops.
        const float ShakeTime = .92f, DieRollTime = .56f, FirstContact = .52f;
        const float ReleaseInterval = DieRollTime * FirstContact;
        const float LastRelease = ShakeTime + (DicePerGift-1)*ReleaseInterval;
        const float CupExitTime = .22f;
        readonly DiceCup[] cups = new DiceCup[DiceCells/DicePerGift];

        void DrawCup(int i, DiceThrow motion)
        {
            if (!diceCamera) return;
            int row = i / DicePerGift;
            var cup = cups[row];
            if (motion.age >= LastRelease + DieRollTime)
            {
                if (cup) cup.Hide();
                return;
            }
            if (!cup)
            {
                var prefab = Resources.Load<GameObject>("ToyDash/GiftDice/CrownCup");
                var shader = Resources.Load<Shader>("ToyDash/GiftDice/CupEnamel");
                if (!prefab || !shader || !shader.isSupported) return;
                int column = DiceColumns + row % DicePerSide;
                int side = i / DiceColumns;
                var preview = Artwork(gameplay.transform, null, "Dice cup");
                Place(preview.rectTransform, 0, 0, 192, 192);
                preview.texture = diceTarget;
                preview.uvRect = new Rect(column/(float)AtlasColumns, (1-side)*.5f, 1f/AtlasColumns, .5f);
                var pos = new Vector3((column-(AtlasColumns-1)*.5f)*DiceCellSize,
                    (.5f-side)*DiceCellSize, Mathf.Sqrt(89f));
                cup = cups[row] = DiceCup.Create(prefab, shader, diceCamera.transform, pos,
                    preview.rectTransform, DicePreviewLayer, side == 1);
            }
            float release = Mathf.Max(0, motion.age-ShakeTime);
            float sinceDrop = motion.age >= LastRelease ? motion.age-LastRelease : release % ReleaseInterval;
            float kick = Mathf.Sin(Mathf.PI * Mathf.Clamp01(sinceDrop / .22f));
            cup.Animate(motion.landing, Mathf.Clamp01(motion.age/ShakeTime),
                Mathf.SmoothStep(0, 1, (motion.age-ShakeTime+.15f)/.15f), kick,
                Mathf.SmoothStep(0, 1, (motion.age-LastRelease-DieRollTime+CupExitTime)/CupExitTime));
        }

        private void DrawDiceModels()
        {
            if (diceCamera) diceCamera.enabled = diceCount > 0 && gameplay.activeInHierarchy;
            for (int i = 0; i < diceModels.Length; i++)
            {
                Transform model = diceModels[i];
                bool visible = diceThrows[i].duration > 0f && diceThrows[i].age >= diceThrows[i].delay && model;
                dicePreviews[i].enabled = visible;
                if (model) model.gameObject.SetActive(visible);
                if (diceThrows[i].duration <= 0f) continue;
                var motion = diceThrows[i];
                if(i%DicePerGift==DiceMiddle) DrawCup(i,motion);
                float t = Mathf.Clamp01((motion.age - motion.delay) / motion.duration);
                float remaining = 1f - t;
                if (model)
                    model.rotation = Quaternion.AngleAxis(motion.spin * remaining * remaining, motion.axis) * diceSettledPose[i];

                // Animate the HUD image so a high toss never crosses into a neighboring atlas cell.
                float height;
                if (t < FirstContact)
                {
                    float fall = t / FirstContact;
                    height = 1f - fall * fall;
                }
                else
                {
                    bool firstBounce = t < .84f;
                    float bounce = firstBounce ? (t - FirstContact) / (.84f - FirstContact) : (t - .84f) / .16f;
                    height = 4f * bounce * (1f - bounce) * (firstBounce ? .25f : .06f);
                }
                float scored = motion.scoreAge;
                float exit = motion.exit;
                float flash = Mathf.Clamp01(1f - Mathf.Abs(t - FirstContact) * 9f);
                float reveal = motion.resolved ? Mathf.Clamp01(1f - scored * 4f) : 0f;
                if (motion.resolved)
                {
                    float pop = Mathf.Clamp01(scored / .18f);
                    dicePreviews[i].rectTransform.anchoredPosition = Vector2.up * (8 * Mathf.Sin(pop * Mathf.PI));
                }
                var plate = (RectTransform)diceGroups[i].transform;
                float approach = Mathf.Max(0, 1 - t / FirstContact);
                plate.anchoredPosition = motion.landing +
                    new Vector2(motion.drift * approach * approach, height * motion.height + 32f * exit);
                plate.localScale = Vector3.one * motion.size * (1f - .25f * remaining + .1f * reveal - .28f * exit);
                if (motion.bonus)
                {
                    float impact=Mathf.Sin(Mathf.Clamp01(scored/.34f)*Mathf.PI);
                    plate.localScale*=1.04f+.06f*impact;
                    plate.anchoredPosition+=Vector2.right*((i%DicePerGift-DiceMiddle)*(2+3*impact));
                    dicePreviews[i].rectTransform.anchoredPosition=Vector2.up*3*impact;
                }
                diceGroups[i].alpha = Mathf.Clamp01((motion.age - motion.delay) * 16f) * (1f - exit);
                if (diceGlows[i])
                    diceGlows[i].SetVector("_Motion", new Vector4(motion.age - motion.delay, flash + reveal, remaining, i));
            }
        }

        // One independent effect per row. The five models stay above the light rays.
        readonly RawImage[] bonusBursts = new RawImage[DiceCells/DicePerGift];
        readonly Text[] bonusLabels = new Text[DiceCells/DicePerGift];

        readonly Text[] handNames = new Text[DiceCells/DicePerGift];

        void ShowDiceHandBurst(int first,Text template,string amount,int tenths,string key)
        {
            int row=first/DicePerGift;
            var burst=bonusBursts[row];
            if(!burst)
            {
                burst=bonusBursts[row]=Artwork(gameplay.transform,Texture2D.whiteTexture,"Dice hand burst");
                Place(burst.rectTransform,0,0,416,304);
                burst.material=new Material(Resources.Load<Shader>("ToyDash/GiftDice/TripleBurst"));
                burst.material.SetFloat("_Dark",first<DiceColumns ? 0 : 1);
                var label=bonusLabels[row]=Instantiate(template,burst.transform);
                Place(label.rectTransform,78,71,142,46);
                label.rectTransform.localScale=Vector3.one;
                label.rectTransform.localRotation=Quaternion.Euler(0,0,2.65f);
                if(GameLanguage.Font) label.font=GameLanguage.Font;
                label.fontSize=28;
                label.alignment=TextAnchor.MiddleCenter;
                label.color=new Color32(255,237,102,255);
                label.supportRichText=true;
                var outline=label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
                outline.effectColor=new Color32(63,15,4,255);
                outline.effectDistance=new Vector2(2,-3);
                label.gameObject.SetActive(true);
                var name=handNames[row]=Instantiate(label,burst.transform);
                name.name="Dice hand name";
                Place(name.rectTransform,-71,64,146,46);
                name.fontStyle=FontStyle.Bold;
                name.supportRichText=false;
                name.horizontalOverflow=HorizontalWrapMode.Overflow;
                name.resizeTextForBestFit=false;
            }
            var title=handNames[row];
            title.text=GameLanguage.T(key);
            title.fontSize=28;
            while(title.fontSize>12 && title.preferredWidth>title.rectTransform.rect.width) title.fontSize--;
            bonusLabels[row].text=string.Format(GameLanguage.T("×{0}  {1}"),(tenths/10f).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),
                "<color=#FFFFFF><size=25>"+amount+"</size></color>");
            burst.gameObject.SetActive(true);
            burst.transform.SetAsLastSibling();
        }

        void AnimateDiceHandBurst(int first,float age,float exit)
        {
            var burst=bonusBursts[first/DicePerGift];
            burst.material.SetFloat("_Age",age);
            burst.rectTransform.anchoredPosition=diceThrows[first+DiceMiddle].landing+Vector2.up*(12+exit*19);
            float pop=Mathf.SmoothStep(.9f,1,age/.09f)+.11f*Mathf.Sin(Mathf.Clamp01(age/.32f)*Mathf.PI);
            burst.rectTransform.localScale=Vector3.one*pop;
            burst.color=new Color(1,1,1,1-exit);
            bonusLabels[first/DicePerGift].canvasRenderer.SetAlpha(1-exit);
            handNames[first/DicePerGift].canvasRenderer.SetAlpha(1-exit);
            if(exit>=1) burst.gameObject.SetActive(false);
        }

        private void ClearDiceModels()
        {
            foreach(var cup in cups) if(cup) cup.Hide();
            foreach(var burst in bonusBursts) if(burst) burst.gameObject.SetActive(false);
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
        public bool LabCupVisible => cups[0] && cups[0].isActiveAndEnabled &&
            cups[0].GetComponentInChildren<MeshRenderer>().sharedMaterial.shader.isSupported;
        public int LabReleasedDice
        {
            get
            {
                int count=0;
                for(int i=0;i<DicePerGift;i++)
                    if(dicePreviews[i].enabled && diceGroups[i].alpha>0) count++;
                return count;
            }
        }

        public float LabDieAge(int column) => diceThrows[column].age - diceThrows[column].delay;

        public bool LabDieClear(int column)
        {
            var die = diceThrows[column];
            var plate = (RectTransform)diceGroups[column].transform;
            return dicePreviews[column].enabled && diceGroups[column].alpha >= .99f &&
                Mathf.Abs(plate.anchoredPosition.x - die.landing.x) < 1f &&
                plate.anchoredPosition.y - die.landing.y < die.height * .3f;
        }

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

            foreach(var burst in bonusBursts) if(burst) Destroy(burst.material);
            foreach (var glow in diceGlows)
                if (glow) Destroy(glow);
        }
    }
}

