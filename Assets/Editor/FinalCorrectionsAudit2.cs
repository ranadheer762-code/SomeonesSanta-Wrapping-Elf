using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEngine; using UnityEngine.UI; using UnityEditor; using UnityEditor.SceneManagement;
public static class FinalCorrectionsAudit2 {
    public static void Run() {
        EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity");
        var sb = new StringBuilder();
        foreach (var rootName in new[]{"Phase09_WorkshopVisuals","Phase08_RoomBackdrop","Phase07_WindowFill"}) {
            var r = GameObject.Find(rootName); if (r == null) { sb.AppendLine("MISSING " + rootName); continue; }
            sb.AppendLine("=== TREE " + rootName + " ===");
            foreach (var t in r.GetComponentsInChildren<Transform>(true)) {
                var rend = t.GetComponent<Renderer>(); string m = rend != null ? string.Join(",", rend.sharedMaterials.Where(x => x != null).Select(x => x.name)) : "-";
                string b = rend != null ? string.Format("bctr=({0:F2},{1:F2},{2:F2}) bsize=({3:F2},{4:F2},{5:F2})", rend.bounds.center.x, rend.bounds.center.y, rend.bounds.center.z, rend.bounds.size.x, rend.bounds.size.y, rend.bounds.size.z) : "";
                sb.AppendLine(string.Format("  {0} pos=({1:F2},{2:F2},{3:F2}) lscale=({4:F2},{5:F2},{6:F2}) mat={7} {8}", PathOf(t, r.transform), t.position.x, t.position.y, t.position.z, t.localScale.x, t.localScale.y, t.localScale.z, m, b));
            }
        }
        sb.AppendLine("=== SCENE-WIDE RENDERERS with bounds center y>2.35 OR name hints ===");
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (!r.gameObject.scene.IsValid()) continue;
            var b = r.bounds; string n = r.name.ToLowerInvariant();
            bool hint = n.Contains("garland") || n.Contains("shelf") || n.Contains("storage") || n.Contains("gift") && (n.Contains("shelf") || n.Contains("storage")) || n.Contains("pendant") || n.Contains("hanging") || n.Contains("ceiling") || n.Contains("disc") || n.Contains("plank") || n.Contains("beam");
            if (b.center.y > 2.35f || hint) {
                string m = string.Join(",", r.sharedMaterials.Where(x => x != null).Select(x => x.name));
                sb.AppendLine(string.Format("{0} | ctr=({1:F2},{2:F2},{3:F2}) size=({4:F2},{5:F2},{6:F2}) | {7} | active={8}", PathOf(r.transform, null), b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, m, r.gameObject.activeInHierarchy));
            }
        }
        sb.AppendLine("=== GameSystems children ===");
        foreach (var t in GameObject.Find("GameSystems").GetComponentsInChildren<Transform>(true)) sb.AppendLine("  " + PathOf(t, null));
        sb.AppendLine("=== GiftStorage children ===");
        foreach (var t in GameObject.Find("GiftStorage").GetComponentsInChildren<Transform>(true)) { var rr = t.GetComponent<Renderer>(); sb.AppendLine("  " + PathOf(t, GameObject.Find("GiftStorage").transform) + " pos=" + t.position.ToString("F2") + " mat=" + (rr != null ? string.Join(",", rr.sharedMaterials.Select(x => x ? x.name : "null")) : "-")); }
        File.WriteAllText(@"C:\Users\thumm\AppData\Local\Temp\kilo\fc_scene_audit2.txt", sb.ToString());
        Debug.Log("FC_AUDIT2_OK");
    }
    static string PathOf(Transform t, Transform stop) { var s = new List<string>(); while (t != null && t != stop) { s.Insert(0, t.name); t = t.parent; } return string.Join("/", s); }
}
