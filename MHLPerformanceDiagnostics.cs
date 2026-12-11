using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace TinyBarnMHL
{
    internal enum MHLPerformanceMetric
    {
        MyModUIUpdate,
        OnlinePlayerRefresh,
        RosterApply,
        StatsTrackerUpdate,
        MinimapUpdate,
        MinimapRinkLookup,
        RinkWatchdog,
        SceneryRefresh,
        RinkNetworkUpdate,
        PassPracticeUpdate,
        PuckHeightLateUpdate,
        PlayerBodyLateUpdate,
        Count
    }

    internal sealed class MHLPerformanceDiagnostics : MonoBehaviour
    {
        private const float ReportIntervalSeconds = 10f;

        private static readonly string[] MetricNames =
        {
            "MyModUI.Update",
            "MyModUI.RefreshOnlinePlayerStats",
            "MHLIceCapSync.ApplyRoster",
            "MHLGameStatsTracker.Update",
            "MinimapTextureSwapper.Update",
            "MinimapTextureSwapper.FindActiveRinkName",
            "RinkSpawnBehaviour.Update",
            "SceneryRowCreator.Update",
            "RinkNetworkAuthority.Update",
            "PassPractice.Update",
            "PuckHeightRing.LateUpdate",
            "PlayerBodySwapper.LateUpdate",
        };

        private static readonly MetricData[] Metrics = CreateMetrics();

        private int frameCount;
        private int fixedUpdateCount;
        private int framesOver33Ms;
        private int framesOver50Ms;
        private int framesOver100Ms;
        private float frameTimeTotalMs;
        private float frameTimeMaxMs;
        private float nextReportTime;
        private int lastGen0Collections;
        private int lastGen1Collections;
        private int lastGen2Collections;

        private sealed class MetricData
        {
            internal long Calls;
            internal double TotalMilliseconds;
            internal double MaxMilliseconds;
        }

        internal struct SampleScope : IDisposable
        {
            private readonly MHLPerformanceMetric metric;
            private readonly long startTimestamp;

            internal SampleScope(MHLPerformanceMetric metric)
            {
                this.metric = metric;
                startTimestamp = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                long elapsedTicks = Stopwatch.GetTimestamp() - startTimestamp;
                Record(metric, elapsedTicks);
            }
        }

        internal static SampleScope Measure(MHLPerformanceMetric metric)
        {
            return new SampleScope(metric);
        }

        private static MetricData[] CreateMetrics()
        {
            var metrics = new MetricData[(int)MHLPerformanceMetric.Count];
            for (int i = 0; i < metrics.Length; i++)
                metrics[i] = new MetricData();
            return metrics;
        }

        private static void Record(MHLPerformanceMetric metric, long elapsedTicks)
        {
            int index = (int)metric;
            if (index < 0 || index >= Metrics.Length)
                return;

            double elapsedMilliseconds = elapsedTicks * 1000.0 / Stopwatch.Frequency;
            MetricData data = Metrics[index];
            data.Calls++;
            data.TotalMilliseconds += elapsedMilliseconds;
            if (elapsedMilliseconds > data.MaxMilliseconds)
                data.MaxMilliseconds = elapsedMilliseconds;
        }

        private void Awake()
        {
            for (int i = 0; i < Metrics.Length; i++)
            {
                Metrics[i].Calls = 0;
                Metrics[i].TotalMilliseconds = 0;
                Metrics[i].MaxMilliseconds = 0;
            }

            nextReportTime = Time.unscaledTime + ReportIntervalSeconds;
            lastGen0Collections = GC.CollectionCount(0);
            lastGen1Collections = GC.CollectionCount(1);
            lastGen2Collections = GC.CollectionCount(2);

            Debug.Log("[TinyBarnPerf] Started; Unity=" + Application.unityVersion
                + ", targetFPS=" + Application.targetFrameRate
                + ", vSync=" + QualitySettings.vSyncCount
                + ", CPU=" + SystemInfo.processorType
                + ", GPU=" + SystemInfo.graphicsDeviceName
                + ", graphicsAPI=" + SystemInfo.graphicsDeviceType + ".");
        }

        private void Update()
        {
            float frameMilliseconds = Time.unscaledDeltaTime * 1000f;
            frameCount++;
            frameTimeTotalMs += frameMilliseconds;
            if (frameMilliseconds > frameTimeMaxMs)
                frameTimeMaxMs = frameMilliseconds;
            if (frameMilliseconds >= 33.3f)
                framesOver33Ms++;
            if (frameMilliseconds >= 50f)
                framesOver50Ms++;
            if (frameMilliseconds >= 100f)
                framesOver100Ms++;

            if (Time.unscaledTime >= nextReportTime)
                WriteReport();
        }

        private void FixedUpdate()
        {
            fixedUpdateCount++;
        }

        private void WriteReport()
        {
            float elapsedSeconds = Mathf.Max(0.001f, Time.unscaledTime - (nextReportTime - ReportIntervalSeconds));
            float averageFrameMs = frameCount > 0 ? frameTimeTotalMs / frameCount : 0f;
            float measuredFps = frameCount / elapsedSeconds;
            long heapBytes = GC.GetTotalMemory(false);
            int gen0Collections = GC.CollectionCount(0);
            int gen1Collections = GC.CollectionCount(1);
            int gen2Collections = GC.CollectionCount(2);
            NetworkManager networkManager = NetworkManager.Singleton;
            string networkState = networkManager == null
                ? "offline"
                : (networkManager.IsServer ? "server" : networkManager.IsClient ? "client" : "connected")
                    + "/clients=" + networkManager.ConnectedClientsIds.Count;
            GameManager gameManager = MHLGameApi.GameManager;
            string gamePhase = gameManager != null ? gameManager.Phase.ToString() : "none";
            var playerManager = MHLGameApi.Players;
            var players = playerManager != null ? playerManager.GetPlayers() : null;
            int playerCount = players != null ? players.Count : -1;

            var report = new StringBuilder(512);
            report.Append("[TinyBarnPerf] scene=").Append(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
                .Append(", phase=").Append(gamePhase)
                .Append(", net=").Append(networkState)
                .Append(", players=").Append(playerCount)
                .Append(", focused=").Append(Application.isFocused)
                .Append(", timeScale=").Append(Time.timeScale.ToString("F2", CultureInfo.InvariantCulture))
                .Append(", fps=").Append(measuredFps.ToString("F1", CultureInfo.InvariantCulture))
                .Append(", frameMs(avg/max)=")
                .Append(averageFrameMs.ToString("F1", CultureInfo.InvariantCulture)).Append('/')
                .Append(frameTimeMaxMs.ToString("F1", CultureInfo.InvariantCulture))
                .Append(", frames>=33/50/100ms=").Append(framesOver33Ms).Append('/')
                .Append(framesOver50Ms).Append('/').Append(framesOver100Ms)
                .Append(", fixedUpdates=").Append(fixedUpdateCount)
                .Append(", GC(0/1/2)=")
                .Append(gen0Collections - lastGen0Collections).Append('/')
                .Append(gen1Collections - lastGen1Collections).Append('/')
                .Append(gen2Collections - lastGen2Collections)
                .Append(", heapMB=")
                .Append((heapBytes / (1024.0 * 1024.0)).ToString("F1", CultureInfo.InvariantCulture))
                .Append(", hotspots=");

            bool hasMetric = false;
            for (int i = 0; i < Metrics.Length; i++)
            {
                MetricData data = Metrics[i];
                if (data.Calls == 0)
                    continue;

                if (hasMetric)
                    report.Append(';');
                hasMetric = true;
                report.Append(MetricNames[i]).Append("[n=").Append(data.Calls)
                    .Append(",avg=")
                    .Append((data.TotalMilliseconds / data.Calls).ToString("F3", CultureInfo.InvariantCulture))
                    .Append("ms,max=")
                    .Append(data.MaxMilliseconds.ToString("F3", CultureInfo.InvariantCulture))
                    .Append("ms]");
                data.Calls = 0;
                data.TotalMilliseconds = 0;
                data.MaxMilliseconds = 0;
            }

            if (!hasMetric)
                report.Append("none");

            Debug.Log(report.ToString());
            lastGen0Collections = gen0Collections;
            lastGen1Collections = gen1Collections;
            lastGen2Collections = gen2Collections;
            frameCount = 0;
            fixedUpdateCount = 0;
            framesOver33Ms = 0;
            framesOver50Ms = 0;
            framesOver100Ms = 0;
            frameTimeTotalMs = 0f;
            frameTimeMaxMs = 0f;
            nextReportTime = Time.unscaledTime + ReportIntervalSeconds;
        }
    }
}
