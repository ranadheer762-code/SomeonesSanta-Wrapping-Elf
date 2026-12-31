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
    public static class Phase09Diag2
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
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var color = prof.Add<ColorAdjustments>(true);
            color.postExposure.Override(pp.postExposure); color.contrast.Override(pp.contrast); color.saturation.Override(pp.saturation);
            var bloom = prof.Add<Bloom>(true);
            bloom.threshold.Override(pp.bloomThreshold); bloom.intensity.Override(pp.bloomIntensity); bloom.scatter.Override(pp.bloomScatter);
            var tone = prof.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            vol.sharedProfile = prof;

            Vector3 origPos = cam.transform.position, origEuler = cam.transform.eulerAngles; float origFov = cam.fieldOfView, origAspect = cam.aspect;
            cam.transform.position = new Vector3(4.10f, 1.95f, -0.90f);
            cam.transform.rotation = Quaternion.LookRotation((new Vector3(4.20f, 2.35f, -5.80f) - cam.transform.position).normalized);
            cam.fieldOfView = 50f; cam.aspect = 16f / 9f;

            Render(cam, outDir, "diag_sign_post.png", 1.0f, true);
            vol.weight = 0f;
            Render(cam, outDir, "diag_sign_nopost.png", 0.0f, true);
            vol.weight = 1f;

            // disable emission keyword on sign + window materials
            var signMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Phase09/P9_Sign_Workshop.mat");
            var winMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Phase09/P9_Window_Night.mat");
            bool se = signMat.IsKeywordEnabled("_EMISSION"), we = winMat.IsKeywordEnabled("_EMISSION");
            signMat.DisableKeyword("_EMISSION"); winMat.DisableKeyword("_EMISSION");
            Render(cam, outDir, "diag_sign_noemission.png", 1.0f, false);
            if (se) signMat.EnableKeyword("_EMISSION"); if (we) winMat.EnableKeyword("_EMISSION");

            cam.transform.position = origPos; cam.transform.rotation = Quaternion.Euler(origEuler); cam.fieldOfView = origFov; cam.aspect = origAspect;
            vol.sharedProfile = old; Object.DestroyImmediate(prof);
            Debug.Log("[P9Diag2] DONE");
        }

        private static void Render(Camera cam, string outDir, string file, float weight, bool save)
        {
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            var req = new RenderPipeline.StandardRequest { destination = rt };
            RenderPipeline.SubmitRenderRequest(cam, req);
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            if (save) File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
            // print center samples of the sign region (center of image)
            var sb = new StringBuilder();
            sb.Append("[P9Diag2] " + file + " weight=" + cam.GetComponent<Camera>() + " samples:");
            foreach (var p in new[] { new Vector2(960, 460), new Vector2(960, 520), new Vector2(900, 500), new Vector2(1020, 500), new Vector2(960, 600), new Vector2(760, 380), new Vector2(1160, 380) })
            {
                Color c = tex.GetPixel((int)p.x, H - 1 - (int)p.y);
                sb.Append($" ({p.x},{p.y})=" + Mathf.RoundToInt(c.r * 255) + "," + Mathf.RoundToInt(c.g * 255) + "," + Mathf.RoundToInt(c.b * 255));
            }
            Debug.Log(sb.ToString());
            RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
    }
}
