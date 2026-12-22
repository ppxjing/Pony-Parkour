using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Text phaseName, phaseTime, phaseReminder;
        private HunterHudView clockView;
        private RectTransform hand;
        private Vector3 dialScale;
        private int lastPhaseSecond = int.MinValue, lastPulse = -1;
        private Font lastPhaseFont;

        private void BindPhaseClock(HunterHudView view)
        {
            clockView=view;
            hand=view.clockHand;
            dialScale=view.clock.localScale;
            phaseName=view.phaseName;
            phaseTime=view.phaseTime;
            phaseReminder=view.phaseReminder;
        }

        private void DrawPhaseReminder(SheepRound round, bool day)
        {
            int left=Mathf.CeilToInt(round.PhaseRemaining);
            int key=day ? left : -left-1;
            // The same three-second warning drives natural and gifted transitions.
            bool urgent=round.SwitchRemaining>0;
            int pulse=urgent ? Mathf.RoundToInt(4+4*Mathf.Cos(2*Mathf.PI*round.SwitchRemaining)) : -1;
            if (key==lastPhaseSecond && pulse==lastPulse && lastPhaseFont==GameLanguage.Font) return;
            lastPhaseFont=GameLanguage.Font;
            if (key!=lastPhaseSecond) phaseTime.text=$"{left/60:00}:{left%60:00}";
            lastPhaseSecond=key;
            lastPulse=pulse;
            string value=$"<color=#FFD66C><size=78>{left}</size></color>";
            if (urgent)
            {
                var tint=Color.Lerp(new Color32(255,44,48,255),new Color32(255,106,97,255),pulse/8f);
                value=$"<color=#{ColorUtility.ToHtmlStringRGB(tint)}><size={82+3*pulse}>{left}</size></color>";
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
