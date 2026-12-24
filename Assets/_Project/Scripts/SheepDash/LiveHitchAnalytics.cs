using System;
using System.Collections.Generic;
using ToyDash;
using Newtonsoft.Json;
using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.UnityConsent;

internal sealed class LiveHitchAnalytics : MonoBehaviour
{
    private const string ConsentKey = "hunter.hitch.consent";
    private const string DayKey = "hunter.hitch.day";
    private const string CountKey = "hunter.hitch.count";
    private const string SevereCountKey = "hunter.hitch.severe.count";
    private const int SevereDailyLimit = 5;
    private static LiveHitchAnalytics instance;
    internal static TikTokLocalBridge Bridge;
    internal static bool Recording => instance && instance.collecting;
    private double lastDispatch, peakTime;
    private bool linked;
    private RoundStatus? status;
    private Polarity? side;
    private string phase, peakPhase;
    private readonly List<Dictionary<string,object>> rows = new();

    internal static void Snapshot(long[] pending, int sheep, SheepRound round, bool video, bool mini)
    {
        if (!instance || (!Recording && LiveMetrics.Current == null)) return;
        var r = instance;
        long total = 0;
        foreach (long n in pending) total += n;
        r.queue = (int)Math.Min(int.MaxValue, total);
        r.entities = sheep;
        LiveMetrics.Current?.Round(round, Time.realtimeSinceStartupAsDouble, video, mini);
        if (!Recording) return;
        if (r.status != round.Status) Mark("round_" + round.Status, "game");
        if (r.side != round.Side) Mark(round.Side == Polarity.Catch ? "hunter" : "prey", "game");
        r.status = round.Status;
        r.side = round.Side;
        string current = video ? "video" : mini ? "minigame" :
            round.Side == Polarity.Catch ? "hunter" : "prey";
        if (current != r.phase) Mark("phase_" + current, "game");
        r.phase = current;
    }

    private struct Entry
    {
        public double Time;
        public string Action, Source, Gift;
        public int Count;
        public float Duration;
    }

    private readonly Entry[] history = new Entry[8];
    private readonly Entry[] before = new Entry[8];
    private readonly Entry[] after = new Entry[4];
    private struct TrendSample
    {
        public double Time;
        public float MeanFrameMs, MemoryMb;
        public int Queue, Entities;
    }

    private readonly TrendSample[] trend = new TrendSample[25];
    private int trendCount, trendFrames, severeStreak;
    private double nextSample, frameTotal, healthySince;
    private TrendSample baseline;
    private bool severeEpisode, severeCapture;
    private int sequence, beforeCount, afterCount, slowFrames, streak, gcStart, previousGc;
    private double previous, trigger, nextReport, ignoreUntil, nextInit;
    private float maxFrame, memory;
    private int queue, entities, peakQueue, peakEntities;
    private string gift, peakGift;
    private bool ready, initializing, collecting, capturing, test, simulated, severeTest;

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Performance/Run Analytics Test")]
    private static void RunEditorTest() => StartEditorTest(false);

    [UnityEditor.MenuItem("Tools/Performance/Run Severe Analytics Test")]
    private static void RunSevereEditorTest() => StartEditorTest(true);

    private static void StartEditorTest(bool severe)
    {
        if (!instance || !UnityEditor.EditorApplication.isPlaying)
        {
            Debug.LogWarning("Enter Play mode before running the Analytics test.");
            return;
        }
        instance.linked = Linked;
        if (!instance.linked || !Share)
        {
            Debug.LogWarning("Link a Unity Cloud project and enable diagnostics before testing.");
            return;
        }
        instance.ResetWindow();
        instance.test = true;
        instance.simulated = false;
        instance.severeTest = severe;
        instance.trendCount = instance.trendFrames = 0;
        instance.nextSample = instance.frameTotal = 0;
        instance.severeEpisode = false;
        instance.severeStreak = 0;
        instance.nextReport = instance.ignoreUntil = Time.realtimeSinceStartupAsDouble + 1;
        Debug.Log($"Performance Analytics {(severe ? "severe" : "ordinary")} test started. Wait for the report ID in the Console.");
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (Application.isBatchMode) return;
        var go = new GameObject("Live performance reporting");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LiveHitchAnalytics>();
    }

    private void Awake()
    {
        linked = Linked;
        test = Array.IndexOf(Environment.GetCommandLineArgs(), "--hitch-test") >= 0;
        ignoreUntil = Time.realtimeSinceStartupAsDouble + (test ? 5 : 30);
        SceneManager.sceneLoaded += SceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        if (instance == this) { EndLive("destroyed"); instance = null; }
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) LiveMetrics.Current?.Scene(scene.name, Time.realtimeSinceStartupAsDouble);
        ignoreUntil = Math.Max(ignoreUntil, Time.realtimeSinceStartupAsDouble + 3);
        ResetWindow();
        severeStreak = 0;
    }

    private void ResetWindow()
    {
        capturing = false;
        sequence = streak = 0;
        gift = phase = null;
        status = null;
        side = null;
        queue = entities = 0;
        previous = 0;
    }

    internal static void Mark(string action, string source, string giftKey = null, int count = 0, float duration = -1)
    {
        var recorder = instance;
        if (!recorder || !recorder.collecting) return;
        var entry = new Entry
        {
            Time = Time.realtimeSinceStartupAsDouble,
            Action = action, Source = source, Gift = giftKey, Count = count, Duration = duration
        };
        recorder.history[recorder.sequence++ % recorder.history.Length] = entry;
        if (recorder.capturing && recorder.afterCount < recorder.after.Length)
            recorder.after[recorder.afterCount++] = entry;
        if (action == "gift_dispatch") { recorder.gift = giftKey; recorder.lastDispatch = entry.Time; }
    }

    private async void Initialize()
    {
        initializing = true;
        try
        {
            var consent = EndUserConsent.GetConsentState();
            if (consent.AnalyticsIntent == ConsentStatus.Denied) return;
            consent.AnalyticsIntent = ConsentStatus.Granted;
            EndUserConsent.SetConsentState(consent);
            await UnityServices.InitializeAsync();
            ready = true;
            nextInit = 0;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Performance Analytics initialization failed: " + error.GetType().Name);
        }
        finally { initializing = false; }
    }

    internal static bool Linked => Guid.TryParse(Application.cloudProjectId, out var id) && id != Guid.Empty;
    internal static bool Share => PlayerPrefs.GetInt(ConsentKey, 1) == 1 &&
        EndUserConsent.GetConsentState().AnalyticsIntent != ConsentStatus.Denied;

    internal static void ToggleSharing()
    {
        bool allow = !Share;
        var consent = EndUserConsent.GetConsentState();
        consent.AnalyticsIntent = allow ? ConsentStatus.Granted : ConsentStatus.Denied;
        EndUserConsent.SetConsentState(consent);
        PlayerPrefs.SetInt(ConsentKey, allow ? 1 : 0);
        PlayerPrefs.Save();
        if (!instance) return;
        instance.ResetWindow();
        if (!allow)
        {
            LiveMetrics.Stop(null);
            instance.outbox.Clear();
            instance.collecting = false;
        }
        else if (Bridge && Bridge.Authenticated)
        {
            StartLive();
            LiveMetrics.Current?.Connected(Time.realtimeSinceStartupAsDouble, Bridge.HostKey, Bridge.HostProfile, Bridge.GameId);
        }
    }

    // Keep pre-authentication and disconnect records while the SDK initializes.
    private readonly Queue<(string session, string json)> outbox = new();
    private bool flushRequested;
    internal static void StartLive()
    {
        if (instance && instance.linked && Share) LiveMetrics.Begin(instance.QueueMetric);
    }

    private void QueueMetric(string session, string json)
    {
        // A session can settle all gift pairs plus buyer summaries together.
        if (outbox.Count >= 2048) { outbox.Dequeue(); LiveMetrics.Current?.LostRow(); }
        outbox.Enqueue((session, json));
    }

    internal static void EndLive(string reason)
    {
        if (LiveMetrics.Current == null) return;
        LiveMetrics.Stop(reason);
        if (!instance) return;
        instance.flushRequested = true;
        instance.Drain(instance.outbox.Count);
    }

    private void Drain(int budget)
    {
        if (!ready || !Share) return;
        try
        {
            while (budget-- > 0 && outbox.Count > 0)
            {
                var item = outbox.Peek();
                AnalyticsService.Instance.RecordEvent(new CustomEvent("live_metrics")
                {
                    { "report_id", item.session }, { "metrics_json", item.json }
                });
                outbox.Dequeue();
            }
            if (outbox.Count == 0 && flushRequested)
            {
                flushRequested = false;
                AnalyticsService.Instance.Flush();
            }
        }
        catch (Exception error)
        {
            nextInit = Time.realtimeSinceStartupAsDouble + 60;
            Debug.LogWarning("Live metrics upload failed: " + error.GetType().Name);
        }
    }

    private void OnApplicationQuit() => EndLive("quit");

    private void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        bool allowed = (test || (Bridge && Bridge.Authenticated)) && linked && Share;
        if (LiveMetrics.Current != null || outbox.Count > 0)
        {
            if (!Share)
            {
                LiveMetrics.Stop(null);
                outbox.Clear();
            }
            else
            {
                LiveMetrics.Current?.Frame(now, queue, entities);
                if (!ready && !initializing && now >= nextInit) { nextInit = now + 60; Initialize(); }
                if (ready && now >= nextInit && (outbox.Count > 0 || flushRequested)) Drain(8);
            }
        }
        if (!allowed)
        {
            if (collecting)
            {
                ResetWindow();
                severeEpisode = severeCapture = false;
                healthySince = nextSample = frameTotal = 0;
                trendCount = trendFrames = severeStreak = 0;
            }
            collecting = false;
            return;
        }
        if (!ready)
        {
            if (!initializing && now >= nextInit) { nextInit = now + 60; Initialize(); }
            return;
        }
        collecting = true;
        float frame = previous > 0 ? (float)((now - previous) * 1000) : 0;
        previous = now;
        int gc = GC.CollectionCount(0);
        int gcBeforeFrame = previousGc;
        previousGc = gc;
        if (now < ignoreUntil) return;
        if (test && !simulated)
        {
            if (severeTest && trendCount < 2)
            {
                SampleTrend(now, frame);
                return;
            }
            simulated = true;
            Mark("diagnostic_probe", "game");
            previous -= severeTest ? 1.05 : .13; // Synthetic frame, never block gameplay.
            return;
        }
        Observe(now, frame, gc, gcBeforeFrame);
    }

    private void Observe(double now, float frame, int gc, int gcBeforeFrame)
    {
        streak = frame > 50 ? streak + 1 : 0;
        severeStreak = frame >= 500 ? severeStreak + 1 : 0;
        if (severeEpisode)
        {
            if (frame <= 50)
            {
                if (healthySince == 0) healthySince = now;
                if (now - healthySince >= 30) severeEpisode = false;
            }
            else healthySince = 0;
        }
        bool severe = !severeEpisode && (frame >= 1000 || severeStreak >= 3);
        if (severe)
        {
            severeEpisode = true;
            healthySince = 0;
        }
        if ((severe && (test || DailyCount(SevereCountKey) < SevereDailyLimit)) ||
            (!capturing && !severeEpisode && (frame > 100 || streak >= 5) &&
             now >= nextReport && (test || DailyCount(CountKey) < 10)))
        {
            severeCapture = severe;
            capturing = true;
            trigger = now;
            gcStart = gcBeforeFrame;
            slowFrames = streak;
            maxFrame = 0;
            beforeCount = afterCount = 0;
            for (int i = Math.Max(0, sequence - before.Length); i < sequence; i++)
            {
                var entry = history[i % history.Length];
                if (entry.Time >= now - 30) before[beforeCount++] = entry;
            }
        }
        else if (capturing && frame > 50) slowFrames++;
        if (!severeEpisode) SampleTrend(now, frame);
        if (!capturing) return;
        if (frame > maxFrame)
        {
            maxFrame = frame;
            memory = Profiler.GetTotalAllocatedMemoryLong() / 1048576f;
            peakQueue = queue;
            peakEntities = entities;
            peakGift = now - lastDispatch <= 30 ? gift : null;
            peakPhase = phase;
            peakTime = now;
        }
        if (now - trigger < 10) return;
        capturing = false;
        nextReport = now + 300;
        try { Send(gc); }
        catch (Exception error) { Debug.LogWarning("Performance Analytics event failed: " + error.GetType().Name); }
        finally
        {
            if (test)
            {
                test = simulated = severeTest = collecting = severeEpisode = false;
                trendCount = trendFrames = severeStreak = 0;
                healthySince = frameTotal = nextSample = nextReport = 0;
                ResetWindow();
            }
        }
    }

    private void SampleTrend(double now, float frame)
    {
        if (frame <= 0) return;
        frameTotal += frame;
        trendFrames++;
        if (now < nextSample) return;
        var sample = new TrendSample
        {
            Time = now, MeanFrameMs = (float)(frameTotal / trendFrames),
            MemoryMb = Profiler.GetTotalAllocatedMemoryLong() / 1048576f,
            Queue = queue, Entities = entities
        };
        if (trendCount == 0) baseline = sample;
        trend[trendCount++ % trend.Length] = sample;
        nextSample = now + (test && severeTest ? 2 : 300);
        frameTotal = trendFrames = 0;
    }

    private int DailyCount(string key) => PlayerPrefs.GetString(DayKey) == DateTime.UtcNow.ToString("yyyyMMdd")
        ? PlayerPrefs.GetInt(key) : 0;

    private void Send(int gc)
    {
        string countKey = severeCapture ? SevereCountKey : CountKey;
        int count = DailyCount(countKey);
        if (!test && count >= (severeCapture ? SevereDailyLimit : 10)) return;
        string id = Guid.NewGuid().ToString("N");
        rows.Clear();
        var summary = new Dictionary<string,object>
        {
            { "report_id", id }, { "max_frame_ms", maxFrame }, { "slow_frame_count", slowFrames },
            { "gc_count_delta", Math.Max(0, gc - gcStart) }, { "memory_mb", memory },
            { "gift_key", peakGift ?? "none" }, { "gift_queue_count", peakQueue },
            { "active_entity_count", peakEntities }, { "build_version", Application.version }, { "is_test", test }
        };
        AddRow("performance_hitch", summary);
        if (!test)
        {
            string today = DateTime.UtcNow.ToString("yyyyMMdd");
            if (PlayerPrefs.GetString(DayKey) != today)
            {
                PlayerPrefs.SetInt(CountKey, 0);
                PlayerPrefs.SetInt(SevereCountKey, 0);
                PlayerPrefs.SetString(DayKey, today);
            }
            PlayerPrefs.SetInt(countKey, count + 1);
            PlayerPrefs.Save();
        }
        for (int i = 0; i < beforeCount + afterCount; i++)
        {
            var entry = i < beforeCount ? before[i] : after[i - beforeCount];
            AddRow("hitch_context", new Dictionary<string,object>
            {
                { "report_id", id }, { "sequence_index", i },
                { "relative_time_ms", (float)((entry.Time - trigger) * 1000) },
                { "action_name", entry.Action }, { "action_source", entry.Source },
                { "gift_key", entry.Gift ?? "none" }, { "item_count", entry.Count },
                { "duration_ms", entry.Duration }, { "is_test", test }
            });
        }
        int index = beforeCount + afterCount;
        AddRow("hitch_context", new Dictionary<string,object>
        {
            { "report_id", id }, { "sequence_index", index++ }, { "relative_time_ms", (float)((peakTime - trigger) * 1000) },
            { "action_name", "peak_phase" }, { "action_source", "game" }, { "gift_key", peakPhase ?? "menu" },
            { "item_count", 0 }, { "duration_ms", -1f }, { "is_test", test }
        });
        if (severeCapture)
        {
            var latest = trendCount > 0 ? trend[(trendCount - 1) % trend.Length] : default;
            if (trendCount > 1) SendTrend(id, index++, "trend_baseline", baseline);
            if (trendCount > 0) SendTrend(id, index++, "trend_before_hitch", latest);
            SendTrend(id, index, "severe_hitch", new TrendSample
            {
                Time = peakTime, MeanFrameMs = maxFrame, MemoryMb = memory,
                Queue = peakQueue, Entities = peakEntities
            });
        }
        WriteReport(id);
    }

    private void AddRow(string name, Dictionary<string,object> fields)
    {
        fields.Add("event_name", name);
        rows.Add(fields);
    }

    private static readonly JsonSerializerSettings AnalyticsJson = new()
    {
        Culture = System.Globalization.CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None
    };

    private void WriteReport(string id)
    {
        bool upload = ready && Share;
        foreach (var row in rows)
        {
            var evt = new CustomEvent((string)row["event_name"]);
            evt.Add("report_id", id);
            evt.Add("metrics_json", JsonConvert.SerializeObject(row, AnalyticsJson));
            if (upload) AnalyticsService.Instance.RecordEvent(evt);
        }
        if (test && upload)
        {
            AnalyticsService.Instance.Flush();
            Debug.Log($"Unity Analytics flush requested. report_id={id} rows={rows.Count}");
        }
    }

    private void SendTrend(string id, int index, string action, TrendSample sample)
    {
        // Keep the existing dashboard schema. The tagged string describes the point's metrics.
        string metrics = FormattableString.Invariant(
            $"frame_ms={sample.MeanFrameMs:F1};mem_mb={sample.MemoryMb:F1};queue={sample.Queue};entities={sample.Entities}");
        AddRow("hitch_context", new Dictionary<string,object>
        {
            { "report_id", id }, { "sequence_index", index },
            { "relative_time_ms", (float)((sample.Time - trigger) * 1000) },
            { "action_name", action }, { "action_source", "game" },
            { "gift_key", metrics }, { "item_count", 0 }, { "duration_ms", -1f }, { "is_test", test }
        });
    }
}
