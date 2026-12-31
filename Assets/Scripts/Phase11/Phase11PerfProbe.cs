using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase07;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Phase11
{
    /// <summary>
    /// Phase 11 performance & stability probe for the built player:
    ///   SomeonesSanta_WrappingElf.exe -phase11perf &lt;outDir&gt; [durationSeconds=150]
    /// Starts a real round from the main menu, then auto-plays it through real interactions (prepare
    /// special gifts, wrap, walk back and forth between two spots beside the station, auto-restart on
    /// Victory / Game Over) while sampling per-frame time, memory, errors and gameplay state.
    /// Writes probe_ready.txt / probe_gameplay_ready.txt (for external startup timing),
    /// perf_seconds.csv, perf_report.json and probe_done.txt, then quits.
    /// </summary>
    public class Phase11PerfProbe : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private float duration = 150f;

        private GameDirector director;
        private GameUI ui;
        private GameStateManager state;
        private ScoreSystem score;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private WrappingLineManager line;
        private Camera cam;
        private Process proc;

        private float readyAt;
        private float gameplayReadyAt = -1f;
        private readonly List<float> frameTimes = new List<float>();
        private readonly StringBuilder secondsCsv = new StringBuilder();
        private readonly List<string> errorSamples = new List<string>();
        private int errorCount, exceptionCount, assertCount;
        private float startupUsedMb;
        private float peakWorkingSetMb;
        private float mainMenuWait;
        private int stateTransitions;
        private GameState lastState = (GameState)(-1);
        private readonly Dictionary<string, int> stateFrames = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase11perf");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase11PerfProbe");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase11PerfProbe>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            if (idx + 2 < args.Length)
            {
                float d;
                if (float.TryParse(args[idx + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 5f)
                    t.duration = Mathf.Min(d, 900f);
            }
            Directory.CreateDirectory(t.outDir);
        }

        private void Start()
        {
            readyAt = Time.realtimeSinceStartup;
            try { File.WriteAllText(Path.Combine(outDir, "probe_ready.txt"), DateTime.Now.ToString("o") + " realtime=" + readyAt.ToString("F2", CultureInfo.InvariantCulture)); } catch { }
            Application.logMessageReceived += OnLog;
            StartCoroutine(Run());
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error) { errorCount++; if (errorSamples.Count < 15) errorSamples.Add("ERROR: " + condition); }
            else if (type == LogType.Exception) { exceptionCount++; if (errorSamples.Count < 15) errorSamples.Add("EXCEPTION: " + condition); }
            else if (type == LogType.Assert) { assertCount++; if (errorSamples.Count < 15) errorSamples.Add("ASSERT: " + condition); }
        }

        private System.Collections.IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            score = FindAnyObjectByType<ScoreSystem>();
            player = FindAnyObjectByType<ElfPlayerController>();
            interaction = FindAnyObjectByType<PlayerInteraction>();
            cam = Camera.main;
            if (director == null || ui == null || player == null || interaction == null)
            {
                Debug.LogError("[P11Perf] missing scene references");
                Finish(false);
                yield break;
            }
            state = director.gameState;
            line = director.line;
            proc = Process.GetCurrentProcess();
            startupUsedMb = proc.WorkingSet64 / (1024f * 1024f);
            peakWorkingSetMb = startupUsedMb;

            // ---- start the round through the real Play button
            yield return new WaitForSecondsRealtime(0.8f); // brief menu idle (music plays)
            mainMenuWait = Time.realtimeSinceStartup - readyAt;
            director.ForcedNextType = GiftType.Normal;
            var play = ui.GetButton("Play");
            if (play != null) play.onClick.Invoke();
            float tWait = Time.realtimeSinceStartup;
            while (state != null && state.State != GameState.Playing && Time.realtimeSinceStartup - tWait < 12f) yield return null;
            gameplayReadyAt = Time.realtimeSinceStartup - readyAt;
            try { File.WriteAllText(Path.Combine(outDir, "probe_gameplay_ready.txt"), DateTime.Now.ToString("o") + " after_ready=" + gameplayReadyAt.ToString("F2", CultureInfo.InvariantCulture)); } catch { }

            secondsCsv.AppendLine("t,fps_avg,fps_min,frame_ms_max,frame_ms_avg,ws_mb,managed_mb,state,score,cat_visible");
            float probeStart = Time.realtimeSinceStartup;
            float nextSecondBoundary = probeStart + 1f;
            float secStart = probeStart;
            int secFrames = 0;
            float secMaxDt = 0f;
            double secSumDt = 0d;
            float secPeakWs = 0f;

            Vector3[] waypoints = { new Vector3(2.35f, 0f, -1.74f), new Vector3(1.50f, 0f, -1.74f) };
            int wp = 0;
            float driveUntil = -1f;
            float nextBurstAt = -1f;
            float nextPrimaryAt = -1f;
            float nextWrapAt = -1f;
            Vector3 driveTarget = waypoints[0];

            while (Time.realtimeSinceStartup - probeStart < duration)
            {
                float dt = Time.unscaledDeltaTime;
                float now = Time.realtimeSinceStartup;
                frameTimes.Add(dt);
                if (dt > secMaxDt) secMaxDt = dt;
                secSumDt += dt;
                secFrames++;
                if (proc != null)
                {
                    try
                    {
                        float ws = proc.WorkingSet64 / (1024f * 1024f);
                        if (ws > peakWorkingSetMb) peakWorkingSetMb = ws;
                        if (ws > secPeakWs) secPeakWs = ws;
                    }
                    catch { }
                }

                GameState st = state != null ? state.State : GameState.MainMenu;
                if (st != lastState)
                {
                    lastState = st;
                    stateTransitions++;
                }
                string stKey = st.ToString();
                if (!stateFrames.ContainsKey(stKey)) stateFrames[stKey] = 0;
                stateFrames[stKey]++;

                if (st == GameState.Playing)
                {
                    if (nextBurstAt < 0f) nextBurstAt = now + 3.0f;
                    if (now >= nextBurstAt && now > driveUntil)
                    {
                        driveTarget = waypoints[wp % waypoints.Length];
                        wp++;
                        driveUntil = now + 0.55f;
                        nextBurstAt = now + 4.8f;
                    }
                    if (now < driveUntil)
                    {
                        Vector3 flat = new Vector3(driveTarget.x - player.transform.position.x, 0f, driveTarget.z - player.transform.position.z);
                        if (flat.magnitude > 0.08f)
                        {
                            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
                            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                            player.Move(Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f));
                        }
                        else player.Move(Vector2.zero);
                    }
                    else
                    {
                        player.Move(Vector2.zero);
                        interaction.Refresh();
                        var cur = interaction.Current;
                        if (cur != null)
                        {
                            if (cur.CanPrimary)
                            {
                                if (now >= nextPrimaryAt) { interaction.TryPrimary(); nextPrimaryAt = now + 0.32f; }
                            }
                            else if (now >= nextWrapAt)
                            {
                                interaction.TryWrap();
                                nextWrapAt = now + 0.4f;
                            }
                        }
                    }
                }
                else if (st == GameState.Victory || st == GameState.GameOver)
                {
                    var again = ui.GetButton(st == GameState.Victory ? "VictoryPlayAgain" : "GameOverRetry");
                    if (again != null) { again.onClick.Invoke(); restarts++; }
                    else { state.Restart(); state.StartGame(); restarts++; }
                    yield return new WaitForSecondsRealtime(0.4f);
                }
                else if (st == GameState.Paused)
                {
                    var resume = ui.GetButton("PauseResume");
                    if (resume != null) resume.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.2f);
                }
                else if (st == GameState.MainMenu)
                {
                    var play2 = ui.GetButton("Play");
                    if (play2 != null) play2.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.4f);
                }

                if (now >= nextSecondBoundary)
                {
                    float span = now - secStart;
                    float fpsAvg = span > 0f ? secFrames / span : 0f;
                    if (fpsAvg < minBucketFps) minBucketFps = fpsAvg;
                    float fpsMin = secMaxDt > 0f ? 1f / secMaxDt : 0f;
                    float frameMsAvg = secFrames > 0 ? (float)(secSumDt / secFrames * 1000.0) : 0f;
                    float managedMb = GC.GetTotalMemory(false) / (1024f * 1024f);
                    secondsCsv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "{0:0.0},{1:0.0},{2:0.0},{3:0.0},{4:0.0},{5:0.0},{6:0.0},{7},{8},{9}",
                        now - probeStart, fpsAvg, fpsMin, secMaxDt * 1000f, frameMsAvg, secPeakWs, managedMb,
                        state != null ? state.State.ToString() : "?", score != null ? score.TotalScore : 0,
                        (director.catCompanion != null && director.catCompanion.IsVisible) ? 1 : 0));
                    secStart = now; nextSecondBoundary = now + 1f; secFrames = 0; secMaxDt = 0f; secSumDt = 0d; secPeakWs = 0f;
                }
                yield return null;
            }
            Finish(true);
        }

        private void Finish(bool completed)
        {
            Application.logMessageReceived -= OnLog;
            float totalTime = 0f;
            float maxDt = 0f;
            double sumDt = 0d;
            foreach (var d in frameTimes)
            {
                sumDt += d;
                totalTime += d;
                if (d > maxDt) maxDt = d;
            }
            // percentiles over the recorded frame times
            var sorted = new List<float>(frameTimes);
            sorted.Sort();
            Func<double, float> pct = q =>
            {
                if (sorted.Count == 0) return 0f;
                int i = Mathf.Clamp((int)Math.Round(q * (sorted.Count - 1)), 0, sorted.Count - 1);
                return sorted[i] * 1000f;
            };
            float avgFps = totalTime > 0f ? frameTimes.Count / totalTime : 0f;
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"phase\": 11,");
            sb.AppendLine("  \"completed\": " + (completed ? "true" : "false") + ",");
            sb.AppendLine("  \"duration_s\": " + totalTime.ToString("F2", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("  \"frames\": " + frameTimes.Count + ",");
            sb.AppendLine("  \"startup\": {");
            sb.AppendLine("    \"probe_ready_realtime_s\": " + readyAt.ToString("F2", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"menu_idle_wait_s\": " + mainMenuWait.ToString("F3", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"to_gameplay_after_ready_s\": " + (gameplayReadyAt >= 0f ? gameplayReadyAt.ToString("F2", CultureInfo.InvariantCulture) : "null") + ",");
            sb.AppendLine("    \"working_set_at_probe_start_mb\": " + startupUsedMb.ToString("F1", CultureInfo.InvariantCulture));
            sb.AppendLine("  },");
            sb.AppendLine("  \"fps\": {");
            sb.AppendLine("    \"avg\": " + avgFps.ToString("F1", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"min_1s_bucket\": " + (minBucketFps > 1e9f ? 0f : minBucketFps).ToString("F1", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"worst_instant_fps\": " + (maxDt > 0f ? (1f / maxDt).ToString("F1", CultureInfo.InvariantCulture) : "0"));
            sb.AppendLine("  },");
            sb.AppendLine("  \"frame_time_ms\": {");
            sb.AppendLine("    \"avg\": " + (frameTimes.Count > 0 ? (sumDt / frameTimes.Count * 1000.0).ToString("F2", CultureInfo.InvariantCulture) : "0") + ",");
            sb.AppendLine("    \"p50\": " + pct(0.50).ToString("F2", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"p95\": " + pct(0.95).ToString("F2", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"p99\": " + pct(0.99).ToString("F2", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"max\": " + (maxDt * 1000f).ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("  },");
            sb.AppendLine("  \"memory\": {");
            sb.AppendLine("    \"working_set_start_mb\": " + startupUsedMb.ToString("F1", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"working_set_peak_mb\": " + peakWorkingSetMb.ToString("F1", CultureInfo.InvariantCulture) + ",");
            sb.AppendLine("    \"working_set_end_mb\": " + (proc != null ? (proc.WorkingSet64 / (1024f * 1024f)).ToString("F1", CultureInfo.InvariantCulture) : "0") + ",");
            sb.AppendLine("    \"managed_heap_end_mb\": " + (GC.GetTotalMemory(false) / (1024f * 1024f)).ToString("F1", CultureInfo.InvariantCulture));
            sb.AppendLine("  },");
            sb.AppendLine("  \"gameplay\": {");
            sb.AppendLine("    \"final_score\": " + (score != null ? score.TotalScore : 0) + ",");
            sb.AppendLine("    \"state_transitions\": " + stateTransitions + ",");
            sb.AppendLine("    \"restarts\": " + restarts + ",");
            sb.AppendLine("    \"state_frames\": {");
            bool first = true;
            foreach (var kv in stateFrames)
            {
                sb.AppendLine("      " + (first ? "" : ",") + "\"" + kv.Key + "\": " + kv.Value);
                first = false;
            }
            sb.AppendLine("    }");
            sb.AppendLine("  },");
            sb.AppendLine("  \"errors\": {");
            sb.AppendLine("    \"error_logs\": " + errorCount + ",");
            sb.AppendLine("    \"exceptions\": " + exceptionCount + ",");
            sb.AppendLine("    \"asserts\": " + assertCount + ",");
            sb.AppendLine("    \"samples\": [" + (errorSamples.Count > 0 ? "\n      \"" + string.Join("\",\n      \"", errorSamples.ToArray()).Replace("\\", "/").Replace("\"", "'") + "\"\n    " : "") + "]");
            sb.AppendLine("  }");
            sb.AppendLine("}");
            try
            {
                File.WriteAllText(Path.Combine(outDir, "perf_report.json"), sb.ToString());
                File.WriteAllText(Path.Combine(outDir, "perf_seconds.csv"), secondsCsv.ToString());
                File.WriteAllText(Path.Combine(outDir, "probe_done.txt"), DateTime.Now.ToString("o"));
            }
            catch (Exception e) { Debug.LogError("[P11Perf] write failed: " + e.Message); }
            Debug.Log("[P11Perf] finished frames=" + frameTimes.Count + " avgFps=" + avgFps.ToString("F1", CultureInfo.InvariantCulture) + " errors=" + (errorCount + exceptionCount + assertCount));
            Application.Quit();
        }

        private float minBucketFps = float.MaxValue;
        private int restarts;
    }
}
