namespace ToyDash
{
    // Each dispatched batch owns its full flight, even if the shell pops on impact.
    internal static class SheepProtectionBubble
    {
        internal const int OceanThreshold = 10;

        internal static float FlightDuration(int count) => count switch
        {
            >= ToyGiftQueue.MaxBubbleCombo => 10f,
            >= OceanThreshold => 5f,
            > 0 => 4f,
            _ => 0f
        };
    }
}
