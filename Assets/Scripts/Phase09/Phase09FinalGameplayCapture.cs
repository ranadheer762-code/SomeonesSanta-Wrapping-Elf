using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.Phase07;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 09 final gameplay-visual-correction evidence capture. Runs inside the BUILT player:
    ///   SomeonesSanta_WrappingElf.exe -phase09final &lt;outDir&gt;
    /// Captures the 12 required genuine gameplay screenshots at the launched resolution and logs
    /// the complete gift pipeline (spawn -> belt travel -> station -> prepare -> wrap -> storage)
    /// plus the live HUD interaction text, purely from the real gameplay systems.
    /// </summary>
    public class Phase09FinalGameplayCapture : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private GameDirector director;
        private GameUI ui;
        private WrappingLineManager line;
        private WrappingMachine machine;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private Camera cam;
        private Vector3 camPos;
        private Quaternion camRot;
        private float camFov;
        private readonly List<Canvas> canvases = new List<Canvas>();
        private readonly List<string> shots = new List<string>();
        private readonly StringBuilder pipeline = new StringBuilder();
        private readonly StringBuilder shotLog = new StringBuilder();
        private readonly StringBuilder summary = new StringBuilder();
        private bool sampling = true;
        private bool hudHidden;
        private float roundStart;
        private float prevX = float.NaN;
        private float prevT = float.NaN;

        private static readonly Vector3 PlayerSpot = new Vector3(2.35f, 0f, -1.74f);
        private static readonly Vector3 StationShotCam = new Vector3(1.95f, 1.75f, -0.95f);
        private static readonly Vector3 StationShotLook = new Vector3(0.62f, 1.12f, -3.25f);
        private const float StationShotFov = 46f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase09final");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase09FinalGameplayCapture");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase09FinalGameplayCapture>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[P09Final] booted -> " + t.outDir);
        }

        private void Start() { StartCoroutine(Run()); }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(3.0f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            cam = Camera.main;
            if (director == null || ui == null || cam == null)
            {
                Debug.LogError("[P09Final] missing director/ui/camera");
                Finish();
                yield break;
            }
            var state = director.gameState;
            line = director.line;
            machine = director.machine;
            player = director.player;
            interaction = director.playerInteraction;
            camPos = cam.transform.position;
            camRot = cam.transform.rotation;
            camFov = cam.fieldOfView;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) canvases.Add(c);

            if (state.State != GameState.Playing)
            {
                director.ForcedNextType = GiftType.Normal;
                var play = ui.GetButton("Play");
                if (play != null) play.onClick.Invoke();
                yield return WaitUntil(() => state.State == GameState.Playing, 12f);
            }
            roundStart = Time.realtimeSinceStartup;
            pipeline.AppendLine("t,giftId,type,state,x,y,bottomY,speed,hudGiftInfo,prompts,scoreText,timerText,machineBusy,scoreTotal,stored");
            StartCoroutine(SamplePipeline());
            yield return new WaitForSecondsRealtime(0.4f);

            // --- 02) Complete SANTA'S WORKSHOP sign (clean close-up, HUD hidden)
            SetHud(false);
            yield return Shot("02_santas_workshop_sign.png", new Vector3(4.45f, 2.55f, 0.30f), new Vector3(4.47f, 3.02f, -5.80f), 23f);
            // --- 03) Wrapping machine interior (clean close-up before a gift parks at the station)
            yield return Shot("03_wrapping_machine_interior.png", new Vector3(0.62f, 1.42f, -1.55f), new Vector3(0.62f, 1.02f, -3.33f), 34f);
            SetHud(true);
            RestoreCam();
            yield return new WaitForSecondsRealtime(0.2f);

            // --- wait for a real gift travelling along the conveyor
            bool sawTravelling = false;
            yield return WaitUntil(() =>
            {
                Gift tg = FirstTravellingGift();
                if (tg == null) return false;
                sawTravelling = true;
                return true;
            }, 25f);
            summary.AppendLine("gift_travelling_detected=" + sawTravelling);
            yield return null;
            yield return Capture("04_gift_travelling_on_conveyor.png");
            // --- 01) Full workshop (same moment, clean plate without HUD, with the travelling gift on the belt)
            SetHud(false);
            yield return new WaitForSecondsRealtime(0.15f);
            yield return Capture("01_full_workshop.png");
            SetHud(true);
            yield return null;

            // --- wait for the first gift to become ReadyToWrap at the station
            Gift front = null;
            yield return WaitUntil(() => { front = FrontStationGift(); return front != null; }, 30f);
            summary.AppendLine("station_ready=" + (front != null));
            // --- 05) Gift at wrapping station (gameplay camera + HUD showing the gift prompt)
            yield return Capture("05_gift_at_wrapping_station.png");
            shotLog.AppendLine("05 prompts=" + ui.LastPromptDisplayed + " | instruction=" + ui.CurrentGiftInstruction);

            // --- 06) Elf approaching the gift (real CharacterController walk from beside the belt)
            yield return DriveTo(new Vector3(3.45f, 0f, -1.95f));
            yield return new WaitForSecondsRealtime(0.15f);
            Vector3 approach = new Vector3(2.45f, 0f, -1.76f);
            player.InputEnabled = false;
            float t0 = Time.realtimeSinceStartup;
            bool shotTaken = false;
            while (player != null && Time.realtimeSinceStartup - t0 < 8f)
            {
                Vector3 flat = new Vector3(approach.x - player.transform.position.x, 0f, approach.z - player.transform.position.z);
                if (flat.magnitude <= 0.25f) break;
                float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                player.Move(Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f));
                if (!shotTaken && flat.magnitude < 0.95f)
                {
                    shotTaken = true;
                    yield return Capture("06_elf_approaching_gift.png");
                }
                yield return null;
            }
            summary.AppendLine("elf_approached=" + shotTaken);

            // --- 07) Normal gift wrapping (mid-wrap close-up, elf stays beside the conveyor)
            yield return WrapStationGift(front, "07_normal_gift_wrapping.png", null, 0);
            yield return new WaitForSecondsRealtime(0.3f);

            // --- 08) Christmas cactus interaction (press E once -> padding applied, HUD shows ready prompt)
            Gift cactus = null;
            yield return WaitForTypeAtStation(GiftType.Cactus, g => cactus = g);
            yield return PressPrimary(cactus, 1, 6);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("08_cactus_interaction.png");
            shotLog.AppendLine("08 prompts=" + ui.LastPromptDisplayed + " | instruction=" + ui.CurrentGiftInstruction + " | feedback=" + ui.CurrentFeedbackText);
            yield return WrapStationGift(cactus, null, null, 0);
            yield return new WaitForSecondsRealtime(0.3f);

            // --- 09) Golden trumpet interaction
            Gift trumpet = null;
            yield return WaitForTypeAtStation(GiftType.Trumpet, g => trumpet = g);
            yield return PressPrimary(trumpet, 1, 6);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("09_trumpet_interaction.png");
            shotLog.AppendLine("09 prompts=" + ui.LastPromptDisplayed + " | instruction=" + ui.CurrentGiftInstruction + " | feedback=" + ui.CurrentFeedbackText);
            yield return WrapStationGift(trumpet, null, null, 0);
            yield return new WaitForSecondsRealtime(0.3f);

            // --- 10) Angry Christmas cat interaction (one calming press -> 1/3 shown, still angry)
            Gift cat = null;
            yield return WaitForTypeAtStation(GiftType.Cat, g => cat = g);
            yield return PressPrimary(cat, 1, 6);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("10_angry_cat_interaction.png");
            shotLog.AppendLine("10 prompts=" + ui.LastPromptDisplayed + " | instruction=" + ui.CurrentGiftInstruction + " | feedback=" + ui.CurrentFeedbackText);
            // finish calming and wrap it for real
            yield return PressPrimary(cat, 3, 6);
            yield return WrapStationGift(cat, null, null, 0);
            yield return new WaitForSecondsRealtime(0.4f);

            // --- 11) Gift shelves close-up (sign + decorated presents, HUD hidden)
            SetHud(false);
            yield return Shot("11_gift_shelves.png", new Vector3(4.50f, 3.12f, 0.55f), new Vector3(4.50f, 2.42f, -5.75f), 28f);
            SetHud(true);
            RestoreCam();
            yield return new WaitForSecondsRealtime(0.25f);

            // --- 12) Final gameplay camera composition: elf beside the belt, HUD + station visible
            yield return DriveTo(PlayerSpot);
            yield return WaitUntil(() => FrontStationGift() != null || FirstTravellingGift() != null || AnyLiveGift() != null, 14f);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("12_final_gameplay_composition.png");
            shotLog.AppendLine("12 prompts=" + ui.LastPromptDisplayed + " | instruction=" + ui.CurrentGiftInstruction + " | score=" + ui.ScoreTextDisplayed + " | timer=" + ui.TimerTextDisplayed);

            sampling = false;
            yield return new WaitForSecondsRealtime(0.25f);

            File.WriteAllText(Path.Combine(outDir, "pipeline_log.csv"), pipeline.ToString());
            File.WriteAllText(Path.Combine(outDir, "shots_log.txt"), shotLog.ToString());
            File.WriteAllText(Path.Combine(outDir, "capture_summary.txt"),
                "resolution=" + Screen.width + "x" + Screen.height + "\n" + summary + "\nshots=" + string.Join(",", shots) + "\n" +
                "score=" + ui.ScoreTextDisplayed + " timer=" + ui.TimerTextDisplayed + " gifts=" + ui.GiftsTextDisplayed + "\n");
            Debug.Log("[P09Final] DONE shots=" + string.Join(",", shots));
            File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), "ok " + DateTime.Now.ToString("o") + " " + Screen.width + "x" + Screen.height);
            yield return new WaitForSecondsRealtime(0.3f);
            Finish();
        }

        // ------------------------------------------------------------- sampling
        private IEnumerator SamplePipeline()
        {
            float start = roundStart;
            while (sampling)
            {
                float t = Time.realtimeSinceStartup - start;
                IInteractable cur = interaction != null ? interaction.Current : null;
                if (line != null)
                {
                    foreach (Gift g in line.Gifts)
                    {
                        if (g == null) continue;
                        Vector3 p = g.transform.position;
                        int id = g.GiftId;
                        float speed = (id == lastId && !float.IsNaN(prevX) && !float.IsNaN(prevT) && t > prevT) ? (p.x - prevX) / (t - prevT) : 0f;
                        if (id == lastId) { prevX = p.x; prevT = t; } else { lastId = id; prevX = p.x; prevT = t; }
                        var h = g.GetComponent<SpecialGiftHandler>();
                        string type = h != null ? h.Type.ToString() : "Normal";
                        bool isCur = cur is GiftInteractable gi && gi.gift == g;
                        string hudInfo = isCur ? "CURRENT" : "";
                        pipeline.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0:0.00},{1},{2},{3},{4:0.000},{5:0.000},{6:0.000},{7:0.000},\"{8}\",\"{9}\",\"{10}\",\"{11}\",{12},{13},{14}",
                            t, id, type, g.State, p.x, p.y, p.y - 0.225f, speed, hudInfo,
                            Escape(ui.LastPromptDisplayed), Escape(ui.ScoreTextDisplayed), Escape(ui.TimerTextDisplayed),
                            machine != null && machine.Busy ? 1 : 0,
                            director.score != null ? director.score.TotalScore : 0,
                            director.storage != null ? director.storage.Count : 0));
                    }
                }
                yield return new WaitForSecondsRealtime(0.2f);
            }
        }
        private int lastId = -1;

        private static string Escape(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("\"", "'").Replace(",", ";");

        // ------------------------------------------------------------- helpers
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

        private void SetHud(bool on)
        {
            hudHidden = !on;
            foreach (var c in canvases) if (c != null) c.enabled = on;
        }

        private void RestoreCam()
        {
            if (cam == null) return;
            cam.transform.position = camPos;
            cam.transform.rotation = camRot;
            cam.fieldOfView = camFov;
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
            Debug.Log("[P09Final] shot " + fileName + " exists=" + File.Exists(path));
        }

        private IEnumerator Shot(string fileName, Vector3 pos, Vector3 lookAt, float fov)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation((lookAt - pos).normalized, Vector3.up);
            cam.fieldOfView = fov;
            yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture(fileName);
            RestoreCam();
            yield return null;
        }

        private IEnumerator DriveTo(Vector3 target)
        {
            if (player == null) yield break;
            player.InputEnabled = false;
            float t0 = Time.realtimeSinceStartup;
            while (player != null)
            {
                Vector3 flat = new Vector3(target.x - player.transform.position.x, 0f, target.z - player.transform.position.z);
                if (flat.magnitude <= 0.22f) break;
                if (Time.realtimeSinceStartup - t0 > 12f) break;
                float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                player.Move(Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f));
                yield return null;
            }
        }

        private static GiftType TypeOf(Gift g)
        {
            if (g == null) return GiftType.Normal;
            var h = g.GetComponent<SpecialGiftHandler>();
            return h != null ? h.Type : GiftType.Normal;
        }

        private Gift FirstTravellingGift()
        {
            Gift best = null; float bestX = float.MinValue;
            if (line == null) return null;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.Processed) continue;
                if (g.State != GiftState.Waiting && g.State != GiftState.Detected) continue;
                float x = g.transform.position.x;
                if (x > -2.35f && x < -0.35f && x > bestX) { bestX = x; best = g; }
            }
            return best;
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

        private IEnumerator WrapStationGift(Gift gift, string closeupShot, Vector3? unusedPos, float unused)
        {
            if (gift == null) yield break;
            var inter = gift.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            for (int attempt = 0; attempt < 10 && gift != null && !inter.WrapRequested; attempt++)
            {
                if (inter.handler != null && !inter.handler.IsReady) yield return PressPrimary(gift, 1, 3);
                if (gift == null) break;
                yield return DriveTo(PlayerSpot);
                interaction.Refresh();
                interaction.TryWrap();
                if (!inter.WrapRequested) yield return new WaitForSecondsRealtime(0.3f);
            }
            if (!string.IsNullOrEmpty(closeupShot))
            {
                float t0 = Time.realtimeSinceStartup;
                while ((machine == null || !machine.Busy) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
                yield return new WaitForSecondsRealtime(0.55f);
                if (machine != null && machine.Busy)
                {
                    SetHud(false);
                    yield return Shot(closeupShot, StationShotCam, StationShotLook, StationShotFov);
                    SetHud(true);
                    RestoreCam();
                }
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
                    yield return WrapStationGift(front, null, null, 0);
                    continue;
                }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 30f);
                if (front == null) yield break;
                onReady(front);
                yield break;
            }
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
    }
}
