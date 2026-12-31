using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Phase08.EditorTools
{
    /// <summary>
    /// Phase 08 build pipeline:
    ///  1. Re-runs the idempotent Phase 07 scene builder against the Phase 08 working copy
    ///     so the scene configuration is provably identical to accepted Phase 07
    ///     (its log lands in Phase_08/Reports as PHASE_07_BUILDER_LOG.txt).
    ///  2. Builds an isolated Phase 08 Windows player into Phase_08/Build/Windows
    ///     (never overwrites the Phase 07 executable).
    /// Invoked from the CLI: -executeMethod Phase08.EditorTools.Phase08Builder.BuildPlayer
    /// </summary>
    public static class Phase08Builder
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string StageRoot => Path.GetFullPath(Path.Combine(ProjectRoot, "..", ".."));
        private static string BuildDir => Path.Combine(StageRoot, "Build", "Windows");
        private static string FinalBuildDir => Path.Combine(StageRoot, "Build", "Final");
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");

        public static void ApplySceneParity()
        {
            Directory.CreateDirectory(ReportsDir);
            Phase07.EditorTools.Phase07Builder.BuildAll();   // idempotent; logs to Phase08/Reports
            // Phase 08 D7-D10 critical visual defect corrections (idempotent, applied after
            // the Phase 07 parity pass so a re-parity keeps the visual fixes).
            Phase08VisualFixApplier.Apply();
            File.AppendAllText(Path.Combine(ReportsDir, "PHASE_08_BUILD_LOG.txt"),
                "[Phase08Builder] scene parity applied via Phase07Builder (idempotent) + Phase08VisualFixApplier (D7-D10).\n");
        }

        public static void BuildPlayer()
        {
            Directory.CreateDirectory(ReportsDir);
            var log = new StringBuilder();
            log.AppendLine("PHASE 08 WINDOWS BUILD");
            log.AppendLine("Unity " + Application.unityVersion + " | " + SystemInfo.graphicsDeviceName);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            log.AppendLine("Opened scene " + ScenePath + " roots=" + scene.rootCount);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "SomeonesSanta_WrappingElf";
            PlayerSettings.companyName = "SomeoneSanta";

            Directory.CreateDirectory(BuildDir);
            string exe = Path.Combine(BuildDir, "SomeonesSanta_WrappingElf.exe");
            var report = BuildPipeline.BuildPlayer(
                new[] { ScenePath },
                exe,
                BuildTarget.StandaloneWindows,
                BuildOptions.None);

            foreach (var step in report.steps) log.AppendLine("STEP " + step);
            log.AppendLine("Result: " + report.summary.result);
            log.AppendLine("TotalSize: " + report.summary.totalSize + " bytes");
            log.AppendLine("OutputPath: " + report.summary.outputPath);
            if (report.summary.result == BuildResult.Succeeded)
                log.AppendLine("PHASE08_BUILD_OK");
            else
                log.AppendLine("PHASE08_BUILD_FAILED");

            File.WriteAllText(Path.Combine(ReportsDir, "PHASE_08_BUILD_LOG.txt"), log.ToString());
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Phase 08 player build failed: " + report.summary.result);
        }

        public static void BuildFinalPlayer()
        {
            Directory.CreateDirectory(ReportsDir);
            var log = new StringBuilder();
            log.AppendLine("PHASE 08 FINAL WINDOWS BUILD");
            log.AppendLine("Unity " + Application.unityVersion + " | " + SystemInfo.graphicsDeviceName);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            log.AppendLine("Opened scene " + ScenePath + " roots=" + scene.rootCount);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "SomeonesSanta_WrappingElf";
            PlayerSettings.companyName = "SomeoneSanta";

            Directory.CreateDirectory(FinalBuildDir);
            string exe = Path.Combine(FinalBuildDir, "SomeonesSanta_WrappingElf.exe");
            var report = BuildPipeline.BuildPlayer(
                new[] { ScenePath },
                exe,
                BuildTarget.StandaloneWindows,
                BuildOptions.None);

            foreach (var step in report.steps) log.AppendLine("STEP " + step);
            log.AppendLine("Result: " + report.summary.result);
            log.AppendLine("TotalSize: " + report.summary.totalSize + " bytes");
            log.AppendLine("OutputPath: " + report.summary.outputPath);
            if (report.summary.result == BuildResult.Succeeded)
                log.AppendLine("PHASE08_FINAL_BUILD_OK");
            else
                log.AppendLine("PHASE08_FINAL_BUILD_FAILED");

            File.WriteAllText(Path.Combine(ReportsDir, "PHASE_08_FINAL_BUILD_LOG.txt"), log.ToString());
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Phase 08 final player build failed: " + report.summary.result);
        }

        [MenuItem("Phase08/1. Apply Scene Parity")]
        public static void MenuParity() => ApplySceneParity();

        [MenuItem("Phase08/2. Build Windows Player")]
        public static void MenuBuild() => BuildPlayer();
    }
}
