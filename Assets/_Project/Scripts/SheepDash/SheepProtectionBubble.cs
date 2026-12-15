namespace ToyDash
{
    internal static class SheepProtectionBubble
    {
        internal const int OceanThreshold = 10;

        internal static float FlightDuration(int count) => count switch
        {
            >= OceanThreshold => 10f,
            > 0 => 4f,
            _ => 0f
        };
    }
}
