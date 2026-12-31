using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Phase07;
using SomeoneSanta.Phase13;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Phase 14 wrapped-present evidence driver (built player):
    ///   SomeonesSanta_WrappingElf.exe -phase14gallery &lt;outDir&gt;
    /// For each of the 7 wrap styles: plays a real wrap at the wrapping station, freezes time at the
    /// completion moment and photographs the finished present from 5 angles (front-right, back-right,
    /// back-left, front-left, top) with the HUD hidden, so paper coverage/UV alignment, ribbon belts,
    /// bow, tag and string can be inspected. Also captures the wrap transformation for style 0.
    /// </summary>
    public class Phase14WrapGallery : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private GameDirector director;
        private GameUI ui;
        private WrappingLineManager line;
        private WrappingMachine machine;
        private ElfPlayerController player;
        private PlayerInteraction interaction;
        private Camera mainCam;
        private Camera galleryCam;
        private Phase13GiftStyleSet styleSet;
        private readonly List<Canvas> canvases = new List<Canvas>();
        private readonly List<string> shots = new List<string>();
        private readonly StringBuilder summary = new StringBuilder();
        private static readonly Vector3 PlayerSpot = new Vector3(2.35f, 0f, -1.74f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-phase14gallery");
            if (idx < 0 || idx + 1 >= args.Length) return;
            booted = true;
            var go = new GameObject("Phase14WrapGallery");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<Phase14WrapGallery>();
            t.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(t.outDir);
            Debug.Log("[P14Gallery] booted -> " + t.outDir);
        }

        private void Start() { StartCoroutine(Run()); }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(3.0f);
            director = FindAnyObjectByType<GameDirector>();
            ui = FindAnyObjectByType<GameUI>();
            mainCam = Camera.main;
            player = FindAnyObjectByType<ElfPlayerController>();
            interaction = FindAnyObjectByType<PlayerInteraction>();
            styleSet = Resources.Load<Phase13GiftStyleSet>("Phase13GiftStyles");
            if (director == null || ui == null || mainCam == null || player == null || interaction == null || styleSet == null || styleSet.styles == null)
            {
                Debug.LogError("[P14Gallery] missing references (styleSet=" + (styleSet != null) + ")");
                Application.Quit();
                yield break;
            }
            line = director.line; machine = director.machine;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) canvases.Add(c);
            var camGo = new GameObject("P14GalleryCam");
            galleryCam = camGo.AddComponent<Camera>();
            galleryCam.CopyFrom(mainCam);
            galleryCam.fieldOfView = 38f;
            galleryCam.depth = mainCam.depth + 10;
            galleryCam.enabled = false;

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
            summary.AppendLine("styles=" + styleSet.styles.Length + " moveSpeed=" + player.MoveSpeed.ToString("F3", CultureInfo.InvariantCulture));

            for (int i = 0; i < styleSet.styles.Length; i++)
            {
                yield return EnsurePlaying();
                Gift gift = null;
                yield return WaitForNormalAtStation(g => gift = g);
                if (gift == null) { summary.AppendLine("style " + i + ": NO GIFT"); continue; }
                yield return DriveTo(PlayerSpot, 5f);
                var app = gift.GetComponent<GiftAppearance>();
                if (app == null) app = gift.gameObject.AddComponent<GiftAppearance>();
                app.Apply(gift, styleSet.styles[i], i);

                interaction.Refresh(); interaction.TryWrap();
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 4f && machine != null && !(machine.Busy && gift.State == GiftState.Wrapping)) yield return null;
                float start = Time.realtimeSinceStartup;
                if (i == 0)
                {
                    yield return WaitRel(start, 0.72f); yield return Capture("p14_wrap_1_paper_rising.png");
                    yield return WaitRel(start, 1.10f); yield return Capture("p14_wrap_2_paper_folding.png");
                    yield return WaitRel(start, 1.52f); yield return Capture("p14_wrap_3_ribbon.png");
                    yield return WaitRel(start, 1.88f); yield return Capture("p14_wrap_4_bow.png");
                }
                float w0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w0 < 6f && gift != null && gift.State != GiftState.Completed) yield return null;
                if (gift == null) { summary.AppendLine("style " + i + ": gift vanished"); continue; }

                // freeze the finished present at the station and photograph it from 5 angles
                Time.timeScale = 0f;
                yield return null; yield return null;
                yield return Capture("p14_style_" + i + "_gameplay.png");
                SetHud(false);
                mainCam.enabled = false;
                galleryCam.enabled = true;
                // move the finished present to an open spot in front of the fixed gameplay camera so the
                // wrapping machine / belt cannot occlude the close-up inspection angles (restored afterwards)
                Vector3 origPos = gift.transform.position;
                gift.transform.position = new Vector3(2.15f, 0.92f, -1.55f);
                galleryCam.nearClipPlane = 0.05f;
                Vector3 gp = gift.transform.TransformPoint(new Vector3(0f, 0.04f, 0f));
                string[] names = { "front_right", "back_right", "back_left", "front_left", "top" };
                float[] az = { 40f, 140f, 220f, 320f, 45f };
                float[] el = { 18f, 18f, 18f, 18f, 58f };
                float[] rad = { 0.62f, 0.62f, 0.62f, 0.62f, 0.72f };
                for (int a = 0; a < names.Length; a++)
                {
                    float azr = az[a] * Mathf.Deg2Rad, elr = el[a] * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Sin(azr) * Mathf.Cos(elr), Mathf.Sin(elr), Mathf.Cos(azr) * Mathf.Cos(elr));
                    galleryCam.transform.position = gp + dir * rad[a];
                    galleryCam.transform.LookAt(gp);
                    yield return null; yield return null;
                    yield return Capture("p14_style_" + i + "_" + names[a] + ".png");
                }
                galleryCam.enabled = false;
                mainCam.enabled = true;
                SetHud(true);
                gift.transform.position = origPos;
                Time.timeScale = 1f;
                summary.AppendLine(string.Format(CultureInfo.InvariantCulture, "style {0} '{1}': gift#{2} captured 5 angles; score={3} wrapped={4} ribbon={5}",
                    i, styleSet.styles[i].displayName, gift.GiftId, ui.ScoreTextDisplayed, gift.IsWrapped, gift.HasRibbon));
                yield return new WaitForSecondsRealtime(0.15f);
                yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 6f);
                yield return WaitStateIdle(2.5f);
                yield return new WaitForSecondsRealtime(0.12f);
            }

            File.WriteAllText(Path.Combine(outDir, "gallery_summary.txt"), summary.ToString());
            File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), "ok " + DateTime.Now.ToString("o") + " shots=" + shots.Count);
            Debug.Log("[P14Gallery] DONE shots=" + shots.Count);
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private void SetHud(bool on) { foreach (var c in canvases) if (c != null) c.enabled = on; }

        private IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            shots.Add(fileName);
            float t0 = Time.realtimeSinceStartup;
            while (!File.Exists(path) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
        }
        private IEnumerator WaitRel(float t0, float rel) { while (Time.realtimeSinceStartup - t0 < rel) yield return null; }
        private IEnumerator WaitUntil(Func<bool> cond, float timeout) { float t0 = Time.realtimeSinceStartup; while (!cond()) { if (Time.realtimeSinceStartup - t0 > timeout) yield break; yield return null; } }
        private IEnumerator WaitStateIdle(float timeout)
        {
            var ea = director.elfAnimation;
            float t0 = Time.realtimeSinceStartup;
            while (ea != null && ea.animator != null && !ea.animator.GetCurrentAnimatorStateInfo(0).IsName("Idle") && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }
        private IEnumerator DriveTo(Vector3 target, float timeout = 10f)
        {
            float t0 = Time.realtimeSinceStartup;
            while (player != null && Time.realtimeSinceStartup - t0 < timeout)
            {
                Vector3 flat = new Vector3(target.x - player.transform.position.x, 0f, target.z - player.transform.position.z);
                if (flat.magnitude <= 0.22f) break;
                float yaw = mainCam != null ? mainCam.transform.eulerAngles.y : 0f;
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * flat;
                player.Move(Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f));
                yield return null;
            }
            if (player != null) player.Move(Vector2.zero);
        }
        private IEnumerator EnsurePlaying()
        {
            if (director.gameState.State == GameState.Playing) yield break;
            var again = ui.GetButton(director.gameState.State == GameState.Victory ? "VictoryPlayAgain" : "GameOverRetry");
            if (again != null) again.onClick.Invoke();
            else { director.gameState.Restart(); director.gameState.StartGame(); }
            yield return WaitUntil(() => director.gameState.State == GameState.Playing, 6f);
            player.InputEnabled = false;
            director.ForcedNextType = GiftType.Normal;
            yield return new WaitForSecondsRealtime(0.4f);
            summary.AppendLine("restarted_mid_gallery=true");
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
        private bool AnyLiveNormal()
        {
            if (line == null) return false;
            foreach (Gift g in line.Gifts) { if (g == null || g.State == GiftState.Stored || g.Processed) continue; if (TypeOf(g) == GiftType.Normal) return true; }
            return false;
        }
        private IEnumerator WrapGeneric(Gift gift)
        {
            if (gift == null) yield break;
            var inter = gift.GetComponent<GiftInteractable>();
            if (inter == null) yield break;
            for (int attempt = 0; attempt < 12 && gift != null && !inter.WrapRequested; attempt++)
            {
                if (inter.handler != null && !inter.handler.IsReady)
                {
                    for (int p = 0; p < 4 && gift != null && !inter.handler.IsReady; p++)
                    {
                        yield return DriveTo(PlayerSpot, 4f);
                        interaction.Refresh(); interaction.TryPrimary();
                        yield return new WaitForSecondsRealtime(0.28f);
                    }
                }
                if (gift == null) break;
                yield return DriveTo(PlayerSpot, 4f);
                interaction.Refresh(); interaction.TryWrap();
                if (inter != null && !inter.WrapRequested) yield return new WaitForSecondsRealtime(0.3f);
            }
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Stored, 14f);
            yield return new WaitForSecondsRealtime(0.15f);
        }
        private IEnumerator WaitForNormalAtStation(Action<Gift> onReady)
        {
            int guard = 0;
            while (guard++ < 10)
            {
                if (director.gameState.State != GameState.Playing) { yield return EnsurePlaying(); continue; }
                if (!AnyLiveNormal()) director.ForcedNextType = GiftType.Normal;
                Gift front = FrontStationGift();
                if (front == null) { yield return WaitUntil(() => FrontStationGift() != null || director.gameState.State != GameState.Playing, 25f); continue; }
                if (TypeOf(front) != GiftType.Normal) { yield return WrapGeneric(front); continue; }
                yield return WaitUntil(() => front == null || front.State == GiftState.ReadyToWrap, 30f);
                if (front == null) yield break;
                onReady(front);
                yield break;
            }
        }
    }
}
