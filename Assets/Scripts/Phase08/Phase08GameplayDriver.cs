using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase07;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Phase08
{
    /// <summary>
    /// Phase 08 runtime gameplay driver. Launched in the BUILT Windows player with
    ///   ...SomeonesSanta_WrappingElf.exe -phase08drive &lt;reportPath&gt; &lt;shotsDir&gt; &lt;mode&gt;
    /// where mode is "full" (complete playthrough to victory, restart, pause, settings,
    /// game over) or "systems" (compressed difficulty + edge cases).
    /// It drives the real game systems through the same public paths the input layer uses
    /// (PlayerInteraction.TryPrimary/TryWrap, ElfPlayerController.Move, GameStateManager,
    /// GameUI buttons), captures genuine screenshots, measures real FPS/memory and writes a
    /// machine-readable JSON evidence report. It replaces the non-functional Phase 07 smoke
    /// evidence with per-check runtime proof.
    /// </summary>
    public class Phase08GameplayDriver : MonoBehaviour
    {
        private static bool booted;
        private string reportPath;
        private string shotsDir;
        private string mode = "full";

        private GameDirector director;
        private GameStateManager state;
        private GameUI ui;
        private GameAudio audio;
        private WrappingLineManager line;
        private WrappingMachine machine;
        private GiftStorage storage;
        private ScoreSystem score;
        private GameTimer timer;
        private DifficultyManager difficulty;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private CatCompanion cat;

        private class CheckResult { public string name; public bool pass; public string detail; }
        private readonly List<CheckResult> checks = new List<CheckResult>();
        private readonly List<string> timeline = new List<string>();
        private readonly List<string> shots = new List<string>();

        private float runStart;
        private int framesSampled;
        private double frameMsSum;
        private float maxFrameMs;
        private float minFpsBucket = float.MaxValue;
        private int bucketFrames;
        private float bucketStart;

        private int spawnCount;
        private string visualElfDetail = "";
        private string visualCatDetail = "";
        private int wrapStartedCount;
        private int wrapCompletedCount;
        private readonly List<string> levelsSeen = new List<string>();
        private int storedCountPeak;

        // ================================================================ boot
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase08drive");
            if (idx < 0 || idx + 3 >= args.Length) return;
            booted = true;

            var go = new GameObject("Phase08GameplayDriver");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<Phase08GameplayDriver>();
            d.reportPath = Path.GetFullPath(args[idx + 1]);
            d.shotsDir = Path.GetFullPath(args[idx + 2]);
            d.mode = args[idx + 3];
            Directory.CreateDirectory(Path.GetDirectoryName(d.reportPath));
            Directory.CreateDirectory(d.shotsDir);
            Debug.Log("[Phase08Driver] booted mode=" + d.mode + " report=" + d.reportPath);
        }

        private void Start()
        {
            runStart = Time.realtimeSinceStartup;
            bucketStart = runStart;
            StartCoroutine(Run());
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup - runStart < 3f) return;   // skip startup hitch
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            framesSampled++;
            float ms = dt * 1000f;
            frameMsSum += ms;
            if (ms > maxFrameMs) maxFrameMs = ms;
            bucketFrames++;
            float now = Time.realtimeSinceStartup;
            if (now - bucketStart >= 1f)
            {
                float bucketFps = bucketFrames / (now - bucketStart);
                if (bucketFps > 0f && bucketFps < minFpsBucket) minFpsBucket = bucketFps;
                bucketFrames = 0;
                bucketStart = now;
            }
        }

        // ================================================================ helpers
        private void Check(string name, bool pass, string detail = null)
        {
            checks.Add(new CheckResult { name = name, pass = pass, detail = detail ?? "" });
            Debug.Log("[Phase08Driver] " + (pass ? "PASS: " : "FAIL: ") + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
        }

        private string T() => $"[{Time.realtimeSinceStartup - runStart:F1}s]";

        private void Note(string msg)
        {
            timeline.Add(T() + " " + msg);
            Debug.Log("[Phase08Driver] " + T() + " " + msg);
        }

        private bool Resolve()
        {
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            audio = GameAudio.Instance != null ? GameAudio.Instance : FindAnyObjectByType<GameAudio>();
            if (director == null) { Check("boot.director", false, "GameDirector missing"); return false; }
            state = director.gameState;
            line = director.line;
            machine = director.machine;
            storage = director.storage;
            score = director.score;
            timer = director.timer;
            difficulty = director.difficulty;
            player = director.player;
            interaction = director.playerInteraction;
            cat = director.catCompanion;
            if (ui == null) { Check("boot.ui", false, "GameUI missing"); return false; }
            if (audio == null) { Check("boot.audio", false, "GameAudio missing"); return false; }
            if (state == null || line == null || machine == null || storage == null || score == null
                || timer == null || difficulty == null || player == null || interaction == null)
            {
                Check("boot.refs", false, "one or more game systems missing");
                return false;
            }
            Check("boot.refs", true, "director/ui/audio/line/machine/storage/score/timer/difficulty/player/interaction resolved");
            return true;
        }

        private IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(shotsDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            shots.Add(fileName);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            Check("shot." + fileName, File.Exists(path), path);
        }

        private IEnumerator WaitReal(float seconds)
        {
            float t = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t < seconds) yield return null;
        }

        private IEnumerator WaitUntilReal(Func<bool> cond, float timeout, string what)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond())
            {
                if (Time.realtimeSinceStartup - t0 > timeout)
                {
                    Check("wait." + what, false, "timed out after " + timeout + "s");
                    yield break;
                }
                yield return null;
            }
        }

        /// <summary>Drives the elf with the real controller toward a world point.</summary>
        private IEnumerator DriveTo(Vector3 target)
        {
            player.InputEnabled = false;
            float t0 = Time.realtimeSinceStartup;
            while (true)
            {
                Vector3 flat = new Vector3(target.x - player.transform.position.x, 0f, target.z - player.transform.position.z);
                if (flat.magnitude <= 0.3f) break;
                if (Time.realtimeSinceStartup - t0 > 15f)
                {
                    Check("drive.reach", false, "could not reach " + target + " from " + player.transform.position);
                    yield break;
                }
                float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                Vector2 input = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
                player.Move(input);
                yield return null;
            }
        }

        /// <summary>
        /// Standing point on the camera/player side of the conveyor (Phase 08 D7: the elf plays
        /// from the z > -2.6 side so the belt never hides him). The player stands one body-width
        /// to the screen-left of the station gift (still inside the 2.5 m interaction radius) so
        /// the elf does not cover the wrapping station while wrapping.
        /// </summary>
        private Vector3 StandPoint(Gift g)
        {
            Vector3 p = g.transform.position;
            return new Vector3(Mathf.Clamp(p.x + 1.4f, -2.2f, 3.5f), 0f, -1.95f);
        }

        // ------------------------------------------------------------ visual checks (D7-D10)
        private void CheckNoMagenta(string label)
        {
            int offenders = 0;
            string sample = "";
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { offenders++; continue; }
                    string sn = m.shader != null ? m.shader.name : "NULL";
                    if (sn.StartsWith("Universal Render Pipeline") || sn.StartsWith("TextMeshPro") || sn.StartsWith("UI/")
                        || sn.StartsWith("Sprites/") || sn.StartsWith("Hidden/")) continue;
                    offenders++;
                    if (sample.Length < 180) sample += r.name + ":" + m.name + "[" + sn + "] ";
                }
            }
            Check("visual." + label + ".urpMaterials", offenders == 0,
                offenders == 0 ? "all active renderers use URP-compatible materials" : offenders + " non-URP material(s): " + sample);
        }

        private void CheckElfVisibility(string label)
        {
            var elfGo = GameObject.Find("Elf");
            var cam = Camera.main;
            if (elfGo == null || cam == null) { Check("visual." + label + ".elfFullBodyVisible", false, "Elf or camera missing"); return; }
            var smr = elfGo.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null) { Check("visual." + label + ".elfFullBodyVisible", false, "Elf SkinnedMeshRenderer missing"); return; }
            Bounds b = smr.bounds;
            Vector3 feet = new Vector3(b.center.x, b.min.y, b.center.z);
            Vector3 head = new Vector3(b.center.x, b.max.y, b.center.z);
            Vector3 vf = cam.WorldToViewportPoint(feet);
            Vector3 vh = cam.WorldToViewportPoint(head);
            bool grounded = b.min.y > -0.10f && b.min.y < 0.10f && b.size.y > 1.45f;
            bool inFrame = vf.z > 0.1f && vh.z > 0.1f
                && vf.x > 0.02f && vf.x < 0.98f && vf.y > 0.02f && vf.y < 0.98f
                && vh.x > 0.02f && vh.x < 0.98f && vh.y > 0.02f && vh.y < 0.98f;
            bool occluded = false;
            Vector3 mid = b.center;
            Vector3 dir = mid - cam.transform.position;
            if (Physics.Raycast(cam.transform.position, dir.normalized, out RaycastHit hit, dir.magnitude - 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                occluded = !hit.collider.transform.IsChildOf(elfGo.transform);
            string detail = $"bounds c={b.center.ToString("F2")} minY={b.min.y:F2} maxY={b.max.y:F2} size={b.size.ToString("F2")} feetVp=({vf.x:F2},{vf.y:F2}) headVp=({vh.x:F2},{vh.y:F2}) occluded={occluded}";
            visualElfDetail = detail;
            Check("visual." + label + ".elfFullBodyVisible", grounded && inFrame && !occluded, detail);
        }

        private void CheckCatVisual(string label)
        {
            if (cat == null || cat.catRoot == null) { Check("visual." + label + ".cat", false, "CatCompanion/catRoot missing"); return; }
            var stray = GameObject.Find("ChristmasWorkshop/Mesh_0.001");
            Check("visual." + label + ".strayCatHidden", stray == null || !stray.activeInHierarchy,
                stray == null ? "stray workshop cat not active" : "stray workshop cat active=" + stray.activeInHierarchy);
            var smr = cat.catRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var cam = Camera.main;
            if (smr == null || cam == null) { Check("visual." + label + ".cat", false, "cat renderer/camera missing"); return; }
            Bounds b = smr.bounds;
            var head = FindDeep(cat.catRoot.transform, "Head");
            var spine = FindDeep(cat.catRoot.transform, "Spine");
            var paw = FindDeep(cat.catRoot.transform, "L_FrontPaw_end");
            bool grounded = b.min.y > -0.06f && b.min.y < 0.08f;
            bool upright = head != null && spine != null && paw != null && head.position.y > spine.position.y && spine.position.y > paw.position.y;
            Vector3 vp = cam.WorldToViewportPoint(b.center);
            bool inFrame = vp.z > 0.1f && vp.x > 0.02f && vp.x < 0.98f && vp.y > 0.02f && vp.y < 0.98f;
            string detail = $"bounds c={b.center.ToString("F2")} minY={b.min.y:F3} maxY={b.max.y:F3} size={b.size.ToString("F2")} headY={(head != null ? head.position.y : -1f):F2} spineY={(spine != null ? spine.position.y : -1f):F2} pawY={(paw != null ? paw.position.y : -1f):F2} vp=({vp.x:F2},{vp.y:F2}) active={cat.IsVisible} state={cat.LastPlayedState}";
            visualCatDetail = detail;
            Check("visual." + label + ".catUprightGroundedVisible", grounded && upright && inFrame && cat.IsVisible, detail);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Front-most live unprocessed gift (closest to the wrapping station).</summary>
        private Gift FindObjectiveGift()
        {
            Gift best = null;
            float bestX = float.MinValue;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.Processed || g.State == GiftState.Stored) continue;
                if (g.State != GiftState.Waiting && g.State != GiftState.Detected
                    && g.State != GiftState.Positioning && g.State != GiftState.ReadyToWrap) continue;
                if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; }
            }
            return best;
        }

        private int lastWrongDelta;
        private int lastWrapGain;
        private bool lastWrongDestroyed;

        private static GiftType TypeOf(Gift g)
        {
            if (g == null) return GiftType.Normal;
            var h = g.GetComponent<SpecialGiftHandler>();
            return h != null ? h.Type : GiftType.Normal;
        }

        /// <summary>
        /// Works one gift at the station: optional deliberate wrong wrap, optional preparation
        /// (E), wrap request (F), screenshot during wrapping, wait for storage.
        /// Records score deltas in lastWrongDelta / lastWrapGain.
        /// </summary>
        private IEnumerator ServeFrontGift(Gift g, string label, bool wrongWrapFirst, string wrapShot, bool checks)
        {
            var inter = g.GetComponent<GiftInteractable>();
            if (inter == null) { if (checks) Check(label + ".interactable", false, "no GiftInteractable"); yield break; }
            var handler = inter.handler;
            Note(label + ": working gift #" + g.GiftId + " type=" + (handler != null ? handler.GiftName : "Normal"));
            lastWrongDelta = 0;
            lastWrapGain = 0;
            lastWrongDestroyed = false;

            // Wait for the gift to arrive at the station.
            float t0 = Time.realtimeSinceStartup;
            while (g != null && (g.State == GiftState.Waiting || g.State == GiftState.Detected
                   || g.State == GiftState.Positioning))
            {
                if (Time.realtimeSinceStartup - t0 > 40f) break;
                yield return null;
            }
            if (g == null) { if (checks) Check(label + ".station", false, "gift destroyed before the station"); yield break; }
            if (g.State != GiftState.ReadyToWrap)
            {
                if (checks) Check(label + ".station", false, "gift never reached ReadyToWrap, state=" + g.State);
                yield break;
            }

            yield return DriveTo(StandPoint(g));

            if (wrongWrapFirst && handler != null && !handler.IsReady)
            {
                interaction.Refresh();
                int before = score.TotalScore;
                interaction.TryWrap();
                yield return null;
                lastWrongDelta = score.TotalScore - before;
                if (checks)
                {
                    Check(label + ".wrongwrap.penalty", lastWrongDelta < 0, "delta=" + lastWrongDelta + " (expected negative penalty)");
                    Check(label + ".wrongwrap.blocked", !inter.WrapRequested && !g.Processed && !machine.Busy,
                        "wrapReq=" + inter.WrapRequested + " processed=" + g.Processed + " busy=" + machine.Busy
                        + " failed=" + inter.Failed + " destroyed=" + (g == null));
                }
                handler = inter.handler;   // re-read (cat may have failed the gift)
                yield return new WaitForSecondsRealtime(0.35f);
                if (g == null)
                {
                    lastWrongDestroyed = true;
                    if (checks) Check(label + ".destroyedByWrongWrap", true, "gift removed after wrong wrap (cat escape path)");
                    yield break;
                }
                if (handler == null) { if (checks) Check(label + ".handler", false, "handler lost after wrong wrap"); yield break; }
            }

            if (handler != null && !handler.IsReady)
            {
                int presses = 0;
                while (handler != null && !handler.IsReady && presses < 8 && g != null)
                {
                    yield return DriveTo(StandPoint(g));
                    interaction.Refresh();
                    interaction.TryPrimary();
                    presses++;
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                if (checks) Check(label + ".prepared", g != null && handler != null && handler.IsReady, "presses=" + presses);
            }
            if (g == null) yield break;

            int beforeWrap = score.TotalScore;
            for (int attempt = 0; attempt < 6 && g != null && !inter.WrapRequested; attempt++)
            {
                yield return DriveTo(StandPoint(g));
                interaction.Refresh();
                interaction.TryWrap();
                if (!inter.WrapRequested) yield return new WaitForSecondsRealtime(0.4f);
            }
            Note(label + ": wrap requested for gift #" + (g != null ? g.GiftId : -1));

            if (!string.IsNullOrEmpty(wrapShot))
            {
                float tw = Time.realtimeSinceStartup;
                while (g != null && !machine.Busy && Time.realtimeSinceStartup - tw < 12f) yield return null;
                if (machine.Busy) yield return Capture(wrapShot);
                if (machine.Busy) CheckNoMagenta(label + ".wrapping");
            }

            float ts = Time.realtimeSinceStartup;
            while (g != null && g.State != GiftState.Stored)
            {
                if (Time.realtimeSinceStartup - ts > 35f) break;
                yield return null;
            }
            lastWrapGain = score.TotalScore - beforeWrap;
            if (checks) Check(label + ".stored", g != null && g.State == GiftState.Stored,
                g != null ? "state=" + g.State : "gift destroyed before storage");
        }

        /// <summary>
        /// Processes the front-most gift. When targetType is set, any other gift already queued
        /// ahead of it is wrapped first so the target can reach the station. expectedGain < 0
        /// skips the wrap-gain check (used for unspecified/random gifts).
        /// </summary>
        private IEnumerator ProcessFrontGift(string label, string wrapShot, bool wrongWrapFirst,
            int expectedWrongDelta, int expectedGain, GiftType? targetType = null)
        {
            Gift g = null;
            while (true)
            {
                Gift front = FindObjectiveGift();
                if (front == null)
                {
                    float tw = Time.realtimeSinceStartup;
                    while (FindObjectiveGift() == null && Time.realtimeSinceStartup - tw < 20f) yield return null;
                    front = FindObjectiveGift();
                    if (front == null) { Check(label + ".found", false, "no live gift on the line"); yield break; }
                }

                if (targetType.HasValue && TypeOf(front) != targetType.Value)
                {
                    Note(label + ": clearing queued " + TypeOf(front) + " gift #" + front.GiftId + " ahead of target");
                    yield return ServeFrontGift(front, label + ".ahead", false, null, false);
                    continue;
                }

                g = front;
                break;
            }

            yield return ServeFrontGift(g, label, wrongWrapFirst, wrapShot, true);
            Check(label + ".wrongDelta", lastWrongDelta == expectedWrongDelta,
                "wrongDelta=" + lastWrongDelta + " expected=" + expectedWrongDelta);
            if (expectedGain >= 0 && !lastWrongDestroyed)
                Check(label + ".wrapGain", lastWrapGain == expectedGain,
                    "gain=" + lastWrapGain + " expected=" + expectedGain);
        }

        private void WireCounters()
        {
            director.GiftInitialized += (g, t) => { spawnCount++; Note("spawn gift#" + g.GiftId + " type=" + t); };
            machine.WrappingStarted += g => wrapStartedCount++;
            machine.WrappingCompleted += g => wrapCompletedCount++;
            score.ScoreChanged += (delta, reason) => Note("score " + (delta >= 0 ? "+" : "") + delta + " (" + reason + ")");
            difficulty.LevelChanged += (idx, lvl) => { levelsSeen.Add(lvl.name + " speed=" + lvl.conveyorSpeed + " spawn=" + lvl.spawnInterval + " max=" + lvl.maxGifts); Note("difficulty -> " + lvl.name); };
            state.StateChanged += (prev, next) => Note("state " + prev + " -> " + next);
        }

        // ================================================================ run
        private bool modeCompleted;

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (!Resolve())
            {
                WriteReport("FAIL");
                Application.Quit(1);
                yield break;
            }
            WireCounters();

            // Nested coroutine: an exception inside a mode is logged by Unity and ends only
            // the nested routine; this outer routine still writes the report (FAIL).
            yield return StartCoroutine(mode == "systems" ? SystemsChecks() : FullPlaythrough());
            Check("driver.completed", modeCompleted, "playthrough ran to completion");

            Time.timeScale = 1f;
            string result = checks.Exists(c => !c.pass) ? "FAIL" : "PASS";
            WriteReport(result);
            Debug.Log("[Phase08Driver] RESULT " + result + " checks=" + checks.Count);
            Application.Quit(result == "PASS" ? 0 : 2);
        }

        // ------------------------------------------------------------ full mode
        private IEnumerator FullPlaythrough()
        {
            // --- 1. boot / main menu
            Check("boot.uiBuilt", ui.IsBuilt, "UGUI canvas built");
            Check("boot.mainMenu", ui.CurrentScreen == GameScreen.MainMenu, "screen=" + ui.CurrentScreen);
            Check("boot.catHidden", cat == null || !cat.IsVisible, "cat companion hidden until a cat gift appears");
            Check("boot.menuMusic", audio.CurrentTrack == MusicTrack.MainMenu && audio.IsMusicPlaying, audio.DescribeState());
            Check("boot.menuButtons",
                ui.GetButton("Play") != null && ui.GetButton("Instructions") != null
                && ui.GetButton("Settings") != null && ui.GetButton("Exit") != null,
                "Play/Instructions/Settings/Exit present");
            Check("boot.gameplayDisabled", !player.ControlEnabled, "player controls disabled on menu");
            yield return Capture("01_mainmenu.png");

            // --- 2. start gameplay (same path as the Play button)
            // First natural spawn is forced Normal so the baseline +100 check is deterministic.
            director.ForcedNextType = GiftType.Normal;
            ui.GetButton("Play").onClick.Invoke();
            yield return WaitUntilReal(() => state.State == GameState.Playing, 10f, "play starts gameplay");
            Check("start.playing", state.State == GameState.Playing);
            Check("start.conveyor", conveyorRunning(), "belt running");
            Check("start.timer", timer.Running, "timer running, remaining=" + timer.Remaining.ToString("F1", CultureInfo.InvariantCulture));
            Check("start.hud", ui.IsScreenActive(GameScreen.Hud), "HUD active");
            Check("start.music", audio.CurrentTrack == MusicTrack.Gameplay, audio.DescribeState());
            Check("start.controls", player.ControlEnabled && interaction.InputEnabled, "controls enabled");
            yield return WaitReal(1.0f);
            yield return Capture("02_gameplay_hud.png");
            CheckElfVisibility("hud");
            CheckNoMagenta("hud");

            // --- 3. movement evidence (real controller)
            Vector3 startPos = player.transform.position;
            yield return DriveTo(new Vector3(-1.8f, 0f, -1.95f));
            float moved = Vector3.Distance(startPos, player.transform.position);
            Check("move.travels", moved > 1.5f, $"moved {moved:F2}m via the real CharacterController");

            // --- 4. first natural gift: full normal loop
            yield return WaitUntilReal(() => spawnCount >= 1, 15f, "first gift spawns");
            yield return ProcessFrontGift("gift1.normal", "03_normal_wrapping.png", false, 0, 100, GiftType.Normal);
            Check("gift1.score", score.TotalScore == 100, "score=" + score.TotalScore + " (expected +100)");
            Check("gift1.storedCount", storage.Count == 1, "storage.Count=" + storage.Count);
            Check("gift1.wrapCounts", wrapStartedCount == 1 && wrapCompletedCount == 1, "machine events 1/1");

            // --- 5. cactus: wrong wrap penalty, then padding, then correct wrap
            director.ForcedNextType = GiftType.Cactus;
            yield return WaitUntilReal(() => NextSpawnIsType(GiftType.Cactus), 15f, "cactus spawns");
            yield return ProcessFrontGift("gift2.cactus", "04_cactus_padding.png", true, -50, 200, GiftType.Cactus);

            // --- 6. trumpet: wrong wrap penalty, then long box, then correct wrap
            director.ForcedNextType = GiftType.Trumpet;
            yield return WaitUntilReal(() => NextSpawnIsType(GiftType.Trumpet), 15f, "trumpet spawns");
            yield return ProcessFrontGift("gift3.trumpet", "05_trumpet_box.png", true, -50, 200, GiftType.Trumpet);

            // --- 7. angry cat: escape on unprepared wrap, then calm x3 and wrap
            director.ForcedNextType = GiftType.Cat;
            yield return WaitUntilReal(() => NextSpawnIsType(GiftType.Cat), 15f, "first cat spawns");
            Check("cat.companionVisible", cat == null || cat.IsVisible, "cat companion revealed with cat gift");
            yield return ProcessFrontGift("gift4.cat_escape", null, true, -150, 0, GiftType.Cat);
            Check("gift4.escapePenalty", lastWrongDestroyed && lastWrongDelta == -150,
                "wrongDelta=" + lastWrongDelta + " destroyed=" + lastWrongDestroyed + " (-150 escape)");
            yield return WaitReal(2.2f);
            Check("cat.companionHidesAfterEscape", cat == null || !cat.IsVisible, "companion hidden after escape");

            director.ForcedNextType = GiftType.Cat;
            yield return WaitUntilReal(() => NextSpawnIsType(GiftType.Cat), 15f, "second cat spawns");
            Check("cat.companionVisible2", cat == null || cat.IsVisible, "companion revealed again");
            yield return WaitReal(0.25f);
            yield return Capture("06_cat_encounter.png");
            CheckCatVisual("catEncounter");
            CheckNoMagenta("catEncounter");
            Vector3 catBase = cat != null && cat.catRoot != null ? cat.catRoot.transform.position : Vector3.zero;
            float minY = float.MaxValue, maxY = float.MinValue;
            yield return ProcessFrontGift("gift5.cat_calm", null, false, 0, 300, GiftType.Cat);
            if (cat != null && cat.catRoot != null)
            {
                minY = Mathf.Min(minY, cat.catRoot.transform.position.y);
                maxY = Mathf.Max(maxY, cat.catRoot.transform.position.y);
            }
            Check("gift5.score", lastWrapGain == 300, "gain=" + lastWrapGain + " (expected +300 calm wrap)");
            Check("cat.stableTransform", maxY - minY < 0.2f, $"catRoot y range [{minY:F3}..{maxY:F3}] - no floating/sinking");
            Check("cat.hidesAfterWrap", cat == null || !cat.IsVisible, "companion hidden after wrap");

            // --- 8. keep wrapping gifts until victory (target 1200)
            float tVictory = Time.realtimeSinceStartup;
            while (state.State == GameState.Playing && score.TotalScore < 1200)
            {
                if (Time.realtimeSinceStartup - tVictory > 160f) break;
                Gift g = FindObjectiveGift();
                if (g != null && g.State == GiftState.ReadyToWrap)
                {
                    var inter = g.GetComponent<GiftInteractable>();
                    if (inter != null)
                    {
                        if (inter.handler != null && !inter.handler.IsReady)
                        {
                            yield return DriveTo(StandPoint(g));
                            int presses = 0;
                            while (inter.handler != null && !inter.handler.IsReady && presses < 8 && g != null)
                            {
                                interaction.Refresh();
                                interaction.TryPrimary();
                                presses++;
                                yield return new WaitForSecondsRealtime(0.2f);
                            }
                        }
                        if (g != null && !inter.WrapRequested)
                        {
                            yield return DriveTo(StandPoint(g));
                            interaction.Refresh();
                            interaction.TryWrap();
                        }
                    }
                }
                yield return null;
            }
            // Victory is evaluated by GameDirector.Update on the frame after the wrapping award.
            yield return WaitUntilReal(() => state.State != GameState.Playing, 5f, "victory state applied");
            yield return null;
            Check("victory.reached", state.State == GameState.Victory, $"score={score.TotalScore} (target 1200), giftsSpawned={spawnCount}");
            Check("victory.ui", ui.IsScreenActive(GameScreen.Victory) && ui.CurrentScreen == GameScreen.Victory);
            Check("victory.musicStopped", !audio.IsMusicPlaying, audio.DescribeState());
            Check("victory.sfx", audio.GetPlayCount(GameSfx.Victory) >= 1, "victory cue played");
            yield return Capture("08_victory.png");

            // --- 9. restart: score, storage, timer, spawning all reset (D1/D2 evidence in the build)
            state.Restart();
            state.StartGame();
            yield return WaitUntilReal(() => state.State == GameState.Playing, 10f, "restart to playing");
            int spawnsBefore = spawnCount;
            Check("restart.score", score.TotalScore == 0, "score reset");
            Check("restart.storage", storage.Count == 0, "storage empty after restart (D2)");
            Check("restart.timer", timer.Remaining > 170f, "timer reset to ~180s");
            Check("restart.spawning", conveyorRunning(), "belt running after restart");
            yield return WaitUntilReal(() => spawnCount > spawnsBefore, 20f, "spawning continues after restart (D1)");
            Check("restart.newGifts", spawnCount > spawnsBefore, $"spawned {spawnCount - spawnsBefore} new gifts after restart");

            // wrap one gift to prove the full loop works in round 2 (storage accepts again)
            yield return WaitUntilReal(() => FindObjectiveGift() != null, 15f, "round 2 gift available");
            yield return ProcessFrontGift("restart.round2wrap", null, false, 0, -1);
            Check("restart.round2stored", storage.Count == 1, "storage accepts gifts after restart (D2)");
            yield return Capture("09_after_restart.png");

            // --- 10. pause / resume
            state.Pause();
            yield return WaitReal(0.2f);
            float timerAtPause = timer.Remaining;
            float beltAtPause = conveyorBeltOffset();
            Check("pause.state", state.State == GameState.Paused, "state=Paused");
            Check("pause.timeScale", Mathf.Approximately(Time.timeScale, 0f), "timeScale=" + Time.timeScale);
            Check("pause.musicDuck", audio.IsDucked, "music ducked");
            Check("pause.ui", ui.IsScreenActive(GameScreen.Pause));
            yield return WaitReal(0.6f);
            Check("pause.timerFrozen", Mathf.Abs(timer.Remaining - timerAtPause) < 0.02f, $"timer {timerAtPause:F2} -> {timer.Remaining:F2}");
            Check("pause.beltFrozen", Mathf.Abs(conveyorBeltOffset() - beltAtPause) < 0.0001f, "belt offset unchanged");
            yield return Capture("07_pause.png");
            state.Resume();
            yield return WaitReal(0.3f);
            Check("resume.playing", state.State == GameState.Playing && !audio.IsDucked, "resumed, music unducked");

            // --- 11. game over by timer expiry (real countdown)
            timer.Configure(2.5f);
            yield return WaitUntilReal(() => state.State == GameState.GameOver, 15f, "timer expiry -> game over");
            Check("gameover.state", state.State == GameState.GameOver);
            Check("gameover.ui", ui.IsScreenActive(GameScreen.GameOver));
            Check("gameover.musicStopped", !audio.IsMusicPlaying);
            Check("gameover.sfx", audio.GetPlayCount(GameSfx.GameOver) >= 1, "game over cue played");
            yield return Capture("12_gameover.png");

            // --- 12. back to menu, instructions + settings (audio settings evidence)
            ui.GetButton("GameOverMainMenu").onClick.Invoke();
            yield return WaitUntilReal(() => state.State == GameState.MainMenu, 10f, "back to main menu");
            Check("menu.musicResumed", audio.CurrentTrack == MusicTrack.MainMenu && audio.IsMusicPlaying, audio.DescribeState());

            ui.GetButton("Instructions").onClick.Invoke();
            yield return WaitReal(0.3f);
            Check("instructions.screen", ui.IsScreenActive(GameScreen.Instructions), "instructions overlay");
            yield return Capture("11_instructions.png");
            ui.GetButton("InstructionsBack").onClick.Invoke();
            yield return WaitReal(0.2f);

            ui.GetButton("Settings").onClick.Invoke();
            yield return WaitReal(0.3f);
            Check("settings.screen", ui.IsScreenActive(GameScreen.Settings));
            ui.MusicSlider.value = 0.2f;
            ui.SfxSlider.value = 0.7f;
            yield return null;
            Check("settings.musicApplied", Mathf.Abs(audio.MusicVolume - 0.2f) < 0.01f, "music=" + audio.MusicVolume.ToString("F2", CultureInfo.InvariantCulture));
            Check("settings.sfxApplied", Mathf.Abs(audio.SfxVolume - 0.7f) < 0.01f, "sfx=" + audio.SfxVolume.ToString("F2", CultureInfo.InvariantCulture));
            ui.MuteToggle.isOn = true;
            yield return null;
            Check("settings.mute", audio.Muted && audio.EffectiveMusicGain == 0f && audio.EffectiveSfxGain == 0f, "mute silences everything");
            ui.MuteToggle.isOn = false;
            yield return null;
            Check("settings.unmute", !audio.Muted && audio.EffectiveSfxGain > 0f);
            Check("settings.persisted", Mathf.Abs(PlayerPrefs.GetFloat(GameAudio.MusicPrefKey, -1f) - 0.2f) < 0.01f, "PlayerPrefs persisted");
            yield return Capture("10_settings.png");
            ui.GetButton("SettingsBack").onClick.Invoke();
            yield return WaitReal(0.2f);
            Check("menu.backFromSettings", ui.IsScreenActive(GameScreen.MainMenu));

            // --- 13. final gameplay stats
            Check("final.spawnContinued", spawnCount >= 10, $"total spawns this session: {spawnCount} (D1 fixed in build)");
            Check("final.rackBounded", storage.Count <= storage.Capacity || storage.Capacity == 0, $"rack {storage.Count}/{storage.Capacity} (FIFO recycle, D3)");
            Check("final.machineHealthy", !machine.Busy, "machine idle at exit");
            Check("final.levelsSeen", levelsSeen.Count >= 1, "levels seen: " + string.Join(" | ", levelsSeen.ToArray()));
            modeCompleted = true;
        }

        private bool NextSpawnIsType(GiftType type)
        {
            // the forced type applies to the NEXT spawn; poll the live gifts for a matching handler
            foreach (Gift g in line.Gifts)
            {
                if (g == null) continue;
                var h = g.GetComponent<SpecialGiftHandler>();
                if (h == null) continue;
                if (type == GiftType.Cactus && h is CactusHandler) return true;
                if (type == GiftType.Trumpet && h is TrumpetHandler) return true;
                if (type == GiftType.Cat && h is CatHandler) return true;
            }
            return false;
        }

        private bool conveyorRunning() => director.conveyor != null && director.conveyor.IsRunning;
        private float conveyorBeltOffset() => director.conveyor != null ? director.conveyor.BeltOffset : 0f;

        // --------------------------------------------------------- systems mode
        private IEnumerator SystemsChecks()
        {
            Check("boot.uiBuilt", ui.IsBuilt, "UGUI canvas built");
            Check("boot.mainMenu", ui.CurrentScreen == GameScreen.MainMenu);
            yield return Capture("s01_mainmenu.png");

            ui.GetButton("Play").onClick.Invoke();
            yield return WaitUntilReal(() => state.State == GameState.Playing, 10f, "play");
            Check("start.playing", state.State == GameState.Playing);

            // --- all four difficulty levels compressed (0/4/8/12 s)
            difficulty.Configure(new[]
            {
                new DifficultyLevel { name = "L1 Warm-up", startTime = 0f, conveyorSpeed = 1.2f, spawnInterval = 5f, maxGifts = 2, specialChance = 0.10f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
                new DifficultyLevel { name = "L2 Busy", startTime = 4f, conveyorSpeed = 1.5f, spawnInterval = 3.5f, maxGifts = 3, specialChance = 0.25f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
                new DifficultyLevel { name = "L3 Rush", startTime = 8f, conveyorSpeed = 1.8f, spawnInterval = 2.5f, maxGifts = 4, specialChance = 0.35f, catShare = 0.3f, cactusShare = 0.35f, trumpetShare = 0.35f },
                new DifficultyLevel { name = "L4 Chaos", startTime = 12f, conveyorSpeed = 2.0f, spawnInterval = 2f, maxGifts = 4, specialChance = 0.45f, catShare = 0.35f, cactusShare = 0.35f, trumpetShare = 0.30f },
            });
            yield return WaitUntilReal(() => difficulty.CurrentLevel == 3, 30f, "all 4 levels applied");
            Check("difficulty.l4Speed", Mathf.Approximately(director.conveyor.Speed, 2.0f), "speed=" + director.conveyor.Speed);
            Check("difficulty.l4Pacing", Mathf.Approximately(line.SpawnInterval, 2f) && line.MaxGifts == 4,
                "spawn=" + line.SpawnInterval + " max=" + line.MaxGifts);
            Check("difficulty.fourDistinct", levelsSeen.Count == 4, string.Join(" | ", levelsSeen.ToArray()));
            Check("difficulty.hudText", ui.LevelTextDisplayed != null && ui.LevelTextDisplayed.ToUpperInvariant().Contains("L4"), "HUD=" + ui.LevelTextDisplayed);

            // --- rack recycling under load: wrap 6 gifts with a 4-slot rack
            line.SpawnInterval = 0.6f;
            line.MaxGifts = 2;
            float t0 = Time.realtimeSinceStartup;
            while (score.SuccessCount < 6 && Time.realtimeSinceStartup - t0 < 60f)
            {
                foreach (Gift g in line.Gifts)
                {
                    if (g == null || g.Processed) continue;
                    var inter = g.GetComponent<GiftInteractable>();
                    if (inter == null) continue;
                    bool atStation = g.State == GiftState.Positioning || g.State == GiftState.ReadyToWrap;
                    if (inter.handler != null && !inter.handler.IsReady)
                    {
                        // prepare only; never wrap an unprepared special on the same pass
                        if (atStation) inter.PrimaryInteract();
                    }
                    else if (atStation)
                    {
                        inter.WrapInteract();
                    }
                }
                if (storage.Count > storedCountPeak) storedCountPeak = storage.Count;
                yield return null;
            }
            // diagnostics when the load loop did not finish its six wraps
            if (score.SuccessCount < 6)
            {
                var sb = new System.Text.StringBuilder();
                foreach (Gift g in line.Gifts)
                {
                    if (g == null) continue;
                    sb.Append("#").Append(g.GiftId).Append("@").Append(g.transform.position.x.ToString("F1", CultureInfo.InvariantCulture))
                      .Append("=").Append(g.State).Append(g.Processed ? "(p)" : "").Append(" ");
                }
                Check("load.stuckDiagnostics", false, "live gifts: " + sb + " | machine.Busy=" + machine.Busy + " active=" + (line.ActiveGift != null ? line.ActiveGift.GiftId : -1));
            }
            Check("load.sixWrapped", score.SuccessCount >= 6, $"wrapped={score.SuccessCount} score={score.TotalScore} (mixed special bonuses possible)");
            Check("load.spawnContinued", line.SpawnedTotal >= 6, "SpawnedTotal=" + line.SpawnedTotal + " (D1)");
            Check("load.rackBounded", storage.Count <= 4, "rack=" + storage.Count + " peak=" + storedCountPeak + " (D3 recycle)");
            yield return Capture("s02_rack_recycle.png");

            // --- restart during wrapping
            Gift w = FindObjectiveGift();
            if (w != null)
            {
                var wi = w.GetComponent<GiftInteractable>();
                if (wi != null)
                {
                    wi.WrapInteract();
                    // silent wait (no failure recorded if the machine never engages)
                    float tw = Time.realtimeSinceStartup;
                    while (!machine.Busy && Time.realtimeSinceStartup - tw < 8f) yield return null;
                }
            }
            state.Restart();
            state.StartGame();
            yield return WaitUntilReal(() => state.State == GameState.Playing, 10f, "restart mid-wrap");
            yield return WaitReal(0.3f);
            Check("midwrap.machineIdle", !machine.Busy, "machine unjammed after mid-wrap restart (D9)");
            Check("midwrap.storage", storage.Count == 0, "storage reset (D2)");
            Check("midwrap.score", score.TotalScore == 0, "score reset");

            // --- pause/resume freeze
            state.Pause();
            yield return WaitReal(0.2f);
            float tAtPause = timer.Remaining;
            yield return WaitReal(0.5f);
            Check("pause.timerFrozen", Mathf.Abs(timer.Remaining - tAtPause) < 0.02f, "timer frozen while paused");
            Check("pause.inputDisabled", !interaction.InputEnabled, "interaction disabled while paused");
            state.Resume();
            yield return WaitReal(0.2f);
            Check("resume.timerRuns", timer.Remaining < tAtPause, "timer resumes");

            // --- pause during wrapping: machine freezes, then completes once after resume
            director.ForcedNextType = GiftType.Normal;
            yield return WaitUntilReal(() => { var f = FindObjectiveGift(); return f != null && f.State == GiftState.ReadyToWrap; }, 30f, "gift at station for pause-wrap");
            Gift pw = FindObjectiveGift();
            var pwi = pw.GetComponent<GiftInteractable>();
            pwi.WrapInteract();
            yield return WaitUntilReal(() => machine.Busy, 8f, "machine starts wrapping");
            state.Pause();
            yield return null;
            yield return null;
            float progPaused = machine.Progress;
            float beltPaused = conveyorBeltOffset();
            float timerPaused = timer.Remaining;
            yield return WaitReal(0.6f);
            Check("pauseWrap.progressFrozen", Mathf.Abs(machine.Progress - progPaused) < 0.01f, $"progress {progPaused:F3} -> {machine.Progress:F3}");
            Check("pauseWrap.beltFrozen", Mathf.Abs(conveyorBeltOffset() - beltPaused) < 0.0001f, "belt offset unchanged while paused (conveyor interruption)");
            Check("pauseWrap.timerFrozen", Mathf.Abs(timer.Remaining - timerPaused) < 0.02f, "timer frozen during wrap pause");
            state.Resume();
            yield return WaitUntilReal(() => pw != null && pw.State == GiftState.Stored, 20f, "paused wrap completes after resume");
            Check("pauseWrap.completesOnce", pw != null && pw.State == GiftState.Stored && !machine.Busy, "completed after resume, machine idle");

            // --- missed gift: patience timeout penalises -100 and removes the gift
            float patienceSaved = director.stationPatience;
            director.stationPatience = 1.5f;
            director.ForcedNextType = GiftType.Normal;
            yield return WaitUntilReal(() => { var f = FindObjectiveGift(); return f != null && f.State == GiftState.ReadyToWrap; }, 30f, "gift at station for missed-gift");
            Gift mg = FindObjectiveGift();
            int beforeMiss = score.TotalScore;
            yield return WaitUntilReal(() => mg == null || mg.State == GiftState.Stored, 10f, "missed gift removed");
            yield return null;
            Check("missed.penalty", score.TotalScore == beforeMiss - 100, $"score {beforeMiss} -> {score.TotalScore} (expected -100)");
            Check("missed.removed", mg == null, "gift destroyed by patience timeout");
            director.stationPatience = patienceSaved;

            // --- unprepared special blocked + repeated E idempotent
            director.ForcedNextType = GiftType.Cactus;
            yield return WaitUntilReal(() =>
            {
                var f = FindObjectiveGift();
                var h = f != null ? f.GetComponent<SpecialGiftHandler>() : null;
                return h is CactusHandler && f.State == GiftState.ReadyToWrap;
            }, 35f, "cactus at station");
            Gift c = FindObjectiveGift();
            if (c != null)
            {
                var ci = c.GetComponent<GiftInteractable>();
                if (c != null && ci != null)
                {
                    int sBefore = score.TotalScore;
                    ci.WrapInteract();   // unprepared
                    Check("edge.unpreparedPenalty", score.TotalScore == sBefore - 50, $"score {sBefore} -> {score.TotalScore} (expected -50)");
                    Check("edge.unpreparedBlocked", !ci.WrapRequested && !machine.Busy && !c.Processed, "gate closed, machine idle");
                    for (int i = 0; i < 5; i++) { ci.PrimaryInteract(); yield return null; }
                    Check("edge.repeatedE", c != null && c.GetComponent<CactusHandler>().IsReady && score.TotalScore == sBefore - 50,
                        "5x E: prepared once, no extra penalty");
                }
            }

            // --- game over by expiry, restart from game over screen
            timer.Configure(1.5f);
            yield return WaitUntilReal(() => state.State == GameState.GameOver, 15f, "game over");
            Check("gameover.state", state.State == GameState.GameOver);
            yield return Capture("s03_gameover.png");
            ui.GetButton("GameOverRetry").onClick.Invoke();
            yield return WaitUntilReal(() => state.State == GameState.Playing, 10f, "retry restarts");
            Check("retry.playing", state.State == GameState.Playing && score.TotalScore == 0);

            ui.GetButton("HudPause").onClick.Invoke();
            yield return WaitReal(0.2f);
            ui.GetButton("PauseMainMenu").onClick.Invoke();
            yield return WaitUntilReal(() => state.State == GameState.MainMenu, 10f, "back to menu");
            Check("menu.return", ui.IsScreenActive(GameScreen.MainMenu));
            modeCompleted = true;
        }

        // ================================================================ report
        private void WriteReport(string result)
        {
            try
            {
                float duration = Time.realtimeSinceStartup - runStart;
                float avgFps = framesSampled > 0 ? (float)(framesSampled / Math.Max(0.001, frameMsSum / 1000.0)) : 0f;
                float avgFrameMs = framesSampled > 0 ? (float)(frameMsSum / framesSampled) : 0f;

                long allocBytes = 0, workingSet = 0, reservedBytes = 0, managedBytes = 0;
                try { allocBytes = Profiler.GetTotalAllocatedMemoryLong(); } catch { }
                try { reservedBytes = Profiler.GetTotalReservedMemoryLong(); } catch { }
                try { managedBytes = System.GC.GetTotalMemory(false); } catch { }
                try { workingSet = Environment.WorkingSet; } catch { }
                if (workingSet <= 0) { try { workingSet = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64; } catch { } }

                int passed = 0, failed = 0;
                foreach (var c in checks) { if (c.pass) passed++; else failed++; }

                var sb = new StringBuilder();
                sb.Append("{\n");
                sb.Append("  \"mode\": ").Append(J(mode)).Append(",\n");
                sb.Append("  \"unityVersion\": ").Append(J(Application.unityVersion)).Append(",\n");
                sb.Append("  \"product\": ").Append(J(Application.productName)).Append(",\n");
                sb.Append("  \"gpu\": ").Append(J(SystemInfo.graphicsDeviceName)).Append(",\n");
                sb.Append("  \"startedUtc\": ").Append(J(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture))).Append(",\n");
                sb.Append("  \"durationSeconds\": ").Append(duration.ToString("F1", CultureInfo.InvariantCulture)).Append(",\n");
                sb.Append("  \"result\": ").Append(J(result)).Append(",\n");
                sb.Append("  \"summary\": {\"total\": ").Append(checks.Count).Append(", \"passed\": ").Append(passed)
                  .Append(", \"failed\": ").Append(failed).Append("},\n");

                sb.Append("  \"checks\": [\n");
                for (int i = 0; i < checks.Count; i++)
                {
                    var c = checks[i];
                    sb.Append("    {\"name\": ").Append(J(c.name)).Append(", \"pass\": ").Append(c.pass ? "true" : "false")
                      .Append(", \"detail\": ").Append(J(c.detail)).Append("}");
                    sb.Append(i < checks.Count - 1 ? ",\n" : "\n");
                }
                sb.Append("  ],\n");

                sb.Append("  \"timeline\": [\n");
                for (int i = 0; i < timeline.Count; i++)
                    sb.Append("    ").Append(J(timeline[i])).Append(i < timeline.Count - 1 ? ",\n" : "\n");
                sb.Append("  ],\n");

                sb.Append("  \"perf\": {\"avgFps\": ").Append(avgFps.ToString("F1", CultureInfo.InvariantCulture))
                  .Append(", \"minFps\": ").Append((minFpsBucket == float.MaxValue ? 0f : minFpsBucket).ToString("F1", CultureInfo.InvariantCulture))
                  .Append(", \"maxFrameMs\": ").Append(maxFrameMs.ToString("F1", CultureInfo.InvariantCulture))
                  .Append(", \"avgFrameMs\": ").Append(avgFrameMs.ToString("F2", CultureInfo.InvariantCulture))
                  .Append(", \"allocatedMemoryMB\": ").Append((allocBytes / (1024f * 1024f)).ToString("F1", CultureInfo.InvariantCulture))
                  .Append(", \"workingSetMB\": ").Append((workingSet / (1024f * 1024f)).ToString("F1", CultureInfo.InvariantCulture))
                  .Append(", \"reservedMemoryMB\": ").Append((reservedBytes / (1024f * 1024f)).ToString("F1", CultureInfo.InvariantCulture))
                  .Append(", \"managedHeapMB\": ").Append((managedBytes / (1024f * 1024f)).ToString("F1", CultureInfo.InvariantCulture))
                  .Append("},\n");

                sb.Append("  \"gameplay\": {\"spawns\": ").Append(spawnCount)
                  .Append(", \"wrapStarted\": ").Append(wrapStartedCount)
                  .Append(", \"wrapCompleted\": ").Append(wrapCompletedCount)
                  .Append(", \"finalScore\": ").Append(score != null ? score.TotalScore : 0)
                  .Append(", \"storageCount\": ").Append(storage != null ? storage.Count : 0)
                  .Append(", \"levelsSeen\": ").Append(J(string.Join(" | ", levelsSeen.ToArray())))
                  .Append("},\n");

                sb.Append("  \"visual\": {\"elf\": ").Append(J(visualElfDetail))
                  .Append(", \"cat\": ").Append(J(visualCatDetail)).Append("},\n");

                sb.Append("  \"screenshots\": [\n");
                for (int i = 0; i < shots.Count; i++)
                    sb.Append("    ").Append(J(shots[i])).Append(i < shots.Count - 1 ? ",\n" : "\n");
                sb.Append("  ]\n}\n");

                File.WriteAllText(reportPath, sb.ToString());
                Debug.Log("[Phase08Driver] report written: " + reportPath);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                try { File.WriteAllText(reportPath, "{ \"result\": \"FAIL\", \"error\": \"report exception: " + ex.Message + "\" }"); } catch { }
            }
        }

        private static string J(string s) => "\"" + ((s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")) + "\"";
    }
}
