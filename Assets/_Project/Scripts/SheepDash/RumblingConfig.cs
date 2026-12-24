namespace ToyDash
{
    internal static class RumblingConfig
    {
        internal const string Model = "ToyDash/March/StoneSentinel";
        internal const int Columns = 18, Rows = 6;
        internal const float Height = 32, SourceHeight = 2.4f;
        // Half the original 560.1 m / 24 s. Two synchronized steps separate ranks.
        internal const float Speed = 560.1f / 48f, StepSeconds = 1.5f;
        internal const float RowGap = 2 * Speed * StepSeconds, ExitSpacing = 1.47f;
        internal const float Regrowth = 4, ApproachTrim = .32f;
        internal const float SideCut = .43f, FaceCut = .70f, ReturnLead = .8f;
        internal const float DustRange = 55, ContactRadius = 5, FootRadius = 2.8f, RecoilCooldown = .65f;
        internal const float StepJitter = .29f;
        internal const float WaveSeconds = .9f, WaveHeight = 1.65f, WaveHalfWidth = .85f;
        // Reach the far corner between steps even when neighbouring giants land out of sync.
        internal static float WaveReach(float spacing)
        {
            float across = spacing*.5f + FootRadius;
            float along = Speed*(StepSeconds*.5f + StepJitter);
            return UnityEngine.Mathf.Sqrt(across*across + along*along) + WaveHalfWidth;
        }
        internal const int WhiteSurvivors = 20;
        internal const int Hits = Rows*2, PulsesPerHit = 5, MinLoss = 2500, MaxLoss = 3200;
        internal const float PulseSeconds = StepSeconds/PulsesPerHit;
        internal const float LaunchRiseSpeed = 23, LaunchSpeed = 5, PeakHeight = 16;
    }
}
