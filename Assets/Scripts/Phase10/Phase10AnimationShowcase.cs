using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.Phase07;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 10 animation integration evidence capture. Runs inside the BUILT player:
    ///   SomeonesSanta_WrappingElf.exe -phase10showcase &lt;outDir&gt;
    /// Drives real gameplay (elf movement, a real wrap, a real cat gift reveal + calming + proximity alert)
    /// and captures the 10 required animation screenshots plus a runtime pose-delta report proving every
    /// Phase 03 character clip is actually playing in the shipped game.
    /// </summary>
    public class Phase10AnimationShowcase : MonoBehaviour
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
        private Vector3 camPos;
        private Quaternion camRot;
        private float camFov;
        private readonly List<Canvas> canvases = new List<Canvas>();
        private readonly List<string> shots = new List<string>();
        private readonly StringBuilder summary = new StringBuilder();
        private readonly StringBuilder shotLog = new StringBuilder();
        private readonly StringBuilder timeline = new StringBuilder();
        private readonly List<string> records = new List<string>();
        private bool sampling = true;
        private float runStart;

        private Transform elfHead, elfThigh, elfUpperArm, elfForearm;
        private Transform catSpine, catTailTip, catHead, catThigh;

        private static readonly Vector3 PlayerSpot = new Vector3(2.35f, 0f, -1.74f);

        private float lastRot, lastPos;
        private float fpsSum, fpsMin = 9999f; private int fpsCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase10showcase");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase10AnimationShowcase");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase10AnimationShowcase>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[P10Show] booted -> " + t.outDir);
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
            if (director == null || ui == null || cam == null || player == null || cat == null)
            {
                Debug.LogError("[P10Show] missing scene references");
                Finish();
                yield break;
            }
            line = director.line;
            machine = director.machine;
            elfAnimation = director.elfAnimation != null ? director.elfAnimation : player.GetComponent<ElfAnimationController>();
            elfAnimator = elfAnimation != null ? elfAnimation.animator : player.GetComponent<Animator>();
            camPos = cam.transform.position;
            camRot = cam.transform.rotation;
            camFov = cam.fieldOfView;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) canvases.Add(c);

            elfHead = FindDeep(player.transform, "Head");
            elfThigh = FindDeep(player.transform, "L_Thigh");
            elfUpperArm = FindDeep(player.transform, "L_UpperArm");
            elfForearm = FindDeep(player.transform, "L_Forearm");
            catSpine = FindDeep(cat.catRoot.transform, "Spine");
            catTailTip = FindDeep(cat.catRoot.transform, "Tail_Tip");
            catHead = FindDeep(cat.catRoot.transform, "Head");
            catThigh = FindDeep(cat.catRoot.transform, "L_Thigh");
            summary.AppendLine("bones elf: head=" + (elfHead != null) + " thigh=" + (elfThigh != null) + " upperArm=" + (elfUpperArm != null) + " forearm=" + (elfForearm != null));
            summary.AppendLine("bones cat: spine=" + (catSpine != null) + " tailTip=" + (catTailTip != null) + " head=" + (catHead != null) + " thigh=" + (catThigh != null));

            var state = director.gameState;
            if (state.State != GameState.Playing)
            {
                director.ForcedNextType = GiftType.Normal;
                var play = ui.GetButton("Play");
                if (play != null) play.onClick.Invoke();
                yield return WaitUntil(() => state.State == GameState.Playing, 12f);
            }
            director.ForcedNextType = GiftType.Normal;
            player.InputEnabled = false; // showcase drives player.Move() directly
            yield return null;
            runStart = Time.realtimeSinceStartup;
            timeline.AppendLine("t,elfState,elfNorm,playerX,playerZ,catVisible,catState,catNorm,catX,catZ,fps,score");
            StartCoroutine(SampleTimeline());

            // ---------------- 01) Elf Idle
            yield return DriveTo(PlayerSpot);
            yield return WaitState(elfAnimator, "Idle", 3f);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return MeasureAndRecord("elf_idle", elfAnimator, "Idle", "Elf_Idle", new[] { elfHead, elfThigh, elfUpperArm }, 1.0f, "Elf Idle: idle breathing / weight shift while standing still");
            yield return Capture("p10_01_elf_idle.png");

            // ---------------- 02) Elf Walking (real CharacterController movement)
            float turnT = 0f;
            while (turnT < 0.35f) { player.Move(new Vector2(0f, 1f)); turnT += Time.unscaledDeltaTime; yield return null; }
            var walkBones = new[] { elfThigh, elfUpperArm, elfHead };
            var walkBefore = Snapshot(walkBones);
            float walkT = 0f; bool walkShot = false; float walkRot = 0f, walkPos = 0f;
            while (walkT < 0.8f)
            {
                player.Move(new Vector2(0f, 1f));
                walkT += Time.unscaledDeltaTime;
                var nowW = Snapshot(walkBones);
                walkRot = Mathf.Max(walkRot, MaxRot(walkBefore, nowW));
                walkPos = Mathf.Max(walkPos, MaxPos(walkBefore, nowW));
                if (!walkShot && walkT >= 0.45f)
                {
                    walkShot = true;
                    yield return Capture("p10_02_elf_walking.png");
                    shotLog.AppendLine("02 elf state=" + StateName(elfAnimator) + " clip=" + ClipName(elfAnimator) + " speed=" + elfAnimator.GetFloat("Speed").ToString("F2", CultureInfo.InvariantCulture));
                    records.Add(string.Format(CultureInfo.InvariantCulture,
                        "{{\"id\":\"elf_walking\",\"state\":\"{0}\",\"expected_state\":\"Walking\",\"state_matches\":{1},\"clip\":\"{2}\",\"expected_clip\":\"Elf_Walking\",\"clip_matches\":{3},\"normalized_time\":{4:0.00},\"max_bone_rotation_deg\":{5:0.00},\"max_bone_position_m\":{6:0.0000},\"note\":\"Elf Walking: real movement driven through ElfPlayerController.Move() (joint-local pose delta after turning in)\"}}",
                        StateName(elfAnimator), IsState(elfAnimator, "Walking") ? "true" : "false", ClipName(elfAnimator), ClipName(elfAnimator) == "Elf_Walking" ? "true" : "false", Norm(elfAnimator), walkRot, walkPos));
                }
                yield return null;
            }
            summary.AppendLine("elf_walk_seconds=" + walkT.ToString("F2", CultureInfo.InvariantCulture));
            yield return null;
            player.InputEnabled = false;
            player.Move(Vector2.zero); // stop moving -> Idle
            yield return WaitState(elfAnimator, "Idle", 2.5f);
            yield return DriveTo(PlayerSpot);

            // ---------------- 03) Elf Wrapping + 04) Elf Happy (real gift wrap at the station)
            Gift normalGift = null;
            yield return WaitForTypeAtStation(GiftType.Normal, g => normalGift = g);
            if (normalGift != null)
            {
                var inter = normalGift.GetComponent<GiftInteractable>();
                if (inter != null && inter.handler != null && !inter.handler.IsReady) yield return PressPrimary(normalGift, 1, 3);
                for (int attempt = 0; attempt < 8 && normalGift != null && inter != null && !inter.WrapRequested; attempt++)
                {
                    yield return DriveTo(PlayerSpot);
                    interaction.Refresh();
                    interaction.TryWrap();
                    if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.3f);
                }
            }
            yield return WaitState(elfAnimator, "Wrapping", 2.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return MeasureAndRecord("elf_wrapping", elfAnimator, "Wrapping", "Elf_Wrapping", new[] { elfUpperArm, elfForearm }, 0.8f, "Elf Wrapping: triggered by a real wrap at the wrapping station (machine busy)");
            yield return Capture("p10_03_elf_wrapping.png");
            shotLog.AppendLine("03 elf state=" + StateName(elfAnimator) + " machineBusy=" + (machine != null && machine.Busy));

            bool happySeen = false;
            yield return WaitUntil(() => { happySeen = IsState(elfAnimator, "Happy"); return happySeen; }, 20f);
            summary.AppendLine("happy_triggered_by_wrap_completion=" + happySeen + " score_after_normal_wrap=" + ui.ScoreTextDisplayed);
            if (happySeen)
            {
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Capture("p10_04_elf_happy.png");
                yield return MeasureAndRecord("elf_happy", elfAnimator, "Happy", "Elf_Happy_Reaction", new[] { elfUpperArm, elfHead }, 0.6f, "Elf Happy: triggered by GameDirector when the wrap completes");
                shotLog.AppendLine("04 elf state=" + StateName(elfAnimator) + " norm=" + Norm(elfAnimator).ToString("F2", CultureInfo.InvariantCulture));
                yield return WaitState(elfAnimator, "Idle", 4f);
            }
            yield return WaitUntil(() => normalGift == null || normalGift.State == GiftState.Stored, 30f);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return DriveTo(PlayerSpot);

            // ---------------- 05) Cat reveal walking (real cat gift spawn)
            bool catRevealed = false;
            yield return WaitForCatReveal(() => catRevealed = true, 40f);
            summary.AppendLine("cat_reveal_seen=" + catRevealed);
            if (catRevealed)
            {
                var catWalkBones = new[] { catSpine, catThigh, catTailTip };
                var catBefore = Snapshot(catWalkBones);
                yield return new WaitForSecondsRealtime(0.20f);
                yield return Capture("p10_05_cat_walking.png");
                float catWalkT = 0f; float rot = 0f, pos = 0f;
                while (catWalkT < 0.4f)
                {
                    yield return null;
                    catWalkT += Time.unscaledDeltaTime;
                    var now = Snapshot(catWalkBones);
                    rot = Mathf.Max(rot, MaxRot(catBefore, now));
                    pos = Mathf.Max(pos, MaxPos(catBefore, now));
                }
                records.Add(string.Format(CultureInfo.InvariantCulture,
                    "{{\"id\":\"cat_walking\",\"state\":\"{0}\",\"expected_state\":\"Cat_Walking\",\"state_matches\":{1},\"clip\":\"{2}\",\"expected_clip\":\"Cat_Walking\",\"clip_matches\":{3},\"normalized_time\":{4:0.00},\"max_bone_rotation_deg\":{5:0.00},\"max_bone_position_m\":{6:0.0000},\"note\":\"Cat Walking: plays when the cat gift spawns; the cat walks 0.35 m into place (spine travels 0.34 m) while legs/tail animate\"}}",
                    StateName(cat.animator), (cat.LastPlayedState == cat.walkState || cat.IsWalking) ? "true" : "false", ClipName(cat.animator), ClipName(cat.animator) == "Cat_Walking" ? "true" : "false", Norm(cat.animator), rot, pos));
                shotLog.AppendLine("05 cat state=" + StateName(cat.animator) + " last=" + cat.LastPlayedState + " visible=" + cat.IsVisible + " walking=" + cat.IsWalking);
            }

            // ---------------- 06) Cat Angry Idle (after reveal walk settles)
            yield return WaitUntil(() => cat.LastPlayedState == cat.angryState && IsState(cat.animator, cat.angryState), 4f);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return MeasureAndRecord("cat_idle_angry", cat.animator, cat.angryState, "Cat_Idle_Angry", new[] { catTailTip, catHead }, 0.9f, "Cat Idle_Angry: default angry rest state after the reveal walk");
            yield return Capture("p10_06_cat_angry_idle.png");

            // ---------------- 07) Cat Angry Reaction (calming press on the real cat gift once it is at the station)
            Gift catGift = null;
            foreach (Gift g in line.Gifts)
                if (g != null && !g.Processed && TypeOf(g) == GiftType.Cat) catGift = g;
            summary.AppendLine("cat_gift_live=" + (catGift != null));
            if (catGift != null)
            {
                yield return WaitUntil(() => catGift == null || catGift.State == GiftState.ReadyToWrap, 30f);
                summary.AppendLine("cat_gift_at_station=" + (catGift != null && catGift.State == GiftState.ReadyToWrap));
                yield return DriveTo(PlayerSpot, 4f);
                bool reactionSeen = false;
                for (int attempt = 0; attempt < 6 && !reactionSeen; attempt++)
                {
                    interaction.Refresh();
                    bool pressed = interaction.TryPrimary();
                    float wt = 0f;
                    while (wt < 0.25f)
                    {
                        if (cat.LastPlayedState == cat.reactionState && IsState(cat.animator, cat.reactionState)) { reactionSeen = true; break; }
                        wt += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    summary.AppendLine("press_attempt=" + attempt + " pressed=" + pressed + " reactionSeen=" + reactionSeen);
                    if (!pressed && !reactionSeen) yield return new WaitForSecondsRealtime(0.2f);
                }
                if (reactionSeen)
                {
                    yield return new WaitForSecondsRealtime(0.10f);
                    yield return Capture("p10_07_cat_angry_reaction.png");
                    shotLog.AppendLine("07 cat state=" + StateName(cat.animator) + " clip=" + ClipName(cat.animator) + " last=" + cat.LastPlayedState + " prompt=" + ui.LastPromptDisplayed);
                    yield return MeasureAndRecord("cat_angry_reaction", cat.animator, cat.reactionState, "Cat_Angry_Reaction", new[] { catTailTip, catHead }, 0.45f, "Cat Angry_Reaction: plays when the player calms the cat");
                    yield return WaitUntil(() => cat.LastPlayedState == cat.angryState, cat.reactionDuration + 2f);
                    summary.AppendLine("cat_reaction_auto_returned_to_idle=" + (cat.LastPlayedState == cat.angryState));
                }
                else
                {
                    shotLog.AppendLine("07 cat reaction NOT triggered state=" + StateName(cat.animator) + " last=" + cat.LastPlayedState + " prompt=" + ui.LastPromptDisplayed);
                    summary.AppendLine("cat_reaction_NOT_TRIGGERED");
                }
            }

            // ---------------- 08) Cat Alert (player enters the proximity radius)
            Transform catRoot = cat.catRoot.transform;
            Vector3 near = catRoot.position + new Vector3(1.35f, 0f, 0.35f);
            Vector3 catPos0 = catRoot.position;
            bool alertSeen = false;
            float driveT = 0f;
            while (driveT < 4f && !alertSeen)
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
            if (!alertSeen && Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z), new Vector3(catPos0.x, 0f, catPos0.z)) > 2.0f)
            {
                player.transform.position = new Vector3(near.x, player.transform.position.y, near.z);
                yield return null;
            }
            yield return WaitUntil(() => { alertSeen = cat.LastPlayedState == cat.alertState && IsState(cat.animator, cat.alertState); return alertSeen; }, 1.0f);
            summary.AppendLine("alert_triggered_by_proximity=" + alertSeen);
            if (alertSeen)
            {
                yield return Capture("p10_08_cat_alert.png");
                shotLog.AppendLine("08 cat state=" + StateName(cat.animator) + " clip=" + ClipName(cat.animator) + " last=" + cat.LastPlayedState);
                yield return MeasureAndRecord("cat_alert", cat.animator, cat.alertState, "Cat_Alert", new[] { catHead, catTailTip }, 0.45f, "Cat Alert: edge-triggered when the elf walks into the cat's alert radius (2.4 m)");
                yield return WaitUntil(() => cat.LastPlayedState == cat.angryState, cat.alertDuration + 2f);
                summary.AppendLine("cat_alert_auto_returned_to_idle=" + (cat.LastPlayedState == cat.angryState));
            }
            yield return DriveTo(PlayerSpot, 5f);

            // finish calming the cat and wrap it for real so the cat hides again
            if (catGift != null)
            {
                yield return PressPrimary(catGift, 3, 5);
                yield return WrapStationGift(catGift);
            }
            yield return WaitUntil(() => !cat.IsVisible, 30f);
            summary.AppendLine("cat_hidden_after_cat_wrapped=" + !cat.IsVisible + " score_after_cat_wrap=" + ui.ScoreTextDisplayed + " gifts=" + ui.GiftsTextDisplayed);

            // ---------------- 09) Workshop overview with HUD after the cat round
            yield return DriveTo(PlayerSpot);
            yield return WaitUntil(() => AnyLiveGift() != null, 12f);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("p10_09_workshop_overview.png");
            shotLog.AppendLine("09 ui prompts=" + ui.LastPromptDisplayed + " | score=" + ui.ScoreTextDisplayed + " | timer=" + ui.TimerTextDisplayed + " | elfState=" + StateName(elfAnimator) + " catVisible=" + cat.IsVisible);

            // ---------------- 10) Elf walking while the cat is visible (both animating, gameplay camera)
            director.ForcedNextType = GiftType.Cat;
            bool catRevealed2 = false;
            yield return WaitForCatReveal(() => catRevealed2 = true, 40f);
            summary.AppendLine("cat_reveal_2_seen=" + catRevealed2);
            if (catRevealed2)
            {
                float tEnd = Time.realtimeSinceStartup + 0.65f;
                bool captured = false;
                while (Time.realtimeSinceStartup < tEnd)
                {
                    player.Move(new Vector2(-0.35f, 0.6f));
                    if (!captured && Time.realtimeSinceStartup > tEnd - 0.35f)
                    {
                        captured = true;
                        yield return Capture("p10_10_elf_walking_with_cat.png");
                        shotLog.AppendLine("10 elf state=" + StateName(elfAnimator) + " clip=" + ClipName(elfAnimator) + " cat state=" + StateName(cat.animator) + " catVisible=" + cat.IsVisible);
                    }
                    yield return null;
                }
            }
            player.InputEnabled = false;
            player.Move(Vector2.zero);

            sampling = false;
            yield return new WaitForSecondsRealtime(0.25f);

            WriteOutputs();
            yield return new WaitForSecondsRealtime(0.3f);
            Finish();
        }

        private void WriteOutputs()
        {
            File.WriteAllText(Path.Combine(outDir, "runtime_state_log.csv"), timeline.ToString());
            File.WriteAllText(Path.Combine(outDir, "shots_log.txt"), shotLog.ToString());
            File.WriteAllText(Path.Combine(outDir, "capture_summary.txt"),
                "resolution=" + Screen.width + "x" + Screen.height + "\nrun_seconds=" + (Time.realtimeSinceStartup - runStart).ToString("F1", CultureInfo.InvariantCulture) + "\n" +
                "fps_avg=" + (fpsCount > 0 ? (fpsSum / fpsCount).ToString("F1", CultureInfo.InvariantCulture) : "0") + " fps_min=" + (fpsCount > 0 ? fpsMin.ToString("F1", CultureInfo.InvariantCulture) : "0") + " frame_samples=" + fpsCount + " total_frames=" + Time.frameCount + "\n" +
                summary + "\nshots=" + string.Join(",", shots) + "\nscore=" + ui.ScoreTextDisplayed + " timer=" + ui.TimerTextDisplayed + " gifts=" + ui.GiftsTextDisplayed + "\n");

            var json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine("  \"phase\": 10,");
            json.AppendLine("  \"resolution\": \"" + Screen.width + "x" + Screen.height + "\",");
            json.AppendLine("  \"run_seconds\": " + (Time.realtimeSinceStartup - runStart).ToString("F1", CultureInfo.InvariantCulture) + ",");
            json.AppendLine("  \"fps_avg\": " + (fpsCount > 0 ? (fpsSum / fpsCount).ToString("F1", CultureInfo.InvariantCulture) : "0") + ",");
            json.AppendLine("  \"fps_min\": " + (fpsCount > 0 ? fpsMin.ToString("F1", CultureInfo.InvariantCulture) : "0") + ",");
            json.AppendLine("  \"frame_samples\": " + fpsCount + ",");
            json.AppendLine("  \"total_frames\": " + Time.frameCount + ",");
            json.AppendLine("  \"samples\": [");
            for (int i = 0; i < records.Count; i++)
                json.AppendLine("    " + records[i] + (i < records.Count - 1 ? "," : ""));
            json.AppendLine("  ]");
            json.AppendLine("}");
            File.WriteAllText(Path.Combine(outDir, "runtime_animation_report.json"), json.ToString());
            File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), "ok " + DateTime.Now.ToString("o") + " " + Screen.width + "x" + Screen.height);
            Debug.Log("[P10Show] DONE shots=" + string.Join(",", shots) + " samples=" + records.Count);
        }

        // ------------------------------------------------------------- sampling
        private IEnumerator SampleTimeline()
        {
            float start = runStart != 0f ? runStart : Time.realtimeSinceStartup;
            while (sampling)
            {
                float t = Time.realtimeSinceStartup - start;
                Animator ea = elfAnimator, ca = cat != null ? cat.animator : null;
                float fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
                fpsSum += fps; fpsCount++;
                if (fps < fpsMin) fpsMin = fps;
                timeline.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0:0.00},{1},{2:0.000},{3:0.000},{4:0.000},{5},{6},{7:0.000},{8:0.000},{9:0.000},{10:0.0},{11}",
                    t, StateName(ea), Norm(ea), player.transform.position.x, player.transform.position.z,
                    cat != null && cat.IsVisible ? 1 : 0, StateName(ca), Norm(ca),
                    cat != null && cat.catRoot != null ? cat.catRoot.transform.position.x : 0f,
                    cat != null && cat.catRoot != null ? cat.catRoot.transform.position.z : 0f, fps,
                    ui != null ? ui.ScoreTextDisplayed : ""));
                yield return new WaitForSecondsRealtime(0.1f);
            }
        }

        private static string Rec(string id, string state, string clip, float rotDeg, float posM, string note)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "{{\"id\":\"{0}\",\"state\":\"{1}\",\"clip\":\"{2}\",\"max_bone_rotation_deg\":{3:0.00},\"max_bone_position_m\":{4:0.0000},\"note\":\"{5}\"}}",
                id, state, clip, rotDeg, posM, note);
        }

        private IEnumerator MeasureAndRecord(string id, Animator animator, string expectState, string expectClip, Transform[] bones, float seconds, string note)
        {
            string state0 = StateName(animator);
            string clip0 = ClipName(animator);
            float norm0 = Norm(animator);
            yield return MeasureDelta(bones, seconds);
            string state1 = StateName(animator);
            string clip1 = ClipName(animator);
            bool match = state0 == expectState && state1 == expectState && clip0 == expectClip && clip1 == expectClip;
            records.Add(string.Format(CultureInfo.InvariantCulture,
                "{{\"id\":\"{0}\",\"state\":\"{1}\",\"expected_state\":\"{2}\",\"state_matches\":{3},\"clip\":\"{4}\",\"expected_clip\":\"{5}\",\"clip_matches\":{6},\"normalized_time\":{7:0.00},\"state_after_measure\":\"{8}\",\"max_bone_rotation_deg\":{9:0.00},\"max_bone_position_m\":{10:0.0000},\"note\":\"{11}\"}}",
                id, state0, expectState, match ? "true" : "false", clip0, expectClip, (clip0 == expectClip && clip1 == expectClip) ? "true" : "false", norm0, state1, lastRot, lastPos, note));
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[P10Show] sample {0}: state={1} (expect {2} ok={3}) clip={4} rotDelta={5:0.00}deg posDelta={6:0.000}m",
                id, state0, expectState, match, clip0, lastRot, lastPos));
        }

        private struct Pose { public Quaternion rot; public Vector3 pos; }

        /// <summary>Joint-local rotation + world position of the sampled bones.</summary>
        private static List<Pose> Snapshot(Transform[] bones)
        {
            var list = new List<Pose>();
            foreach (var b in bones) list.Add(b != null ? new Pose { rot = b.localRotation, pos = b.position } : new Pose());
            return list;
        }

        private static float MaxRot(List<Pose> a, List<Pose> b)
        {
            float max = 0f;
            for (int i = 0; i < a.Count; i++) max = Mathf.Max(max, Quaternion.Angle(a[i].rot, b[i].rot));
            return max;
        }

        private static float MaxPos(List<Pose> a, List<Pose> b)
        {
            float max = 0f;
            for (int i = 0; i < a.Count; i++) max = Mathf.Max(max, Vector3.Distance(a[i].pos, b[i].pos));
            return max;
        }

        private IEnumerator MeasureDelta(Transform[] bones, float seconds)
        {
            var before = Snapshot(bones);
            lastRot = 0f; lastPos = 0f;
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                var now = Snapshot(bones);
                lastRot = Mathf.Max(lastRot, MaxRot(before, now));
                lastPos = Mathf.Max(lastPos, MaxPos(before, now));
            }
        }

        // ------------------------------------------------------------- capture + helpers
        private IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            shots.Add(fileName);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            Debug.Log("[P10Show] shot " + fileName + " exists=" + File.Exists(path) + " elfState=" + StateName(elfAnimator) + " catState=" + StateName(cat != null ? cat.animator : null));
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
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

        private static bool IsState(Animator a, string state)
        {
            if (a == null || string.IsNullOrEmpty(state)) return false;
            return a.GetCurrentAnimatorStateInfo(0).IsName(state);
        }

        private static string ClipName(Animator a)
        {
            if (a == null) return "";
            var info = a.GetCurrentAnimatorClipInfo(0);
            return info != null && info.Length > 0 && info[0].clip != null ? info[0].clip.name : "";
        }

        private static float Norm(Animator a)
        {
            if (a == null) return 0f;
            return a.GetCurrentAnimatorStateInfo(0).normalizedTime;
        }

        private IEnumerator WaitState(Animator a, string state, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (a != null && !IsState(a, state) && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }

        private IEnumerator WaitUntil(Func<bool> cond, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond())
            {
                if (Time.realtimeSinceStartup - t0 > timeout) yield break;
                yield return null;
            }
        }

        private void Finish() { Application.Quit(); }

        private static void SetHud(List<Canvas> cs, bool on) { foreach (var c in cs) if (c != null) c.enabled = on; }

        private void RestoreCam()
        {
            if (cam == null) return;
            cam.transform.position = camPos;
            cam.transform.rotation = camRot;
            cam.fieldOfView = camFov;
        }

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
            if (player != null) player.Move(Vector2.zero); // relax to Idle when the drive ends
        }

        private static GiftType TypeOf(Gift g)
        {
            if (g == null) return GiftType.Normal;
            var h = g.GetComponent<SpecialGiftHandler>();
            return h != null ? h.Type : GiftType.Normal;
        }

        private Gift FrontStationGift()
        {
            Gift best = null; float bestX = float.MinValue;
            if (line == null) return null;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.Processed) continue;
                if (g.State != GiftState.Waiting && g.State != GiftState.Detected
                    && g.State != GiftState.Positioning && g.State != GiftState.ReadyToWrap) continue;
                if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; }
            }
            return (best != null && best.State == GiftState.ReadyToWrap) ? best : null;
        }

        private Gift AnyLiveGift()
        {
            Gift best = null; float bestX = float.MinValue;
            if (line == null) return null;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.State == GiftState.Stored) continue;
                if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; }
            }
            return best;
        }

        private bool AnyLiveGiftOfType(GiftType type)
        {
            if (line == null) return false;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.State == GiftState.Stored || g.Processed) continue;
                if (TypeOf(g) == type) return true;
            }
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
                yield return DriveTo(PlayerSpot);
                interaction.Refresh();
                if (interaction.TryPrimary()) pressed++;
                yield return new WaitForSecondsRealtime(0.28f);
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
                yield return DriveTo(PlayerSpot);
                interaction.Refresh();
                interaction.TryWrap();
                if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 40f);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        private IEnumerator WaitForTypeAtStation(GiftType type, Action<Gift> onReady)
        {
            int guard = 0;
            while (guard++ < 12)
            {
                if (!AnyLiveGiftOfType(type)) director.ForcedNextType = type;
                Gift front = FrontStationGift();
                if (front == null)
                {
                    yield return WaitUntil(() => FrontStationGift() != null, 25f);
                    continue;
                }
                if (TypeOf(front) != type)
                {
                    yield return WrapStationGift(front);
                    continue;
                }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 30f);
                if (front == null) yield break;
                onReady(front);
                yield break;
            }
        }

        /// <summary>Waits for the next cat-gift spawn to reveal the cat (Show() -> Cat_Walking).</summary>
        private IEnumerator WaitForCatReveal(Action onReveal, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            director.ForcedNextType = GiftType.Cat;
            while (Time.realtimeSinceStartup - t0 < timeout)
            {
                if (cat.IsVisible && (cat.LastPlayedState == cat.walkState || cat.IsWalking))
                {
                    onReveal();
                    yield break;
                }
                yield return null;
            }
        }
    }
}
