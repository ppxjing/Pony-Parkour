using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private sealed class ResultBoard
        {
            public GameObject Root;
            public Text Title, Score;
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
            board.Score.color = lost ? new Color32(165, 46, 45, 255) : new Color32(4, 35, 40, 255);
            board.Score.text = round.FlockText;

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
        private Sprite progressSprite;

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
            pauseProgress.sizeDelta = new Vector2(432 * progress, 16);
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
            RawImage Art(string name, int x, int y, Transform parent = null)
            {
                var texture = Resources.Load<Texture2D>("RoundResults/" + name);
                var image = Artwork(parent ? parent : board, texture, name);
                Place(image.rectTransform, x + texture.width * .5f - 836, 470.5f - y - texture.height * .5f,
                    texture.width, texture.height);
                string key = name switch {
                    "Next_round_label"=>"Next round", "Main_menu_label"=>"Main menu",
                    "End_round_label"=>"End Round", "Resume_label"=>"Resume", "Paused_label"=>"Paused",
                    "MVP_subtitle"=>"Top supporters", "List_heading"=>"Top supporters", _=>null };
                if(key!=null && (!GameLanguage.English || panel==pause))
                {
                    image.enabled=false;
                    GameLanguage.Plate(image.transform,key,0,0,texture.width,texture.height+8,Mathf.RoundToInt(texture.height*.83f),Color.clear);
                }
                return image;
            }

            Text Label(string name, float x, float y, int w, int h, int size, Transform parent = null)
            {
                var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(parent ? parent : board, false);
                Place(text.rectTransform, x - 836, 470.5f - y, w, h);
                text.font = GameLanguage.English ? result.font : GameLanguage.Font;
                text.fontStyle = FontStyle.BoldAndItalic;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = new Color32(4, 35, 40, 255);
                text.supportRichText = false;
                text.raycastTarget = false;
                if (!GameLanguage.English) GameLanguage.Fit(text);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = text.fontSize = size;
                return text;
            }

            void ActionButton(string id, int x, int y, int labelX, int labelY, UnityEngine.Events.UnityAction action,
                string caption = null)
            {
                var face = Art(id + "_button", x, y);
                face.raycastTarget = true;
                var button = face.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                button.onClick.AddListener(action);
                Art((caption ?? id) + "_label", labelX, labelY);
            }

            if (panel == pause || summary == compactResults)
            {
                // Keep the original corners and remove 308 pixels from the middle.
                void ShortPanel(string id)
                {
                    var top = Art(id, 495, 242);
                    var bottom = Art(id, 495, 492);
                    const float slice = 250f / 808f;
                    top.uvRect = new Rect(0, 1 - slice, 1, slice);
                    bottom.uvRect = new Rect(0, 0, 1, slice);
                    Place(top.rectTransform, 0, 103.5f, 682, 250);
                    Place(bottom.rectTransform, 0, -146.5f, 682, 250);
                }

                // The source border ends partway through the lower outline.
                Art("Panel_foot", 495, 738);
                ShortPanel("Cream_fill_82pct");
                ShortPanel("Opaque_border");
                Art("Header_plate", 589, 196);
                Art("Happy_sheep", 493, 142);
                Art("Evil_sheep", 1048, 140);
                Art("Trophy", 607, 340);
                Art("Separator_297", 560, 504);
                if (summary == compactResults)
                {
                    summary.Title = Label("Title", 842, 250, 393, 64, 52);
                    summary.Score = Label("Final flock", 900, 405, 370, 108, 82);
                    ActionButton("Next_round", 542, 535, 588, 548, NextRound);
                    ActionButton("Main_menu", 668, 648, 694, 654, () => SceneManager.LoadScene("HunterStartPage"));
                    return;
                }
                pauseBoard = board;
                Art("Paused_label", 636, 221);
                GameLanguage.Bind(Label("Flock", 900, 344, 358, 40, 30), "SHEEP AT HOME");
                pauseScore = Label("Paused flock", 900, 406, 358, 78, 66);
                Art("Progress_track", 616, 455);
                // Slice the caps so a short fill does not squash the rounded ends.
                var fill = new GameObject("Progress fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                fill.transform.SetParent(board, false);
                var texture = RoundTexture("Progress_fill");
                progressSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, new Vector4(8, 0, 8, 0));
                fill.sprite = progressSprite;
                fill.type = Image.Type.Sliced;
                fill.raycastTarget = false;
                pauseProgress = fill.rectTransform;
                pauseProgress.pivot = new Vector2(0, .5f);
                pauseProgress.anchoredPosition = new Vector2(-216, 3.5f);
                ActionButton("Next_round", 542, 535, 676, 547, Resume, "Resume");
                void Secondary(string key, int x, UnityEngine.Events.UnityAction click)
                {
                    var face=Art("Main_menu_button",x,648);
                    face.rectTransform.sizeDelta=new Vector2(278,face.rectTransform.sizeDelta.y);
                    face.raycastTarget=true;
                    var button=face.gameObject.AddComponent<Button>();
                    button.targetGraphic=face;
                    button.onClick.AddListener(click);
                    GameLanguage.Plate(face.transform,key,0,5,248,51,36,Color.clear);
                }
                Secondary("Settings",514,OpenPauseSettings);
                Secondary("End Round",822,RequestEnd);
                return;
            }

            Art("Cream_fill_82pct", 494, 111);
            Art("Opaque_border", 494, 111);
            Art("Header_plate", 586, 65);
            Art("Happy_sheep", 495, 16);
            Art("Evil_sheep", 1041, 12);
            summary.Title = Label("Title", 839, 119, 393, 64, 50);
            Art("Trophy", 596, 188);
            summary.Score = Label("Final flock", 896, 232, 364, 96, 72);
            Art("Separator_297", 557, 297);
            Art("MVP_card", 592, 336);
            Art("MVP_badge", 714, 306);
            Art("MVP_title", 762, 310);
            var mvpDetails = Group(board, "MVP details").gameObject;
            Art("MVP_avatar_ring", 643, 349, mvpDetails.transform);
            Art("MVP_avatar", 648, 359, mvpDetails.transform);
            Art("MVP_subtitle_plate", 771, 408, mvpDetails.transform);
            Art("MVP_subtitle", 777, 409, mvpDetails.transform);
            mvpName = Label("MVP name", 891, 375, 306, 59, 48);
            Art("Separator_297", 557, 473);
            Art("List_caption", 688, 479);
            Art("List_heading", 708, 481);
            for (int i = 0; i < 3; i++)
            {
                int y = 522 + 66 * i;
                Art("Row_1", 546, y);
                Art("Rank_badge_1", 553, y + 5);
                Art("Rank_" + (i + 1), 556, y + 8);
                var row = Group(board, "Supporter " + (i + 1));
                supporterRows[i] = row.gameObject;
                Art("Avatar_ring_1", 623, y + 2, row);
                Art(i == 1 ? "Avatar_2" : "Avatar_1", 627, y + 8, row);
                supporterNames[i] = Label("Name", 804, y + 28, 248, 46, 33, row);
                Art("Coins_chip_1", 944, y + 10, row);
                contributions[i] = Label("Contribution", 1028, y + 29, 157, 36, 25, row);
            }
            ActionButton("Next_round", 541, 734, 587, 747, NextRound);
            ActionButton("Main_menu", 669, 830, 695, 836, () => SceneManager.LoadScene("HunterStartPage"));
        }
    }
}
