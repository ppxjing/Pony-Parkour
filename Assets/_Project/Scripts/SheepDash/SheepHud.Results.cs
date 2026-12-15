using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Text roundTitle, outcome, finalScore, winRate, mvpName;
        private readonly Text[] supporterNames = new Text[3], contributions = new Text[3];
        private readonly GameObject[] supporterRows = new GameObject[3];
        private GameObject mvpDetails;
        private int resultVersion = -1;

        private void UpdateResults(bool visible, SheepRound round)
        {
            if (!visible)
            {
                results.SetActive(false);
                return;
            }

            if (!roundTitle) BuildRoundPanel(results);
            if (results.activeSelf && resultVersion == arena.Gifts.Version) return;
            resultVersion = arena.Gifts.Version;
            results.SetActive(true);
            bool won = round.Status == RoundStatus.Cleared;
            bool lost = round.Status == RoundStatus.Failed;
            roundTitle.text = won ? "MISSION COMPLETE!" : lost ? "ALL SHEEP LOST!" : "ROUND ENDED";
            outcome.text = won ? $"All {SheepRound.MaxSheep} sheep are home!" :
                lost ? "Lifetime ranch job unlocked!" : "Sheep at the ranch";
            finalScore.text = round.FlockText;
            double rate = 100d * round.Wins / round.FinishedRounds;
            winRate.text = $"Session Win Rate   {round.Wins} / {round.FinishedRounds}   ({rate:0.#}%)";

            var leaders = arena.Gifts.OverallTopThree();
            mvpDetails.SetActive(leaders.Length > 0);
            mvpName.text = leaders.Length > 0 ? leaders[0].Name : "No supporters";
            Place(mvpName.rectTransform, leaders.Length > 0 ? 55 : -6, leaders.Length > 0 ? 96 : 75, 306, 59);
            for (int i = 0; i < supporterRows.Length; i++)
            {
                supporterRows[i].SetActive(i < leaders.Length);
                if (i >= leaders.Length) continue;
                supporterNames[i].text = leaders[i].Name;
                contributions[i].text = leaders[i].Contribution.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " coins";
            }
        }

        private RectTransform pauseBoard, pauseProgress;
        private Sprite progressSprite;

        private void UpdatePausePanel(bool visible, SheepRound round)
        {
            if (!visible)
            {
                pause.SetActive(false);
                return;
            }

            if (!pauseBoard) BuildRoundPanel(pause);
            pause.SetActive(true);
            var area = ((RectTransform)pause.transform).rect;
            float scale = Mathf.Min(.765f, Mathf.Min(area.width / 750f, area.height / 680f));
            pauseBoard.localScale = Vector3.one * scale;
            pauseScore.text = round.FlockText;
            float progress = Mathf.Clamp01((float)round.SheepCount / SheepRound.MaxSheep);
            pauseProgress.sizeDelta = new Vector2(432 * progress, 16);
        }

        private void BuildRoundPanel(GameObject panel)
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
            board.localScale = Vector3.one * .74f;
            RawImage Art(string name, int x, int y, Transform parent = null)
            {
                var texture = Resources.Load<Texture2D>("RoundResults/" + name);
                var image = Artwork(parent ? parent : board, texture, name);
                Place(image.rectTransform, x + texture.width * .5f - 836, 470.5f - y - texture.height * .5f,
                    texture.width, texture.height);
                return image;
            }

            Text Label(string name, float x, float y, int w, int h, int size, Transform parent = null)
            {
                var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(parent ? parent : board, false);
                Place(text.rectTransform, x - 836, 470.5f - y, w, h);
                text.font = result.font;
                text.fontStyle = FontStyle.BoldAndItalic;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = new Color32(4, 35, 40, 255);
                text.supportRichText = false;
                text.raycastTarget = false;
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

            if (panel == pause)
            {
                pauseBoard = board;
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
                Art("Paused_label", 636, 221);
                Art("Trophy", 607, 340);
                Label("Flock", 900, 344, 358, 40, 30).text = "SHEEP AT HOME";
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
                Art("Separator_297", 560, 504);
                ActionButton("Next_round", 542, 535, 676, 547, Resume, "Resume");
                ActionButton("Main_menu", 668, 648, 706, 651, RequestEnd, "End_round");
                return;
            }

            Art("Cream_fill_82pct", 494, 111);
            Art("Opaque_border", 494, 111);
            Art("Header_plate", 586, 65);
            Art("Happy_sheep", 495, 16);
            Art("Evil_sheep", 1041, 12);
            roundTitle = Label("Title", 839, 119, 393, 64, 50);
            Art("Trophy", 596, 188);
            outcome = Label("Outcome", 897, 195, 422, 33, 27);
            finalScore = Label("Final flock", 896, 232, 364, 69, 57);
            Art("Separator_297", 557, 297);
            Art("MVP_card", 592, 336);
            Art("MVP_badge", 714, 306);
            Art("MVP_title", 762, 310);
            mvpDetails = Group(board, "MVP details").gameObject;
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
            winRate = Label("Session win rate", 896, 278, 366, 30, 23);
        }
    }
}
