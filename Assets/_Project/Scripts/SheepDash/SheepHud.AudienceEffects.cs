using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        const int DicePerGift = 5, DicePerSide = 2, DiceColumns = DicePerGift * DicePerSide;
        const int DiceMiddle = DicePerGift / 2;
        const int DiceCells = DiceColumns * 2;
        readonly SheepArena.DiceTicket[] diceTickets = new SheepArena.DiceTicket[DiceCells];
        readonly Text[] diceTiles = new Text[DiceCells];
        readonly RawImage[] diceNamePlates = new RawImage[DiceCells];
        readonly (int slot, string name, string avatar, int face)[] diceRolls =
            new (int, string, string, int)[DiceCells];
        Text commentNotice;
        Font diceSenderFont;

        // Each die scores its face plus one. Apply the hand bonus before the gift limits.
        static (int points,int tenths,int gold,int cyan,string key) DiceAward(int a,int b,int c,int d,int e)
        {
            System.Span<int> counts = stackalloc int[6];
            counts.Clear();
            counts[a]++; counts[b]++; counts[c]++; counts[d]++; counts[e]++;
            var (tenths,key,gold,cyan)=RankDice(counts,counts[0]==0 || counts[5]==0);
            int total=10+a+b+c+d+e;
            // Scale the original whole-sheep payout after applying its floor and cap.
            const int basePrice = 30;
            int baseAward = Mathf.Clamp((total*tenths+5)/10, 20, 45);
            int points = (baseAward * ToyGiftQueue.DicePrice + basePrice/2) / basePrice;
            return (points,tenths,gold,cyan,key);
        }

        // Both dice tiers use the same poker hands, multipliers and matching-face masks.
        static (int tenths,string key,int gold,int cyan) RankDice(System.ReadOnlySpan<int> counts,bool consecutive)
        {
            int primary=0, secondary=0, highest=0;
            for(int face=0;face<counts.Length;face++)
            {
                int n=counts[face];
                if(n<2) continue;
                if(n>highest)
                {
                    secondary=primary;
                    primary=1<<face;
                    highest=n;
                }
                else secondary=1<<face;
            }
            bool straight=highest==0 && consecutive;
            var (tenths,key)=highest switch
            {
                5 => (50,"Five of a Kind"),
                4 => (30,"Four of a Kind"),
                3 => secondary!=0 ? (25,"Full House") : (18,"Three of a Kind"),
                2 => secondary!=0 ? (15,"Two Pair") : (12,"One Pair"),
                _ => straight ? (20,"Straight") : (10,"High Card")
            };
            return (tenths,key,straight ? (1<<counts.Length)-1 : primary,secondary);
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
            if (command.Equals("PREY", ignoreCase)) return -1;
            return 0;
        }

        public bool ReceiveLiveComment(string message) => ReceiveLiveComment("AudienceComment", message, 1);

        internal bool ReceiveLiveComment(string instruction, string text, int count) =>
            AcceptComment(instruction, text, count, false, null);

        internal bool AcceptComment(string instruction, string text, int count, bool live, string viewer)
        {
            if (count < 1 || string.IsNullOrWhiteSpace(instruction)) return false;
            const System.StringComparison ignoreCase = System.StringComparison.OrdinalIgnoreCase;
            instruction = instruction.Trim();
            static bool IsKick(string command) =>
                string.Equals(command, "RUN", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(command, "KICK", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(command, "ADD", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(command, "AddSheep", System.StringComparison.OrdinalIgnoreCase);
            if (IsKick(instruction) ||
                ((instruction.Equals("AudienceComment", ignoreCase) || instruction.Equals("web_comment", ignoreCase)) &&
                 IsKick(text?.Trim())))
            {
                if (!arena || !arena.QueueCommentKicks(count)) return false;
                if (live) LiveMetrics.Current?.Comment(0, count, viewer);
                return true;
            }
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
            if (live) LiveMetrics.Current?.Comment(side, count, viewer);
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
                if (i % DicePerGift != DiceMiddle) continue;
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

        Text marchNumber;
        int displayedMarchLoss;
        void RefreshMarchLoss()
        {
            float age=arena.MarchLossAge;
            int loss=arena.MarchLoss;
            if (loss<=0 || age>=.5f)
            {
                if (marchNumber) marchNumber.gameObject.SetActive(false);
                return;
            }
            if (!marchNumber)
            {
                // Clone the black loss result so a simultaneous roll retains its own animation.
                marchNumber=Instantiate(flights[1,ButtonFlights].Label,gameplay.transform);
                marchNumber.name="March loss";
                var rect=marchNumber.rectTransform;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,.63f);
                rect.pivot=Vector2.one*.5f;
                rect.sizeDelta=new Vector2(252,108);
                marchNumber.fontSize=72;
                marchNumber.GetComponent<Outline>().effectDistance=new Vector2(3,-3);
            }
            if (displayedMarchLoss!=loss)
            {
                displayedMarchLoss=loss;
                marchNumber.text=string.Format(GameLanguage.T("-{0}"),loss);
            }
            marchNumber.gameObject.SetActive(true);
            float t=Mathf.Clamp01(age/RumblingConfig.PulseSeconds);
            float punch=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t*1.7f));
            marchNumber.rectTransform.localScale=Vector3.one*(.85f+.27f*punch);
            marchNumber.rectTransform.anchoredPosition=Vector2.up*(22*t);
            var ink=PkColor(1);
            ink.a=(1-.45f*t)*Mathf.Clamp01((.5f-age)/.2f);
            marchNumber.color=ink;
        }

        private void ResetAudienceEffects()
        {
#if UNITY_EDITOR
            LabDiceFaces.Clear();
#endif
            ClearDiceModels();
            pendingPurifyComments = pendingRageComments = displayedPurify = displayedRage = 0;
            diceCount = 0;
            for(int i=0;i<diceTickets.Length;i++)
            {
                diceTickets[i]?.Finish(true);
                diceTickets[i]=null;
            }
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
                if (diceThrows[start].duration>0) TickDiceHand(start,dt);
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
        void ThrowDiceHand(int slot,string name,string avatar)
        {
            int first=FreeDiceRow(slot-7);
            // AdvanceReceipt increments started after this hand, even with two rows in flight.
            var combo=playback[slot]?.First?.Value;
            bool tenth=combo!=null && combo.started%10==9;
            bool guarantee=tenth && !combo.rolledFiveOfAKind;
            bool fiveOfAKind=true;
            for(int i=first;i<first+DicePerGift;i++)
            {
                int face=Random.Range(0,6);
#if UNITY_EDITOR
                if (LabDiceFaces.Count>0) face=LabDiceFaces.Dequeue()-1;
#endif
                if(i!=first)
                {
                    int lead=diceRolls[first].face;
                    if(guarantee) face=lead;
                    if(face!=lead) fiveOfAKind=false;
                }
                diceRolls[i]=(slot,name,avatar,face);
                StartDiceModel(i);
                diceNamePlates[i].enabled=diceTiles[i].enabled=false;
                dicePreviews[i].rectTransform.anchoredPosition=Vector2.zero;
                diceGroups[i].alpha=0;
                diceGroups[i].gameObject.SetActive(true);
            }
            if(combo!=null)
                combo.rolledFiveOfAKind=!tenth && (combo.rolledFiveOfAKind || fiveOfAKind);
            DrawCup(first+DiceMiddle,diceThrows[first+DiceMiddle]);
            diceCount+=DicePerGift;
            RegisterThrow(false);
            if (LiveMetrics.Current!=null)
            {
                diceTickets[first]=new SheepArena.DiceTicket { slot=slot, remaining=1 };
                LiveMetrics.Current.Started(slot,tag:diceTickets[first]);
            }
            AdvanceReceipt(slot,1);
            arena.GiftCue(slot);
        }

        const float DiceResultHold = 1.25f, DiceResultFade = .52f;

        void TickDiceHand(int first,float dt)
        {
            int middle=first+DiceMiddle, side=first/DiceColumns, row=first%DiceColumns/DicePerGift;
            bool landed=true;
            for(int i=first;i<first+DicePerGift;i++)
            {
                ref var motion=ref diceThrows[i];
                motion.landing=DiceLanding(i);
                // Keep releases distinct even when a frame stalls.
                motion.age+=motion.resolved ? dt : Mathf.Min(dt,ReleaseInterval*.5f);
                if(motion.age<motion.duration+motion.delay) landed=false;
            }
            if(!landed) return;
            if(!diceThrows[first].resolved)
            {
                if(!arena.DiceLaneReady) return;
                var gift=diceRolls[middle];
                var hand=DiceAward(diceRolls[first].face,diceRolls[first+1].face,gift.face,
                    diceRolls[first+3].face,diceRolls[first+4].face);
                bool bonus=hand.tenths>10;
                for(int i=first;i<first+DicePerGift;i++)
                {
                    diceThrows[i].resolved=true;
                    diceThrows[i].bonus=bonus;
                    SetDieResult(i,hand.gold,hand.cyan);
                    if(i==middle || !diceModels[i]) ShowDiceSender(i);
                }
                int points=hand.points;
                int delta=arena.QueueDiceRun(side==0 ? points : -points,row,diceTickets[first]);
                diceTickets[first]=null;
                var flight=flights[side,ButtonFlights+row];
                string amount=delta.ToString("+0;-0;0",System.Globalization.CultureInfo.InvariantCulture);
                ShowDiceHandBurst(first,flight.Label,amount,hand.tenths,hand.key);
                for(int j=first;j<first+DicePerGift;j++) diceGroups[j].transform.SetAsLastSibling();
#if UNITY_EDITOR
                executed[gift.slot]++;
#endif
            }
            float age=diceThrows[first].scoreAge+dt;
            bool winner=diceThrows[first].bonus;
            ref var lead=ref diceThrows[first];
            lead.finishedAge=arena.DiceRunBusy(side,row) ? 0 : lead.finishedAge+dt;
            float fadeAge=Mathf.Min(age-(winner ? 1.65f : 1f),lead.finishedAge-DiceResultHold);
            float exit=Mathf.SmoothStep(0,1,fadeAge/DiceResultFade);
            AnimateDiceHandBurst(first,age,exit);
            for(int i=first;i<first+DicePerGift;i++)
            {
                diceThrows[i].scoreAge=age;
                diceThrows[i].exit=exit;
                if(fadeAge<DiceResultFade) continue;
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
