using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Phase07;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 14 Continuation contest demo driver:
    ///   SomeonesSanta_WrappingElf.exe -contestdemo &lt;outDir&gt;
    /// Plays a genuine gameplay session that opens with a rebellious puppy (the first gift on the belt),
    /// then snowman (quick wrap), bouncing ball (timed catches), cactus, trumpet, cat, and normal gifts
    /// until Victory. Writes demo_summary.txt (incl. play_time for trimming the first-5-seconds clip)
    /// and intermediate screenshots to outDir.
    /// </summary>
    public class ContestDemo : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private GameDirector director;
        private GameUI ui;
        private WrappingLineManager line;
        private WrappingMachine machine;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private Animator elfAnimator;
        private float playTime;
        private readonly StringBuilder summary = new StringBuilder();
        private static readonly Vector3 PlayerSpot = new Vector3(2.35f, 0f, -1.74f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-contestdemo");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("ContestDemo");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<ContestDemo>();
            d.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(d.outDir);
            Debug.Log("[CDemo] booted -> " + d.outDir);
        }

        private void Start() { StartCoroutine(Run()); }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2.0f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            player = FindAnyObjectByType<ElfPlayerController>();
            interaction = FindAnyObjectByType<PlayerInteraction>();
            if (director == null || ui == null || player == null || interaction == null) { Debug.LogError("[CDemo] refs missing"); Application.Quit(); yield break; }
            line = director.line; machine = director.machine;
            elfAnimator = director.elfAnimation != null ? director.elfAnimation.animator : player.GetComponent<Animator>();

            var state = director.gameState;
            if (state.State != GameState.Playing)
            {
                director.ForcedNextType = GiftType.Puppy;
                var play = ui.GetButton("Play");
                playTime = Time.realtimeSinceStartup;
                File.WriteAllText(Path.Combine(outDir, "demo_times.txt"), "play_time=" + playTime.ToString("F3", CultureInfo.InvariantCulture));
                if (play != null) play.onClick.Invoke();
                yield return WaitUntil(() => state.State == GameState.Playing, 12f);
            }
            player.InputEnabled = false;
            playTime = Time.realtimeSinceStartup;
            File.WriteAllText(Path.Combine(outDir, "demo_times.txt"), "play_time=" + playTime.ToString("F3", CultureInfo.InvariantCulture));
            summary.AppendLine("PLAY_TIME=" + playTime.ToString("F3", CultureInfo.InvariantCulture));
            yield return null;
            director.ForcedNextType = GiftType.Puppy;

            // ---------------- 1) PUPPY opening: wiggle on the belt -> wrong wrap -> bolts away
            yield return DriveTo(PlayerSpot, 8f);
            Gift puppy = null;
            yield return WaitForTypeAtStation(GiftType.Puppy, g => puppy = g);
            if (puppy != null)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Capture("p18_puppy_wiggle.png");
                summary.AppendLine("puppy_gift#" + puppy.GiftId + " score_before=" + ui.ScoreTextDisplayed);
                interaction.Refresh();
                interaction.TryWrap(); // wrong wrap: puppy is not settled -> bolts (-150)
                yield return new WaitForSecondsRealtime(0.10f);
                yield return Capture("p18_puppy_escape_1.png");
                yield return new WaitForSecondsRealtime(0.22f);
                yield return Capture("p18_puppy_escape_2.png");
                summary.AppendLine("puppy_escape score_after=" + ui.ScoreTextDisplayed);
                yield return new WaitForSecondsRealtime(0.6f);
            }
            else summary.AppendLine("puppy: no gift");

            // ---------------- 2) SNOWMAN: quick wrap for the bonus
            yield return StepSpecial(GiftType.Snowman, "snowman", false);
            // ---------------- 3) BOUNCING BALL: timed catches then wrap
            yield return StepSpecial(GiftType.Ball, "ball", false);
            // ---------------- 4) CACTUS wrong + correct
            yield return StepSpecial(GiftType.Cactus, "cactus", true);
            // ---------------- 5) TRUMPET wrong + correct
            yield return StepSpecial(GiftType.Trumpet, "trumpet", true);
            // ---------------- 6) CAT: calm x3 + wrap
            yield return StepSpecial(GiftType.Cat, "cat", false);

            // ---------------- 7) normal gifts until Victory (1,200)
            float tEnd = Time.realtimeSinceStartup + 110f;
            int guard = 0;
            while (Time.realtimeSinceStartup < tEnd && state.State == GameState.Playing && guard++ < 30)
            {
                Gift g = null;
                yield return WaitForTypeAtStation(GiftType.Normal, x => g = x);
                if (g == null) break;
                yield return DriveTo(PlayerSpot, 4f);
                interaction.Refresh(); interaction.TryWrap();
                yield return WaitUntil(() => g == null || g.State == GiftState.Completed, 5f);
                yield return WaitUntil(() => g == null || g.State == GiftState.Stored, 5f);
                yield return WaitForSecondsOrStateChange(0.35f);
                summary.AppendLine("normal#" + guard + " score=" + ui.ScoreTextDisplayed + " state=" + state.State);
            }
            // victory / end screen capture
            yield return WaitUntil(() => state.State == GameState.Victory || state.State == GameState.GameOver, 6f);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Capture(state.State == GameState.Victory ? "p18_victory_screen.png" : "p18_gameover_screen.png");
            summary.AppendLine("final_state=" + state.State + " score=" + ui.ScoreTextDisplayed + " elapsed=" + (Time.realtimeSinceStartup - playTime).ToString("F1", CultureInfo.InvariantCulture));
            File.WriteAllText(Path.Combine(outDir, "demo_summary.txt"), summary.ToString());
            Debug.Log("[CDemo] DONE\n" + summary);
            yield return new WaitForSecondsRealtime(2.5f);
            Application.Quit();
        }

        private IEnumerator StepSpecial(GiftType type, string tag, bool wrongFirst)
        {
            Gift gift = null;
            yield return WaitForTypeAtStation(type, g => gift = g);
            if (gift == null) { summary.AppendLine(tag + ": no gift"); yield break; }
            var inter = gift.GetComponent<GiftInteractable>();
            var handler = inter != null ? inter.handler : null;
            yield return DriveTo(PlayerSpot, 5f);
            string s0 = ui.ScoreTextDisplayed;
            if (wrongFirst)
            {
                interaction.Refresh(); interaction.TryWrap();
                yield return new WaitForSecondsRealtime(0.12f);
                yield return Capture("p18_" + tag + "_wrong.png");
                yield return new WaitForSecondsRealtime(0.4f);
                summary.AppendLine(tag + "_wrong score " + s0 + " -> " + ui.ScoreTextDisplayed);
            }
            // preparation
            if (handler != null && !handler.IsReady)
            {
                int presses = 0;
                float deadline = Time.realtimeSinceStartup + 8f;
                while (gift != null && handler != null && !handler.IsReady && presses < 16 && Time.realtimeSinceStartup < deadline)
                {
                    yield return DriveTo(PlayerSpot, 3f);
                    interaction.Refresh();
                    if (interaction.TryPrimary()) presses++;
                    if (tag == "ball") yield return new WaitForSecondsRealtime(0.10f);
                    else yield return new WaitForSecondsRealtime(0.26f);
                }
                summary.AppendLine(tag + "_prepare presses=" + presses + " ready=" + (handler != null && handler.IsReady));
                if (tag == "ball")
                {
                    if (presses > 0) yield return Capture("p18_ball_caught.png");
                    summary.AppendLine("ball_catches=" + (handler is BallHandler bh ? bh.Catches : -1));
                }
                if (tag == "snowman") yield return Capture("p18_snowman_ready.png");
            }
            else if (tag == "snowman")
            {
                yield return Capture("p18_snowman_at_station.png");
            }
            // wrap
            yield return DriveTo(PlayerSpot, 3f);
            for (int attempt = 0; attempt < 10 && gift != null && inter != null && !inter.WrapRequested; attempt++)
            {
                interaction.Refresh(); interaction.TryWrap();
                if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Completed, 6f);
            if (gift != null) yield return Capture("p18_" + tag + "_wrapped.png");
            summary.AppendLine(tag + "_wrap score " + s0 + " -> " + ui.ScoreTextDisplayed + (handler is SnowmanHandler sm ? (" quick=" + sm.IsQuick + " melt=" + sm.MeltFraction.ToString("F2", CultureInfo.InvariantCulture)) : ""));
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 6f);
            yield return WaitForSecondsOrStateChange(0.25f);
        }

        // ------------------------------------------------------------ helpers
        private IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
        }
        private IEnumerator WaitForSecondsOrStateChange(float s)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < s && director.gameState.State == GameState.Playing) yield return null;
        }
        private IEnumerator WaitUntil(Func<bool> cond, float timeout) { float t0 = Time.realtimeSinceStartup; while (!cond()) { if (Time.realtimeSinceStartup - t0 > timeout) yield break; yield return null; } }
        private IEnumerator DriveTo(Vector3 target, float timeout = 10f)
        {
            float t0 = Time.realtimeSinceStartup;
            var camm = Camera.main;
            while (player != null && Time.realtimeSinceStartup - t0 < timeout)
            {
                Vector3 flat = new Vector3(target.x - player.transform.position.x, 0f, target.z - player.transform.position.z);
                if (flat.magnitude <= 0.22f) break;
                float yaw = camm != null ? camm.transform.eulerAngles.y : 0f;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                player.Move(Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f));
                yield return null;
            }
            if (player != null) player.Move(Vector2.zero);
        }
        private static GiftType TypeOf(Gift g) { if (g == null) return GiftType.Normal; var h = g.GetComponent<SpecialGiftHandler>(); return h != null ? h.Type : GiftType.Normal; }
        private Gift FrontStationGift()
        {
            Gift best = null; float bestX = float.MinValue;
            if (line == null) return null;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.Processed) continue;
                if (g.State != GiftState.Waiting && g.State != GiftState.Detected && g.State != GiftState.Positioning && g.State != GiftState.ReadyToWrap) continue;
                if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; }
            }
            return (best != null && best.State == GiftState.ReadyToWrap) ? best : null;
        }
        private bool AnyLiveOfType(GiftType type)
        {
            if (line == null) return false;
            foreach (Gift g in line.Gifts) { if (g == null || g.State == GiftState.Stored || g.Processed) continue; if (TypeOf(g) == type) return true; }
            return false;
        }
        private IEnumerator WrapGeneric(Gift gift)
        {
            if (gift == null) yield break;
            var inter = gift.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            for (int attempt = 0; attempt < 12 && gift != null && !(inter.WrapRequested); attempt++)
            {
                if (inter.handler != null && !inter.handler.IsReady)
                {
                    for (int p = 0; p < 8 && gift != null && inter.handler != null && !inter.handler.IsReady; p++)
                    {
                        yield return DriveTo(PlayerSpot, 3f);
                        interaction.Refresh(); interaction.TryPrimary();
                        yield return new WaitForSecondsRealtime(0.24f);
                    }
                }
                if (gift == null) break;
                yield return DriveTo(PlayerSpot, 3f);
                interaction.Refresh(); interaction.TryWrap();
                if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 12f);
            yield return new WaitForSecondsRealtime(0.15f);
        }
        private IEnumerator WaitForTypeAtStation(GiftType type, Action<Gift> onReady)
        {
            int guard = 0;
            while (guard++ < 12)
            {
                if (director.gameState.State != GameState.Playing) yield break;
                if (!AnyLiveOfType(type)) director.ForcedNextType = type;
                Gift front = FrontStationGift();
                if (front == null) { yield return WaitUntil(() => FrontStationGift() != null || director.gameState.State != GameState.Playing, 25f); continue; }
                if (TypeOf(front) != type) { yield return WrapGeneric(front); continue; }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 30f);
                if (front == null) yield break;
                onReady(front);
                yield break;
            }
        }
    }
}
