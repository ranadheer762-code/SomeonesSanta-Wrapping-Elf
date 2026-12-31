using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Phase08.EditorTools
{
    public static class Phase08VisualAudit
    {
        public static void Audit()
        {
            var sb = new StringBuilder();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity", OpenSceneMode.Single);
            sb.AppendLine("=== VISUAL AUDIT ===");

            // ---- Lighting / environment ----
            sb.AppendLine("[RenderSettings] ambientMode=" + RenderSettings.ambientMode
                + " sky=" + RenderSettings.ambientSkyColor + " eq=" + RenderSettings.ambientEquatorColor
                + " gnd=" + RenderSettings.ambientGroundColor + " intensity=" + RenderSettings.ambientIntensity
                + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")
                + " fog=" + RenderSettings.fog);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sb.AppendLine("  LIGHT " + l.name + " activeInHierarchy=" + l.gameObject.activeInHierarchy + " enabled=" + l.enabled
                    + " type=" + l.type + " intensity=" + l.intensity + " range=" + l.range
                    + " color=" + l.color + " shadows=" + l.shadows + " pos=" + l.transform.position
                    + " rot=" + l.transform.eulerAngles + " parent=" + (l.transform.parent != null ? l.transform.parent.name : "ROOT"));
            }
            foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sb.AppendLine("  VOLUME " + v.name + " active=" + v.gameObject.activeInHierarchy + " weight=" + v.weight + " isGlobal=" + v.isGlobal
                    + " profile=" + (v.sharedProfile != null ? v.sharedProfile.name : "null"));
            }

            // ---- Camera ----
            var cam = Camera.main;
            if (cam != null)
            {
                sb.AppendLine("[Camera] " + cam.name + " pos=" + cam.transform.position + " euler=" + cam.transform.eulerAngles
                    + " fov=" + cam.fieldOfView + " near=" + cam.nearClipPlane + " far=" + cam.farClipPlane
                    + " enabled=" + cam.enabled + " rect=" + cam.rect);
            }

            // ---- Elf ----
            var elf = GameObject.Find("Elf");
            if (elf != null)
            {
                DumpBounds(sb, "ELF", elf);
                var cc = elf.GetComponent<CharacterController>();
                sb.AppendLine("  ELF CC height=" + cc.height + " radius=" + cc.radius + " center=" + cc.center + " step=" + cc.stepOffset
                    + " isGrounded=" + cc.isGrounded);
                if (cam != null)
                {
                    Vector3 p = elf.transform.position;
                    foreach (var pt in new[] { p + Vector3.up * 0.05f, p + Vector3.up * 0.75f, p + Vector3.up * 1.45f })
                    {
                        sb.AppendLine("  ELF point " + pt + " viewport=" + cam.WorldToViewportPoint(pt));
                        var ray = new Ray(cam.transform.position, (pt - cam.transform.position).normalized);
                        if (Physics.Raycast(ray, out RaycastHit hit, 30f))
                            sb.AppendLine("     firstRayHit=" + hit.collider.name + " dist=" + hit.distance + " point=" + hit.point);
                    }
                }
            }

            // ---- Cat ----
            var catComp = Object.FindAnyObjectByType<SomeoneSanta.Gameplay.CatCompanion>(FindObjectsInactive.Include);
            if (catComp != null)
            {
                sb.AppendLine("[CAT] companion=" + catComp.name + " pos=" + catComp.transform.position + " euler=" + catComp.transform.eulerAngles
                    + " catRoot=" + (catComp.catRoot != null ? catComp.catRoot.name : "null"));
                if (catComp.catRoot != null)
                {
                    DumpBounds(sb, "CAT", catComp.catRoot);
                    foreach (var t in catComp.catRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == catComp.catRoot.transform || t.parent == catComp.catRoot.transform || t.GetComponent<Renderer>() != null || t.name == "Root" || t.name.Contains("Armature"))
                            sb.AppendLine("  CAT node " + t.name + " localPos=" + t.localPosition + " localEuler=" + t.localEulerAngles
                                + " lossyScale=" + t.lossyScale + " parent=" + (t.parent != null ? t.parent.name : "-"));
                    }
                }
            }

            // ---- Key renderers and materials ----
            string[] keys = { "WrappingMachine", "BeltSurface", "WrapPoint", "Entry", "Exit", "GiftStorage" };
            foreach (var k in keys)
            {
                foreach (var go in GameObject.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (go.name == k)
                    {
                        DumpBounds(sb, "OBJ:" + k, go.gameObject);
                    }
                }
            }

            // ---- Distinct materials and shaders ----
            sb.AppendLine("[MATERIALS IN SCENE]");
            var seen = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { sb.AppendLine("  NULL material on " + r.name); continue; }
                    if (!seen.Add(m)) continue;
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.magenta);
                    Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    bool pink = m.shader == null || m.shader.name.Contains("InternalError") || m.shader.name == "Hidden/InternalErrorShader";
                    sb.AppendLine("  " + m.name + " | shader=" + (m.shader != null ? m.shader.name : "NULL") + " | base=" + c + " | tex=" + (tex != null ? tex.name : "null")
                        + (pink ? "  <<< PINK/MISSING" : "") + " | users=" + r.name);
                }
            }

            string outPath = System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..")), "..", "..", "Reports", "PHASE_08_VISUAL_AUDIT_RAW.txt");
            System.IO.File.WriteAllText(outPath, sb.ToString());
            Debug.Log("PHASE08_VISUAL_AUDIT_WRITTEN " + outPath);
        }

        private static void DumpBounds(StringBuilder sb, string label, GameObject root)
        {
            var rs = root.GetComponentsInChildren<Renderer>(true);
            var b = new Bounds(root.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in rs)
            {
                if (r is SkinnedMeshRenderer smr)
                {
                    if (first) { b = smr.bounds; first = false; } else b.Encapsulate(smr.bounds);
                }
                else
                {
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                }
            }
            sb.AppendLine("[" + label + "] pos=" + root.transform.position + " euler=" + root.transform.eulerAngles + " lossyScale=" + root.transform.lossyScale
                + " active=" + root.activeInHierarchy + " renderers=" + rs.Length + " boundsCenter=" + b.center + " boundsSize=" + b.size);
            foreach (var r in rs)
            {
                var rb = (r is SkinnedMeshRenderer s) ? s.bounds : r.bounds;
                sb.AppendLine("   R " + r.GetType().Name + " " + r.name + " bounds c=" + rb.center + " s=" + rb.size + " mats=" + r.sharedMaterials.Length
                    + " enabled=" + r.enabled + " active=" + r.gameObject.activeInHierarchy);
            }
        }
    }
}
