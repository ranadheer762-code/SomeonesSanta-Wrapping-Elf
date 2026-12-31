using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEngine.UI; using UnityEditor; using UnityEditor.SceneManagement;
public static class FinalCorrectionsAudit {
    public static void Run() {
        EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity");
        var sb = new StringBuilder();
        sb.AppendLine("=== OBJECTS UNDER ChristmasWorkshop (renderers) ===");
        var root = GameObject.Find("ChristmasWorkshop");
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) {
            var b = r.bounds; string mats = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
            sb.AppendLine(string.Format("{0} | pos=({1:F2},{2:F2},{3:F2}) size=({4:F2},{5:F2},{6:F2}) ctr=({7:F2},{8:F2},{9:F2}) | {10} | active={11}", PathOf(r.transform, root.transform), r.transform.position.x, r.transform.position.y, r.transform.position.z, b.size.x, b.size.y, b.size.z, b.center.x, b.center.y, b.center.z, mats, r.gameObject.activeInHierarchy));
        }
        sb.AppendLine("=== CANVAS / SCROLL / SCROLLBAR ===");
        foreach (var sr in Resources.FindObjectsOfTypeAll<ScrollRect>()) {
            if (!sr.gameObject.scene.IsValid()) continue;
            var rt = sr.GetComponent<RectTransform>();
            sb.AppendLine(string.Format("ScrollRect {0} active={1} enabled={2} rect=({3:F0}x{4:F0}) at ({5:F0},{6:F0}) anchors=({7}) hs={8} vs={9} content={10} viewport={11}", PathOf(sr.transform, null), sr.gameObject.activeInHierarchy, sr.enabled, rt.rect.width, rt.rect.height, rt.position.x, rt.position.y, Anchors(rt), sr.horizontalScrollbar != null ? sr.horizontalScrollbar.name : "null", sr.verticalScrollbar != null ? sr.verticalScrollbar.name : "null", sr.content != null ? sr.content.name + " " + sr.content.rect.width.ToString("F0") + "x" + sr.content.rect.height.ToString("F0") : "null", sr.viewport != null ? sr.viewport.name : "null"));
        }
        foreach (var sbe in Resources.FindObjectsOfTypeAll<Scrollbar>()) {
            if (!sbe.gameObject.scene.IsValid()) continue;
            var rt = sbe.GetComponent<RectTransform>();
            sb.AppendLine(string.Format("Scrollbar {0} active={1} enabled={2} rect=({3:F0}x{4:F0}) at ({5:F0},{6:F0}) anchors=({7}) direction={8} parentChain={9}", PathOf(sbe.transform, null), sbe.gameObject.activeInHierarchy, sbe.enabled, rt.rect.width, rt.rect.height, rt.position.x, rt.position.y, Anchors(rt), sbe.direction, ParentChain(sbe.transform, 5)));
        }
        sb.AppendLine("=== ALL CANVASES ===");
        foreach (var c in Resources.FindObjectsOfTypeAll<Canvas>()) if (c.gameObject.scene.IsValid()) sb.AppendLine(c.name + " root=" + (c.isRootCanvas) + " active=" + c.gameObject.activeInHierarchy + " scale=" + c.scaleFactor + " canvasRT=" + (c.transform as RectTransform).rect.size + " scaler=" + (c.GetComponent<CanvasScaler>() != null ? c.GetComponent<CanvasScaler>().uiScaleMode + "/" + c.GetComponent<CanvasScaler>().referenceResolution + "/m" + c.GetComponent<CanvasScaler>().matchWidthOrHeight : "none"));
        sb.AppendLine("=== SCENE ROOTS ===");
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) sb.AppendLine(go.name + " active=" + go.activeInHierarchy + " children=" + go.transform.childCount);
        sb.AppendLine("=== NAMED OBJECTS (time/machine/scroll/ceiling) ===");
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("scroll") || n.Contains("clock") || n.Contains("timebar") || n.Contains("timer") || n.Contains("disc") || n.Contains("bar") || n.Contains("garland") || n.Contains("shelf") || n.Contains("clock") || n.Contains("pendulum") || n.Contains("chandelier") || n.Contains("lamp")) sb.AppendLine(PathOf(t, root.transform) + " active=" + t.gameObject.activeInHierarchy + " pos=" + t.position.ToString("F2") + " lossyScale=" + t.lossyScale.ToString("F2"));
        }
        File.WriteAllText(@"C:\Users\thumm\AppData\Local\Temp\kilo\fc_scene_audit.txt", sb.ToString());
        Debug.Log("FC_AUDIT_OK");
    }
    static string Anchors(RectTransform rt) { return string.Format("{0}/{1}..{2}/{3} amin={4} amax={5} piv={6} offMin={7} offMax={8}", rt.anchorMin.x, rt.anchorMin.y, rt.anchorMax.x, rt.anchorMax.y, rt.anchorMin, rt.anchorMax, rt.pivot, rt.offsetMin, rt.offsetMax); }
    static string ParentChain(Transform t, int n) { var s = new List<string>(); for (int i = 0; i < n && t != null; i++, t = t.parent) s.Add(t.name); return string.Join("<-", s); }
    static string PathOf(Transform t, Transform stop) { var s = new List<string>(); while (t != null && t != stop) { s.Insert(0, t.name); t = t.parent; } return string.Join("/", s); }
}
