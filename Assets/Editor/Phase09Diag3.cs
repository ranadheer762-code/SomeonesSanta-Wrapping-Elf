using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SomeoneSanta.Phase07;

namespace Phase09.EditorTools
{
    public static class Phase09Diag3
    {
        public static void Run()
        {
            string stage = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            string outDir = Path.Combine(stage, "Reports", "p09_preview");
            Directory.CreateDirectory(outDir);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity", OpenSceneMode.Single);
            var cam = Camera.main;
            var pp = Object.FindAnyObjectByType<Phase07PostProcessing>(FindObjectsInactive.Include);
            Volume vol = pp.volume;
            VolumeProfile old = vol.sharedProfile;
            Vector3 origPos = cam.transform.position, origEuler = cam.transform.eulerAngles; float origFov = cam.fieldOfView, origAspect = cam.aspect;
            cam.transform.position = new Vector3(1.6f, 3.4f, 2.6f);
            cam.transform.rotation = Quaternion.LookRotation((new Vector3(1.55f, 0.8f, -3.0f) - cam.transform.position).normalized);
            cam.fieldOfView = 58f; cam.aspect = 16f / 9f;

            string[] labels = { "nopost", "color", "tonemap", "bloom", "full" };
            for (int i = 0; i < labels.Length; i++)
            {
                var prof = ScriptableObject.CreateInstance<VolumeProfile>();
                if (labels[i] == "color" || labels[i] == "full")
                {
                    var c = prof.Add<ColorAdjustments>(true);
                    c.postExposure.Override(pp.postExposure); c.contrast.Override(pp.contrast); c.saturation.Override(pp.saturation);
                }
                if (labels[i] == "tonemap" || labels[i] == "full")
                {
                    var t = prof.Add<Tonemapping>(true); t.mode.Override(TonemappingMode.ACES);
                }
                if (labels[i] == "bloom" || labels[i] == "full")
                {
                    var b = prof.Add<Bloom>(true);
                    b.threshold.Override(pp.bloomThreshold); b.intensity.Override(pp.bloomIntensity); b.scatter.Override(pp.bloomScatter);
                    b.highQualityFiltering.Override(false);
                }
                if (labels[i] == "full")
                {
                    var v = prof.Add<Vignette>(true); v.intensity.Override(pp.vignetteIntensity); v.smoothness.Override(0.5f); v.color.Override(new Color(0.05f, 0.02f, 0.07f));
                    var w = prof.Add<WhiteBalance>(true); w.temperature.Override(pp.whiteBalanceTemperature); w.tint.Override(0f);
                }
                vol.sharedProfile = prof;
                vol.weight = 1f;
                Render(cam, outDir, "diag3_" + labels[i] + ".png", labels[i]);
                Object.DestroyImmediate(prof);
            }
            cam.transform.position = origPos; cam.transform.rotation = Quaternion.Euler(origEuler); cam.fieldOfView = origFov; cam.aspect = origAspect;
            vol.sharedProfile = old;
            Debug.Log("[P9Diag3] DONE");
        }

        private static void Render(Camera cam, string outDir, string file, string label)
        {
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            var req = new RenderPipeline.StandardRequest { destination = rt };
            RenderPipeline.SubmitRenderRequest(cam, req);
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
            int mag = 0; long sr = 0, sg = 0, sb = 0;
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i += 7)
            {
                Color c = px[i];
                if (c.r > 0.60f && c.g < 0.36f && c.b > 0.42f) mag++;
                sr += (int)(c.r * 255); sg += (int)(c.g * 255); sb += (int)(c.b * 255);
            }
            int n = (px.Length + 6) / 7;
            Debug.Log($"[P9Diag3] {label} magentaSample={mag} mean=({sr / n},{sg / n},{sb / n})");
            RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
    }
}
