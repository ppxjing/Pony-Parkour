using System;

namespace ToyDash
{
    internal sealed partial class LiveMetrics
    {
        private int countdownAttempt;
        private bool atGoal, countdownVisible;
        private double CountdownNow => probe ? Math.Max(contextAt, sample) : Now;

        private string CountdownStage(SheepRound r)
        {
            if (r.Status == RoundStatus.Paused) return "paused";
            if (!atGoal) return countdownAttempt == 0 ? "normal" : "recovery";
            return countdownVisible ? "visible" : "held";
        }

        private void BeginCountdownTracking(double now)
        {
            countdownVisible = false;
            atGoal = currentRound.SettlementRemaining > 0;
            countdownAttempt = atGoal ? 1 : 0;
            currentRound.SheepCountChanged += GoalChanged;
            currentRound.SettlementRestarted += ClockRestarted;
            if (atGoal) CountdownEvent("observed", now);
        }

        private void DetachCountdown()
        {
            if (currentRound == null) return;
            currentRound.SheepCountChanged -= GoalChanged;
            currentRound.SettlementRestarted -= ClockRestarted;
        }

        // Observe score changes synchronously so a drop and re-entry in one frame survive.
        private void GoalChanged(SheepRound round)
        {
            bool reached = round.SettlementRemaining > 0;
            if (reached == atGoal) return;
            double now = CountdownNow;
            atGoal = reached;
            countdownVisible = false;
            if (reached) countdownAttempt++;
            ObserveContext(now);
            CountdownEvent(reached ? "reach" : "drop", now);
        }

        internal void CountdownHud(SheepRound round, bool visible, double now)
        {
            if (!playing || round != currentRound || !atGoal || countdownVisible == visible) return;
            countdownVisible = visible;
            ObserveContext(now);
            CountdownEvent(visible ? "show" : "hide", now);
        }

        private void ClockRestarted(float previous, int? paidSlot)
        {
            if (atGoal) CountdownEvent("reset", CountdownNow, previous, paidSlot);
        }

        private void EndCountdownTracking(double now, string result)
        {
            DetachCountdown();
            if (atGoal) CountdownEvent(result == "Cleared" ? "clear" : "stop", now);
        }

        private void CountdownEvent(string action, double now, float? previous = null, int? paidSlot = null)
        {
            AddAnalysis(new {
                metric = "goal_clock", action, attempt = countdownAttempt,
                round_s = Math.Max(0, now - roundStart), sheep = currentRound.SheepCount,
                goal = SheepRound.MaxSheep, remaining_s = currentRound.SettlementRemaining,
                previous_s = previous, visible = countdownVisible,
                gift_name = paidSlot.HasValue ? GiftName(paidSlot.Value) : null
            });
        }
    }
}
