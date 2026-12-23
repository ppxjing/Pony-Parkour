using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Unity.Services.Analytics;
using UnityEngine;
using UnityEngine.Profiling;

namespace ToyDash
{
    // Main thread only. Never serialize raw platform identifiers.
    internal sealed class LiveMetrics
    {
        private const string DirtyKey = "hunter.live.unclosed";
        internal static LiveMetrics Current { get; private set; }
        private static double Now => Time.realtimeSinceStartupAsDouble;
        private readonly string session = Guid.NewGuid().ToString("N");
        private readonly bool probe;
        private readonly Action<string,string> emit;
        private readonly Gift[] gifts = new Gift[ToyGiftQueue.Commands.Length];
        private readonly double launch;
        private double connectedAt, window, lastFrame, worst, firstMemory, initialFps;
        private int frames, slow, errors, exceptions, assets, videos, duplicates, rejected, requests;
        private int peakQueue, peakSheep, seq, roundId, switches, reversals, lead, score;
        private long light, dark;
        private bool connected, closed, playing, paused;
        private double roundStart, sample, hunter, prey;
        private Polarity side;
        private SheepRound currentRound;
        private readonly HashSet<string> senders = new(), catchers = new(), runners = new(), adders = new(), participants = new();
        private long copies, coins, unpriced, missingSender, catchCount, runCount, addCount, missingCommenter, likes;
        private double lastEnd, lastSettings;
        private string lastResult, screen = "menu", phase = "none";
        private bool opening, settingsDirty;

        internal void Comment(int side, int count, string viewer)
        {
            if (!connected || closed || count <= 0) return;
            if (side > 0) catchCount += count;
            else if (side < 0) runCount += count;
            else addCount += count;
            if (string.IsNullOrWhiteSpace(viewer)) { missingCommenter += count; return; }
            (side > 0 ? catchers : side < 0 ? runners : adders).Add(viewer);
            participants.Add(viewer);
        }

        internal void Likes(int count) => likes += count;

        private void Audience()
        {
            Row("audience", new {
                gift_copies = copies, gift_coins = coins, unpriced_copies = unpriced,
                gift_senders = senders.Count, missing_sender_copies = missingSender,
                catch_count = catchCount, run_count = runCount, catch_users = catchers.Count,
                run_users = runners.Count, add_count = addCount, add_users = adders.Count, command_users = participants.Count,
                missing_commenter_count = missingCommenter, likes
            });
        }

        internal void Opening(bool start, bool completed = false)
        {
            if (!playing || opening == start) return;
            opening = start;
            Row("guide", new { state = start ? "start" : completed ? "completed" : "interrupted" });
        }

        internal void Screen(string value)
        {
            if (value == screen) return;
            if (screen == "controls") Row("controls", new { opened = false });
            screen = value;
            if (screen == "controls") Row("controls", new { opened = true });
        }

        internal void Scene(string name, double now)
        {
            if (playing) FinishRound("interrupted", now);
            phase = "none";
            Screen(name == "HunterRoundSettings" ? "setup" : name == "ToyDash_Playtest" ? "game" : "menu");
        }

        private GameDifficulty roundDifficulty;
        internal void DifficultyChanged(GameDifficulty previous, GameDifficulty selected, string source)
        {
            SettingsChanged();
            if (source == "pause" && playing) roundDifficulty = selected;
            if (!closed) Row("difficulty_change", new { previous = previous.ToString(), difficulty = selected.ToString(), source });
        }

        internal void SettingsChanged() => settingsDirty = true;
        private void Settings(double now)
        {
            if (probe || !connected) return;
            settingsDirty = false;
            lastSettings = now;
            Row("settings", new {
                language = GameLanguage.Code, quality = QualitySettings.GetQualityLevel(),
                difficulty = HunterOrPrey.HunterSettings.Difficulty.ToString(), goal = SheepRound.MaxSheep, outfit = HunterOrPrey.HunterSettings.SelectedOutfit,
                master = Mathf.RoundToInt(PlayerPrefs.GetFloat(HunterOrPrey.HunterSettings.MasterKey, .8f) * 100),
                music = Mathf.RoundToInt(HunterOrPrey.HunterSettings.Music * 100),
                effects = Mathf.RoundToInt(HunterOrPrey.HunterSettings.Effects * 100)
            });
        }

        internal LiveMetrics(double now, bool test, Action<string,string> output)
        {
            launch = now;
            probe = test;
            emit = output;
            for (int i = 0; i < gifts.Length; i++) gifts[i] = new Gift();
        }

        internal static void Begin(Action<string,string> output)
        {
            if (Current != null) return;
            Current = new LiveMetrics(Now, false, output);
            bool unclosed = PlayerPrefs.GetInt(DirtyKey) != 0;
            PlayerPrefs.SetInt(DirtyKey, 1);
            PlayerPrefs.Save();
            Current.Row("launch", new { previous_unclosed = unclosed });
            Application.logMessageReceived += Current.Log;
        }

        internal static void Stop(string reason)
        {
            var m = Current;
            if (m == null) return;
            Current = null;
            Application.logMessageReceived -= m.Log;
            if (reason != null && LiveHitchAnalytics.Share) m.Close(reason, Now);
            PlayerPrefs.DeleteKey(DirtyKey);
            PlayerPrefs.Save();
        }

        private void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) exceptions++;
            else if (type == LogType.Error || type == LogType.Assert) errors++;
        }

        private void Row(string kind, object data)
        {
            try
            {
                emit(session, JsonConvert.SerializeObject(new {
                    kind, seq = ++seq, round = playing ? roundId : 0, is_test = probe, data
                }));
            }
            catch (Exception e) { Debug.LogWarning("Live metrics: " + e.GetType().Name); }
        }

        internal static string HostKey(string gameId, string playId)
        {
            if (string.IsNullOrWhiteSpace(gameId) || string.IsNullOrWhiteSpace(playId)) return null;
            using var hash = System.Security.Cryptography.SHA256.Create();
            var bytes = System.Text.Encoding.UTF8.GetBytes($"live-host-v1:{gameId.Length}:{gameId}:{playId}");
            return "v1_" + BitConverter.ToString(hash.ComputeHash(bytes), 0, 16).Replace("-", "").ToLowerInvariant();
        }

        internal void Connected(double now, string hostKey = null, LiveHostProfile profile = null)
        {
            if (connected || closed) return;
            connected = true;
            connectedAt = window = lastFrame = now;
            firstMemory = Memory();
            Row("connected", new { auth_ms = (now - launch) * 1000, host_key = hostKey,
                host_info_present = profile != null, host_region = profile?.Region,
                host_has_avatar = profile?.AvatarUrl != null,
                host_nickname = profile?.Nickname,
                version = probe ? "test" : Application.version, language = probe ? "en" : GameLanguage.Code });
            if (!probe) Scene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, now);
            Settings(now);
        }

        internal void Close(string reason, double now)
        {
            if (closed) return;
            if (playing)
            {
                if (currentRound.IsComplete) Round(currentRound, now);
                else FinishRound("interrupted", now);
            }
            if (settingsDirty) Settings(now);
            closed = true;
            Flush(now, true);
            Row("session_end", new { reason, screen, phase, elapsed_s = now - launch, connected_s = connected ? now - connectedAt : 0 });
        }

        private static double Memory() => Profiler.GetTotalAllocatedMemoryLong() / 1048576d;
        internal void Frame(double now, int queued, int sheep)
        {
            if (!connected || closed) return;
            if (settingsDirty && now - lastSettings >= 1) Settings(now);
            double dt = now - lastFrame;
            lastFrame = now;
            if (dt > 0)
            {
                frames++;
                worst = Math.Max(worst, dt);
                if (dt > .05) slow++;
            }
            peakQueue = Math.Max(peakQueue, queued);
            peakSheep = Math.Max(peakSheep, sheep);
            if (now - window >= 60) Flush(now, false);
        }

        private void Flush(double now, bool final)
        {
            double elapsed = connected ? now - window : 0;
            if (connected) Audience();
            if (connected && elapsed > 0)
            {
                double fps = frames / elapsed, memory = Memory();
                if (initialFps == 0 && elapsed >= 60) initialFps = fps;
                Row("health", new {
                    elapsed_s = elapsed, connected_s = now - connectedAt, frames, fps,
                    min_fps = worst > 0 ? 1 / worst : 0, slow_frames = slow,
                    fps_delta = initialFps > 0 ? fps - initialFps : 0,
                    memory_mb = memory, growth_mb = memory - firstMemory,
                    peak_queue = peakQueue, peak_sheep = peakSheep, requests, duplicates, rejected
                });
            }
            if (errors + exceptions + videos + assets > 0)
                Row("errors", new { errors, exceptions, video_failures = videos, asset_failures = assets });
            FlushGifts(now, final);
            window = now;
            frames = slow = peakQueue = peakSheep = requests = duplicates = rejected = 0;
            worst = 0;
            errors = exceptions = videos = assets = 0;
        }

        private void FlushGifts(double now, bool final)
        {
            for (int i = 0; i < gifts.Length; i++)
            {
                var g = gifts[i];
                g.Expire(now);
                if (!g.dirty && (!final || g.pending + g.active == 0)) continue;
                Row("gift", new {
                    key = ToyGiftQueue.Commands[i], g.coins, g.unpriced,
                    g.samples, score_before_sum = g.before, score_after_sum = g.after,
                    side_changes = g.sideChanges, g.received, g.queued, g.dispatched, g.started, g.finished,
                    g.failed, g.duplicates, g.overdue, g.pending, g.active, g.interrupted, g.points,
                    max_wait_ms = g.maxWait, max_handler_ms = g.maxHandler, max_start_wait_ms = g.maxStartWait, asset_retries = g.assetRetries, final
                });
                g.ResetWindow();
            }
        }

        internal void Round(SheepRound r, double now, bool video = false, bool mini = false, string startSource = "observed")
        {
            if (!connected || closed || r == null) return;
            phase = video ? "video" : mini ? "minigame" : r.IsComplete ? "results" :
                r.Status == RoundStatus.Paused ? "paused" : r.SettlementRemaining > 0 ? "countdown" :
                r.Side == Polarity.Catch ? "hunter" : "prey";
            if (r.Status != RoundStatus.Paused) Screen(r.IsComplete && !video ? "results" : "game");
            if (playing && (r != currentRound || r.Status == RoundStatus.Setup))
                FinishRound("interrupted", now);
            if (!playing)
            {
                if (r.Status != RoundStatus.Playing && r.Status != RoundStatus.Paused) return;
                FlushGifts(now, false);
                playing = true;
                currentRound = r;
                roundDifficulty = r.Difficulty;
                roundId++;
                roundStart = sample = now;
                side = r.Side;
                hunter = prey = 0;
                switches = reversals = lead = 0;
                if (settingsDirty) Settings(now);
                Row("round_start", new { difficulty = roundDifficulty.ToString(), source = startSource, mode = side.ToString(), score = r.Score, goal = SheepRound.MaxSheep,
                    connected_s = now - connectedAt, launch_s = now - launch, previous_result = lastResult,
                    replay_s = lastResult == null ? (double?)null : now - lastEnd });
            }
            Accumulate(now);
            paused = r.Status == RoundStatus.Paused;
            if (side != r.Side) { switches++; side = r.Side; }
            int sign = Math.Sign(r.GiftBalance);
            if (sign != 0)
            {
                if (lead != 0 && lead != sign) reversals++;
                lead = sign;
            }
            score = r.Score;
            light = r.CatchGiftScore;
            dark = r.RunGiftScore;
            if (r.IsComplete) FinishRound(r.Status.ToString(), now);
        }

        private void Accumulate(double now)
        {
            if (!paused)
            {
                if (side == Polarity.Catch) hunter += now - sample;
                else prey += now - sample;
            }
            sample = now;
        }

        private void FinishRound(string result, double now)
        {
            Accumulate(now);
            Opening(false);
            lastEnd = now;
            lastResult = result;
            FlushGifts(now, false);
            Row("round_end", new { difficulty = roundDifficulty.ToString(), result, duration_s = now - roundStart, hunter_s = hunter, prey_s = prey,
                switches, reversals, score, light, dark });
            playing = paused = false;
            currentRound = null;
        }

        // Pending quantities are aged in one-second buckets. A slow gift stays eligible to play.
        private sealed class Gift
        {
            internal bool dirty;
            internal long received, queued, dispatched, started, finished, failed, duplicates, overdue,
                pending, active, interrupted, points, assetRetries;
            internal long coins, unpriced, samples, before, after, sideChanges;
            internal int sampleRound, startScore;
            internal Polarity startSide;
            internal float maxWait, maxHandler, maxStartWait;
            private long expired;
            private double oldestExpired = -1;
            private readonly Queue<(double time,long end)> ages = new();
            private double bucket = -1;
            private long total, consumed;
            internal void Add(int n, double now)
            {
                Expire(now);
                queued += n;
                pending += n;
                if (bucket < 0 || now >= bucket + 1)
                {
                    if (bucket >= 0 && total > consumed) ages.Enqueue((bucket, total));
                    bucket = now;
                }
                total += n;
                dirty = true;
            }

            internal void Expire(double now)
            {
                if (bucket >= 0 && now - bucket >= 60)
                {
                    ages.Enqueue((bucket, total));
                    bucket = -1;
                }
                while (ages.Count > 0 && (ages.Peek().end <= consumed || now - ages.Peek().time >= 60))
                {
                    var group = ages.Dequeue();
                    long end = group.end;
                    long count = Math.Max(0, end - Math.Max(consumed, expired));
                    expired = end;
                    if (count > 0)
                    {
                        if (expired - count <= consumed) oldestExpired = group.time;
                        overdue += count;
                        dirty = true;
                    }
                }
            }

            internal long Take(int n, double now, bool started = false)
            {
                Expire(now);
                long count = Math.Min(pending, n);
                if (count > 0 && started)
                {
                    double oldest = consumed < expired ? oldestExpired : ages.Count > 0 ? ages.Peek().time : bucket;
                    maxStartWait = Math.Max(maxStartWait, (float)((now - oldest) * 1000));
                }
                pending -= count;
                consumed += count;
                dirty |= count != 0;
                return count;
            }

            internal void ResetWindow()
            {
                received = queued = dispatched = started = finished = failed = duplicates = overdue = 0;
                interrupted = points = assetRetries = 0;
                coins = unpriced = samples = before = after = sideChanges = 0;
                maxWait = maxHandler = maxStartWait = 0;
                dirty = false;
            }
        }

        internal void Request(int slot, int count, bool duplicate)
        {
            requests++;
            if (duplicate) duplicates++;
            if (slot < 0) return;
            var g = gifts[slot];
            g.dirty = true;
            if (duplicate) g.duplicates++;
            else g.received += Math.Max(0, count);
        }

        internal void Reject(int slot, int count)
        {
            rejected++;
            if (slot < 0) return;
            var g = gifts[slot];
            g.failed += Math.Max(0, count);
            g.dirty = true;
        }

        internal void Enqueue(int slot, int count, double now, string viewer = null)
        {
            if (!connected || closed || count <= 0) return;
            var g = gifts[slot];
            g.Add(count, now);
            int price = SheepHud.GiftPrice(slot);
            if (price > 0)
            {
                long value = (long)price * count;
                coins += value;
                g.coins += value;
            }
            else { unpriced += count; g.unpriced += count; }
            if (string.IsNullOrWhiteSpace(viewer)) missingSender += count;
            else senders.Add(viewer);
            if (copies == 0)
                Row("first_gift", new { key = ToyGiftQueue.Commands[slot], connected_s = now - connectedAt,
                    round_s = playing ? now - roundStart : (double?)null });
            copies += count;
        }
        internal void Dispatch(int slot, int count, float wait, float handler)
        {
            var g = gifts[slot];
            g.dispatched += count;
            g.maxWait = Math.Max(g.maxWait, wait);
            g.maxHandler = Math.Max(g.maxHandler, handler);
            g.dirty = true;
        }
        internal void Started(int slot, int count = 1, double? at = null)
        {
            var g = gifts[slot];
            long n = g.Take(count, at ?? Now, true);
            if (n == 0) return;
            // Only match a single isolated copy of this type within one round.
            g.sampleRound = playing && g.active == 0 && n == 1 ? roundId : 0;
            if (g.sampleRound != 0)
            {
                g.startScore = currentRound.Score;
                g.startSide = currentRound.Side;
            }
            g.active += n;
            g.started += n;
        }
        internal void Done(int slot, int count = 1, long points = 0, bool interrupted = false)
        {
            var g = gifts[slot];
            long n = Math.Min(g.active, count);
            if (n == 0) return;
            if (!interrupted && playing && g.sampleRound == roundId)
            {
                g.samples++;
                g.before += g.startScore;
                g.after += currentRound.Score;
                if (g.startSide != currentRound.Side) g.sideChanges++;
            }
            g.sampleRound = 0;
            g.active -= n;
            if (interrupted) g.interrupted += n;
            else g.finished += n;
            g.points += points;
            g.dirty = true;
        }
        internal void Failed(int slot, int count = 1)
        {
            var g = gifts[slot];
            g.failed += g.Take(count, Now);
        }
        internal void Instant(int slot, int n = 1)
        {
            Started(slot, n);
            Done(slot, n);
        }

        internal void VideoError() => videos++;
        internal void AssetError(int slot)
        {
            assets++;
            gifts[slot].assetRetries++;
            gifts[slot].dirty = true;
        }
    }
}

