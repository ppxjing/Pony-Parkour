$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../Assets/_Project/Scripts/SheepDash/SheepRound.cs')
Add-Type -TypeDefinition ($source + @'

namespace ToyDash
{
    public static class WolfReliefCheck
    {
        public static void Run()
        {
            foreach (GameDifficulty mode in Enum.GetValues(typeof(GameDifficulty)))
            {
                var r = new SheepRound();
                r.TryStart(0, mode);
                r.EnterPhase(Polarity.Chase);
                float baseline = r.PursuitScale;
                void Expect(int limit, float factor)
                {
                    if (r.CloseWolfLimit != limit || Math.Abs(r.PursuitScale - baseline * factor) > .0001f)
                        throw new Exception($"{mode}: expected {limit} wolves at {factor}");
                }
                for (int i = 0; i < 8; i++)
                    if (!r.TryTakeHit()) throw new Exception("Early wave cap");
                if (r.TryTakeHit()) throw new Exception("Missing wave cap");
                Expect(8, 1);
                r.Tick(7);
                r.TryTakeHit();
                Expect(8, 1);
                r.Tick(r.WaveInterval);
                r.TryTakeHit();
                Expect(6, .95f);
                for (int i = 0; i < 2; i++)
                {
                    r.Tick(r.WaveInterval);
                    r.TryTakeHit();
                    Expect(4, .9f);
                }
                r.SetPaused(true);
                r.Tick(30);
                r.SetPaused(false);
                r.Tick(9);
                Expect(4, .9f);
                r.Tick(1);
                Expect(6, .95f);
                r.Tick(10);
                Expect(8, 1);
                r.TryTakeHit();
                r.Tick(r.WaveInterval);
                r.TryTakeHit();
                Expect(6, .95f);
                r.EnterPhase(Polarity.Catch);
                r.EnterPhase(Polarity.Chase);
                r.TryTakeHit();
                Expect(8, 1);
            }
        }
    }
}
'@)
[ToyDash.WolfReliefCheck]::Run()
Write-Output 'Wolf relief checks passed for all three difficulties.'
