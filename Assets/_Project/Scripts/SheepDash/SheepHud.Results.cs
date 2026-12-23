using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class Replay
        {
            public ToyGiftQueue Gifts;
            public System.Collections.Generic.Queue<(string Id, string Name, string Avatar, GiftCategory Category, long Coins)> Credits;
            public int Likes;
            public long Boxes;
            public int Outfit;
        }

        private static Replay pendingReplay;
        private bool replayFromSetup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void CancelReplay() => pendingReplay = null;

        internal static bool HasPendingReplay => pendingReplay != null;
        internal static int SetupOutfit => pendingReplay?.Outfit ?? HunterOrPrey.HunterSettings.SelectedOutfit;

        public void NextRound()
        {
            if (!arena.Round.IsComplete) return;
            int unlocked = arena.Round.Status == RoundStatus.Cleared ? arena.UnlockedOutfit : 0;

            // Keep the pending gifts across setup without retaining the old HUD.
            giftQueue.Dispatched = null;
            pendingReplay = new Replay
            {
                Gifts = giftQueue, Credits = nextRoundCredits,
                Likes = likeRemainder, Boxes = pendingLikeBoxes,
                Outfit = unlocked > 0 ? unlocked : HunterOrPrey.HunterSettings.SelectedOutfit
            };
            SceneManager.LoadScene(HunterOrPrey.HunterStartPageController.SetupScene);
        }

        private void RestoreReplay()
        {
            if (pendingReplay == null) return;
            giftQueue = pendingReplay.Gifts;
            nextRoundCredits = pendingReplay.Credits;
            likeRemainder = pendingReplay.Likes;
            pendingLikeBoxes = pendingReplay.Boxes;
            replayFromSetup = true;
            pendingReplay = null;
        }

        private sealed class ResultBoard
        {
            public GameObject Root;
            public Text Title, Score, Unlock, Outfit;

            public void ShowUnlock(int index)
            {
                Unlock.gameObject.SetActive(index > 0);
                Outfit.gameObject.SetActive(index > 0);
                if (index > 0)
                    Outfit.text = GameLanguage.T(index == 1 ? "Scarlet Dress, Silver Tail" : index == 2 ? "Wolf King of the Night" : "Christmas Noelle");
            }
        }
        private readonly ResultBoard compactResults = new(), rankedResults = new();
        private Text mvpName;
        private readonly Text[] supporterNames = new Text[3], contributions = new Text[3];
        private readonly GameObject[] supporterRows = new GameObject[3];
        private int resultVersion = -1;

        private void UpdateResults(bool visible, SheepRound round)
        {
            if (!visible)
            {
                results.SetActive(false);
                return;
            }

            void FitBoard(ResultBoard active)
            {
                var area = ((RectTransform)results.transform).rect;
                float height = active == rankedResults ? 960f : 680f;
                active.Root.transform.localScale = Vector3.one * Mathf.Min(.74f, Mathf.Min(area.width / 750f, area.height / height));
            }

            if (results.activeSelf && resultVersion == arena.Gifts.Version)
            {
                FitBoard(rankedResults.Root && rankedResults.Root.activeSelf ? rankedResults : compactResults);
                return;
            }
            var leaders = arena.Gifts.OverallTopThree();
            bool ranked = leaders.Length > 0;
            var board = ranked ? rankedResults : compactResults;
            if (!board.Root) BuildRoundPanel(results, board);
            if (compactResults.Root) compactResults.Root.SetActive(!ranked);
            if (rankedResults.Root) rankedResults.Root.SetActive(ranked);
            resultVersion = arena.Gifts.Version;
            results.SetActive(true);
            FitBoard(board);
            bool won = round.Status == RoundStatus.Cleared;
            bool lost = round.Status == RoundStatus.Failed;
            board.Title.text = GameLanguage.T(won ? "VICTORY!" : lost ? "ALL SHEEP LOST!" : "ROUND ENDED");
            board.Score.color = lost ? new Color32(254, 156, 126, 255) : new Color32(255, 245, 216, 255);
            board.Score.text = round.FlockText;
            board.ShowUnlock(won ? arena.UnlockedOutfit : 0);

            if (!ranked) return;
            mvpName.text = leaders[0].Name;
            for (int i = 0; i < supporterRows.Length; i++)
            {
                supporterRows[i].SetActive(i < leaders.Length);
                if (i >= leaders.Length) continue;
                supporterNames[i].text = leaders[i].Name;
                contributions[i].text = leaders[i].Contribution.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " " + GameLanguage.T("coins");
            }
        }

        private RectTransform pauseBoard, pauseProgress;


        private void UpdatePausePanel(bool visible, SheepRound round)
        {
            if (!visible)
            {
                if(pauseSettings) pauseSettings.gameObject.SetActive(false);
                pause.SetActive(false);
                return;
            }

            if (!pauseBoard) BuildRoundPanel(pause);
            pause.SetActive(true);
            pauseBoard.gameObject.SetActive(!pauseSettings || !pauseSettings.gameObject.activeSelf);
            var area = ((RectTransform)pause.transform).rect;
            float scale = Mathf.Min(.765f, Mathf.Min(area.width / 750f, area.height / 680f));
            pauseBoard.localScale = Vector3.one * scale;
            pauseScore.text = round.FlockText;
            float progress = Mathf.Clamp01((float)round.SheepCount / SheepRound.MaxSheep);
            pauseProgress.sizeDelta = new Vector2(432 * progress, 5);
        }

        private void BuildRoundPanel(GameObject panel, ResultBoard summary = null)
        {
            var root = (RectTransform)panel.transform;
            foreach (Transform child in root) child.gameObject.SetActive(false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var scrim = panel.GetComponent<Image>();
            scrim.sprite = null;
            scrim.color = new Color32(19, 13, 29, 105);
            scrim.raycastTarget = true;

            RectTransform Group(Transform parent, string name)
            {
                var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                rect.SetParent(parent, false);
                Place(rect, 0, 0, 1672, 941);
                return rect;
            }

            // PSD positions use the top left of the 1672 x 941 artboard.
            var board = Group(root, panel == pause ? "Round Paused" : "Round Results");
            if (summary != null) summary.Root = board.gameObject;
            board.localScale = Vector3.one * .74f;
            bool paused=panel==pause;
            bool ranked=summary==rankedResults;
            int half=ranked?438:294;
            Color cream=new Color32(255,246,218,255);
            Color amber=new Color32(245,211,137,255);

            Image Shape(string id,float x,float y,float w,float h,Color tint)
            {
                var image=new GameObject(id,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(board,false);
                Place(image.rectTransform,x,y,w,h);
                image.color=tint;
                image.raycastTarget=false;
                return image;
            }
            Text Label(string id,string key,float x,float y,int width,int size,Color color)
            {
                var t=new GameObject(id,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(board,false);
                Place(t.rectTransform,x,y,width,size*1.55f);
                t.alignment=TextAnchor.MiddleCenter;
                t.fontSize=size;
                t.supportRichText=false;
                t.color=color;
                t.raycastTarget=false;
                if(key!=null) GameLanguage.Bind(t,key);
                else GameLanguage.Fit(t);
                return t;
            }
            void ButtonAt(string key,int x,int y,int width,UnityEngine.Events.UnityAction click)
            {
                bool primary=key=="Resume" || key=="Next round";
                if(primary) HunterOrPrey.HunterStartPageController.Brush(board,x-12,y,391);
                var face=Shape(key,x,y,width,72,new Color32(52,87,69,primary?(byte)0:(byte)72));
                if(!primary) HunterOrPrey.HunterStartPageController.MetalRule(board,x,y-36,width-24);
                face.raycastTarget=true;
                var b=face.gameObject.AddComponent<Button>();
                b.targetGraphic=face;
                b.onClick.AddListener(click);
                var t=Label("Caption",key,0,0,width-16,36,cream);
                t.rectTransform.SetParent(face.transform,false);
            }
            Shape("Pine",0,0,690,half*2,new Color32(5,28,26,238));
            HunterOrPrey.HunterStartPageController.Frame(board,690,half*2);
            var title=Label("Title",paused?"Paused":null,0,half-68,620,54,amber);
            Label("Flock","Sheep at home",0,half-146,590,30,cream);
            var amount=Label("Final flock",null,0,half-204,560,62,cream);
            if(paused)
            {
                pauseBoard=board;
                pauseScore=amount;
                Shape("Track",0,15,432,5,new Color(1,1,1,.25f));
                pauseProgress=Shape("Progress",-216,15,432,5,amber).rectTransform;
                pauseProgress.pivot=new Vector2(0,.5f);
                ButtonAt("Resume",0,-84,600,Resume);
                ButtonAt("Settings",-155,-180,290,OpenPauseSettings);
                ButtonAt("End Round",155,-180,290,RequestEnd);
                return;
            }
            summary.Title=title;
            summary.Score=amount;
            int rewardY=ranked ? -182 : -12;
            summary.Unlock=Label("Unlock","New outfit unlocked!",0,rewardY+19,580,26,amber);
            summary.Outfit=Label("Outfit",null,0,rewardY-18,580,32,cream);
            summary.ShowUnlock(0);
            if(ranked)
            {
                Label("Supporters","Top supporters",0,148,590,32,amber);
                mvpName=Label("Leader",null,0,92,580,42,cream);
                for(int i=0;i<3;i++)
                {
                    var row=Group(board,"Rank "+(i+1));
                    supporterRows[i]=row.gameObject;
                    int y=21-63*i;
                    var rank=Label("Rank",null,-268,y,46,32,amber);
                    rank.text=(i+1).ToString();
                    supporterNames[i]=Label("Viewer",null,-98,y,270,32,cream);
                    contributions[i]=Label("Contribution",null,170,y,245,28,cream);
                    foreach(var t in new[]{rank,supporterNames[i],contributions[i]}) t.transform.SetParent(row,false);
                }
            }
            ButtonAt("Next round",0,178-half,580,NextRound);
            ButtonAt("Main menu",0,84-half,580,()=>SceneManager.LoadScene("HunterStartPage"));
        }
    }
}
