using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Text phaseName, phaseTime, phaseReminder;
        private RectTransform hand;
        private Vector3 dialScale;
        private int lastPhaseSecond = int.MinValue, lastPulse = -1;
        private Font lastPhaseFont;

        private void BindPhaseClock(HunterHudView view)
        {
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
            string value=left.ToString();
            if (urgent)
            {
                var tint=Color.Lerp(new Color32(255,44,48,255),new Color32(255,106,97,255),pulse/8f);
                value=$"<color=#{ColorUtility.ToHtmlStringRGB(tint)}><size={82+3*pulse}>{value}</size></color>";
            }
            phaseReminder.text=string.Format(GameLanguage.T(day ? "Night in {0}s" : "Day in {0}s"),value);
        }

        private void DrawPhaseClock(SheepRound round)
        {
            bool day=round.Side==Polarity.Catch;
            phaseName.color=day ? new Color32(255,212,103,255) : new Color32(172,204,255,255);
            phaseName.text=GameLanguage.T(day ? "Day" : "Night");
            DrawPhaseReminder(round,day);
            float fraction=round.PhaseRemaining/SheepRound.PhaseSeconds;
            hand.localRotation=Quaternion.Euler(0,0,90*(fraction-(day?0:1)));
        }
    }
}
