using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // Serialized references let designers rename or reorder artwork without breaking bindings.
    public sealed class HunterHudView : MonoBehaviour
    {
        public void ConfigureFlockGoal()
        {
            count.text = SheepRound.StartingSheep.ToString();
            ((RectTransform)count.transform.parent).anchoredPosition = new Vector2(0,370);
            foreach (var label in plate.GetComponentsInChildren<Text>(true))
                if (label.name == "Flock target") label.text = "/ " + SheepRound.MaxSheep;
        }

        public Text count, countTitle, likes;
        public RawImage plate, shepherdess, sheep, pinLight;
        public RectTransform pin, pursuit;
        public RectTransform likePanel, likeFill, bar;
        public PkGradient gradient;
        public Text[] totals, modes;
        public RawImage[] faces;
        public RectTransform[] buttons;
        public SheepHud.RankRow[] rows;
        public SheepHud.Receipt[] receipts;
    }
}
