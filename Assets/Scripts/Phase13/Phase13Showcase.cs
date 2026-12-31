using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.Phase07;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Phase13;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 13 evidence driver (built player only):
    ///   SomeonesSanta_WrappingElf.exe -phase13showcase &lt;outDir&gt;
    /// Captures the redesigned wrapping presentation (full wrap sequence + all wrap colour styles),
    /// wrong / correct special-gift wrapping, elf locomotion (idle, walking, turning, stopping,
    /// wrapping, happy) and the cat sequence (walk, idle, angry reaction, alert, calming, wrapped),
    /// plus runtime metrics (player speed, animation pace match, stop slide, pose deltas).
    /// </summary>
    public class Phase13Showcase : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private GameDirector director;
        private GameUI ui;
        private WrappingLineManager line;
        private WrappingMachine machine;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private ElfAnimationController elfAnimation;
        private Animator elfAnimator;
        private CatCompanion cat;
        private Camera cam;
        private readonly List<string> shots = new List<string>();
        private readonly StringBuilder summary = new StringBuilder();
        private readonly StringBuilder shotLog = new StringBuilder();
        private readonly StringBuilder records = new StringBuilder();
        private Transform elfHead, elfThigh, elfUpperArm, elfFootL, elfFootR;
        private Transform catSpine, catTailTip, catHead, catThighF, catThighR;
        private static readonly Vector3 PlayerSpot = new Vector3(2.35f, 0f, -1.74f);
        private float lastRot, lastPos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase13showcase");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase13Showcase");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase13Showcase>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[P13Show] booted -> " + t.outDir);
        }

        private void Start() { StartCoroutine(Run()); }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(3.0f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            cam = Camera.main;
            player = FindAnyObjectByType<ElfPlayerController>();
            interaction = FindAnyObjectByType<PlayerInteraction>();
            cat = FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            if (director == null || ui == null || player == null || interaction == null || cat == null)
            {
                Debug.LogError("[P13Show] missing scene references");
                Application.Quit();
                yield break;
            }
            line = director.line; machine = director.machine;
            elfAnimation = director.elfAnimation != null ? director.elfAnimation : player.GetComponent<ElfAnimationController>();
            elfAnimator = elfAnimation != null ? elfAnimation.animator : player.GetComponent<Animator>();
            elfHead = FindDeep(player.transform, "Head"); elfThigh = FindDeep(player.transform, "L_Thigh");
            elfUpperArm = FindDeep(player.transform, "L_UpperArm"); elfFootL = FindDeep(player.transform, "L_Foot"); elfFootR = FindDeep(player.transform, "R_Foot");
            catSpine = FindDeep(cat.catRoot.transform, "Spine"); catTailTip = FindDeep(cat.catRoot.transform, "Tail_Tip");
            catHead = FindDeep(cat.catRoot.transform, "Head"); catThighF = FindDeep(cat.catRoot.transform, "L_FrontUpper"); catThighR = FindDeep(cat.catRoot.transform, "R_FrontUpper");

            var state = director.gameState;
            if (state.State != GameState.Playing)
            {
                director.ForcedNextType = GiftType.Normal;
                var play = ui.GetButton("Play");
                if (play != null) play.onClick.Invoke();
                yield return WaitUntil(() => state.State == GameState.Playing, 12f);
            }
            director.ForcedNextType = GiftType.Normal;
            player.InputEnabled = false;
            yield return null;
            summary.AppendLine("moveSpeed=" + player.MoveSpeed.ToString("F3", CultureInfo.InvariantCulture) + " walkAnimSpeedFull=" + (elfAnimation != null ? elfAnimation.walkAnimSpeedFull.ToString("F3", CultureInfo.InvariantCulture) : "?") + " turnSpeedFieldSerializedViaScene");
            summary.AppendLine("bones elf head=" + (elfHead != null) + " thigh=" + (elfThigh != null) + " upperArm=" + (elfUpperArm != null) + " footL=" + (elfFootL != null) + " footR=" + (elfFootR != null));
            summary.AppendLine("bones cat spine=" + (catSpine != null) + " tailTip=" + (catTailTip != null) + " head=" + (catHead != null) + " frontL=" + (catThighF != null) + " frontR=" + (catThighR != null));

            // ---------------- ELF: idle
            yield return DriveTo(PlayerSpot);
            yield return WaitState(elfAnimator, "Idle", 3f);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return MeasureDelta(new[] { elfHead, elfThigh, elfUpperArm }, 0.9f);
            Record("elf_idle", "Idle", "Elf_Idle", lastRot, lastPos, "Idle: breathing / sway while stationary");
            yield return Capture("p13_elf_idle.png");

            // ---------------- ELF: walking, turning, stopping metrics
            // walk in +Y for a while, measure steady-state speed / animator pace
            float accelT = 0f;
            while (accelT < 0.45f) { player.Move(new Vector2(0f, 1f)); accelT += Time.unscaledDeltaTime; yield return null; }
            float speedSum = 0f; int speedN = 0; float animSpeedSum = 0f;
            float walkT = 0f; bool shotA = false, shotB = false;
            var wb = Snapshot(new[] { elfThigh, elfFootL, elfFootR });
            float wRot = 0f, wPos = 0f;
            while (walkT < 0.95f)
            {
                player.Move(new Vector2(0f, 1f));
                walkT += Time.unscaledDeltaTime;
                speedSum += player.CurrentSpeed; speedN++;
                animSpeedSum += elfAnimator.GetFloat("WalkAnimSpeed");
                var now = Snapshot(new[] { elfThigh, elfFootL, elfFootR });
                wRot = Mathf.Max(wRot, MaxRot(wb, now)); wPos = Mathf.Max(wPos, MaxPos(wb, now));
                if (!shotA && walkT > 0.30f) { shotA = true; yield return Capture("p13_elf_walking_a.png"); }
                if (!shotB && walkT > 0.56f) { shotB = true; yield return Capture("p13_elf_walking_b.png"); }
                yield return null;
            }
            summary.AppendLine("walk_steady: measuredSpeed=" + (speedSum / Mathf.Max(1, speedN)).ToString("F3", CultureInfo.InvariantCulture) +
                               " m/s animWalkAnimSpeed=" + (animSpeedSum / Mathf.Max(1, speedN)).ToString("F2", CultureInfo.InvariantCulture) +
                               " state=" + StateName(elfAnimator));
            Record("elf_walking", StateName(elfAnimator), ClipName(elfAnimator), wRot, wPos, "Walking: two captured stride phases 0.26 s apart; joint-local pose delta over the window");
            // turning: press left while walking, capture mid-turn
            float turnT = 0f;
            while (turnT < 0.30f) { player.Move(new Vector2(-1f, 0.3f)); turnT += Time.unscaledDeltaTime; yield return null; }
            yield return Capture("p13_elf_turning.png");
            shotLog.AppendLine("turning captured: state=" + StateName(elfAnimator));
            // stop: release input, capture shortly after, measure stopping slide
            Vector3 stopPos = player.transform.position;
            float stopT = 0f; float stopDist = -1f; float stopTime = -1f;
            bool stopShot = false;
            while (stopT < 0.8f)
            {
                player.Move(Vector2.zero);
                stopT += Time.unscaledDeltaTime;
                if (!stopShot && stopT >= 0.10f) { stopShot = true; yield return Capture("p13_elf_stopping.png"); }
                if (stopTime < 0 && player.CurrentSpeed <= 0.01f) { stopTime = stopT; stopDist = Vector3.Distance(stopPos, player.transform.position); }
                yield return null;
            }
            summary.AppendLine("stop: time_to_zero_speed=" + stopTime.ToString("F2", CultureInfo.InvariantCulture) + " slide_distance_m=" + stopDist.ToString("F3", CultureInfo.InvariantCulture));
            yield return WaitState(elfAnimator, "Idle", 2f);
            yield return Capture("p13_elf_idle_after_stop.png");

            // ---------------- WRAPPING SEQUENCE + 7 WRAP STYLES
            var styleLog = new List<string>();
            var styleSeen = new HashSet<int>();
            int styleCaptured = 0;
            for (int k = 1; k <= 14 && styleSeen.Count < 7; k++)
            {
                Gift gift = null;
                yield return WaitForTypeAtStation(GiftType.Normal, 1, g => gift = g);
                if (gift == null) { summary.AppendLine("wrap_seq_" + k + ": no gift"); continue; }
                var app = gift.GetComponent<GiftAppearance>();
                yield return DriveTo(PlayerSpot, 4f);
                interaction.Refresh(); interaction.TryWrap();
                // wait until machine starts on this gift
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 4f && machine != null && !(machine.Busy && gift.State == GiftState.Wrapping)) { yield return null; }
                float start = Time.realtimeSinceStartup;
                if (k == 1)
                {
                    // full wrap sequence frames (timings: approach 0.4, paper 0.8, ribbon 0.4, release 0.4)
                    yield return WaitRel(start, 0.20f); yield return Capture("p13_wrap_1_approach.png");
                    yield return WaitRel(start, 0.68f); yield return Capture("p13_wrap_2_paper_rising.png");
                    yield return WaitRel(start, 1.05f); yield return Capture("p13_wrap_3_paper_folding.png");
                    if (StateName(elfAnimator) == "Wrapping") yield return Capture("p13_elf_wrapping.png");
                    yield return WaitRel(start, 1.50f); yield return Capture("p13_wrap_4_ribbon.png");
                    yield return WaitRel(start, 1.86f); yield return Capture("p13_wrap_5_bow_pop.png");
                }
                // wait for completion
                float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 6f && gift != null && gift.State != GiftState.Completed) yield return null;
                if (gift != null)
                {
                    string styleName = app != null ? app.styleName : "?";
                    int sidx = app != null ? app.styleIndex : -1;
                    if (sidx >= 0) styleSeen.Add(sidx);
                    string shot = string.Format(CultureInfo.InvariantCulture, "p13_style_{0}_{1}.png", sidx, Sanitize(styleName));
                    if (sidx >= 0) yield return Capture(shot);
                    styleLog.Add("gift#" + gift.GiftId + " styleIndex=" + sidx + " style='" + styleName + "'");
                    summary.AppendLine("style_capture gift#" + gift.GiftId + " index=" + sidx + " name=" + styleName + " wrapped=" + gift.IsWrapped + " ribbon=" + gift.HasRibbon);
                    styleCaptured++;
                }
                yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 6f);
                yield return WaitState(elfAnimator, "Idle", 3f);
                yield return new WaitForSecondsRealtime(0.15f);
            }
            summary.AppendLine("styles_captured=" + styleCaptured);
            foreach (var s in styleLog) summary.AppendLine("  " + s);
            yield return Capture("p13_styles_overview.png");

            // ---------------- WRONG + CORRECT SPECIAL WRAPS (cactus, trumpet)
            yield return SpecialCase(GiftType.Cactus, "cactus");
            yield return SpecialCase(GiftType.Trumpet, "trumpet");

            // ---------------- CAT SEQUENCE
            yield return EnsurePlaying();
            bool catSeen = false;
            yield return WaitForCatReveal(() => catSeen = true, 40f);
            summary.AppendLine("cat_reveal_seen=" + catSeen);
            if (catSeen)
            {
                yield return new WaitForSecondsRealtime(0.12f);
                yield return Capture("p13_cat_walking_1.png");
                yield return new WaitForSecondsRealtime(0.30f);
                yield return Capture("p13_cat_walking_2.png");
                shotLog.AppendLine("cat walking captured state=" + StateName(cat.animator) + " last=" + cat.LastPlayedState);
                yield return WaitUntil(() => cat.LastPlayedState == cat.angryState && IsState(cat.animator, cat.angryState), 4f);
                yield return new WaitForSecondsRealtime(0.25f);
                yield return MeasureDelta(new[] { catTailTip, catHead }, 0.9f);
                Record("cat_idle_angry", StateName(cat.animator), ClipName(cat.animator), lastRot, lastPos, "Idle_Angry: tail swish / look around / breathing");
                yield return Capture("p13_cat_idle.png");

                Gift catGift = null;
                foreach (Gift g in line.Gifts) if (g != null && !g.Processed && TypeOf(g) == GiftType.Cat) catGift = g;
                if (catGift != null)
                {
                    yield return WaitUntil(() => catGift == null || catGift.State == GiftState.ReadyToWrap, 30f);
                    yield return DriveTo(PlayerSpot, 4f);
                    // E press 1 -> Angry_Reaction
                    yield return PressPrimary(catGift, 1, 2);
                    yield return WaitUntil(() => cat.LastPlayedState == cat.reactionState && IsState(cat.animator, cat.reactionState), 1.0f);
                    yield return new WaitForSecondsRealtime(0.10f);
                    yield return Capture("p13_cat_angry_reaction_1.png");
                    yield return MeasureDelta(new[] { catTailTip, catHead, catThighF }, 0.45f);
                    Record("cat_angry_reaction", StateName(cat.animator), ClipName(cat.animator), lastRot, lastPos, "Angry_Reaction: calming press 1/3");
                    yield return WaitUntil(() => cat.LastPlayedState == cat.angryState, cat.reactionDuration + 2f);
                    // E press 2 -> Angry_Reaction
                    yield return PressPrimary(catGift, 1, 2);
                    yield return WaitUntil(() => cat.LastPlayedState == cat.reactionState && IsState(cat.animator, cat.reactionState), 1.0f);
                    yield return new WaitForSecondsRealtime(0.12f);
                    yield return Capture("p13_cat_angry_reaction_2.png");
                    yield return WaitUntil(() => cat.LastPlayedState == cat.angryState, cat.reactionDuration + 2f);
                    snapshot("after_press2");
                    // proximity alert
                    Vector3 catPos = cat.catRoot.transform.position;
                    Vector3 near = catPos + new Vector3(1.35f, 0f, 0.35f);
                    bool alertSeen = false; float driveT = 0f;
                    while (driveT < 5f && !alertSeen)
                    {
                        Vector3 flat = new Vector3(near.x - player.transform.position.x, 0f, near.z - player.transform.position.z);
                        if (flat.magnitude <= 0.22f) break;
                        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
                        Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                        player.Move(Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f));
                        driveT += Time.unscaledDeltaTime;
                        alertSeen = cat.LastPlayedState == cat.alertState && IsState(cat.animator, cat.alertState);
                        yield return null;
                    }
                    player.Move(Vector2.zero);
                    yield return WaitUntil(() => { alertSeen = cat.LastPlayedState == cat.alertState && IsState(cat.animator, cat.alertState); return alertSeen; }, 1.0f);
                    summary.AppendLine("proximity_alert_seen=" + alertSeen);
                    if (alertSeen)
                    {
                        yield return Capture("p13_cat_alert.png");
                        yield return MeasureDelta(new[] { catTailTip, catHead }, 0.4f);
                        Record("cat_alert", StateName(cat.animator), ClipName(cat.animator), lastRot, lastPos, "Alert: player entered the proximity radius");
                        yield return WaitUntil(() => cat.LastPlayedState == cat.angryState, cat.alertDuration + 2f);
                    }
                    yield return DriveTo(PlayerSpot, 6f);
                    // E press 3 -> SetCalm -> Alert (calm perk-up)
                    yield return PressPrimary(catGift, 1, 2);
                    yield return WaitUntil(() => cat.LastPlayedState == cat.alertState && IsState(cat.animator, cat.alertState), 1.0f);
                    yield return new WaitForSecondsRealtime(0.10f);
                    yield return Capture("p13_cat_calm.png");
                    summary.AppendLine("calm_prompt_after_3_presses=" + ui.LastPromptDisplayed);
                    yield return WaitUntil(() => catGift == null || catGift.State == GiftState.Stored, 2f);
                    snapshot("after_press3");
                    // wrap the calm cat
                    yield return WrapStationGift(catGift);
                    snapshot("after_cat_wrap");
                    yield return Capture("p13_cat_wrapped.png");
                    yield return WaitUntil(() => !cat.IsVisible, 6f);
                    summary.AppendLine("cat_hidden_after_wrap=" + !cat.IsVisible);
                }
            }

            // ---------------- final gameplay loop shot
            yield return DriveTo(PlayerSpot, 5f);
            yield return WaitUntil(() => AnyLiveGift() != null, 15f);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("p13_gameplay_loop.png");
            summary.AppendLine("final score=" + ui.ScoreTextDisplayed + " timer=" + ui.TimerTextDisplayed + " gifts=" + ui.GiftsTextDisplayed);

            File.WriteAllText(Path.Combine(outDir, "showcase_summary.txt"), summary.ToString());
            File.WriteAllText(Path.Combine(outDir, "shots_log.txt"), shotLog.ToString());
            var json = new StringBuilder();
            json.AppendLine("{\"phase\": 13, \"samples\": [");
            json.Append(records.ToString().TrimEnd().TrimEnd(','));
            json.AppendLine("\n]}");
            File.WriteAllText(Path.Combine(outDir, "runtime_metrics.json"), json.ToString());
            File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), "ok " + DateTime.Now.ToString("o"));
            Debug.Log("[P13Show] DONE shots=" + string.Join(",", shots));
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private void snapshot(string label)
        {
            if (ui != null)
                summary.AppendLine(label + ": score=" + ui.ScoreTextDisplayed + " prompt='" + ui.LastPromptDisplayed + "'");
        }

        private IEnumerator EnsurePlaying()
        {
            if (director == null || ui == null) yield break;
            if (director.gameState.State == GameState.Playing) yield break;
            var again = ui.GetButton(director.gameState.State == GameState.Victory ? "VictoryPlayAgain" : "GameOverRetry");
            if (again != null) again.onClick.Invoke();
            else { director.gameState.Restart(); director.gameState.StartGame(); }
            yield return WaitUntil(() => director.gameState.State == GameState.Playing, 6f);
            player.InputEnabled = false;
            director.ForcedNextType = GiftType.Normal;
            yield return new WaitForSecondsRealtime(0.4f);
            summary.AppendLine("restarted_mid_showcase=true");
        }

        private IEnumerator SpecialCase(GiftType type, string tag)
        {
            yield return EnsurePlaying();
            Gift gift = null;
            yield return WaitForTypeAtStation(type, 1, g => gift = g);
            if (gift == null) { summary.AppendLine(tag + ": no gift at station"); yield break; }
            var inter = gift.GetComponent<GiftInteractable>();
            yield return DriveTo(PlayerSpot, 4f);
            snapshot(tag + "_before");
            // wrong wrap (not prepared)
            interaction.Refresh();
            bool wrongDone = interaction.TryWrap();
            yield return new WaitForSecondsRealtime(0.10f);
            yield return Capture("p13_wrong_" + tag + "_a.png");
            yield return new WaitForSecondsRealtime(0.14f);
            yield return Capture("p13_wrong_" + tag + "_b.png");
            snapshot(tag + "_after_wrong_wrap");
            summary.AppendLine(tag + "_wrong_trywrap_returned=" + wrongDone + " giftProcessed=" + (gift != null && gift.Processed));
            // correct: press E until ready, then wrap
            yield return PressPrimary(gift, 1, 4);
            snapshot(tag + "_after_prepare");
            yield return DriveTo(PlayerSpot, 3f);
            for (int attempt = 0; attempt < 8 && gift != null && inter != null && !inter.WrapRequested; attempt++)
            {
                interaction.Refresh(); interaction.TryWrap();
                if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.25f);
            }
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 6f && gift != null && gift.State != GiftState.Completed) yield return null;
            if (gift != null)
            {
                yield return Capture("p13_correct_" + tag + ".png");
                var app = gift.GetComponent<GiftAppearance>();
                summary.AppendLine(tag + "_wrapped style='" + (app != null ? app.styleName : "?") + "'");
            }
            snapshot(tag + "_after_wrap");
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 8f);
            yield return WaitState(elfAnimator, "Idle", 3f);
            yield return new WaitForSecondsRealtime(0.15f);
        }

        // ---------------------------------------------------------------- helpers
        private IEnumerator WaitRel(float t0, float rel) { while (Time.realtimeSinceStartup - t0 < rel) yield return null; }
        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "style";
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString().Trim('_');
        }
        private void Record(string id, string state, string clip, float rot, float pos, string note)
        {
            records.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{{\"id\":\"{0}\",\"state\":\"{1}\",\"clip\":\"{2}\",\"max_joint_rotation_deg\":{3:0.00},\"max_bone_travel_m\":{4:0.0000},\"note\":\"{5}\"}},", id, state, clip, rot, pos, note));
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[P13Show] {0}: state={1} clip={2} rot={3:0.00}deg pos={4:0.000}m", id, state, clip, rot, pos));
        }
        private struct Pose { public Quaternion rot; public Vector3 pos; }
        private static List<Pose> Snapshot(Transform[] b) { var l = new List<Pose>(); foreach (var t in b) l.Add(new Pose { rot = t != null ? t.localRotation : Quaternion.identity, pos = t != null ? t.position : Vector3.zero }); return l; }
        private static float MaxRot(List<Pose> a, List<Pose> b) { float m = 0; for (int i = 0; i < a.Count; i++) m = Mathf.Max(m, Quaternion.Angle(a[i].rot, b[i].rot)); return m; }
        private static float MaxPos(List<Pose> a, List<Pose> b) { float m = 0; for (int i = 0; i < a.Count; i++) m = Mathf.Max(m, Vector3.Distance(a[i].pos, b[i].pos)); return m; }
        private IEnumerator MeasureDelta(Transform[] bones, float seconds)
        {
            var before = Snapshot(bones); lastRot = 0; lastPos = 0; float t = 0;
            while (t < seconds)
            {
                yield return null; t += Time.unscaledDeltaTime;
                var now = Snapshot(bones);
                lastRot = Mathf.Max(lastRot, MaxRot(before, now)); lastPos = Mathf.Max(lastPos, MaxPos(before, now));
            }
        }
        private IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            shots.Add(fileName);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            Debug.Log("[P13Show] shot " + fileName + " exists=" + File.Exists(path) + " elf=" + StateName(elfAnimator) + " cat=" + StateName(cat != null ? cat.animator : null));
        }
        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        private static string StateName(Animator a)
        {
            if (a == null) return "";
            var info = a.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("Idle")) return "Idle";
            if (info.IsName("Walking")) return "Walking";
            if (info.IsName("Wrapping")) return "Wrapping";
            if (info.IsName("Happy")) return "Happy";
            if (info.IsName("Idle_Angry")) return "Idle_Angry";
            if (info.IsName("Cat_Walking")) return "Cat_Walking";
            if (info.IsName("Angry_Reaction")) return "Angry_Reaction";
            if (info.IsName("Alert")) return "Alert";
            return ClipName(a);
        }
        private static bool IsState(Animator a, string state) { if (a == null || string.IsNullOrEmpty(state)) return false; return a.GetCurrentAnimatorStateInfo(0).IsName(state); }
        private static string ClipName(Animator a) { if (a == null) return ""; var info = a.GetCurrentAnimatorClipInfo(0); return info != null && info.Length > 0 && info[0].clip != null ? info[0].clip.name : ""; }
        private IEnumerator WaitState(Animator a, string st, float timeout) { float t0 = Time.realtimeSinceStartup; while (a != null && !IsState(a, st) && Time.realtimeSinceStartup - t0 < timeout) yield return null; }
        private IEnumerator WaitUntil(Func<bool> cond, float timeout) { float t0 = Time.realtimeSinceStartup; while (!cond()) { if (Time.realtimeSinceStartup - t0 > timeout) yield break; yield return null; } }
        private IEnumerator DriveTo(Vector3 target, float timeout = 10f)
        {
            if (player == null) yield break;
            float t0 = Time.realtimeSinceStartup;
            while (player != null && Time.realtimeSinceStartup - t0 < timeout)
            {
                Vector3 flat = new Vector3(target.x - player.transform.position.x, 0f, target.z - player.transform.position.z);
                if (flat.magnitude <= 0.22f) break;
                float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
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
        private Gift AnyLiveGift()
        {
            Gift best = null; float bestX = float.MinValue;
            if (line == null) return null;
            foreach (Gift g in line.Gifts) { if (g == null || g.State == GiftState.Stored) continue; if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; } }
            return best;
        }
        private bool AnyLiveGiftOfType(GiftType type)
        {
            if (line == null) return false;
            foreach (Gift g in line.Gifts) { if (g == null || g.State == GiftState.Stored || g.Processed) continue; if (TypeOf(g) == type) return true; }
            return false;
        }
        private IEnumerator PressPrimary(Gift gift, int times, int maxPresses)
        {
            if (gift == null) yield break;
            var inter = gift.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            int pressed = 0;
            for (int i = 0; i < maxPresses && gift != null && pressed < times; i++)
            {
                if (inter.handler != null && inter.handler.IsReady) break;
                yield return DriveTo(PlayerSpot, 5f);
                interaction.Refresh();
                if (interaction.TryPrimary()) pressed++;
                yield return new WaitForSecondsRealtime(0.30f);
            }
        }
        private IEnumerator WrapStationGift(Gift gift)
        {
            if (gift == null) yield break;
            var inter = gift.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            for (int attempt = 0; attempt < 12 && gift != null && !inter.WrapRequested; attempt++)
            {
                if (inter.handler != null && !inter.handler.IsReady) yield return PressPrimary(gift, 1, 3);
                if (gift == null) break;
                yield return DriveTo(PlayerSpot, 4f);
                interaction.Refresh(); interaction.TryWrap();
                if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 15f);
            yield return new WaitForSecondsRealtime(0.2f);
        }
        private IEnumerator WaitForTypeAtStation(GiftType type, int guardLimit, Action<Gift> onReady)
        {
            int guard = 0;
            while (guard++ < guardLimit + 8)
            {
                if (director.gameState.State != GameState.Playing) { yield return EnsurePlaying(); continue; }
                if (!AnyLiveGiftOfType(type)) director.ForcedNextType = type;
                Gift front = FrontStationGift();
                if (front == null) { yield return WaitUntil(() => FrontStationGift() != null || director.gameState.State != GameState.Playing, 25f); continue; }
                if (TypeOf(front) != type) { yield return WrapStationGift(front); continue; }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 30f);
                if (front == null) yield break;
                onReady(front);
                yield break;
            }
        }
        private IEnumerator WaitForCatReveal(Action onReveal, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            director.ForcedNextType = GiftType.Cat;
            while (Time.realtimeSinceStartup - t0 < timeout)
            {
                if (cat.IsVisible && (cat.LastPlayedState == cat.walkState || cat.IsWalking)) { onReveal(); yield break; }
                yield return null;
            }
        }
    }
}
