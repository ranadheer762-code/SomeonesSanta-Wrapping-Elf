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
    /// Phase 14C companion evidence driver:
    ///   SomeonesSanta_WrappingElf.exe -companiondemo &lt;outDir&gt;
    /// Plays normal gameplay (wraps normal gifts at the station) while the companion cat roams the
    /// workshop: captures periodic screenshots + companion state log. Finally forces a cat-gift
    /// encounter to show the encounter cat working side-by-side with the companion.
    /// </summary>
    public class CompanionEvidence : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private GameDirector director;
        private GameUI ui;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private PlayerInteraction _unused;
        private WrappingLineManager line;
        private CatCompanion cat;
        private readonly StringBuilder log = new StringBuilder();
        private readonly StringBuilder states = new StringBuilder();
        private int shotIndex;
        private bool sampling;
        private static readonly Vector3 PlayerSpot = new Vector3(2.35f, 0f, -1.74f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-companiondemo");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("CompanionEvidence");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<CompanionEvidence>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[CatEvidence] booted -> " + t.outDir);
        }

        private void Start() { StartCoroutine(Run()); }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            player = FindAnyObjectByType<ElfPlayerController>();
            interaction = FindAnyObjectByType<PlayerInteraction>();
            cat = FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            if (director == null || ui == null || player == null || interaction == null) { Application.Quit(); yield break; }
            line = director.line;
            var state = director.gameState;
            if (state.State != GameState.Playing)
            {
                director.ForcedNextType = GiftType.Normal;
                var play = ui.GetButton("Play");
                if (play != null) play.onClick.Invoke();
                yield return WaitUntil(() => state.State == GameState.Playing, 12f);
            }
            player.InputEnabled = false;
            director.ForcedNextType = GiftType.Normal;
            yield return null;
            // --- normal gameplay phase (~30 s): wrap normal gifts while the cat roams
            sampling = true;
            StartCoroutine(Sampler());
            yield return DriveTo(PlayerSpot, 6f);
            float tEnd = Time.realtimeSinceStartup + 30f;
            int wrapped = 0;
            while (Time.realtimeSinceStartup < tEnd && state.State == GameState.Playing)
            {
                Gift gift = null;
                yield return WaitForType(GiftType.Normal, g => gift = g);
                if (gift == null) break;
                yield return DriveTo(PlayerSpot, 4f);
                interaction.Refresh(); interaction.TryWrap();
                yield return WaitUntil(() => gift == null || gift.State == GiftState.Completed, 5f);
                yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 5f);
                wrapped++;
                yield return new WaitForSecondsRealtime(0.4f);
            }
            sampling = false;
            log.AppendLine("normal_wrapped=" + wrapped + " score=" + ui.ScoreTextDisplayed);

            // --- cat encounter alongside the companion
            yield return EnsurePlaying();
            bool catSeen = false;
            {
                float t0 = Time.realtimeSinceStartup;
                director.ForcedNextType = GiftType.Cat;
                int guard = 0;
                while (Time.realtimeSinceStartup - t0 < 30f && guard++ < 400)
                {
                    if (cat != null && cat.IsVisible && (cat.LastPlayedState == cat.walkState || cat.IsWalking)) { catSeen = true; break; }
                    Gift front = FrontStationGift();
                    if (front != null && TypeOf(front) != GiftType.Cat && !AnyLiveType(GiftType.Cat))
                    {
                        // clear the queued gift so the forced cat can spawn next
                        yield return DriveTo(PlayerSpot, 3f);
                        interaction.Refresh(); interaction.TryWrap();
                        yield return WaitUntil(() => front == null || front.State == GiftState.Stored, 8f);
                    }
                    else if (!AnyLiveType(GiftType.Cat)) director.ForcedNextType = GiftType.Cat;
                    yield return null;
                }
            }
            log.AppendLine("cat_encounter_seen=" + catSeen);
            if (catSeen)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Capture("p19_cat_encounter_walking.png");
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Capture("p19_cat_encounter_both_visible.png");
                log.AppendLine("encounter_state=" + (cat != null ? cat.LastPlayedState : "?") + " companion=" + CompanionCat.DebugState());
            }
            yield return new WaitForSecondsRealtime(0.2f);
            File.WriteAllText(Path.Combine(outDir, "companion_log.txt"), log.ToString() + "\n--- cat state samples ---\n" + states.ToString());
            File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), "ok " + DateTime.Now.ToString("o"));
            Debug.Log("[CatEvidence] DONE shots=" + shotIndex);
            yield return new WaitForSecondsRealtime(2.5f);
            Application.Quit();
        }

        private IEnumerator Sampler()
        {
            while (sampling)
            {
                states.AppendLine(string.Format(CultureInfo.InvariantCulture, "t={0:F1} {1}", Time.time, CompanionCat.DebugState()));
                shotIndex++;
                yield return Capture("p19_companion_" + shotIndex.ToString("00") + ".png");
                yield return new WaitForSecondsRealtime(0.55f);
            }
        }

        private IEnumerator EnsurePlaying()
        {
            if (director.gameState.State == GameState.Playing) yield break;
            var again = ui.GetButton(director.gameState.State == GameState.Victory ? "VictoryPlayAgain" : "GameOverRetry");
            if (again != null) again.onClick.Invoke();
            else { director.gameState.Restart(); director.gameState.StartGame(); }
            yield return WaitUntil(() => director.gameState.State == GameState.Playing, 6f);
            player.InputEnabled = false;
        }

        private IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
        }
        private IEnumerator WaitUntil(Func<bool> cond, float timeout) { float t0 = Time.realtimeSinceStartup; while (!cond()) { if (Time.realtimeSinceStartup - t0 > timeout) yield break; yield return null; } }
        private IEnumerator WaitForSecondsRealtime(float s) { yield return new WaitForSecondsRealtime(s); }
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
        private bool AnyLiveType(GiftType type)
        {
            if (line == null) return false;
            foreach (Gift g in line.Gifts) { if (g == null || g.State == GiftState.Stored || g.Processed) continue; if (TypeOf(g) == type) return true; }
            return false;
        }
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
        private IEnumerator WaitForType(GiftType type, Action<Gift> onReady)
        {
            int guard = 0;
            while (guard++ < 8)
            {
                if (director.gameState.State != GameState.Playing) yield break;
                if (!AnyLiveType(type)) director.ForcedNextType = type;
                Gift front = FrontStationGift();
                if (front == null) { yield return WaitUntil(() => FrontStationGift() != null || director.gameState.State != GameState.Playing, 20f); continue; }
                if (TypeOf(front) != type)
                {
                    yield return DriveTo(PlayerSpot, 3f);
                    interaction.Refresh(); interaction.TryWrap();
                    yield return WaitUntil(() => front == null || front.State == GiftState.Stored, 8f);
                    continue;
                }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 25f);
                if (front == null) yield break;
                onReady(front);
                yield break;
            }
        }
    }
}
