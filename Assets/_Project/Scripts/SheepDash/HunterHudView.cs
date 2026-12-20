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
            flockTarget.text = "/ " + SheepRound.MaxSheep;
            phaseName.text=GameLanguage.T("Day");
            phaseReminder.text=string.Format(GameLanguage.T("Night in {0}s"),SheepRound.PhaseSeconds);
            GameLanguage.Fit(phaseName);
            GameLanguage.Fit(phaseTime);
            GameLanguage.Fit(phaseReminder);
        }

        // Keep the Chinese prefab preview independent of the runtime translation keys.
        internal void PrepareCaptions()
        {
            countTitle.text="CAUGHT";
            addedTitle.text="Sheep Added";
            removedTitle.text="Sheep Removed";
            commentCommand.text="Comment add";
            commentEffect.text="to add sheep or wolves";
            likeTitle.text="Likes";
        }

        public RectTransform clock, clockHand, leftReceipts;
        public Text phaseName, phaseTime, phaseReminder;
        public Text addedTitle, removedTitle, commentCommand, commentEffect, likeTitle;
        public Text count, flockTarget, countTitle, likes;
        public RawImage plate, shepherdess, sheep, pinLight;
        public RectTransform pin, pursuit;
        public RectTransform likePanel, likeFill, bar;
        public PkGradient gradient;
        public Text[] totals, modes;
        public RawImage[] faces;
        public SheepHud.RankRow[] rows;
        public SheepHud.Receipt[] receipts;
    }
}
