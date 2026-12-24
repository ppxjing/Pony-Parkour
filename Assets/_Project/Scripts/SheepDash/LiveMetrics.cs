using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Unity.Services.Analytics;
using UnityEngine;
using UnityEngine.Profiling;

namespace ToyDash
{
    // Main thread only. Never serialize raw platform identifiers.
    internal sealed partial class LiveMetrics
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
        private readonly Dictionary<string, (int slot, double at)> lastGift = new(StringComparer.Ordinal);
        private readonly Dictionary<(int from, int to), long> switchesByGift = new();
        private readonly HashSet<string> catchers = new(), runners = new(), adders = new(), participants = new();
        private long copies, coins, unpriced, missingSender, catchCount, runCount, addCount, missingCommenter, likes;
        private double lastEnd, lastSettings;
        private string lastResult, screen = "menu", phase = "none";
        private bool opening, settingsDirty, visitedSetup;
        private int previousGoal;
        private HunterOrPrey.MapId previousMap;
        private string lastTrigger, closeSource;
        private int? platformCode;
        internal void ConfirmQuit() => closeSource = "quit_button";
        internal void PlatformDisconnect(int code)
        {
            closeSource = "platform_disconnect";
            platformCode = code;
        }

        internal void Comment(int side, int count, string viewer, double? at=null)
        {
            if (!connected || closed || count <= 0) return;
            if (side > 0) catchCount += count;
            else if (side < 0) runCount += count;
            else addCount += count;
            if (string.IsNullOrWhiteSpace(viewer)) { missingCommenter += count; return; }
            (side > 0 ? catchers : side < 0 ? runners : adders).Add(viewer);
            participants.Add(viewer);
            if (!lastGift.ContainsKey(viewer)) commenters.TryAdd(viewer,(side,at ?? Now));
        }

        internal void Likes(int count) => likes += count;

        private void Audience()
        {
            Row("audience", new {
                gift_copies = copies, gift_coins = coins, unpriced_copies = unpriced,
                gift_senders = lastGift.Count, missing_sender_copies = missingSender,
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
            if (connected && !closed)
            {
                double at=Now;
                Row("page",new { from=screen,to=value,elapsed_s=Math.Max(0,at-pageAt),connected_s=at-connectedAt });
                pageAt=at;
            }
            if (screen == "controls") Row("controls", new { opened = false });
            screen = value;
            if (screen == "controls") Row("controls", new { opened = true });
        }

        internal void Scene(string name, double now)
        {
            if (playing)
            {
                if (currentRound.IsComplete) Round(currentRound, now);
                else FinishRound("interrupted", now, name switch {
                    "HunterRoundSettings" => "return_setup", "HunterStartPage" => "return_menu",
                    "ToyDash_Playtest" => "reload_game", _ => "scene_change"
                });
            }
            if (name == "HunterRoundSettings") visitedSetup = true;
            if (name=="ToyDash_Playtest" && loading>=0) Funnel("scene_loaded",now);
            phase = "none";
            Screen(name == "HunterRoundSettings" ? "setup" : name == "ToyDash_Playtest" ? "game" : "menu");
        }

        private GameDifficulty roundDifficulty;
        internal void DifficultyChanged(GameDifficulty previous, GameDifficulty selected, string source)
        {
            SettingsChanged();
            if (source == "pause" && playing)
            {
                double at = probe ? contextAt : Now;
                ObserveContext(at);
                roundDifficulty = selected;
                ObserveContext(at);
            }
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
            else m.DetachCountdown();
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
            catch (Exception e) { emitErrors++; Debug.LogWarning("Live metrics: " + e.GetType().Name); }
        }

        internal static string HostKey(string gameId, string playId)
        {
            if (string.IsNullOrWhiteSpace(gameId) || string.IsNullOrWhiteSpace(playId)) return null;
            using var hash = System.Security.Cryptography.SHA256.Create();
            var bytes = System.Text.Encoding.UTF8.GetBytes($"live-host-v1:{gameId.Length}:{gameId}:{playId}");
            return "v1_" + BitConverter.ToString(hash.ComputeHash(bytes), 0, 16).Replace("-", "").ToLowerInvariant();
        }

        // CDN query strings can carry temporary access signatures.
        internal static string HostAvatarUrl(string value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 ||
                uri.Host.Length == 0 || uri.AbsolutePath == "/") return null;
            return uri.GetLeftPart(UriPartial.Path);
        }

        internal void Connected(double now, string hostKey = null, LiveHostProfile profile = null, string gameId = null)
        {
            if (connected || closed) return;
            connected = true;
            pageAt = connectedAt = window = lastFrame = now;
            firstMemory = Memory();
            Row("connected", new { analysis_version=2, auth_ms = (now - launch) * 1000, host_key = hostKey,
                game_id = gameId,
                host_user_key = string.IsNullOrWhiteSpace(gameId) ? null : HostKey("user:" + gameId, profile?.UserId),
                room_key = string.IsNullOrWhiteSpace(gameId) ? null : HostKey("room:" + gameId, profile?.RoomId),
                host_info_present = profile?.HasUserInfo == true, host_region = profile?.Region,
                host_has_avatar = profile?.AvatarUrl != null,
                host_avatar_url = HostAvatarUrl(profile?.AvatarUrl),
                host_nickname = profile?.Nickname,
                version = probe ? "test" : Application.version, language = probe ? "en" : GameLanguage.Code });
            if (!probe) Scene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, now);
            Settings(now);
        }

        private string CloseTrigger(string reason) =>
            reason == "quit" ? closeSource ?? "application_quit" : reason;

        internal void Close(string reason, double now)
        {
            if (closed) return;
            if (playing)
            {
                if (currentRound.IsComplete) Round(currentRound, now);
                else FinishRound("interrupted", now, CloseTrigger(reason));
            }
            if (loading>=0 || clicked>=0) Funnel("abandoned",now);
            if (settingsDirty) Settings(now);
            closed = true;
            Flush(now, true);
            Row("session_end", new { reason, expected_rows=seq+1, quiet_s=now-(lastConnectionGift<0?connectedAt:lastConnectionGift), total_coins=coins, total_copies=copies, last_page_s=Math.Max(0,now-pageAt), trigger = CloseTrigger(reason), platform_code = platformCode, screen, phase, last_result = lastResult, last_trigger = lastTrigger, after_round_s = lastResult == null ? (double?)null : now - lastEnd, elapsed_s = now - launch, connected_s = connected ? now - connectedAt : 0 });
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
            FlushAnalysis(now, final);
            for (int i = 0; i < gifts.Length; i++)
            {
                var g = gifts[i];
                g.Expire(now);
                if (g.purchaseDirty)
                {
                    Row("gift_purchase", new {
                        key = ToyGiftQueue.Commands[i], gift_name = GiftName(i),
                        combo_seconds = SheepRound.ComboWindowSeconds,
                        first_buyers = g.firstBuyers, entry_buyers = g.entryBuyers,
                        repeat_buyers = g.repeatBuyers, repeat_orders = g.repeatOrders,
                        combo_buyers = g.comboBuyers, combo_requests = g.comboRequests,
                        combo_extra_copies = g.comboExtra, multi_requests = g.multiRequests,
                        switch_in = g.switchIn, switch_out = g.switchOut, switch_buyers = g.switchBuyers,
                        unknown_requests = g.unknownRequests, unknown_copies = g.unknownCopies
                    });
                    g.ResetPurchases();
                }
                if (!g.dirty && (!final || g.pending + g.active == 0)) continue;
                Row("gift", new {
                    key = ToyGiftQueue.Commands[i], gift_name = GiftName(i), g.coins, g.unpriced,
                    request_count = g.requestCount, max_combo = g.maxCombo,
                    peak_1s = g.peak1, peak_10s = g.peak10,
                    unique_senders = g.bySender.Count, max_sender_copies = g.maxSenderCopies,
                    blocked_seconds = Math.Round(g.blocked, 3), dice_full_seconds = Math.Round(g.diceFull, 3),
                    g.samples, score_before_sum = g.before, score_after_sum = g.after,
                    side_changes = g.sideChanges, g.received, g.queued, g.dispatched, g.started, g.finished,
                    g.failed, g.duplicates, g.overdue, overdue_combo = g.overdueCombo, overdue_unknown = g.overdueUnknown, replaced_peels = g.replacedPeels, g.pending, g.active, g.interrupted, g.points,
                    max_wait_ms = g.maxWait, max_handler_ms = g.maxHandler, max_start_wait_ms = g.maxStartWait, asset_retries = g.assetRetries, final
                });
                g.ResetWindow();
            }
            foreach (var pair in switchesByGift)
                Row("gift_switch", new {
                    from_key = ToyGiftQueue.Commands[pair.Key.from], to_key = ToyGiftQueue.Commands[pair.Key.to],
                    from_name = GiftName(pair.Key.from), to_name = GiftName(pair.Key.to),
                    transitions = pair.Value
                });
            switchesByGift.Clear();
        }

        internal void Round(SheepRound r, double now, bool video = false, bool mini = false, string startSource = "observed")
        {
            if (!connected || closed || r == null) return;
            if (playing && (r != currentRound || r.Status == RoundStatus.Setup))
                FinishRound("interrupted", now, r != currentRound ? "round_replaced" : "round_reset");
            phase = video ? "video" : mini ? "minigame" : r.IsComplete ? "results" :
                r.Status == RoundStatus.Paused ? "paused" : r.SettlementRemaining > 0 ? "countdown" :
                r.Side == Polarity.Catch ? "hunter" : "prey";
            if (r.Status != RoundStatus.Paused) Screen(r.IsComplete && !video ? "results" : "game");
            if (!playing)
            {
                if (r.Status != RoundStatus.Playing && r.Status != RoundStatus.Paused) return;
                FlushGifts(now, false);
                playing = true;
                currentRound = r;
                var map = HunterOrPrey.RoundMap.Current;
                bool difficultyChanged = roundId > 0 && r.Difficulty != roundDifficulty;
                bool goalChanged = roundId > 0 && SheepRound.MaxSheep != previousGoal;
                bool mapChanged = roundId > 0 && map != previousMap;
                previousGoal = SheepRound.MaxSheep;
                previousMap = map;
                roundDifficulty = r.Difficulty;
                roundId++;
                paceAt = roundStart = sample = now;
                Funnel("started",now);
                outfit = probe ? 0 : HunterOrPrey.HunterSettings.SelectedOutfit;
                contextAt = now;
                side = r.Side;
                hunter = prey = 0;
                switches = reversals = lead = 0;
                if (settingsDirty) Settings(now);
                Row("round_start", new { difficulty = roundDifficulty.ToString(), source = startSource, mode = side.ToString(), score = r.Score, goal = SheepRound.MaxSheep,
                    connected_s = now - connectedAt, launch_s = now - launch, previous_result = lastResult,
                    previous_trigger = lastTrigger, via_setup = visitedSetup, map = map.ToString(),
                    difficulty_changed = difficultyChanged, goal_changed = goalChanged, map_changed = mapChanged,
                    replay_s = lastResult == null ? (double?)null : now - lastEnd });
                visitedSetup = false;
                BeginCountdownTracking(now);
            }
            Pace(now);
            ObserveContext(now);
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

        private void FinishRound(string result, double now, string trigger = null)
        {
            Accumulate(now);
            Opening(false);
            EndCountdownTracking(now, result);
            EndBehaviour(now,result);
            EndContext(now);
            lastEnd = now;
            lastResult = result;
            lastTrigger = trigger ?? (result == "Ended" ? "end_round" : "settlement");
            FlushGifts(now, false);
            Row("round_end", new { difficulty = roundDifficulty.ToString(), result, trigger = lastTrigger, screen, phase, duration_s = now - roundStart, hunter_s = hunter, prey_s = prey,
                switches, reversals, score, light, dark });
            playing = paused = false;
            currentRound = null;
        }

        // Pending quantities are aged in one-second buckets. A slow gift stays eligible to play.
        [Flags]
        private enum Buyer : byte { Seen = 1, Repeat = 2, Combo = 4, Switched = 8 }

        // Buyer flags survive minute/round flushes. Only aggregate increments leave the client.
        private sealed class Gift
        {
            internal readonly Dictionary<string, Buyer> buyers = new(StringComparer.Ordinal);
            internal bool purchaseDirty;
            internal long firstBuyers, entryBuyers, repeatBuyers, repeatOrders, comboBuyers, comboRequests,
                comboExtra, multiRequests, switchIn, switchOut, switchBuyers, unknownRequests, unknownCopies;

            internal void ResetPurchases()
            {
                firstBuyers = entryBuyers = repeatBuyers = repeatOrders = comboBuyers = comboRequests =
                    comboExtra = multiRequests = switchIn = switchOut = switchBuyers = unknownRequests = unknownCopies = 0;
                purchaseDirty = false;
            }

            internal readonly Dictionary<string,long> bySender = new(StringComparer.Ordinal);
            internal long requestCount, maxSenderCopies, peak1, peak10;
            internal int maxCombo, blockedFrame = -1;
            internal double blocked, diceFull;
            private readonly Queue<(double time,int copies)> recent1 = new(), recent10 = new();
            private long sum1, sum10;

            // Peaks belong to the window of the last arrival. Keep the lookback across flushes.
            private static long Roll(Queue<(double time,int copies)> arrivals, ref long sum,
                double now, int seconds, int copies)
            {
                while (arrivals.Count > 0 && now - arrivals.Peek().time >= seconds)
                    sum -= arrivals.Dequeue().copies;
                arrivals.Enqueue((now, copies));
                return sum += copies;
            }

            internal void RecordArrival(int count, double now, string viewer)
            {
                requestCount++;
                maxCombo = Math.Max(maxCombo, count);
                peak1 = Math.Max(peak1, Roll(recent1, ref sum1, now, 1, count));
                peak10 = Math.Max(peak10, Roll(recent10, ref sum10, now, 10, count));
                if (string.IsNullOrWhiteSpace(viewer)) return;
                bySender.TryGetValue(viewer, out long previous);
                bySender[viewer] = previous + count;
                maxSenderCopies = Math.Max(maxSenderCopies, previous + count);
            }

            internal bool dirty;
            internal long received, queued, dispatched, started, finished, failed, duplicates, overdue,
                pending, active, interrupted, points, assetRetries, replacedPeels;
            internal long coins, unpriced, samples, before, after, sideChanges;
            internal int sampleRound, startScore;
            internal Polarity startSide;
            internal float maxWait, maxHandler, maxStartWait;
            internal long overdueCombo, overdueUnknown;
            // Half-open FIFO offsets, retained only until started or first counted overdue.
            private readonly Queue<(long start,long end,bool unknown)> extras = new();
            internal void MarkTail(int n, bool unknown)
            {
                if (n > 0) extras.Enqueue((total - n, total, unknown));
            }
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
                    long begin = Math.Max(consumed, expired);
                    while (extras.Count > 0 && extras.Peek().end <= end)
                    {
                        var range = extras.Dequeue();
                        long part = Math.Max(0, range.end - Math.Max(range.start, begin));
                        if (range.unknown) overdueUnknown += part;
                        else overdueCombo += part;
                    }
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
                while (extras.Count > 0 && extras.Peek().end <= consumed) extras.Dequeue();
                dirty |= count != 0;
                return count;
            }

            internal void ResetWindow()
            {
                bySender.Clear();
                requestCount = maxSenderCopies = peak1 = peak10 = 0;
                maxCombo = 0;
                blocked = diceFull = 0;
                received = queued = dispatched = started = finished = failed = duplicates = overdue = 0;
                interrupted = points = assetRetries = replacedPeels = overdueCombo = overdueUnknown = 0;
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
            if (duplicate) repeatRequests++; else requestUnits+=Math.Max(0,count);
            if (duplicate) g.duplicates++;
            else g.received += Math.Max(0, count);
        }

        internal void Reject(int slot, int count)
        {
            rejected++;
            if (slot < 0) return;
            var g = gifts[slot];
            rejectedUnits+=Math.Max(0,count);
            g.failed += Math.Max(0, count);
            g.dirty = true;
        }

        private void TrackPurchase(int slot, int count, double now, string viewer, int price)
        {
            var gift = gifts[slot];
            gift.purchaseDirty = true;
            bool anonymous = string.IsNullOrWhiteSpace(viewer);
            bool known = lastGift.TryGetValue(viewer ?? string.Empty, out var last);
            bool changed = known && last.slot != slot;
            bool continued = known && !changed && now - last.at <= SheepRound.ComboWindowSeconds;
            AnalyzeArrival(slot, count, now, anonymous ? null : viewer, price, known ? last.slot : -1, continued);
            if (anonymous)
            {
                missingSender += count;
                gift.unknownRequests++;
                gift.unknownCopies += count;
                gift.MarkTail(count, true);
                return;
            }

            if (!known) gift.entryBuyers++;
            if (changed)
            {
                var source = gifts[last.slot];
                source.purchaseDirty = true;
                source.switchOut++;
                source.buyers.TryGetValue(viewer, out var flags);
                if ((flags & Buyer.Switched) == 0) source.switchBuyers++;
                source.buyers[viewer] = flags | Buyer.Switched;
                gift.switchIn++;
                var pair = (last.slot, slot);
                switchesByGift.TryGetValue(pair, out long previous);
                switchesByGift[pair] = previous + 1;
            }

            gift.buyers.TryGetValue(viewer, out var buyer);
            if (continued) gift.comboRequests++;
            else if ((buyer & Buyer.Seen) == 0) gift.firstBuyers++;
            else
            {
                gift.repeatOrders++;
                if ((buyer & Buyer.Repeat) == 0) gift.repeatBuyers++;
                buyer |= Buyer.Repeat;
            }
            if (count > 1) gift.multiRequests++;
            if (continued || count > 1)
            {
                if ((buyer & Buyer.Combo) == 0) gift.comboBuyers++;
                int extra = continued ? count : count - 1;
                gift.comboExtra += extra;
                gift.MarkTail(extra, false);
                buyer |= Buyer.Combo;
            }
            gift.buyers[viewer] = buyer | Buyer.Seen;
            lastGift[viewer] = (slot, now);
        }

        internal void Enqueue(int slot, int count, double now, string viewer = null)
        {
            if (!connected || closed || count <= 0) return;
            var g = gifts[slot];
            g.Add(count, now);
            g.RecordArrival(count, now, viewer);
            int price = SheepHud.GiftPrice(slot);
            if (price > 0)
            {
                long value = (long)price * count;
                coins += value;
                g.coins += value;
            }
            else { unpriced += count; g.unpriced += count; }
            TrackPurchase(slot, count, now, viewer, price);
            if (copies == 0)
                Row("first_gift", new { key = ToyGiftQueue.Commands[slot], gift_name = GiftName(slot), connected_s = now - connectedAt,
                    round_s = playing ? now - roundStart : (double?)null });
            copies += count;
        }
        // The scheduler may revisit the same lane many times during one frame.
        internal void Blocked(int slot, int frame, double seconds, bool diceFull)
        {
            if (!connected || closed || seconds <= 0) return;
            var g = gifts[slot];
            if (g.pending <= 0 || g.blockedFrame == frame) return;
            g.blockedFrame = frame;
            if (diceFull) g.diceFull += seconds;
            else g.blocked += seconds;
            g.dirty = true;
        }

        internal void Dispatch(int slot, int count, float wait, float handler)
        {
            var g = gifts[slot];
            g.dispatched += count;
            g.maxWait = Math.Max(g.maxWait, wait);
            g.maxHandler = Math.Max(g.maxHandler, handler);
            g.dirty = true;
        }
        internal void Started(int slot, int count = 1, double? at = null, object tag=null)
        {
            var g = gifts[slot];
            double time = at ?? Now;
            long n = g.Take(count, time, true);
            MatchCopies(slot,n,tag,true);
            ConsumeOrders(slot, n, time, true);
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
        internal void PeelReplaced()
        {
            var gift = gifts[ToyGiftQueue.BananaSlot];
            gift.replacedPeels++;
            gift.dirty = true;
        }

        internal void Done(int slot, int count = 1, long points = 0, bool interrupted = false, object tag=null, bool replaced=false, double? at=null)
        {
            var g = gifts[slot];
            long n = FinishCopies(slot,Math.Min(g.active,count),tag,interrupted,replaced,at ?? Now);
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
            long n = g.Take(count, Now);
            MatchCopies(slot,n,null,false);
            ConsumeOrders(slot, n, Now, false);
            g.failed += n;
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

