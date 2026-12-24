using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class SlotMachine
        {
            internal string Name, Avatar, ViewerId;
            internal int Slot = 14;
            internal long Points;
            internal readonly int[] Faces = new int[DicePerGift];
            internal int Tenths, Gold, Cyan;
            internal string HandName;
            internal bool ResultShown, GuaranteedFive;
            public bool Announced;
            internal long Count = 1, Started = 1;
            internal float Age;
        }

        private readonly Queue<SlotMachine> waitingMachines = new();
        private readonly SlotMachine[] machines = new SlotMachine[GiantRows];
        private readonly Receipt[] machineCards = new Receipt[GiantRows];
        private readonly Image[] machinePlates = new Image[GiantRows];
        // Select a hand first. Only keep sets whose face sum times the actual
        // multiplier falls inside that hand's price band. Never cap a displayed win.
        static readonly (int multiplier,int weight,int minOffset,int maxOffset)[] CrownBands =
        {
            (10, 9,-39,-19), (12,26,-17,-5), (15,26,-4,5), (18,15,6,10),
            (20,10,11,11), (25,7,12,20), (30,5,21,25), (50,2,26,33)
        };
        static readonly List<int[]>[] CrownRolls=BuildCrownRolls();

        static (int points,int tenths,string key,int gold,int cyan) CrownAward(int[] faces)
        {
            System.Span<int> counts=stackalloc int[12];
            counts.Clear();
            int min=int.MaxValue,max=0,sum=0;
            foreach(int face in faces)
            {
                counts[face]++;
                int value=CrownDie.Values[face];
                min=System.Math.Min(min,value);
                max=System.Math.Max(max,value);
                sum+=value;
            }
            var rank=RankDice(counts,max-min==DicePerGift-1);
            return ((sum*rank.tenths+5)/10,rank.tenths,rank.key,rank.gold,rank.cyan);
        }

        static List<int[]>[] BuildCrownRolls()
        {
            var groups=new List<int[]>[CrownBands.Length];
            for(int i=0;i<groups.Length;i++) groups[i]=new();
            // Enumerate 4,368 unordered hands once, then shuffle only the chosen hand.
            var faces=new int[DicePerGift];
            void Collect(int start,int index)
            {
                if(index<faces.Length)
                {
                    for(int face=start;face<CrownDie.Values.Length;face++)
                    {
                        faces[index]=face;
                        Collect(face,index+1);
                    }
                    return;
                }
                var award=CrownAward(faces);
                int offset=award.points-ToyGiftQueue.SpinPrice;
                for(int i=0;i<groups.Length;i++)
                {
                    var band=CrownBands[i];
                    if(band.multiplier==award.tenths && offset>=band.minOffset && offset<=band.maxOffset)
                        groups[i].Add((int[])faces.Clone());
                }
            }
            Collect(0,0);
            return groups;
        }

        static void ScoreCrown(SlotMachine hand)
        {
            var award=CrownAward(hand.Faces);
            hand.Tenths=award.tenths;
            hand.HandName=award.key;
            hand.Gold=award.gold;
            hand.Cyan=award.cyan;
            hand.Points=hand.Slot==ToyGiftQueue.GainSpin ? -award.points : award.points;
        }

        private static void RollSlot(SlotMachine hand, SheepRound round)
        {
            if(hand.Slot==14)
            {
                // The old phase-reversal command moves the meter, not the flock.
                hand.Points=(round.Side==Polarity.Chase ? -1 : 1)*SheepRound.PointerLimit;
                hand.Tenths=50;
                hand.HandName="Five of a Kind";
                hand.Gold=1;
                return;
            }
            int pick=hand.GuaranteedFive ? 99 : Random.Range(0,100);
            int group=0;
            while(pick>=CrownBands[group].weight) pick-=CrownBands[group++].weight;
            var options=CrownRolls[group];
            options[Random.Range(0,options.Count)].CopyTo(hand.Faces,0);
            for(int i=hand.Faces.Length-1;i>0;i--)
            {
                int j=Random.Range(0,i+1);
                (hand.Faces[i],hand.Faces[j])=(hand.Faces[j],hand.Faces[i]);
            }
            ScoreCrown(hand);
        }

        void RollCrownCombo(SlotMachine hand,SheepRound round)
        {
            var combo=playback[hand.Slot]?.First?.Value;
            bool tenth=combo!=null && combo.started%10==9;
            hand.GuaranteedFive=tenth && !combo.rolledFiveOfAKind;
            RollSlot(hand,round);
            if(combo!=null) combo.rolledFiveOfAKind=!tenth && (combo.rolledFiveOfAKind || hand.Tenths==50);
        }

        private static string FormatSlotPoints(long delta) =>
            (-delta).ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture);

        private static float Pulse(float time, float duration)
        {
            return time > 0 && time < duration ? Mathf.Sin(Mathf.PI * time / duration) : 0;
        }

        private Text spectacleToast, blasterReticle;
        private float spectacleToastUntil;
        private int lastSpectacleSlot = -1, spectacleCombo;
        private string lastSpectacleSender;

        private int PendingSlotMachines => waitingMachines.Count;

        private void BuildSpectacleToast()
        {
            spectacleToast = Instantiate(sideLabel, gameplay.transform);
            Place(spectacleToast.rectTransform, 0, 150, 510, 32);
            spectacleToast.alignment = TextAnchor.MiddleCenter;
            spectacleToast.supportRichText = false;
            spectacleToast.resizeTextForBestFit = true;
            spectacleToast.resizeTextMinSize = 12;
            spectacleToast.resizeTextMaxSize = 24;
            spectacleToast.raycastTarget = false;
            spectacleToast.gameObject.SetActive(false);
        }

        private void BuildSlotMachines()
        {
            if (!spectacleToast) BuildSpectacleToast();
            blasterReticle = Instantiate(spectacleToast, gameplay.transform);
            Place(blasterReticle.rectTransform, 0, 0, 50, 46);
            blasterReticle.text = "+";
            blasterReticle.fontSize = 29;
            blasterReticle.color = new Color(.35f, 1f, .91f);
            BuildGiantRows();
        }

        private static void AddGiftTextOutline(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.10f, .04f, .18f, .95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private void QueueSlotMachine(string name, string avatar, string viewerId, int slot = 14)
        {
            waitingMachines.Enqueue(new SlotMachine { Slot = slot, Name = name, Avatar = avatar, ViewerId = viewerId });
        }

        private void ResetSlotMachines(bool keepWaiting = false)
        {
            comboTime=giantLayout=0;
            if(tableCombo) tableCombo.gameObject.SetActive(false);
            foreach(var cup in giantCups) if(cup) cup.Hide();
            foreach(var model in giantModels) if(model) model.gameObject.SetActive(false);
            if (!keepWaiting) waitingMachines.Clear();
            var carry = keepWaiting ? new List<SlotMachine>() : null;
            for (int i = 0; i < machines.Length; i++)
            {
                if (keepWaiting && machines[i] != null)
                {
                    machines[i].Age = 0f;
                    machines[i].ResultShown=false;
                    carry.Add(machines[i]);
                }
                else if (machines[i]?.Announced==true)
                    LiveMetrics.Current?.Done(machines[i].Slot,interrupted:true,tag:machines[i]);
                machines[i] = null;
                if (machinePlates[i]) machinePlates[i].gameObject.SetActive(false);
            }
            if (carry != null && carry.Count > 0)
            {
                carry.AddRange(waitingMachines);
                waitingMachines.Clear();
                foreach (var machine in carry) waitingMachines.Enqueue(machine);
            }
            if (spectacleToast) spectacleToast.gameObject.SetActive(false);
            if (blasterReticle) blasterReticle.gameObject.SetActive(false);
            spectacleCombo = 0;
            lastSpectacleSlot = -1;
        }

        private void ShowSpectacleToast(int slot, string name)
        {
            if (slot==19) return;
            spectacleCombo = slot == lastSpectacleSlot && name == lastSpectacleSender && spectacleToastUntil > Time.time
                ? spectacleCombo + 1 : 1;
            lastSpectacleSlot = slot;
            lastSpectacleSender = name;
            spectacleToastUntil = Time.time + 2.2f;
            Place(spectacleToast.rectTransform, 0, slot == 13 ? -252 : 150, 510, 32);
            if (slot == 13 && !spectacleToast.TryGetComponent<Outline>(out _))
            {
                var outline = spectacleToast.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.08f, .036f, .02f, .92f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            string controls = slot == 13 ? "   ·   "+GameLanguage.T("Dodge the lava!") : "";
            string combo = spectacleCombo > 1 ? $"  ×{spectacleCombo}" : "";
            spectacleToast.text = $"{AudienceName(name)}  ·  {GameLanguage.T(ToyGiftQueue.Effects[slot])}{combo}{controls}";
            spectacleToast.color = new Color(1f, .83f, .38f);
            spectacleToast.gameObject.SetActive(true);
        }

        private void OnOwnerFootImpact(int streak, Vector3 screen, int points, string sender, string avatar)
        {
            marchPressure+=points;
            marchSender=sender;
            marchAvatar=avatar;
        }

        private void OnGiantGiftLanded(int slot, string name, string avatar)
        {
            if (slot == 19) return; // Each impact already sent its share.
            change = "GIANT HAND  •  PURIFIED";
            flash = 1.6f;
            CreditKing(kingDisplayed, arena.Round, name, avatar);
        }

        private void BindSlotReceipt(int i, SlotMachine machine)
        {
            if (!machine.Announced)
            {
                var notice = playback[machine.Slot]?.First?.Value;
                LiveMetrics.Current?.Started(machine.Slot,tag:machine);
                AdvanceReceipt(machine.Slot, 1);
                machine.Announced = true;
                if (notice != null)
                {
                    machine.Count = notice.count;
                    machine.Started = notice.started;
                }
            }
            var card = machineCards[i] ??= CreateVideoReceipt(machinePlates[i].rectTransform);
            card.root.name = "Dice sender";
            card.root.anchorMin = card.root.anchorMax = card.root.pivot = new Vector2(.5f,.5f);
            card.root.localScale = Vector3.one * .8f;
            ShowReceipt(card, machine.Slot, machine.Count, machine.Name, 0, machine.Started);
            // Allow for stacked Burmese vowel marks on two-line sender cards.
            if(GameLanguage.Burmese && card.sender.rectTransform.anchoredPosition.y>5)
            {
                FitReceiptLine(card.sender,-155,16,268,.36f);
                FitReceiptLine(card.gift,-155,-11,268,.30f);
            }
        }

        const int GiantRows = 3, GiantPerHand = DicePerGift;
        const float GiantRoll = DieRollTime, GiantInterval = ReleaseInterval;
        const float GiantLastRelease = ShakeTime + (GiantPerHand-1)*GiantInterval;
        const float GiantLanded = GiantLastRelease + GiantRoll;
        const float GiantLifetime = GiantLanded + 1.76f;
        readonly Transform[] giantModels = new Transform[GiantRows*GiantPerHand];
        readonly RawImage[] giantImages = new RawImage[GiantRows*GiantPerHand];
        readonly Material[] giantAuras = new Material[GiantRows*GiantPerHand];
        readonly DiceCup[] giantCups = new DiceCup[GiantRows];
        Mesh numberedCrownMesh;
        MaterialPropertyBlock giantProperties;
        readonly GameObject[] giantPrefabs = new GameObject[2];
        Text tableCombo;
        int tableStreak;
        float comboTime, giantLayout;
        bool giantInStreak;

        void RegisterThrow(bool giant)
        {
            if (comboTime<=0) { tableStreak=0; giantInStreak=false; }
            giantInStreak |= giant;
            tableStreak++;
            comboTime=4f;
            if (!tableCombo) return;
            tableCombo.text=GameLanguage.T("Combo")+" ×"+tableStreak;
            tableCombo.gameObject.SetActive(giantInStreak && tableStreak>1);
            tableCombo.transform.SetAsLastSibling();
        }

        Text TableLabel(Transform parent, int size)
        {
            var label=Instantiate(spectacleToast,parent);
            label.fontStyle=FontStyle.Bold;
            if(GameLanguage.Font) label.font=GameLanguage.Font;
            label.resizeTextMaxSize=label.fontSize=size;
            Place(label.rectTransform,0,0,346,size+18);
            label.color=new Color32(255,220,97,255);
            AddGiftTextOutline(label);
            return label;
        }

        void BuildGiantRows()
        {
            tableCombo=TableLabel(gameplay.transform,32);
            tableCombo.rectTransform.anchoredPosition=Vector2.up*251;
            for(int row=0;row<GiantRows;row++)
            {
                var plate=new GameObject("Crown dice hand",typeof(RectTransform),typeof(Image));
                plate.transform.SetParent(gameplay.transform,false);
                var panel=machinePlates[row]=plate.GetComponent<Image>();
                panel.raycastTarget=false;
                panel.color=Color.clear;
                Place(panel.rectTransform,0,0,420,240);
                for(int j=0;j<GiantPerHand;j++)
                {
                    int i=row*GiantPerHand+j;
                    var aura=Artwork(plate.transform,Texture2D.whiteTexture,"Dice sparks");
                    aura.material=giantAuras[i]=new Material(Resources.Load<Shader>("ToyDash/GiftDice/DiceAura"));
                    Place(aura.rectTransform,0,0,224,224);
                    var image=giantImages[i]=Artwork(aura.transform,null,"Crown D12");
                    Place(image.rectTransform,0,0,104,104);
                    image.uvRect=DiceCell(i%AtlasColumns,2+i/AtlasColumns);
                }

                plate.SetActive(false);
            }
        }

        void BeginGiantHand(int row,SlotMachine hand)
        {
            if(!EnsureDiceRenderer()) return;
            giantProperties ??= new MaterialPropertyBlock();
            int side=hand.Points>0 ? 1 : 0;
            int burstRow=SmallRows+row;
            if(bonusBursts[burstRow]) bonusBursts[burstRow].gameObject.SetActive(false);
            if(!giantCups[row])
                giantCups[row]=CreateCup(machinePlates[row].transform,GiantPerHand*GiantRows-AtlasColumns+row,3,224,side==1);
            if(giantCups[row]) giantCups[row].SetDark(side==1);
            var prefab=giantPrefabs[side];
            if(!prefab) prefab=giantPrefabs[side]=Resources.Load<GameObject>(
                "ToyDash/GiftDice/"+(side==0 ? "IvoryD12" : "ObsidianD12"));
            for(int j=0;j<GiantPerHand;j++)
            {
                int i=row*GiantPerHand+j;
                var model=giantModels[i];
                if(!model)
                {
                    model=giantModels[i]=Instantiate(prefab,diceCamera.transform,false).transform;
                    var filter=model.GetComponent<MeshFilter>();
                    if(!numberedCrownMesh) numberedCrownMesh=CrownDie.CreateNumberedMesh(filter.sharedMesh);
                    filter.sharedMesh=numberedCrownMesh;
                    model.gameObject.layer=DicePreviewLayer;
                    model.localPosition=DiceCellPosition(i%AtlasColumns,2+i/AtlasColumns);
                    model.localScale=Vector3.one*1.12f;
                }
                model.GetComponent<MeshRenderer>().sharedMaterial=prefab.GetComponent<MeshRenderer>().sharedMaterial;
                giantAuras[i].SetFloat("_Dark",side);
                giantImages[i].texture=diceTarget;
            }
        }

        void DrawGiantHand(int row,SlotMachine hand,float dt)
        {
            float age=hand.Age;
            float result=age-GiantLanded;
            var cup=giantCups[row];
            if(cup) AnimateCup(cup,Vector2.down*64,age,GiantLastRelease,true);
            bool dark=hand.Points>0;
            for(int j=0;j<GiantPerHand;j++)
            {
                int i=row*GiantPerHand+j;
                float elapsed=age-ShakeTime-j*GiantInterval;
                var image=giantImages[i];
                var pivot=(RectTransform)image.transform.parent;
                var model=giantModels[i];
                pivot.gameObject.SetActive(elapsed>=0 && model);
                if(!model) continue;
                model.gameObject.SetActive(elapsed>=0);
                if(elapsed<0) continue;
                int face=hand.Faces[j];
                float t=Mathf.Clamp01(elapsed/GiantRoll);
                float left=1-t;
                float reach=Mathf.Max(0,1-t/FirstContact);
                float bounce=t<FirstContact ? 1-Mathf.Pow(t/FirstContact,2) :
                    .94f*left*Mathf.Abs(Mathf.Sin((t-FirstContact)*2*Mathf.PI/(1-FirstContact)));
                float impact=Pulse(elapsed-GiantRoll*FirstContact+.06f,.18f);
                int group=result<0 ? 0 : DieGroup(face,hand.Gold,hand.Cyan);
                bool match=group>0;
                float win=Pulse(result,.36f)*(match ? 1 : .35f);
                float ripple=match ? Pulse(result-.24f-j*.063f,.24f) : 0;
                var axis=new Vector3(.75f,(dark?-1:1)*(.8f+j*.31f),.46f).normalized;
                model.localRotation=Quaternion.AngleAxis((670+93*j)*left*left,axis)*
                    Quaternion.Euler(0,0,(DiceMiddle-j)*3)*Quaternion.Inverse(CrownDie.Faces[face]);
                giantProperties.SetFloat("_Flash",impact*.56f+win+.6f*ripple);
                giantProperties.SetFloat("_Combo",group);
                giantProperties.SetFloat("_FaceValue",CrownDie.Values[face]);
                giantAuras[i].SetFloat("_Combo",group);
                giantProperties.SetFloat("_Royal",hand.Slot==14 ? SheepRound.PointerLimit/(5f*DicePerGift) : 0);
                model.GetComponent<MeshRenderer>().SetPropertyBlock(giantProperties);
                pivot.anchoredPosition=new Vector2((j-DiceMiddle)*92*(1-reach*reach),
                    58*bounce+8*win+7*ripple);
                float size=Mathf.SmoothStep(.25f,1,elapsed/.2f)*(1+.09f*win);
                pivot.localScale=new Vector3(1+.07f*impact,1-.13f*impact,1)*size;
                giantAuras[i].SetVector("_Motion",new Vector4(elapsed,impact+win+ripple,left,i));
                if(elapsed>=GiantRoll*FirstContact && elapsed-dt<GiantRoll*FirstContact)
                    KickSmallDice(pivot);
            }
            if(result<0) return;
            int burstRow=SmallRows+row;
            if(!hand.ResultShown)
            {
                ShowHandBanner(burstRow,machinePlates[row].transform,spectacleToast,
                    FormatSlotPoints(hand.Points),hand.Tenths,hand.HandName,dark);
                hand.ResultShown=true;
            }
            AnimateHandBanner(burstRow,Vector2.zero,result,0);
        }

        // A short displacement from the heavy die's impact. Never reroll settled faces.
        void KickSmallDice(RectTransform impact)
        {
            Vector2 center=gameplay.transform.InverseTransformPoint(impact.position);
            for(int i=0;i<DiceCells;i++)
            {
                ref var die=ref diceThrows[i];
                if(die.duration<=0 || die.age<die.delay) continue;
                Vector2 delta=((RectTransform)diceGroups[i].transform).anchoredPosition-center;
                float strength=Mathf.Clamp01(1-delta.magnitude/340f);
                die.kick+=delta.normalized*strength*46;
            }
        }

        void UpdateSlotMachines(SheepRound round)
        {
            if (spectacleToastUntil <= Time.time) spectacleToast.gameObject.SetActive(false);
            blasterReticle.gameObject.SetActive(arena.RocketViewActive && arena.TryGetBlasterState(out _, out _));
            float dt=Time.deltaTime;
            int active=0;
            bool canStart=!arena.HoldFieldStarts;
            foreach(var running in machines)
                if(running!=null)
                {
                    active++;
                    if(running.Age<.32f) canStart=false;
                }
            if(canStart && waitingMachines.Count>0 && active<GiantRows)
            {
                int row=System.Array.IndexOf(machines,null);
                var next=machines[row]=waitingMachines.Dequeue();
                if(next.Tenths==0) RollCrownCombo(next,round);
                BindSlotReceipt(row,next);
                BeginGiantHand(row,next);
                if(Application.isPlaying) arena.GiftCue(next.Points>0 ? 8 : 7);
                RegisterThrow(true);
                active++;
            }
            comboTime-=dt;
            if(comboTime<=0 || (active==0 && diceCount==0)) tableCombo.gameObject.SetActive(false);
            else tableCombo.rectTransform.localScale=Vector3.one*(1+.23f*Pulse(4-comboTime,.32f));
            giantLayout=Mathf.MoveTowards(giantLayout,active>0?1:0,dt*4);
            if(diceCamera) diceCamera.enabled=(active>0 || diceCount>0) && gameplay.activeInHierarchy;
            if(active==0) return;
            float width=((RectTransform)gameplay.transform).rect.width;
            float scale=Mathf.Clamp((width-464)/(active*480),.5f,1f);
            int order=0;
            for(int i=0;i<machines.Length;i++)
            {
                var machine=machines[i];
                if(machine==null) continue;
                machine.Age+=machine.Age<GiantLanded ? Mathf.Min(dt,GiantInterval*.5f) : dt;
                var plate=machinePlates[i];
                bool entering=!plate.gameObject.activeSelf;
                plate.gameObject.SetActive(true);
                var card=machineCards[i];
                card.root.gameObject.SetActive(true);
                card.root.anchoredPosition=Vector2.down*75;
                float exit=Mathf.SmoothStep(0,1,(GiantLifetime-machine.Age)/.23f);
                float height=Mathf.SmoothStep(81,104,(machine.Age-GiantLastRelease)/GiantRoll);
                var destination=new Vector2((order++-(active-1)*.5f)*480*scale,height);
                // Ease existing hands aside when a new sender joins the table.
                float move=entering || !Application.isPlaying ? 1 : 1-Mathf.Exp(-20*dt);
                plate.rectTransform.localScale=Vector3.Lerp(plate.rectTransform.localScale,Vector3.one*scale,move)*exit;
                plate.rectTransform.anchoredPosition=Vector2.Lerp(plate.rectTransform.anchoredPosition,destination,move);
                DrawGiantHand(i,machine,dt);
                if(machine.Age<GiantLifetime) continue;
                for(int j=0;j<GiantPerHand;j++)
                {
                    var model=giantModels[i*GiantPerHand+j];
                    if(model) model.gameObject.SetActive(false);
                }

                plate.gameObject.SetActive(false);
                machines[i] = null;
                // Keep each hand's score separate until it reaches the bar.
                if (machine.Slot is ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin)
                {
                    int before = round.SheepCount;
                    round.ApplyGiftDelta(machine.Slot, (int)-machine.Points,machine);
                    arena.FlySlotSheep(round.SheepCount - before, i);
                }
                else if (machine.Points != 0)
                {
                    int side = machine.Points > 0 ? 1 : 0;
                    var flight = flights[side, SlotFlightStart + i];
                    flight.PopupOrigin = flight.Label.transform.parent.InverseTransformPoint(plate.rectTransform.position);
                    StartFlight(flight, machine.Points, machine.Name, machine.Avatar, false);
                    flight.Label.gameObject.SetActive(true);
                    DrawFlight(flight, side);
                }
                LiveMetrics.Current?.Done(machine.Slot, points: machine.Points,tag:machine);
#if UNITY_EDITOR
                executed[machine.Slot]++;
#endif
            }
        }
    }
}
