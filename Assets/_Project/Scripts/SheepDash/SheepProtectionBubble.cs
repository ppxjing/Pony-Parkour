using System;

namespace ToyDash
{
    internal sealed class SheepProtectionBubble
    {
        internal const int FlightThreshold = 20;
        internal const float ComboWindow = 3f;
        internal const float ProtectionDuration = 8f;
        internal const float FlightDuration = 5f;

        internal float ProtectionSeconds { get; private set; }
        internal float FlightSeconds { get; private set; }
        internal int Combo { get; private set; }
        private float comboSeconds;
        private bool flightTriggered;

        internal void AddGift()
        {
            ProtectionSeconds = ProtectionDuration;
            comboSeconds = ComboWindow;
            if (Combo < int.MaxValue) Combo++;
            if (!flightTriggered && Combo >= FlightThreshold)
            {
                flightTriggered = true;
                FlightSeconds = FlightDuration;
            }
        }

        internal void Tick(float seconds)
        {
            ProtectionSeconds = Math.Max(0f, ProtectionSeconds - seconds);
            FlightSeconds = Math.Max(0f, FlightSeconds - seconds);
            comboSeconds = Math.Max(0f, comboSeconds - seconds);
            if (comboSeconds > 0f) return;
            Combo = 0;
            flightTriggered = false;
        }

        internal void Reset()
        {
            comboSeconds = ProtectionSeconds = FlightSeconds = 0f;
            Combo = 0;
            flightTriggered = false;
        }
    }
}

