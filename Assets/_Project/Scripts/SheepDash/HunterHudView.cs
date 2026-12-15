using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // Serialized references let designers rename or reorder artwork without breaking bindings.
    public sealed class HunterHudView : MonoBehaviour
    {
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
