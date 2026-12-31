using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEngine.UI; using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Phase14FC
{
    /// <summary>Final Corrections evidence capture: runs in the built player with -finalcapture &lt;dir&gt;.
    /// Captures menu + HUD at the current resolution, dumps UI/world right-edge suspects, then three
    /// detail views (back-wall garland, gift-supply wall, gift shelves) with the real gameplay camera.</summary>
    public class FinalAcceptanceCapture : MonoBehaviour
    {
        private static bool booted;
        private string outDir;
        private readonly StringBuilder ui = new StringBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-finalcapture");
            if (idx < 0 || idx + 1 >= args.Length || booted) return;
            booted = true;
            var go = new GameObject("FinalAcceptanceCapture"); DontDestroyOnLoad(go);
            var c = go.AddComponent<FinalAcceptanceCapture>(); c.outDir = Path.GetFullPath(args[idx + 1]);
            Directory.CreateDirectory(c.outDir);
            Debug.Log("[FinalCapture] booted -> " + c.outDir);
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            string tag = Screen.width + "x" + Screen.height;
            var uiRoot = FindAnyObjectByType<SomeoneSanta.Phase07.GameUI>();
            yield return Shot("before_menu_" + tag + ".png");
            ui.AppendLine("=== MAIN MENU " + tag + " ==="); DumpUI();
            var play = uiRoot != null ? uiRoot.GetButton("Play") : null;
            if (play != null) play.onClick.Invoke();
            yield return new WaitForSecondsRealtime(4.0f);
            yield return Shot("before_hud_" + tag + ".png");
            ui.AppendLine("=== GAMEPLAY HUD " + tag + " ==="); DumpUI();
            DumpSuspects();
            File.WriteAllText(Path.Combine(outDir, "ui_dump.txt"), ui.ToString());

            // detail views with the gameplay camera
            var cam = Camera.main;
            if (cam != null)
            {
                var rig = cam.GetComponent<SomeoneSanta.Phase07.WorkshopCameraRig>(); if (rig != null) rig.enabled = false;
                var fol = cam.GetComponent("CinemachineBrain"); if (fol != null) ((Behaviour)fol).enabled = false;
                yield return View(cam, "after_garland_" + tag + ".png", new Vector3(3.25f, 2.35f, 1.0f), new Vector3(3.2f, 3.5f, -5.7f), 55f);
                yield return View(cam, "after_supply_wall_" + tag + ".png", new Vector3(1.6f, 2.1f, 0.9f), new Vector3(5.65f, 2.95f, -2.5f), 55f);
                yield return View(cam, "after_shelf_" + tag + ".png", new Vector3(3.3f, 1.55f, -0.5f), new Vector3(5.1f, 1.5f, -2.2f), 55f);
            }
            File.WriteAllText(Path.Combine(outDir, "capture_done.txt"), "done " + tag);
            Debug.Log("[FinalCapture] done " + tag);
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private IEnumerator Shot(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, file));
            yield return null; yield return new WaitForSecondsRealtime(0.35f);
        }

        private IEnumerator View(Camera cam, string file, Vector3 pos, Vector3 lookAt, float fov)
        {
            cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation((lookAt - pos).normalized, Vector3.up);
            float oldFov = cam.fieldOfView; cam.fieldOfView = fov;
            yield return null; yield return new WaitForEndOfFrame(); yield return null;
            yield return Shot(file);
            cam.fieldOfView = oldFov;
        }

        private void DumpUI()
        {
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                ui.AppendLine("CANVAS " + canvas.name + " " + canvas.renderMode + " scaler=" + (canvas.GetComponent<CanvasScaler>() != null ? canvas.GetComponent<CanvasScaler>().referenceResolution + " m" + canvas.GetComponent<CanvasScaler>().matchWidthOrHeight : "-"));
                foreach (var rt in canvas.GetComponentsInChildren<RectTransform>(true))
                {
                    var c = rt.GetComponent<CanvasGroup>(); bool vis = rt.gameObject.activeInHierarchy;
                    var corners = new Vector3[4]; rt.GetWorldCorners(corners);
                    Vector2 mn = RectTransformUtility.WorldToScreenPoint(null, corners[0]); Vector2 mx = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                    var img = rt.GetComponent<Image>(); var raw = rt.GetComponent<RawImage>();
                    var r = rt.GetComponent<Renderer>();
                    string col = img != null ? img.color.ToString() : (raw != null ? raw.color.ToString() : "-");
                    string sp = raw != null && raw.texture == null ? "RAW" : "";
                    string comps = string.Join("+", rt.GetComponents<Component>().Where(x => x != null && !(x is Transform) && !(x is RectTransform)).Select(x => x.GetType().Name));
                    ui.AppendLine(string.Format("{0}{1} vis={2} scr=({3:F0},{4:F0})-({5:F0},{6:F0}) anchors=({7:F2},{8:F2})-({9:F2},{10:F2}) col={11} {12} comps=[{13}]", new string(' ', Depth(rt)), rt.name, vis, mn.x, mn.y, mx.x, mx.y, rt.anchorMin.x, rt.anchorMin.y, rt.anchorMax.x, rt.anchorMax.y, col, sp, comps));
                }
            }
        }

        private static int Depth(RectTransform rt) { int d = 0; for (var t = rt.parent; t != null; t = t.parent) d++; return Mathf.Min(d, 20); }

        private void DumpSuspects()
        {
            var cam = Camera.main; if (cam == null) return;
            // UI: tall narrow elements near right edge
            foreach (var rt in FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
            {
                if (!rt.gameObject.activeInHierarchy) continue;
                var corners = new Vector3[4]; rt.GetWorldCorners(corners);
                Vector2 mn = RectTransformUtility.WorldToScreenPoint(null, corners[0]); Vector2 mx = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                float w = mx.x - mn.x, h = mx.y - mn.y;
                if (mx.x > Screen.width * 0.90f && h > Screen.height * 0.40f && w < Screen.width * 0.10f)
                    Debug.Log("[FCSuspect] UI " + rt.name + " scr=(" + mn.x.ToString("F0") + "," + mn.y.ToString("F0") + ")-(" + mx.x.ToString("F0") + "," + mx.y.ToString("F0") + ") bounds=(" + rt.anchorMin + ")-(" + rt.anchorMax + ")");
            }
            // world: renderers whose projected box is tall at the right edge of the screen
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                Vector3 vp = cam.WorldToViewportPoint(b.center);
                if (vp.z < 0.5f) continue;
                float minx = 9, maxx = -9, miny = 9, maxy = -9;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + new Vector3(((i & 1) == 0 ? -1 : 1) * b.extents.x, ((i & 2) == 0 ? -1 : 1) * b.extents.y, ((i & 4) == 0 ? -1 : 1) * b.extents.z);
                    Vector3 p = cam.WorldToViewportPoint(corner); minx = Mathf.Min(minx, p.x); maxx = Mathf.Max(maxx, p.x); miny = Mathf.Min(miny, p.y); maxy = Mathf.Max(maxy, p.y);
                }
                if (maxx > 0.93f && (maxy - miny) > 0.35f && (maxx - minx) < 0.18f && vp.x > 0.85f)
                    Debug.Log("[FCSuspect] WORLD " + r.name + " vpX=" + vp.x.ToString("F2") + " vpY=" + vp.y.ToString("F2") + " h=" + (maxy - miny).ToString("F2") + " w=" + (maxx - minx).ToString("F2") + " mat=" + string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null")) + " ctr=" + b.center.ToString("F2"));
            }
        }
    }
}
