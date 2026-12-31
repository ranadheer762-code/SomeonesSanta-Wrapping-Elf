using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Phase15VisualAudit
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity");
        var sb = new StringBuilder();
        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Func<Transform, string> pathOf = t => { var s = new List<string>(); while (t != null) { s.Insert(0, t.name); t = t.parent; } return string.Join("/", s); };
        Func<Transform, Renderer> rend = t => t.GetComponent<Renderer>();

        sb.AppendLine("=== SCENE ROOTS ===");
        foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects()) sb.AppendLine("  " + r.name + " active=" + r.activeSelf);

        sb.AppendLine("=== HIGH / CEILING-HUNG RENDERERS (center y > 2.45 or min y > 2.2) ===");
        foreach (var t in all)
        {
            var r = rend(t); if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            var b = r.bounds;
            if (b.center.y > 2.45f || b.min.y > 2.2f)
            {
                string mat = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
                sb.AppendLine(string.Format(Inv, "  {0} | c=({1:F2},{2:F2},{3:F2}) size=({4:F2},{5:F2},{6:F2}) | {7}", pathOf(t), b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, mat));
            }
        }

        sb.AppendLine("=== GREEN-PINE / GARLAND MATERIAL RENDERERS ===");
        foreach (var t in all)
        {
            var r = rend(t); if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            string mats = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
            string low = (mats + " " + t.name).ToLowerInvariant();
            if (low.Contains("pine") || low.Contains("garland") || low.Contains("green"))
            {
                var b = r.bounds;
                bool onBackWall = Mathf.Abs(b.center.z + 5.8f) < 0.45f;
                bool onSideWall = Mathf.Abs(b.center.x - 5.8f) < 0.45f;
                sb.AppendLine(string.Format(Inv, "  {0} | c=({1:F2},{2:F2},{3:F2}) size=({4:F2},{5:F2},{6:F2}) | {7} | backWall={8} sideWall={9}", pathOf(t), b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, mats, onBackWall, onSideWall));
            }
        }

        sb.AppendLine("=== NAME HINTS (pipe/tube/bar/disc/scroll/plank/beam/pendant/hanging/cornerpost/orphanshelf/swag) ===");
        foreach (var t in all)
        {
            string low = t.name.ToLowerInvariant();
            if (low.Contains("pipe") || low.Contains("tube") || low.Contains("scroll") || low.Contains("disc") || low.Contains("pendant") || low.Contains("hanging") || low.Contains("cornerpost") || low.Contains("orphan") || low.Contains("swag"))
            {
                var r = rend(t); var b = r != null ? r.bounds : new Bounds();
                string mats = r != null ? string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name)) : "-";
                sb.AppendLine(string.Format(Inv, "  {0} | active={1} | c=({2:F2},{3:F2},{4:F2}) size=({5:F2},{6:F2},{7:F2}) | {8}", pathOf(t), t.gameObject.activeInHierarchy, b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, mats));
            }
        }

        sb.AppendLine("=== GIFT STORAGE / RACK / SHELVES ===");
        foreach (var t in all)
        {
            string low = t.name.ToLowerInvariant();
            if (low.Contains("storagerack") || low.Contains("giftstorage") || low.Contains("shelf") || low.Contains("rack") || low.Contains("decor_fixed") || low.Contains("sidedecor") || low.Contains("garland"))
            {
                var r = rend(t); var b = r != null ? r.bounds : new Bounds();
                string mats = r != null ? string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name)) : "-";
                sb.AppendLine(string.Format(Inv, "  {0} | active={1} | c=({2:F2},{3:F2},{4:F2}) size=({5:F2},{6:F2},{7:F2}) | {8}", pathOf(t), t.gameObject.activeInHierarchy, b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, mats));
            }
        }

        sb.AppendLine("=== CONVEYOR / MACHINE / WRAPPING ===");
        foreach (var t in all)
        {
            string low = t.name.ToLowerInvariant();
            if (low.Contains("conveyor") || low.Contains("wrappingmachine") || low.Contains("machine") || low.Contains("station") || low.Contains("arch") || low.Contains("giftgate"))
            {
                if (t.childCount > 6) continue;
                var r = rend(t); var b = r != null ? r.bounds : new Bounds();
                string mats = r != null ? string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name)) : "-";
                sb.AppendLine(string.Format(Inv, "  {0} | active={1} | c=({2:F2},{3:F2},{4:F2}) size=({5:F2},{6:F2},{7:F2}) | {8}", pathOf(t), t.gameObject.activeInHierarchy, b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, mats));
            }
        }

        sb.AppendLine("=== CAMERAS ===");
        foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine(string.Format(Inv, "  {0} | pos=({1:F2},{2:F2},{3:F2}) rot=({4:F2},{5:F2},{6:F2}) fov={7:F1} depth={8} tag={9} active={10} ortho={11}", pathOf(c.transform), c.transform.position.x, c.transform.position.y, c.transform.position.z, c.transform.eulerAngles.x, c.transform.eulerAngles.y, c.transform.eulerAngles.z, c.fieldOfView, c.depth, c.tag, c.gameObject.activeInHierarchy, c.orthographic));
        var main = Camera.main;
        if (main != null)
        {
            sb.AppendLine("  Main camera near/far: " + main.nearClipPlane.ToString("F2", Inv) + " / " + main.farClipPlane.ToString("F1", Inv) + " rect=" + main.rect);
            sb.AppendLine("  Main camera production: " + (main.GetComponent<Camera>() != null ? "Camera" : "") + " URPAdditional=" + main.GetUniversalAdditionalCameraData().renderPostProcessing + " antialiasing=" + main.GetUniversalAdditionalCameraData().antialiasing);
            foreach (var w in new[] { new Vector3(-1.2f, 0f, -2.2f), new Vector3(2.4f, 0.9f, -1.8f), new Vector3(0.6f, 1.0f, -3.0f), new Vector3(1.0f, 0f, -1.0f), new Vector3(5.0f, 1.5f, -2.2f) })
            {
                Vector3 vp = main.WorldToViewportPoint(w);
                sb.AppendLine(string.Format(Inv, "  viewport({0:F1},{1:F1},{2:F1}) -> ({3:F2},{4:F2}) z={5:F2}", w.x, w.y, w.z, vp.x, vp.y, vp.z));
            }
        }
        foreach (var rig in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(m => m != null && m.GetType().Name.Contains("CameraRig")))
            sb.AppendLine("  CameraRig: " + pathOf(rig.transform) + " enabled=" + rig.enabled);

        sb.AppendLine("=== LIGHTS ===");
        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine(string.Format(Inv, "  {0} | type={1} intensity={2:F2} color=({3:F2},{4:F2},{5:F2}) shadows={6} range={7:F1} pos=({8:F2},{9:F2},{10:F2}) active={11}", pathOf(l.transform), l.type, l.intensity, l.color.r, l.color.g, l.color.b, l.shadows, l.range, l.transform.position.x, l.transform.position.y, l.transform.position.z, l.gameObject.activeInHierarchy));
        sb.AppendLine("  ambientMode=" + RenderSettings.ambientMode + " ambient=" + RenderSettings.ambientLight + " ambientIntensity=" + RenderSettings.ambientIntensity.ToString("F2", Inv) + " fog=" + RenderSettings.fog + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null"));
        sb.AppendLine("  quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " vSync=" + QualitySettings.vSyncCount);
        sb.AppendLine("  URP assets: " + string.Join(", ", AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Select(g => AssetDatabase.GUIDToAssetPath(g))));
        foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("  Volume: " + pathOf(v.transform) + " profile=" + (v.sharedProfile != null ? v.sharedProfile.name : "null") + " weight=" + v.weight.ToString("F2", Inv) + " active=" + v.gameObject.activeInHierarchy);

        sb.AppendLine("=== MATERIAL COLOR SUMMARY (unique names) ===");
        foreach (var m in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" }).Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).Where(m => m != null).OrderBy(m => m.name))
        {
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.magenta);
            sb.AppendLine(string.Format(Inv, "  {0} | shader={1} | color=({2:F2},{3:F2},{4:F2}) | emission={5}", m.name, m.shader != null ? m.shader.name : "null", c.r, c.g, c.b, m.IsKeywordEnabled("_EMISSION")));
        }

        Directory.CreateDirectory("X:/Evidence/Phase_15/Measurements");
        File.WriteAllText("X:/Evidence/Phase_15/Measurements/visual_audit.txt", sb.ToString());
        Debug.Log("P15_VISUAL_AUDIT_OK");
    }
}
