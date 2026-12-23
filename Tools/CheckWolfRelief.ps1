$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../Assets/_Project/Scripts/SheepDash/SheepRound.cs')
$balance = Get-Content -Raw (Join-Path $PSScriptRoot '../Assets/_Project/Scripts/SheepDash/GameBalance.cs')
Add-Type -TypeDefinition ($source + $balance + @'

namespace ToyDash
{
    public static class WolfReliefCheck
    {
        public static void Run()
        {
            foreach (GameDifficulty mode in Enum.GetValues(typeof(GameDifficulty)))
            {
                if (SheepRound.DefaultGoalFor(mode) != new[] { 3000, 5000, 8000 }[(int)mode])
                    throw new Exception("Default goal "+mode);
                var clock = new SheepRound();
                clock.TryStart(0,mode);
                if (!clock.TimedNight) throw new Exception("Night default "+mode);
                clock.SetTimedNight(false);
                clock.Tick(SheepRound.PhaseSeconds+1);
                if (clock.Side != (mode == GameDifficulty.Easy ? Polarity.Catch : Polarity.Chase))
                    throw new Exception("Night toggle "+mode);
                clock.SetPaused(true);
                clock.ChangeDifficulty(GameDifficulty.Normal);
                if (!clock.TimedNight) throw new Exception("Paused night switch");
                var expected = mode switch
                {
                    GameDifficulty.Easy => new[] { (400,60,2), (300,100,4), (200,140,6) },
                    GameDifficulty.Normal => new[] { (280,100,4), (200,150,8), (120,200,14) },
                    _ => new[] { (210,110,8), (150,150,12), (90,210,18) }
                };
                foreach (int goal in new[] { 3000, 5000, 20000 })
                {
                    SheepRound.SetGoal(goal);
                    var game = new SheepRound();
                    game.TryStart(0, mode);
                    game.EnterPhase(Polarity.Chase);
                    var prev = expected[0];
                    for (int n=0; n<=goal+1; n++)
                    {
                        game.ApplyVacuumScore(n-game.Score);
                        var now = (game.NightWhiteTarget, game.ChaseCapacity, game.CloseWolfLimit);
                        int anchor = n<=10 ? 0 : n==goal/2 ? 1 : n>=goal ? 2 : -1;
                        if ((anchor>=0 && now!=expected[anchor]) || now.Item1>prev.Item1 ||
                            now.Item2<prev.Item2 || now.Item3<prev.Item3)
                            throw new Exception($"{mode} {n}/{goal}: {now}");
                        prev = now;
                    }
                    game.ReserveDarkSheep(3);
                    game.ClearDarkSheep(5);
                    game.ApplyVacuumScore(goal/2-game.Score);
                    if (game.ChaseCapacity != expected[1].Item2-8) throw new Exception("Lost reservations");
                    game.Tick(1.5f);
                    if (game.ChaseCapacity != expected[1].Item2-3) throw new Exception("Respawn");
                    game.SetPaused(true);
                    game.ChangeDifficulty(GameDifficulty.Easy);
                    if (game.ChaseCapacity!=97 || game.CloseWolfLimit!=4 || game.NightWhiteTarget!=300)
                        throw new Exception("Paused difficulty change");
                    game.SetPaused(false);
                    game.EnterPhase(Polarity.Catch);
                    game.EnterPhase(Polarity.Chase);
                    if (game.ChaseCapacity!=100) throw new Exception("New night");
                }
                SheepRound.SetGoal(SheepRound.DefaultGoal);
                var r = new SheepRound();
                r.TryStart(0, mode);
                r.EnterPhase(Polarity.Chase);
                float baseline = r.PursuitScale;
                if (mode == GameDifficulty.Hard && Math.Abs(baseline - .95f) > .0001f)
                    throw new Exception("Hard pursuit speed");
                int[] spawns = mode switch
                {
                    GameDifficulty.Easy => new[] { 300, 800, 1300 },
                    GameDifficulty.Normal => new[] { 200, 700, 1200, 1700 },
                    _ => new[] { 100, 600, 1100, 1600, 2100 }
                };
                void CheckLargeWolves(int score, int quota)
                {
                    r.ApplyVacuumScore(score - r.Score);
                    if (r.LargeWolfTarget != quota)
                        throw new Exception($"{mode} at {score}: expected {quota} large wolves, got {r.LargeWolfTarget}");
                }
                for (int i = 0; i < spawns.Length; i++)
                {
                    CheckLargeWolves(spawns[i] - 1, i);
                    CheckLargeWolves(spawns[i], i + 1);
                }
                CheckLargeWolves(20000, spawns.Length);
                for (int i = spawns.Length - 1; i >= 0; i--)
                    CheckLargeWolves(spawns[i] - 1, i);
                CheckLargeWolves(spawns[0], 1);
                r.EnterPhase(Polarity.Catch);
                if (r.LargeWolfTarget != 0) throw new Exception("Daytime large wolf");
                r.EnterPhase(Polarity.Chase);
                r.ApplyVacuumScore(SheepRound.StartingSheep - r.Score);
                void Expect(int level)
                {
                    int limit = Math.Max(1, expected[0].Item3 - 2 * level);
                    float factor = 1f - .05f * level;
                    if (r.CloseWolfLimit != limit || Math.Abs(r.PursuitScale - baseline * factor) > .0001f)
                        throw new Exception($"{mode}: expected {limit} wolves at {factor}");
                }
                for (int i = 0; i < 8; i++)
                    if (!r.TryTakeHit()) throw new Exception("Early wave cap");
                if (r.TryTakeHit()) throw new Exception("Missing wave cap");
                Expect(0);
                r.Tick(7);
                r.TryTakeHit();
                Expect(0);
                r.Tick(r.WaveInterval);
                r.TryTakeHit();
                Expect(1);
                for (int i = 0; i < 2; i++)
                {
                    r.Tick(r.WaveInterval);
                    r.TryTakeHit();
                    Expect(2);
                }
                r.SetPaused(true);
                r.Tick(30);
                r.SetPaused(false);
                r.Tick(9);
                Expect(2);
                r.Tick(1);
                Expect(1);
                r.Tick(10);
                Expect(0);
                r.TryTakeHit();
                r.Tick(r.WaveInterval);
                r.TryTakeHit();
                Expect(1);
                r.EnterPhase(Polarity.Catch);
                r.EnterPhase(Polarity.Chase);
                r.TryTakeHit();
                Expect(0);
            }
        }
    }
}
'@)
[ToyDash.WolfReliefCheck]::Run()
Write-Output 'Wolf relief checks passed for all three difficulties.'
