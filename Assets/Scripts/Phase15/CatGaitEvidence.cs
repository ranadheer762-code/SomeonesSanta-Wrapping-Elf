using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Phase07;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 15 cat gait evidence driver:
    ///   SomeonesSanta_WrappingElf.exe -catgaitdemo &lt;outDir&gt;
    /// Enters normal gameplay, disables the elf, then drives the companion cat at constant full cadence
    /// along a straight 2.4 m leg (wrapping to the start each pass) — first Cat_Walking, then Cat_Running —
    /// while CompanionCat's per-stance telemetry records every paw stance to cat_gait_records.csv.
    /// </summary>
    public class CatGaitEvidence : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private GameDirector director;
        private GameUI ui;
        private ElfPlayerController player;
        private readonly StringBuilder csv = new StringBuilder();
        private int recordCount;
        private bool recording;
        private static readonly Vector3 Origin = new Vector3(-1.0f, 0f, -1.6f);
        private static readonly Vector3 Dir = new Vector3(1f, 0f, 0.12f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-catgaitdemo");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("CatGaitEvidence");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<CatGaitEvidence>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[CatGaitEvidence] booted -> " + t.outDir);
        }

        private void Start() { StartCoroutine(Run()); }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            player = FindAnyObjectByType<ElfPlayerController>();
            if (director == null || ui == null || player == null) { Debug.LogError("[CatGaitEvidence] missing refs"); Application.Quit(); yield break; }
            if (director.gameState.State != GameState.Playing)
            {
                director.ForcedNextType = GiftType.Normal;
                var play = ui.GetButton("Play");
                if (play != null) play.onClick.Invoke();
                float t0 = Time.realtimeSinceStartup;
                while (director.gameState.State != GameState.Playing && Time.realtimeSinceStartup - t0 < 12f) yield return null;
            }
            player.InputEnabled = false;
            player.ControlEnabled = false;
            director.ForcedNextType = GiftType.Normal;

            // wait for the companion cat
            float tw = Time.realtimeSinceStartup;
            while (CompanionCat.DebugState() == "not-ready" && Time.realtimeSinceStartup - tw < 20f) yield return null;
            CompanionCat.VerboseFootLog = true;
            Action<string> onRecord = line => { if (recording) { csv.AppendLine(line); recordCount++; } };
            CompanionCat.FootStanceRecorded += onRecord;

            // ---- WALK: 26 s at full cadence (0.2006 m/s) -> ~27 cycles -> ~110 stance records
            yield return new WaitForSecondsRealtime(0.5f);
            recording = true;
            CompanionCat.StartGaitEvidence(false, Origin, Dir);
            yield return new WaitForSecondsRealtime(26f);
            CompanionCat.StopGaitEvidence();
            yield return new WaitForSecondsRealtime(1.0f);

            // ---- RUN: 18 s at full cadence (0.3510 m/s) -> ~33 cycles -> ~130 stance records
            CompanionCat.StartGaitEvidence(true, Origin, Dir);
            yield return new WaitForSecondsRealtime(18f);
            CompanionCat.StopGaitEvidence();
            recording = false;
            yield return new WaitForSecondsRealtime(1.0f);

            CompanionCat.FootStanceRecorded -= onRecord;
            CompanionCat.VerboseFootLog = false;

            string header = "state,paw,timestamp_s,exit_norm,entry_norm,anim_speed,stance_s,paw_slip_mm,char_disp_mm,char_speed,paw_disp_mm,sample,pad";
            File.WriteAllText(Path.Combine(outDir, "cat_gait_records.csv"), header + "\n" + csv.ToString());
            File.WriteAllText(Path.Combine(outDir, "cat_gait_done.txt"), "records=" + recordCount + " time=" + DateTime.Now.ToString("o") + " walkSpeed=" + CatGait.WalkSpeed.ToString("F4", CultureInfo.InvariantCulture) + " runSpeed=" + CatGait.RunSpeed.ToString("F4", CultureInfo.InvariantCulture) + " walkLen=" + (CatGait.WalkFrames / CatGait.Fps).ToString("F4", CultureInfo.InvariantCulture) + " runLen=" + (CatGait.RunFrames / CatGait.Fps).ToString("F4", CultureInfo.InvariantCulture));
            Debug.Log("[CatGaitEvidence] DONE records=" + recordCount);
            yield return new WaitForSecondsRealtime(1.0f);
            Application.Quit();
        }
    }
}
