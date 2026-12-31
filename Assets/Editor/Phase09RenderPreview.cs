using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SomeoneSanta.Phase07;

namespace Phase09.EditorTools
{
    /// <summary>
    /// Renders review previews of the actual Phase 09 scene through the real gameplay camera
    /// (plus inspection angles) with the runtime-equivalent URP post profile applied.
    /// Output: Phase_09/Reports/p09_preview/*.png
    /// </summary>
    public static class Phase09RenderPreview
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";

        public static void RenderAll()
        {
            string stage = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            string outDir = Path.Combine(stage, "Reports", "p09_preview");
            Directory.CreateDirectory(outDir);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("[P9Preview] MainCamera missing"); return; }
            var rig = cam.GetComponent<WorkshopCameraRig>();
            var pp = Object.FindAnyObjectByType<Phase07PostProcessing>(FindObjectsInactive.Include);
            Volume vol = pp != null ? pp.volume : null;
            VolumeProfile oldProfile = vol != null ? vol.sharedProfile : null;
            VolumeProfile prof = null;
            if (vol != null && pp != null)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                prof.hideFlags = HideFlags.DontSave;
                var tone = prof.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
                var color = prof.Add<ColorAdjustments>(true);
                color.postExposure.Override(pp.postExposure); color.contrast.Override(pp.contrast); color.saturation.Override(pp.saturation);
                color.hueShift.Override(0f); color.colorFilter.Override(Color.white);
                var bloom = prof.Add<Bloom>(true);
                bloom.threshold.Override(pp.bloomThreshold); bloom.intensity.Override(pp.bloomIntensity); bloom.scatter.Override(pp.bloomScatter);
                bloom.highQualityFiltering.Override(false);
                var vig = prof.Add<Vignette>(true);
                vig.intensity.Override(pp.vignetteIntensity); vig.smoothness.Override(0.5f); vig.color.Override(new Color(0.05f, 0.02f, 0.07f));
                var wb = prof.Add<WhiteBalance>(true);
                wb.temperature.Override(pp.whiteBalanceTemperature); wb.tint.Override(0f);
                vol.sharedProfile = prof;
            }

            Vector3 origPos = cam.transform.position, origEuler = cam.transform.eulerAngles;
            float origFov = cam.fieldOfView, origAspect = cam.aspect;

            // gameplay framing
            if (rig != null) rig.ApplyFraming();
            // warm-up render: Unity's async shader compilation can return placeholder
            // magenta materials on the very first frame of a headless session.
            Warmup(cam);
            Render(cam, outDir, "view_gameplay.png", null, null, null);
            Render(cam, outDir, "view_gameplay_4x3.png", null, null, 4f / 3f);

            // inspection angles
            Render(cam, outDir, "view_station.png", new Vector3(2.55f, 2.15f, -0.55f), new Vector3(0.62f, 1.00f, -3.55f), 16f / 9f, 48f);
            Render(cam, outDir, "view_station_side.png", new Vector3(-1.9f, 1.65f, -0.9f), new Vector3(0.55f, 1.05f, -3.6f), 16f / 9f, 46f);
            Render(cam, outDir, "view_elf.png", new Vector3(3.55f, 1.65f, 0.15f), new Vector3(2.25f, 0.95f, -1.75f), 16f / 9f, 42f);
            Render(cam, outDir, "view_rack.png", new Vector3(3.30f, 1.75f, 0.30f), new Vector3(5.10f, 1.15f, -2.35f), 16f / 9f, 42f);
            Render(cam, outDir, "view_tree_window.png", new Vector3(-0.85f, 1.95f, 0.05f), new Vector3(-4.30f, 1.75f, -5.45f), 16f / 9f, 50f);
            Render(cam, outDir, "view_shelves_sign.png", new Vector3(4.10f, 1.95f, -0.90f), new Vector3(4.20f, 2.35f, -5.80f), 16f / 9f, 50f);
            Render(cam, outDir, "view_conveyor.png", new Vector3(1.40f, 1.55f, -0.45f), new Vector3(0.25f, 0.72f, -3.05f), 16f / 9f, 46f);
            Render(cam, outDir, "view_wide.png", new Vector3(3.6f, 2.75f, 2.2f), new Vector3(0.4f, 0.85f, -3.4f), 16f / 9f, 52f);
            Render(cam, outDir, "view_topdown.png", new Vector3(0.35f, 3.82f, -0.6f), new Vector3(0.35f, 0f, -1.55f), 16f / 9f, 76f);

            cam.transform.position = origPos; cam.transform.rotation = Quaternion.Euler(origEuler);
            cam.fieldOfView = origFov; cam.aspect = origAspect;
            if (vol != null) vol.sharedProfile = oldProfile;
            if (prof != null) Object.DestroyImmediate(prof);
            Debug.Log("[P9Preview] RENDER_DONE " + outDir);
            File.WriteAllText(Path.Combine(outDir, "render_done.txt"), "ok");
        }

        private static void Warmup(Camera cam)
        {
            const int W = 640, H = 360;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    RenderPipeline.SubmitRenderRequest(cam, req);
                }
            }
            catch (System.Exception ex) { Debug.Log("[P9Preview] warmup exception " + ex.Message); }
            finally { rt.Release(); Object.DestroyImmediate(rt); }
        }

        private static void Render(Camera cam, string outDir, string file, Vector3? pos, Vector3? look, float? aspect, float? fov = null)
        {
            Vector3 oldPos = cam.transform.position, oldEuler = cam.transform.eulerAngles;
            float oldFov = cam.fieldOfView, oldAspect = cam.aspect;
            if (pos.HasValue) cam.transform.position = pos.Value;
            if (look.HasValue) cam.transform.rotation = Quaternion.LookRotation((look.Value - cam.transform.position).normalized, Vector3.up);
            if (aspect.HasValue) cam.aspect = aspect.Value;
            if (fov.HasValue) cam.fieldOfView = fov.Value;

            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            rt.Create();
            try
            {
                var req = new RenderPipeline.StandardRequest { destination = rt };
                RenderPipeline.SubmitRenderRequest(cam, req);
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Debug.Log("[P9Preview] wrote " + file);
            }
            catch (System.Exception ex)
            {
                Debug.Log("[P9Preview] EXCEPTION " + file + " : " + ex);
            }
            finally
            {
                RenderTexture.active = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                cam.transform.position = oldPos; cam.transform.rotation = Quaternion.Euler(oldEuler);
                cam.fieldOfView = oldFov; cam.aspect = oldAspect;
            }
        }
    }
}
