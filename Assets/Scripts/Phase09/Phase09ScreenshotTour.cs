using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SomeoneSanta.Phase07;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 09 additional visual polish screenshot tour. Runs inside the BUILT Windows player:
    ///   SomeonesSanta_WrappingElf.exe -phase09tour &lt;shotsDir&gt;
    /// It starts a real round, captures the final gameplay camera, then frames the finished
    /// workshop (conveyor + wrapping machine, elf, storage rack, overall lighting) and finally
    /// serves a normal gift plus the Christmas cactus, golden trumpet and angry Christmas cat,
    /// capturing each at the real wrapping station. Uses only the real gameplay systems.
    /// </summary>
    public class Phase09ScreenshotTour : MonoBehaviour
    {
        private static bool booted;
        private string shotsDir;
        private bool hudOnly;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase09tour");
            bool hud = false;
            if (idx < 0) { idx = Array.IndexOf(args, "-phase09hud"); hud = idx >= 0; }
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase09ScreenshotTour");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase09ScreenshotTour>();
            t.hudOnly = hud;
            t.shotsDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.shotsDir);
            Debug.Log("[P09Tour] booted -> " + t.shotsDir);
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
                Debug.LogError("[P09Tour] missing director/ui/camera");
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
            yield return new WaitForSecondsRealtime(1.6f);

            // 10) final gameplay camera view (HUD visible)
            yield return Capture("10_final_gameplay_camera.png");

            // 1) full workshop view (gameplay framing, clean plate without HUD)
            SetHud(false);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("01_full_workshop.png");
            if (hudOnly)
            {
                SetHud(true);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Capture("10_final_gameplay_camera.png");
                Debug.Log("[P09Tour] HUD_ONLY DONE shots=" + string.Join(",", shots));
                File.WriteAllText(Path.Combine(shotsDir, "tour_done.txt"), "ok " + DateTime.Now.ToString("o"));
                yield return new WaitForSecondsRealtime(0.3f);
                Finish();
                yield break;
            }

            // 9) overall lighting & environment (elevated wide angle)
            yield return Shot("09_overall_lighting_environment.png", new Vector3(3.35f, 3.05f, 2.05f), new Vector3(0.35f, 0.95f, -3.75f), 60f);

            // 2) main conveyor and wrapping machine
            yield return Shot("02_conveyor_and_wrapping_machine.png", new Vector3(2.72f, 2.08f, -0.30f), new Vector3(0.55f, 1.02f, -3.55f), 46f);

            // 8) gift storage area
            yield return Shot("08_gift_storage_area.png", new Vector3(3.60f, 1.85f, 0.45f), new Vector3(5.15f, 1.25f, -2.35f), 46f);

            // 3) elf standing beside the conveyor (idle animation keeps running)
            yield return Shot("03_elf_beside_conveyor.png", new Vector3(3.72f, 1.72f, -0.05f), new Vector3(2.42f, 0.98f, -1.95f), 46f);

            // 4) normal gift on the conveyor + wrapping
            yield return ServeType(GiftType.Normal, "04_normal_gift_on_conveyor.png",
                new Vector3(1.95f, 1.75f, -0.95f), new Vector3(0.62f, 1.12f, -3.25f), 46f, "04b_normal_gift_wrapping.png");
            // 5) Christmas cactus (prepared with its protective padding)
            yield return ServeType(GiftType.Cactus, "05_christmas_cactus.png",
                new Vector3(1.95f, 1.75f, -0.95f), new Vector3(0.62f, 1.12f, -3.25f), 46f, null);
            // 6) Golden trumpet (open long box)
            yield return ServeType(GiftType.Trumpet, "06_golden_trumpet.png",
                new Vector3(1.95f, 1.75f, -0.95f), new Vector3(0.62f, 1.12f, -3.25f), 46f, null);
            // 7) Angry Christmas cat (calmed, companion visible)
            yield return ServeType(GiftType.Cat, "07_angry_christmas_cat.png",
                new Vector3(1.95f, 1.70f, -0.90f), new Vector3(0.62f, 1.05f, -3.20f), 46f, null);
            director.ForcedNextType = null;

            // 8) gift storage area again, now populated with wrapped gifts
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("08_gift_storage_area.png", new Vector3(3.60f, 1.85f, 0.45f), new Vector3(5.15f, 1.22f, -2.35f), 46f);

            // 10) final gameplay camera (HUD restored)
            RestoreCam();
            SetHud(true);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("10_final_gameplay_camera.png");

            Debug.Log("[P09Tour] DONE shots=" + string.Join(",", shots));
            File.WriteAllText(Path.Combine(shotsDir, "tour_done.txt"), "ok " + DateTime.Now.ToString("o"));
            yield return new WaitForSecondsRealtime(0.4f);
            Finish();
        }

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

        private void Finish()
        {
            Application.Quit();
        }

        private void SetHud(bool on)
        {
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
            string path = Path.Combine(shotsDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            shots.Add(fileName);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            Debug.Log("[P09Tour] shot " + fileName + " exists=" + File.Exists(path));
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
                if (flat.magnitude <= 0.28f) break;
                if (Time.realtimeSinceStartup - t0 > 15f) break;
                float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                Vector2 input = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
                player.Move(input);
                yield return null;
            }
        }

        private Vector3 StandPoint(Gift g)
        {
            // PlayerInteraction prefers the ReadyToWrap station gift, so the elf can prepare and
            // wrap from the spot beside the conveyor (2.40, -1.72) - 2.38 m from the wrap point -
            // keeping the wrapping station fully visible from the gameplay camera.
            return PhotoSpot;
        }

        private static readonly Vector3 PhotoSpot = new Vector3(2.40f, 0f, -1.72f);

        private static GiftType TypeOf(Gift g)
        {
            if (g == null) return GiftType.Normal;
            var h = g.GetComponent<SpecialGiftHandler>();
            return h != null ? h.Type : GiftType.Normal;
        }

        private Gift FindObjectiveGift()
        {
            Gift best = null;
            float bestX = float.MinValue;
            if (line == null) return null;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.Processed || g.State == GiftState.Stored) continue;
                if (g.State != GiftState.Waiting && g.State != GiftState.Detected
                    && g.State != GiftState.Positioning && g.State != GiftState.ReadyToWrap) continue;
                if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; }
            }
            return best;
        }

        private IEnumerator CompleteGift(Gift gift)
        {
            if (gift == null) yield break;
            var inter = gift.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            yield return DriveTo(StandPoint(gift));
            int presses = 0;
            while (gift != null && inter != null && inter.handler != null && !inter.handler.IsReady && presses < 10)
            {
                yield return DriveTo(StandPoint(gift));
                if (gift == null) yield break;
                interaction.Refresh();
                interaction.TryPrimary();
                presses++;
                yield return new WaitForSecondsRealtime(0.28f);
            }
            for (int attempt = 0; attempt < 8 && gift != null && !inter.WrapRequested; attempt++)
            {
                yield return DriveTo(StandPoint(gift));
                if (gift == null) yield break;
                interaction.Refresh();
                interaction.TryWrap();
                if (!inter.WrapRequested) yield return new WaitForSecondsRealtime(0.35f);
            }
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 40f);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        private IEnumerator ServeType(GiftType type, string shotName, Vector3 shotPos, Vector3 shotLook, float fov, string wrapShotName)
        {
            director.ForcedNextType = type;
            int guard = 0;
            while (guard++ < 10)
            {
                Gift front = FindObjectiveGift();
                if (front == null)
                {
                    yield return WaitUntil(() => FindObjectiveGift() != null, 25f);
                    continue;
                }
                if (TypeOf(front) != type)
                {
                    yield return CompleteGift(front);
                    // keep the forced type set for the next spawn
                    director.ForcedNextType = type;
                    continue;
                }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 40f);
                if (front == null) yield break;
                yield return ServeFrontGift(front, shotName, shotPos, shotLook, fov, wrapShotName, type == GiftType.Cat);
                yield break;
            }
        }

        private IEnumerator ServeFrontTarget(string shotName, Vector3 shotPos, Vector3 shotLook, float fov)
        {
            Gift front = FindObjectiveGift();
            if (front == null || TypeOf(front) != GiftType.Cat) yield break;
            yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 40f);
            if (front == null) yield break;
            yield return ServeFrontGift(front, shotName, shotPos, shotLook, fov, null, true);
        }

        private IEnumerator ServeFrontGift(Gift front, string shotName, Vector3 shotPos, Vector3 shotLook, float fov, string wrapShotName, bool waitCompanion)
        {
            var inter = front.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            if (front.State != GiftState.ReadyToWrap) yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 40f);
            if (front == null) yield break;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return PrepGift(front, inter);
            if (waitCompanion) yield return new WaitForSecondsRealtime(0.8f);
            yield return new WaitForSecondsRealtime(0.25f);
            // Step back to a photo spot off the close-up line so the station is unobstructed.
            yield return DriveTo(PhotoSpot);
            SetHud(false);
            yield return null;
            yield return Shot(shotName, shotPos, shotLook, fov);

            // Wrap it for real (keeps the round healthy and populates the storage rack)
            for (int attempt = 0; attempt < 8 && front != null && !inter.WrapRequested; attempt++)
            {
                yield return PrepGift(front, inter);
                if (front == null) break;
                yield return DriveTo(StandPoint(front));
                if (front == null) break;
                interaction.Refresh();
                interaction.TryWrap();
                if (!inter.WrapRequested) yield return new WaitForSecondsRealtime(0.35f);
            }
            if (!string.IsNullOrEmpty(wrapShotName))
            {
                float t0 = Time.realtimeSinceStartup;
                while ((machine == null || !machine.Busy) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
                yield return new WaitForSecondsRealtime(0.55f);
                if (machine != null && machine.Busy)
                {
                    yield return DriveTo(PhotoSpot);
                    yield return Shot(wrapShotName, shotPos, shotLook, fov);
                }
            }
            yield return WaitUntil(() => front == null || front.State == GiftState.Stored, 40f);
            yield return new WaitForSecondsRealtime(0.4f);
        }

        private IEnumerator PrepGift(Gift front, GiftInteractable inter)
        {
            int presses = 0;
            while (front != null && inter != null && inter.handler != null && !inter.handler.IsReady && presses < 10)
            {
                yield return DriveTo(StandPoint(front));
                if (front == null) yield break;
                interaction.Refresh();
                interaction.TryPrimary();
                presses++;
                yield return new WaitForSecondsRealtime(0.28f);
            }
        }
    }
}
