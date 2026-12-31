using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace SomeoneSanta.Phase11
{
    /// <summary>
    /// Phase 11 audio evidence: captures the real final audio mix of the running game to a WAV file.
    ///   SomeonesSanta_WrappingElf.exe -phase11audiocapture &lt;outDir&gt;
    /// The hook component lives on the AudioListener GameObject: Unity calls its OnAudioFilterRead with
    /// the fully mixed output (background music + all sound effects). The audio-thread callback only
    /// copies and enqueues the buffer (no I/O, no locks); the main thread drains the queue, writes a
    /// 16-bit PCM WAV and computes per-second peak / RMS levels.
    /// </summary>
    public class Phase11AudioCapture : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private string wavPath;
        private FileStream fs;
        private readonly ConcurrentQueue<float[]> queue = new ConcurrentQueue<float[]>();
        private int channels = 2;
        private int sampleRate = 48000;
        private long samplesWritten;
        private int droppedBuffers;
        private float globalPeak;
        private double globalSumSq;
        private long globalSamples;
        private float secPeak;
        private double secSumSq;
        private long secSamples;
        private double secStart;
        private int activeSeconds;
        private int totalSeconds;
        private readonly StringBuilder csv = new StringBuilder();
        private bool capturing = true;
        private volatile bool ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase11audiocapture");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase11AudioCapture");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase11AudioCapture>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[P11Audio] booted -> " + t.outDir);
        }

        private void Start()
        {
            sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            wavPath = Path.Combine(outDir, "game_audio_capture.wav");
            var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            AudioListener target = null;
            foreach (var l in listeners) { if (l != null && l.isActiveAndEnabled) { target = l; break; } }
            if (target == null && listeners.Length > 0) target = listeners[0];
            if (target == null)
            {
                Debug.LogError("[P11Audio] no AudioListener found; capture disabled");
                capturing = false;
                return;
            }
            fs = new FileStream(wavPath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            WriteWavHeader(fs, 0, channels, sampleRate);
            fs.Seek(0, SeekOrigin.End);
            var listenerGo = target.gameObject;
            if (listenerGo.GetComponent<Phase11AudioCaptureHook>() == null)
                listenerGo.AddComponent<Phase11AudioCaptureHook>().Sink = this;
            ready = true;
            secStart = Time.realtimeSinceStartupAsDouble;
            csv.AppendLine("t,peak_dbfs,rms_dbfs,active_pct");
            Debug.Log("[P11Audio] capturing from AudioListener on '" + listenerGo.name + "' rate=" + sampleRate + " ch=" + channels);
        }

        /// <summary>Audio thread: enqueue a copy of the mixed buffer only (no I/O, no locks).</summary>
        public void OnAudio(float[] data, int ch)
        {
            if (!capturing || data == null || data.Length == 0) return;
            if (queue.Count > 2600) { Interlocked.Increment(ref droppedBuffers); return; }
            channels = Mathf.Clamp(ch, 1, 8);
            var copy = new float[data.Length];
            Array.Copy(data, copy, data.Length);
            queue.Enqueue(copy);
        }

        private void Update()
        {
            if (!ready || fs == null) return;
            Drain();
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - secStart >= 1.0)
            {
                double dur = now - secStart;
                secStart = now;
                totalSeconds++;
                float peakDb = secPeak > 0f ? 20f * Mathf.Log10(secPeak) : -120f;
                float rms = secSamples > 0 ? (float)Math.Sqrt(secSumSq / secSamples) : 0f;
                float rmsDb = rms > 0f ? 20f * Mathf.Log10(rms) : -120f;
                double denom = Math.Max(1e-6, dur * sampleRate * channels);
                float activePct = (float)Math.Min(1.0, secSamples / denom) * 100f;
                if (rmsDb > -50f) activeSeconds++;
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0},{2:0.0},{3:0.0}", now, peakDb, rmsDb, activePct));
                secPeak = 0f; secSumSq = 0d; secSamples = 0;
            }
        }

        private void Drain()
        {
            float[] buf;
            int drained = 0;
            while (drained < 96 && queue.TryDequeue(out buf))
            {
                drained++;
                int ch = channels;
                byte[] bytes = new byte[buf.Length * 2];
                for (int i = 0; i < buf.Length; i++)
                {
                    float v = Mathf.Clamp(buf[i], -1f, 1f);
                    float a = v < 0f ? -v : v;
                    if (a > secPeak) secPeak = a;
                    if (a > globalPeak) globalPeak = a;
                    double sq = (double)v * v;
                    secSumSq += sq; globalSumSq += sq;
                    short s = (short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767);
                    bytes[i * 2] = (byte)(s & 0xff);
                    bytes[i * 2 + 1] = (byte)((s >> 8) & 0xff);
                }
                fs.Write(bytes, 0, bytes.Length);
                long n = buf.Length / Mathf.Max(1, ch);
                secSamples += n; globalSamples += n; samplesWritten += n;
            }
        }

        private void OnApplicationQuit() { Finish(); }

        private void Finish()
        {
            if (!capturing || fs == null) return;
            capturing = false;
            Drain();
            fs.Flush();
            fs.Seek(0, SeekOrigin.Begin);
            WriteWavHeader(fs, samplesWritten, channels, sampleRate);
            fs.Close();
            fs = null;
            double dur = (double)samplesWritten / sampleRate;
            float globalPeakDb = globalPeak > 0f ? 20f * Mathf.Log10(globalPeak) : -120f;
            double rms = globalSamples > 0 ? Math.Sqrt(globalSumSq / globalSamples) : 0d;
            float globalRmsDb = rms > 0 ? (float)(20.0 * Math.Log10(rms)) : -120f;
            File.WriteAllText(Path.Combine(outDir, "audio_levels.csv"), csv.ToString());
            string json = "{\n" +
                "  \"phase\": 11,\n" +
                "  \"wav\": \"" + wavPath.Replace("\\", "/") + "\",\n" +
                "  \"sample_rate\": " + sampleRate + ",\n" +
                "  \"channels\": " + channels + ",\n" +
                "  \"samples_written\": " + samplesWritten + ",\n" +
                "  \"duration_s\": " + dur.ToString("F2", CultureInfo.InvariantCulture) + ",\n" +
                "  \"peak_dbfs\": " + globalPeakDb.ToString("F2", CultureInfo.InvariantCulture) + ",\n" +
                "  \"rms_dbfs\": " + globalRmsDb.ToString("F2", CultureInfo.InvariantCulture) + ",\n" +
                "  \"active_seconds_rms_above_minus50\": " + activeSeconds + ",\n" +
                "  \"total_seconds\": " + totalSeconds + ",\n" +
                "  \"dropped_buffers\": " + droppedBuffers + "\n" +
                "}\n";
            File.WriteAllText(Path.Combine(outDir, "audio_capture_report.json"), json);
            Debug.Log("[P11Audio] finished: " + json.Replace("\n", " "));
        }

        private static void WriteWavHeader(Stream s, long sampleFrames, int ch, int rate)
        {
            using (var w = new BinaryWriter(s, Encoding.ASCII, true))
            {
                long dataBytes = sampleFrames * ch * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write((int)(36 + dataBytes));
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);              // PCM
                w.Write((short)ch);
                w.Write(rate);
                w.Write(rate * ch * 2);
                w.Write((short)(ch * 2));
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write((int)dataBytes);
            }
            s.Flush();
        }
    }

    /// <summary>Dedicated hook on the AudioListener GameObject (its OnAudioFilterRead receives the final mix).</summary>
    public class Phase11AudioCaptureHook : MonoBehaviour
    {
        public Phase11AudioCapture Sink;
        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (Sink != null) Sink.OnAudio(data, channels);
        }
    }
}
