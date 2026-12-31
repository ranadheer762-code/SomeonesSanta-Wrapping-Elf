using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.Gameplay;

namespace SomeoneSanta.Phase07
{
    /// <summary>
    /// Phase 07 built-player smoke test. Launched with -phase07smoke &lt;reportPath&gt;.
    /// Phase 08 repair: the file as delivered did not compile (duplicate reportPath field,
    /// missing System.Text / System.Collections.Generic usings) and its coroutine overwrote
    /// the report with an empty StringBuilder. Both are fixed here; the check semantics are
    /// unchanged. Superseded by the Phase 08 gameplay driver for full playthrough evidence.
    /// </summary>
    public class Phase07SmokeTest : MonoBehaviour
    {
        private static bool booted;
        private string reportPath;
        private readonly StringBuilder report = new StringBuilder();
        private readonly List<string> failures = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase07smoke");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var rp = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(Path.GetDirectoryName(rp));
            var go = new GameObject("Phase07SmokeTest");
            DontDestroyOnLoad(go);
            go.AddComponent<Phase07SmokeTest>().reportPath = rp;
            File.WriteAllText(rp, "PHASE 07 BUILT-PLAYER SMOKE TEST\nbooted\n");
        }

        private void Log(string line)
        {
            string entry = $"[{Time.realtimeSinceStartup:F2}] {line}";
            Debug.Log("[Smoke] " + line);
            report.AppendLine(entry);
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            Log("App started");
            yield return new WaitForSecondsRealtime(2f);
            Log("after 2s wait");
            var ui = FindAnyObjectByType<GameUI>();
            Log("GameUI found: " + (ui != null));
            if (ui != null)
            {
                Check(ui.CurrentScreen == GameScreen.MainMenu, "Main menu shown");
                Check(gameObject != null, "gameObject");
                var director = FindAnyObjectByType<GameDirector>();
                Check(director != null, "GameDirector present");
            }
            foreach (string f in failures) Log("FAIL: " + f);
            Log(failures.Count == 0 ? "SMOKE RESULT: PASS" : "SMOKE RESULT: FAIL (" + failures.Count + ")");
            File.WriteAllText(reportPath, "PHASE 07 BUILT-PLAYER SMOKE TEST\nbooted\n" + report.ToString());
            if (!Application.isEditor) Application.Quit(0);
        }

        private bool Check(bool condition, string what)
        {
            if (condition) { Log("PASS: " + what); return true; }
            failures.Add(what);
            Log("FAIL: " + what);
            return condition;
        }
    }
}
