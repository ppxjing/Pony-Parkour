using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        const int DicePerGift = 3, DicePerSide = 2, DiceColumns = DicePerGift * DicePerSide;
        const int TripleMultiplier = 2;
        const int DiceCells = DiceColumns * 2;
        readonly Text[] diceTiles = new Text[DiceCells];
        readonly RawImage[] diceNamePlates = new RawImage[DiceCells];
        readonly (int slot, string name, string avatar, int face)[] diceRolls =
            new (int, string, string, int)[DiceCells];
        Text commentNotice;
        Font diceSenderFont;

        // Map the sum 3..18 to 7..13, rounding to the nearest sheep before doubling.
        private static int DiceAward(int a, int b, int c)
        {
            int normal = 7 + ((a+b+c-3)*2+2)/5;
            return a==b && b==c ? TripleMultiplier*normal : normal;
        }

        private long pendingPurifyComments, pendingRageComments, displayedPurify, displayedRage;
        private float commentSeconds;
        private int diceCount;

        private static string FullAudienceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Viewer";
            return name.Replace('\n', ' ').Replace('\r', ' ').Trim();
        }

        internal static string AudienceName(string name)
        {
            name = FullAudienceName(name);
            return name.Length > 18 ? name.Substring(0, 18) + "…" : name;
        }

        private static int CommentSide(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return 0;
            string command = message.Trim();
            const System.StringComparison ignoreCase = System.StringComparison.OrdinalIgnoreCase;
            if (command.Equals("CATCH", ignoreCase) || command.Equals("HUNTER", ignoreCase)) return 1;
            if (command.Equals("RUN", ignoreCase) || command.Equals("PREY", ignoreCase)) return -1;
            return 0;
        }

        public bool ReceiveLiveComment(string message) => ReceiveLiveComment("AudienceComment", message, 1);

        internal bool ReceiveLiveComment(string instruction, string text, int count)
        {
            if (count < 1 || string.IsNullOrWhiteSpace(instruction)) return false;
            const System.StringComparison ignoreCase = System.StringComparison.OrdinalIgnoreCase;
            instruction = instruction.Trim();
            if (instruction.Equals("ADD", ignoreCase) ||
                ((instruction.Equals("AudienceComment", ignoreCase) || instruction.Equals("web_comment", ignoreCase)) &&
                 string.Equals(text?.Trim(), "ADD", ignoreCase)))
                return arena && arena.QueueCommentAnimals(count);
            int side = CommentSide(instruction);
            if (side == 0)
            {
                if (!instruction.Equals("AudienceComment", ignoreCase) && !instruction.Equals("web_comment", ignoreCase))
                    return false;
                side = CommentSide(text);
                if (side == 0) return false;
            }
            // TT already matched CATCH/RUN using its "contains" rule. Only legacy
            // aliases retain the original body consistency check.
            else if ((instruction.Equals("HUNTER", ignoreCase) || instruction.Equals("PREY", ignoreCase)) &&
                     !string.IsNullOrWhiteSpace(text) && CommentSide(text) != side) return false;
            if (side > 0) pendingPurifyComments += count;
            else pendingRageComments += count;
            return true;
        }

        private void BuildAudienceEffects()
        {
            commentNotice = Instantiate(sideLabel, gameplay.transform);
            Place(commentNotice.rectTransform, 0, -267, 580, 34);
            commentNotice.fontSize = 18;
            commentNotice.raycastTarget = false;
            commentNotice.gameObject.SetActive(false);
            var atlas = Resources.Load<Texture2D>("ToyDash/GiftDice/DiceHud");
            // Atlas rectangles use top-left design coordinates at half texture resolution.
            RawImage Art(Transform parent, string title, int x, int y, int w, int h)
            {
                var image = Artwork(parent, atlas, title);
                image.uvRect = new Rect(x / 512f, 1 - (y + h) / 256f, w / 512f, h / 256f);
                return image;
            }
            var font = diceSenderFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 32);
            for (int i = 0; i < diceTiles.Length; i++)
            {
                var tile = new GameObject("Dice Result", typeof(RectTransform), typeof(CanvasGroup));
                tile.transform.SetParent(gameplay.transform, false);
                diceGroups[i] = tile.GetComponent<CanvasGroup>();
                diceGroups[i].blocksRaycasts = false;
                BuildDicePreview(tile.transform, i);
                var namePlate = diceNamePlates[i] = Art(tile.transform, "Sender", 128, i < DiceColumns ? 80 : 208, 128, 48);
                Place(namePlate.rectTransform, 0, -73, 122, 38);
                var label = Instantiate(sideLabel, namePlate.transform);
                Place(label.rectTransform, 0, 1, 102, 28);
                label.rectTransform.localScale = Vector3.one;
                label.font = font;
                label.fontStyle = FontStyle.Bold;
                label.fontSize = 18;
                label.resizeTextForBestFit = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.alignment = TextAnchor.MiddleCenter;
                label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .85f);
                label.supportRichText = false;
                label.raycastTarget = false;
                diceTiles[i] = label;
                tile.SetActive(false);
                if (i % DicePerGift != 1) continue;
                var delta = Instantiate(label, gameplay.transform);
                delta.name = "Dice result";
                Place(delta.rectTransform, 0, 70, 134, 48);
                delta.resizeTextForBestFit = false;
                delta.fontStyle = FontStyle.BoldAndItalic;
                delta.fontSize = 30;
                delta.GetComponent<Outline>().effectColor = PkColor(1 - i / DiceColumns);
                delta.GetComponent<Outline>().effectDistance = new Vector2(2, -2);
                delta.color = PkColor(i / DiceColumns);
                delta.gameObject.SetActive(false);
                flights[i / DiceColumns, ButtonFlights + i % DiceColumns / DicePerGift] = new PushFlight { Label = delta };
            }
        }

        private void ResetAudienceEffects()
        {
#if UNITY_EDITOR
            LabDiceFaces.Clear();
#endif
            ClearDiceModels();
            pendingPurifyComments = pendingRageComments = displayedPurify = displayedRage = 0;
            diceCount = 0;
            System.Array.Clear(diceThrows, 0, diceThrows.Length);
            System.Array.Clear(diceRolls, 0, diceRolls.Length);
            commentSeconds = 0f;
            if (commentNotice) commentNotice.gameObject.SetActive(false);
            foreach (var tile in diceGroups)
                if (tile) tile.gameObject.SetActive(false);
        }

        private void UpdateAudienceEffects(SheepRound round)
        {
            float dt = Time.deltaTime;
            commentSeconds = Mathf.Max(0f, commentSeconds - dt);
            if (pendingPurifyComments + pendingRageComments > 0)
            {
                if (commentSeconds == 0f) displayedPurify = displayedRage = 0;
                displayedPurify += pendingPurifyComments;
                displayedRage += pendingRageComments;
                chatRun = pendingRageComments;
                chatCatch = pendingPurifyComments;
                pendingPurifyComments = pendingRageComments = 0;
                commentSeconds = 2.5f;
                commentNotice.text = $"{GameLanguage.T("Comments")}  ·  CATCH +{displayedPurify}  ·  RUN +{displayedRage}";
            }
            commentNotice.gameObject.SetActive(commentSeconds > 0f);

            if (diceCount == 0) return;
            for (int start=0; start<DiceCells; start+=DicePerGift)
                if (diceThrows[start].duration>0) TickTriple(start,dt);
            DrawDiceModels();
        }

        int FreeDiceRow(int side)
        {
            for(int i=side*DiceColumns; i<(side+1)*DiceColumns; i+=DicePerGift)
                if(diceThrows[i].duration<=0) return i;
            return -1;
        }

#if UNITY_EDITOR
        public readonly Queue<int> LabDiceFaces = new();
        public int LabDiceCount => diceCount;
#endif
        void ThrowTriple(int slot,string name,string avatar)
        {
            int first=FreeDiceRow(slot-7);
            for(int i=first;i<first+DicePerGift;i++)
            {
                int face=Random.Range(0,6);
#if UNITY_EDITOR
                if (LabDiceFaces.Count>0) face=LabDiceFaces.Dequeue()-1;
#endif
                diceRolls[i]=(slot,name,avatar,face);
                StartDiceModel(i);
                diceNamePlates[i].enabled=diceTiles[i].enabled=false;
                dicePreviews[i].rectTransform.anchoredPosition=Vector2.zero;
                diceGroups[i].gameObject.SetActive(true);
            }
            diceCount+=DicePerGift;
            LiveMetrics.Current?.Started(slot);
            AdvanceReceipt(slot,1);
            arena.GiftCue(slot);
        }

        void TickTriple(int first,float dt)
        {
            int middle=first+1, side=first/DiceColumns, row=first%DiceColumns/DicePerGift;
            bool landed=true;
            for(int i=first;i<first+DicePerGift;i++)
            {
                ref var motion=ref diceThrows[i];
                motion.landing=DiceLanding(i);
                motion.age+=dt;
                if(motion.age<motion.duration+motion.delay) landed=false;
            }
            if(!landed) return;
            if(!diceThrows[first].resolved)
            {
                if(!arena.DiceLaneReady) return;
                var gift=diceRolls[middle];
                int a=diceRolls[first].face+1,b=gift.face+1,c=diceRolls[first+2].face+1;
                bool triple=a==b && b==c;
                for(int i=first;i<first+DicePerGift;i++)
                {
                    diceThrows[i].resolved=true;
                    diceThrows[i].triple=triple;
                    if(triple) OutlineDie(i,new Color(1,.75f,.08f));
                    if(i==middle || !diceModels[i]) ShowDiceSender(i);
                }
                int points=DiceAward(a,b,c);
                int delta=arena.QueueDiceRun(side==0 ? points : -points,row);
                var flight=flights[side,ButtonFlights+row];
                string amount=delta.ToString("+0;-0;0",System.Globalization.CultureInfo.InvariantCulture);
                if(triple) ShowTripleBurst(first,flight.Label,amount);
                else
                {
                    flight.PopupOrigin=diceThrows[middle].landing+Vector2.up*57;
                    flight.Label.transform.SetAsLastSibling();
                    StartFlight(flight,delta,gift.name,gift.avatar,true);
                    flight.Label.text=amount;
                    flight.Label.gameObject.SetActive(delta!=0);
                    DrawFlight(flight,side);
                }
                LiveMetrics.Current?.Done(gift.slot,points:delta);
#if UNITY_EDITOR
                executed[gift.slot]++;
#endif
            }
            float age=diceThrows[first].scoreAge+dt;
            bool winner=diceThrows[first].triple;
            ref var lead=ref diceThrows[first];
            if(!arena.DiceRunBusy(side,row)) lead.finishedAge+=dt;
            float fadeAge=Mathf.Min(age-(winner ? 1.65f : 1f),lead.finishedAge-.5f);
            float exit=Mathf.SmoothStep(0,1,fadeAge/.28f);
            if(winner) AnimateTripleBurst(first,age,exit);
            for(int i=first;i<first+DicePerGift;i++)
            {
                diceThrows[i].scoreAge=age;
                diceThrows[i].exit=exit;
                if(fadeAge<.28f) continue;
                diceThrows[i]=default;
                diceRolls[i]=default;
                diceGroups[i].gameObject.SetActive(false);
                diceCount--;
            }
        }

        private void ShowDiceSender(int i)
        {
            var result = diceRolls[i];
            var tile = diceTiles[i];
            tile.color = result.slot == 8 ? new Color32(248, 226, 255, 255) : new Color32(255, 246, 205, 255);
            string name = FullAudienceName(result.name);
            if (!diceModels[i]) name = $"[{result.face + 1}]  {name}";
            SetViewerFont(tile, name, diceSenderFont);
            tile.fontSize = 18;
            while (tile.fontSize > 14 && !FitsRank(tile, name)) tile.fontSize--;
            SetRankName(tile, name, diceSenderFont);
            diceNamePlates[i].enabled = tile.enabled = true;
        }
    }
}
