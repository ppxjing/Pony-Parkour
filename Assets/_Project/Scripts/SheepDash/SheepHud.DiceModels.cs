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
            public Vector2 landing, kick;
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
            Place(preview.rectTransform, 0, 0, 156, 156);
            preview.uvRect = DiceCell(index%DiceColumns,index/DiceColumns);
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
            diceTarget = new RenderTexture(AtlasColumns*224, AtlasRows*224, 24, RenderTextureFormat.ARGB32)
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
            diceCamera.orthographicSize = DiceCellSize*AtlasRows*.5f;
            diceCamera.aspect = AtlasColumns/(float)AtlasRows;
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
            float spacing=Mathf.Clamp((half-48)/5.5f,38,59);
            float x=Mathf.Clamp(half-(top ? 426 : 340),spacing*2.75f,390);
            // Leave the bottom corners clear for chat and likes when both tiers are busy.
            if(!top)
            {
                x=Mathf.Lerp(x,Mathf.Min(x,182),giantLayout);
                spacing*=1-.16f*giantLayout;
            }
            float y=Mathf.Lerp(top ? 78 : -110,top ? -118 : -268,giantLayout);
            return new Vector2((index<DiceColumns ? -x : x)+(index%DicePerGift-DiceMiddle)*spacing,y);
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
            if(diceGlows[i]) diceGlows[i].SetFloat("_Combo",0);
            plate.SetAsLastSibling();
            if (!EnsureDiceRenderer()) return;
            var anchor = diceCamera.transform;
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
            root.localPosition=DiceCellPosition(i%DiceColumns,i/DiceColumns);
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

        // Zero is rolling. A negative value dims unmatched faces.
        static int DieGroup(int face,int primary,int secondary)
        {
            int bit=1<<face;
            return (primary&bit)!=0 ? 1 : (secondary&bit)!=0 ? 2 : -1;
        }

        void SetDieResult(int index,int primary,int secondary)
        {
            int group=diceThrows[index].resolved ? DieGroup(diceRolls[index].face,primary,secondary) : 0;
            if(diceGlows[index]) diceGlows[index].SetFloat("_Combo",group);
            if (!diceModels[index]) return;
            var renderer = diceModels[index].GetComponentInChildren<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetFloat("_Combo",group);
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
        // Two rows of five-die hands and cups, then fifteen D12s and three cups.
        const int AtlasColumns = DiceColumns + DicePerSide, AtlasRows=4;
        static Rect DiceCell(int column,int row) => new Rect(column/(float)AtlasColumns,
            (AtlasRows-1-row)/(float)AtlasRows,1f/AtlasColumns,1f/AtlasRows);
        static Vector3 DiceCellPosition(int column,int row) => new Vector3(
            (column-(AtlasColumns-1)*.5f)*DiceCellSize,((AtlasRows-1)*.5f-row)*DiceCellSize,Mathf.Sqrt(89f));
        // At first contact the die has cleared the mouth. Bounce while the next die drops.
        const float ShakeTime = .92f, DieRollTime = .56f, FirstContact = .52f;
        const float ReleaseInterval = DieRollTime * FirstContact;
        const float LastRelease = ShakeTime + (DicePerGift-1)*ReleaseInterval;
        const float CupExitTime = .22f;
        readonly DiceCup[] cups = new DiceCup[DiceCells/DicePerGift];

        DiceCup CreateCup(Transform parent,int column,int row,int size,bool dark)
        {
            var prefab=Resources.Load<GameObject>("ToyDash/GiftDice/CrownCup");
            var shader=Resources.Load<Shader>("ToyDash/GiftDice/CupEnamel");
            if(!prefab || !shader || !shader.isSupported) return null;
            var preview=Artwork(parent,null,"Dice cup");
            preview.texture=diceTarget;
            Place(preview.rectTransform,0,0,size,size);
            preview.uvRect=DiceCell(column,row);
            return DiceCup.Create(prefab,shader,diceCamera.transform,DiceCellPosition(column,row),
                preview.rectTransform,DicePreviewLayer,dark);
        }

        void DrawCup(int i,DiceThrow motion)
        {
            if(!diceCamera) return;
            int row=i/DicePerGift,side=i/DiceColumns;
            if(!cups[row] && motion.age<LastRelease+DieRollTime)
                cups[row]=CreateCup(gameplay.transform,DiceColumns+row%DicePerSide,side,192,side==1);
            if(cups[row]) AnimateCup(cups[row],motion.landing,motion.age,LastRelease);
        }

        void AnimateCup(DiceCup cup,Vector2 landing,float age,float last,bool giant=false)
        {
            if(age>=last+DieRollTime) { cup.Hide(); return; }
            float sinceDrop=age>=last ? age-last : Mathf.Max(0,age-ShakeTime)%ReleaseInterval;
            float kick=Mathf.Sin(Mathf.PI*Mathf.Clamp01(sinceDrop/.22f));
            cup.Animate(landing,Mathf.Clamp01(age/ShakeTime),
                Mathf.SmoothStep(0,1,(age-ShakeTime+.15f)/.15f),kick,
                Mathf.SmoothStep(0,1,(age-last-DieRollTime+CupExitTime)/CupExitTime),giant,giant ? 0 : giantLayout);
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
                diceThrows[i].kick*=Mathf.Exp(-10*Time.deltaTime);
                plate.anchoredPosition = motion.landing + motion.kick +
                    new Vector2(motion.drift * approach * approach, height * motion.height + 32f * exit);
                plate.localScale = Vector3.one * motion.size * (1f - .25f * remaining + .1f * reveal - .28f * exit);
                if (i%DiceColumns>=DicePerGift) plate.localScale*=1-.16f*giantLayout;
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

        const int SmallRows=DiceCells/DicePerGift, BannerRows=SmallRows+GiantRows;
        readonly RawImage[] bonusBursts = new RawImage[BannerRows];
        readonly Text[] bonusLabels = new Text[BannerRows];

        readonly Text[] handNames = new Text[BannerRows];

        void ShowDiceHandBurst(int first,Text template,string amount,int tenths,string key)
        {
            ShowHandBanner(first/DicePerGift,gameplay.transform,template,amount,tenths,key,first>=DiceColumns);
        }

        void ShowHandBanner(int row,Transform parent,Text template,string amount,int tenths,string key,bool dark)
        {
            bool giant=row>=SmallRows;
            float lift=giant ? 22 : 0;
            var burst=bonusBursts[row];
            if(!burst)
            {
                burst=bonusBursts[row]=Artwork(parent,Texture2D.whiteTexture,"Dice hand burst");
                Place(burst.rectTransform,0,0,giant ? 480 : 416,304);
                burst.material=new Material(Resources.Load<Shader>("ToyDash/GiftDice/TripleBurst"));
                burst.material.SetFloat("_Lift",lift);
                var label=bonusLabels[row]=Instantiate(template,burst.transform);
                Place(label.rectTransform,giant ? 90 : 78,71+lift,giant ? 164 : 142,46);
                label.rectTransform.localScale=Vector3.one;
                label.rectTransform.localRotation=Quaternion.Euler(0,0,2.65f);
                if(GameLanguage.Font) label.font=GameLanguage.Font;
                label.resizeTextForBestFit=giant;
                if(giant) { label.resizeTextMinSize=16; label.resizeTextMaxSize=30; }
                label.fontSize=giant ? 30 : 28;
                label.alignment=TextAnchor.MiddleCenter;
                label.color=new Color32(255,237,102,255);
                label.supportRichText=true;
                var outline=label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
                outline.effectColor=new Color32(63,15,4,255);
                outline.effectDistance=new Vector2(2,-3);
                label.gameObject.SetActive(true);
                var name=handNames[row]=Instantiate(label,burst.transform);
                name.name="Dice hand name";
                Place(name.rectTransform,giant ? -82 : -71,64+lift,giant ? 168 : 146,46);
                name.fontStyle=FontStyle.Bold;
                name.supportRichText=false;
                name.horizontalOverflow=HorizontalWrapMode.Overflow;
                name.resizeTextForBestFit=false;
            }
            burst.material.SetFloat("_Dark",dark ? 1 : 0);
            var title=handNames[row];
            title.text=GameLanguage.T(key);
            title.fontSize=giant ? 30 : 28;
            while(title.fontSize>12 && title.preferredWidth>title.rectTransform.rect.width) title.fontSize--;
            bonusLabels[row].text=string.Format(GameLanguage.T("×{0}  {1}"),(tenths/10f).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture),
                "<color=#FFFFFF><size=25>"+amount+"</size></color>");
            burst.gameObject.SetActive(true);
            if(giant) burst.transform.SetAsFirstSibling();
            else burst.transform.SetAsLastSibling();
        }

        void AnimateDiceHandBurst(int first,float age,float exit)
        {
            AnimateHandBanner(first/DicePerGift,diceThrows[first+DiceMiddle].landing+Vector2.up*(12+exit*19),age,exit);
        }

        void AnimateHandBanner(int row,Vector2 center,float age,float exit)
        {
            var burst=bonusBursts[row];
            burst.material.SetFloat("_Age",age);
            burst.rectTransform.anchoredPosition=center;
            float pop=Mathf.SmoothStep(.9f,1,age/.09f)+.11f*Mathf.Sin(Mathf.Clamp01(age/.32f)*Mathf.PI);
            if(row<SmallRows && row%DicePerSide!=0) pop*=1-.18f*giantLayout;
            burst.rectTransform.localScale=Vector3.one*pop;
            burst.color=new Color(1,1,1,1-exit);
            bonusLabels[row].canvasRenderer.SetAlpha(1-exit);
            handNames[row].canvasRenderer.SetAlpha(1-exit);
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
        public void LabStartTable(int row)
        {
            int[,] secondRow={{4,4,2,4,4},{2,2,3,5,5}};
            for(int side=0;side<2;side++)
            {
                int first=side*DiceColumns+row*DicePerGift;
                for(int j=0;j<DicePerGift;j++)
                {
                    int i=first+j;
                    int face=row==0 ? (side==0 ? 3 : j) : secondRow[side,j]-1;
                    diceRolls[i]=(7+side,side==0?"Alice":"River",null,face);
                    StartDiceModel(i);
                    diceThrows[i].age=3;
                    diceThrows[i].resolved=true;
                    diceThrows[i].scoreAge=.45f;
                    diceThrows[i].bonus=true;
                    diceGroups[i].gameObject.SetActive(true);
                    diceNamePlates[i].enabled=diceTiles[i].enabled=false;
                }
                ShowDiceSender(first+DiceMiddle);
                var hand=DiceAward(diceRolls[first].face,diceRolls[first+1].face,diceRolls[first+2].face,
                    diceRolls[first+3].face,diceRolls[first+4].face);
                for(int j=0;j<DicePerGift;j++) SetDieResult(first+j,hand.gold,hand.cyan);
                ShowDiceHandBurst(first,flights[side,ButtonFlights+row].Label,
                    ((1-2*side)*hand.points).ToString("+0;-0;0"),hand.tenths,hand.key);
                diceCount+=DicePerGift;
                RegisterThrow(false);
            }
        }

        public static string LabCrownBalance()
        {
            int weight=0, count=0;
            double average=0;
            for(int i=0;i<CrownBands.Length;i++)
            {
                var band=CrownBands[i];
                var choices=CrownRolls[i];
                if(choices.Count==0) throw new System.Exception("No D12 rolls for multiplier "+band.multiplier);
                long sum=0;
                foreach(var faces in choices)
                {
                    var hand=CrownAward(faces);
                    if(hand.tenths!=band.multiplier || hand.points is <260 or >325)
                        throw new System.Exception("D12 payout outside price band");
                    sum+=hand.points;
                }
                average+=sum*(double)band.weight/choices.Count/100;
                weight+=band.weight;
                count+=choices.Count;
            }
            var guaranteed=new SlotMachine { Slot=ToyGiftQueue.GainSpin, GuaranteedFive=true };
            RollSlot(guaranteed,null);
            double miss=1-CrownBands[CrownBands.Length-1].weight/100.0;
            double batch=average+System.Math.Pow(miss,9)*(-guaranteed.Points-average)/10;
            if(weight!=100 || guaranteed.Tenths!=50 || System.Math.Abs(average-ToyGiftQueue.SpinPrice)>2 ||
                System.Math.Abs(batch-ToyGiftQueue.SpinPrice)>2)
                throw new System.Exception("D12 price or ten-gift guarantee");
            return $"D12 {count} hands, mean {average:F2}, ten-gift mean per throw {batch:F2}";
        }

        public void LabSetCrown(int[] values,float age)
        {
            var hand=waitingMachines.Peek();
            for(int j=0;j<DicePerGift;j++)
                hand.Faces[j]=System.Array.IndexOf(CrownDie.Values,values[j]);
            ScoreCrown(hand);
            hand.Age=age;
        }

        public void LabCheckCrown(int row,float age,int visible)
        {
            var hand=machines[row];
            hand.Age=age;
            UpdateSlotMachines(arena.Round);
            int shown=0;
            for(int j=0;j<GiantPerHand;j++)
            {
                var model=giantModels[row*GiantPerHand+j];
                if(!model.gameObject.activeSelf) continue;
                shown++;
                if(age>=GiantLanded && Vector3.Dot(model.localRotation*CrownDie.Faces[hand.Faces[j]]*Vector3.back,Vector3.back)<.995f)
                    throw new System.Exception("D12 face does not match the result");
            }
            if(shown!=visible || giantCups[row].isActiveAndEnabled!=(age<GiantLanded) ||
                hand.ResultShown!=(age>=GiantLanded))
                throw new System.Exception("D12 cup, release or reveal timing");
        }

        public void LabReplayTable(float age)
        {
            // Replay the two deterministic hands at a fixed frame rate for visual review.
            for(int row=0;row<2;row++)
            {
                var hand=machines[row];
                hand.Age=age;
                if(age<GiantLanded)
                {
                    hand.ResultShown=false;
                    bonusBursts[SmallRows+row].gameObject.SetActive(false);
                }
            }
            comboTime=Mathf.Max(0,4-age);
            UpdateSlotMachines(arena.Round);
            LabDrawTable(age);
        }

        public void LabDrawTable(float age=3f)
        {
            for(int i=0;i<DiceCells;i++)
                if(diceThrows[i].duration>0)
                {
                    diceThrows[i].landing=DiceLanding(i);
                    diceThrows[i].age=age;
                    bool landed=age>=LastRelease+DieRollTime;
                    diceThrows[i].scoreAge=Mathf.Max(0,age-LastRelease-DieRollTime);
                    if(landed!=diceThrows[i].resolved)
                    {
                        diceThrows[i].resolved=diceThrows[i].bonus=landed;
                        int first=i-i%DicePerGift;
                        var hand=DiceAward(diceRolls[first].face,diceRolls[first+1].face,diceRolls[first+2].face,
                            diceRolls[first+3].face,diceRolls[first+4].face);
                        SetDieResult(i,hand.gold,hand.cyan);
                    }
                    if(i%DicePerGift==DiceMiddle)
                    {
                        bonusBursts[i/DicePerGift].gameObject.SetActive(landed);
                        AnimateDiceHandBurst(i-DiceMiddle,diceThrows[i].scoreAge,0);
                    }
                    diceGroups[i].transform.SetAsLastSibling();
                }
            DrawDiceModels();
        }

        public void LabCloseTable()
        {
            foreach(var tile in diceGroups) tile.gameObject.SetActive(false);
            foreach(var burst in bonusBursts) if(burst) burst.gameObject.SetActive(false);
            diceCamera.targetTexture=null;
            diceTarget.Release();
            DestroyImmediate(diceTarget);
            DestroyImmediate(diceCamera.gameObject);
            DestroyImmediate(diceSurface);
            foreach(var mat in diceGlows) DestroyImmediate(mat);
            foreach(var mat in giantAuras) DestroyImmediate(mat);
            foreach(var burst in bonusBursts) if(burst) DestroyImmediate(burst.material);
        }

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
            if (numberedCrownMesh) Destroy(numberedCrownMesh);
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
