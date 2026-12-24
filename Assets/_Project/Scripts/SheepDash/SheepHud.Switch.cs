using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Text phaseName, phaseTime, phaseReminder;
        private HunterHudView clockView;
        private RectTransform hand;
        // Visual lead time only. The round's shorter switch window also gates gameplay.
        private const int PhaseReminderSeconds = 10;
        private Vector3 dialScale, reminderScale;
        private float reminderY;
        private Color reminderColor;
        private int lastPhaseSecond = int.MinValue;
        private Font lastPhaseFont;

        private void BindPhaseClock(HunterHudView view)
        {
            clockView=view;
            hand=view.clockHand;
            dialScale=view.clock.localScale;
            phaseName=view.phaseName;
            phaseTime=view.phaseTime;
            phaseReminder=view.phaseReminder;
            reminderScale=phaseReminder.rectTransform.localScale;
            reminderY=phaseReminder.rectTransform.anchoredPosition.y;
            reminderColor=phaseReminder.color;
            lastPhaseSecond=int.MinValue;
        }

        private void DrawPhaseReminder(SheepRound round, bool day)
        {
            float remaining=round.PhaseRemaining;
            int left=Mathf.CeilToInt(remaining);
            int key=day ? left : -left-1;
            bool urgent=left>0 && left<=PhaseReminderSeconds;
            if (urgent)
            {
                // Peak on each new second and freeze with the phase clock.
                float pulse=.5f+.5f*Mathf.Cos(2*Mathf.PI*remaining);
                phaseReminder.rectTransform.localScale=reminderScale*Mathf.Lerp(1.18f,1.45f,pulse);
                phaseReminder.color=Color.Lerp(new Color32(242,36,40,235),new Color32(255,82,72,255),pulse);
            }
            if (key==lastPhaseSecond && lastPhaseFont==GameLanguage.Font) return;
            lastPhaseFont=GameLanguage.Font;
            if (key!=lastPhaseSecond) phaseTime.text=$"{left/60:00}:{left%60:00}";
            lastPhaseSecond=key;
            // Clear the progress bar above tall glyphs, keeping any horizontal gift offset.
            var position=phaseReminder.rectTransform.anchoredPosition;
            position.y=urgent ? reminderY-10f : reminderY;
            phaseReminder.rectTransform.anchoredPosition=position;
            string value=$"<size=78>{left}</size>";
            if (!urgent)
            {
                phaseReminder.rectTransform.localScale=reminderScale;
                phaseReminder.color=reminderColor;
                value=$"<color=#FFD66C>{value}</color>";
            }
            phaseReminder.text=string.Format(GameLanguage.T(day ? "Night in {0}s" : "Day in {0}s"),value);
        }

        private void DrawPhaseClock(SheepRound round)
        {
            bool day=round.Side==Polarity.Catch;
            clockView.SetDialSide(day);
            phaseName.color=day ? new Color32(255,245,212,255) : new Color32(205,229,255,255);
            phaseName.text=GameLanguage.T(day ? "Day" : "Night");
            bool running=!round.DayClockStopped;
            phaseTime.enabled=phaseReminder.enabled=running;
            if(running) DrawPhaseReminder(round,day);
            float elapsed=1f-round.PhaseRemaining/SheepRound.PhaseSeconds;
            // Clockwise: dawn at six, dusk at twelve. The round also drives gift resets.
            hand.localRotation=Quaternion.Euler(0,0,(day?180f:0f)-180f*elapsed);
        }
    }
}
