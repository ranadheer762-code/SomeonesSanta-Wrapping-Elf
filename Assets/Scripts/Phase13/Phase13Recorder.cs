using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SomeoneSanta.Phase13
{
    /// <summary>
    /// Phase 13 in-game frame recorder (evidence tooling, built player only):
    ///   SomeonesSanta_WrappingElf.exe ... -phase13record &lt;out.mp4&gt; [ffmpegExe]
    /// Captures the real rendered back-buffer at a paced 30 fps (duplicating the last frame when the
    /// frame budget is missed) and pipes RGB24 frames straight into ffmpeg (libx264). Works even when
    /// the desktop session is locked or a screen saver is on (unlike desktop capture), and produces
    /// a video that starts on the first rendered frame (the main menu). Pair with
    /// -phase11audiocapture for the audio mix; both start on the first scene frame, so they align.
    /// </summary>
    public class Phase13Recorder : MonoBehaviour
    {
        private static bool booted;
        private string outPath;
        private string ffmpegExe;
        private Process ff;
        private Stream stdin;
        private volatile bool stop;
        private Texture2D tex;
        private byte[] buffer;
        private int width, height;
        private int framesWritten;
        private float startTime;
        private string markerDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase13record");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase13Recorder");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<Phase13Recorder>();
            r.outPath = Path.GetFullPath(args[idx + 1]);
            r.ffmpegExe = (idx + 2 < args.Length && File.Exists(args[idx + 2])) ? args[idx + 2] : "ffmpeg";
            Directory.CreateDirectory(Path.GetDirectoryName(r.outPath));
            Debug.Log("[P13Rec] booted -> " + r.outPath);
        }

        private IEnumerator Start()
        {
            yield return null; // let the first scene frame settle
            width = Screen.width; height = Screen.height;
            tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            buffer = new byte[width * height * 3];
            markerDone = outPath + ".done";
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = ffmpegExe,
                    Arguments = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "-y -hide_banner -loglevel error -f rawvideo -pix_fmt rgb24 -s {0}x{1} -r 30 -i - -vf vflip -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p -movflags +faststart \"{2}\"",
                        width, height, outPath),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardError = false,
                };
                ff = Process.Start(psi);
                if (ff == null) { Debug.LogError("[P13Rec] ffmpeg failed to start"); yield break; }
                stdin = ff.StandardInput.BaseStream;
            }
            catch (Exception e)
            {
                Debug.LogError("[P13Rec] ffmpeg start failed: " + e.Message);
                yield break;
            }
            StartCoroutine(CaptureLoop());
        }

        private IEnumerator CaptureLoop()
        {
            startTime = Time.realtimeSinceStartup;
            int due;
            while (!stop)
            {
                yield return new WaitForEndOfFrame();
                if (ff == null || stdin == null) yield break;
                due = (int)((Time.realtimeSinceStartup - startTime) * 30f);
                if (due <= framesWritten) continue;
                if (due - framesWritten > 8) due = framesWritten + 8; // cap catch-up duplicates after a hitch
                try
                {
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    var native = tex.GetRawTextureData<byte>();
                    if (native.Length == buffer.Length) native.CopyTo(buffer);
                    else { buffer = native.ToArray(); width = Screen.width; height = Screen.height; }
                    while (framesWritten < due)
                    {
                        stdin.Write(buffer, 0, buffer.Length);
                        framesWritten++;
                    }
                    if ((framesWritten % 90) == 0) stdin.Flush();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[P13Rec] capture stopped: " + e.Message);
                    stop = true;
                }
            }
        }

        private void OnApplicationQuit() { Finalize(); }
        private void OnDestroy() { Finalize(); }

        private void Finalize()
        {
            if (markerDone != null && File.Exists(markerDone)) return;
            stop = true;
            try
            {
                if (stdin != null) { stdin.Flush(); stdin.Close(); }
                if (ff != null)
                {
                    if (!ff.WaitForExit(5000)) { try { ff.Kill(); } catch { } }
                    try { File.WriteAllText(markerDone, "frames=" + framesWritten + " at " + DateTime.Now.ToString("o")); } catch { }
                    ff = null;
                }
            }
            catch { }
        }
    }
}
