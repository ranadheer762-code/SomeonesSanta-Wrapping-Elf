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

namespace Phase09.EditorTools
{
    public static class Phase09SceneAudit
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private static readonly StringBuilder sb = new StringBuilder();
        private static string StageRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");

        private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        private static string V(Vector3 v) => "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")";
        private static string C(Color c) => "(" + F(c.r) + "," + F(c.g) + "," + F(c.b) + (c.a < 0.999f ? "," + F(c.a) : "") + ")";
        private static void L(string s) { sb.AppendLine(s); Debug.Log("[P9Audit] " + s); }

        public static void Run()
        {
            sb.Clear();
            Directory.CreateDirectory(ReportsDir);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            L("=== PHASE 09 VISUAL AUDIT " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===");
            L("Unity " + Application.unityVersion + " | pipeline=" + (GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "null") + " | colorSpace=" + PlayerSettings.colorSpace);
            L("RenderSettings: ambientMode=" + RenderSettings.ambientMode + " sky=" + C(RenderSettings.ambientSkyColor) + " equator=" + C(RenderSettings.ambientEquatorColor) + " ground=" + C(RenderSettings.ambientGroundColor) + " intensity=" + F(RenderSettings.ambientIntensity) + " fog=" + RenderSettings.fog + " reflectionIntensity=" + F(RenderSettings.reflectionIntensity) + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null"));

            var cam = Camera.main;
            if (cam != null)
            {
                L("Camera: pos=" + V(cam.transform.position) + " euler=" + V(cam.transform.eulerAngles) + " fov=" + F(cam.fieldOfView) + " near=" + F(cam.nearClipPlane) + " far=" + F(cam.farClipPlane) + " aspect=" + F(cam.aspect) + " bg=" + C(cam.backgroundColor) + " hdr=" + cam.allowHDR + " post=" + (cam.GetComponent<UniversalAdditionalCameraData>() != null && cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing));
                var rig = cam.GetComponent<SomeoneSanta.Phase07.WorkshopCameraRig>();
                if (rig != null) L("  rig cameraPosition=" + V(rig.cameraPosition) + " lookAt=" + V(rig.lookAtPoint) + " fov=" + F(rig.fieldOfView));
            }
            var ppp = Object.FindAnyObjectByType<SomeoneSanta.Phase07.Phase07PostProcessing>(FindObjectsInactive.Include);
            if (ppp != null) L("PostProcessing: exposure=" + F(ppp.postExposure) + " contrast=" + F(ppp.contrast) + " saturation=" + F(ppp.saturation) + " bloom=" + F(ppp.bloomIntensity) + "@" + F(ppp.bloomThreshold) + " vignette=" + F(ppp.vignetteIntensity) + " wbTemp=" + F(ppp.whiteBalanceTemperature));

            // ---- lights
            L("");
            L("=== LIGHTS ===");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                L("LIGHT " + GetPath(l.transform) + " active=" + l.gameObject.activeInHierarchy + " enabled=" + l.enabled + " type=" + l.type + " color=" + C(l.color) + " intensity=" + F(l.intensity) + " range=" + F(l.range) + " shadows=" + l.shadows + " pos=" + V(l.transform.position) + " euler=" + V(l.transform.eulerAngles));
            }

            // ---- renderers (scene objects only)
            L("");
            L("=== RENDERERS (scene, incl. inactive) ===");
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is SkinnedMeshRenderer && !r.name.StartsWith("Mesh_0")) { }
                    string path = GetPath(r.transform);
                    if (path.Contains("Elf_Armature/") || path.Contains("Cat_Armature/")) continue;
                    Bounds b = r.bounds;
                    var mats = r.sharedMaterials;
                    string matInfo = "";
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) { matInfo += " [NULL]"; continue; }
                        Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                        float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                        float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f;
                        bool em = m.IsKeywordEnabled("_EMISSION");
                        matInfo += " " + m.name + "{base=" + C(col) + ",m=" + F(metal) + ",s=" + F(smooth) + (em ? ",em=" + C(m.GetColor("_EmissionColor")) : "") + ",tex=" + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "-") + "}";
                    }
                    L("REND " + path + " | active=" + r.gameObject.activeInHierarchy + " en=" + r.enabled + " | pos=" + V(r.transform.position) + " euler=" + V(r.transform.eulerAngles) + " scale=" + V(r.transform.lossyScale) + " | bCenter=" + V(b.center) + " bSize=" + V(b.size) + " |" + matInfo);
                }
            }

            // ---- non-renderer interesting transforms
            L("");
            L("=== MARKERS / GAMEPLAY TRANSFORMS ===");
            foreach (var n in new[] { "Entry", "WrapPoint", "Exit", "BeltSurface", "ConveyorSystem", "WrappingMachine", "WrappingLineManager", "Elf", "CatCompanion", "Phase07PlayBounds", "MainCamera" })
            {
                var go = GameObject.Find(n);
                if (go == null) { L("MARK " + n + " MISSING"); continue; }
                L("MARK " + GetPath(go.transform) + " pos=" + V(go.transform.position) + " euler=" + V(go.transform.eulerAngles) + " scale=" + V(go.transform.lossyScale) + " active=" + go.activeInHierarchy + " comps=" + string.Join(",", go.GetComponents<Component>().Select(c => c == null ? "NULL" : c.GetType().Name)));
            }
            var gs = GameObject.Find("GiftStorage");
            if (gs != null)
            {
                foreach (Transform c in gs.transform) L("SLOT " + c.name + " pos=" + V(c.position) + " euler=" + V(c.eulerAngles));
            }
            var pp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gift.prefab");
            if (pp != null)
            {
                L("");
                L("=== GIFT PREFAB ===");
                foreach (var t in pp.GetComponentsInChildren<Transform>(true))
                {
                    var r = t.GetComponent<Renderer>();
                    Bounds b = r != null ? r.bounds : new Bounds();
                    var lp = t.localPosition; var le = t.localEulerAngles; var ls = t.localScale;
                    string mats = r != null ? string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name + "{base=" + C(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white) + "}" : "NULL")) : "";
                    L("PREFAB " + GetPath(t, pp.transform) + " active=" + t.gameObject.activeSelf + " localPos=" + V(lp) + " localEuler=" + V(le) + " localScale=" + V(ls) + (r != null ? " lBoundsSize=" + V(b.size) : "") + (mats.Length > 0 ? " mats=" + mats : ""));
                }
            }

            // ---- camera projections
            if (cam != null)
            {
                L("");
                L("=== VIEWPORT PROJECTIONS (MainCamera, 16:9) ===");
                var pts = new List<(string, Vector3)>();
                foreach (var n in new[] { "Entry", "WrapPoint", "Exit", "Elf", "CatCompanion", "StorageRack" })
                {
                    var go = GameObject.Find(n);
                    if (go != null) pts.Add((n, go.transform.position));
                }
                for (int i = 0; i < 4; i++) { var go = GameObject.Find("GiftStorage/Slot_" + i); if (go != null) pts.Add(("Slot_" + i, go.transform.position)); }
                var beltGo = GameObject.Find("BeltSurface");
                if (beltGo != null) { var br = beltGo.GetComponent<Renderer>(); if (br != null) { pts.Add(("BeltCenter", br.bounds.center)); pts.Add(("BeltMinX", new Vector3(br.bounds.min.x, br.bounds.center.y, br.bounds.center.z))); pts.Add(("BeltMaxX", new Vector3(br.bounds.max.x, br.bounds.center.y, br.bounds.center.z))); pts.Add(("BeltFrontTop", new Vector3(br.bounds.center.x, br.bounds.max.y, br.bounds.min.z))); } }
                // machine bounds
                Bounds mb = new Bounds(); bool mfirst = true; int mn = 0;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!r.name.StartsWith("part_")) continue;
                    if (Mathf.Abs(r.transform.position.x - 0.62f) > 1.7f || Mathf.Abs(r.transform.position.z + 4.05f) > 1.7f) continue;
                    mn++;
                    if (mfirst) { mb = r.bounds; mfirst = false; } else mb.Encapsulate(r.bounds);
                }
                L("MachineStation parts=" + mn + " center=" + V(mb.center) + " size=" + V(mb.size) + " min=" + V(mb.min) + " max=" + V(mb.max));
                pts.Add(("MachineCenter", mb.center)); pts.Add(("MachineTop", new Vector3(mb.center.x, mb.max.y, mb.center.z))); pts.Add(("MachineMinZ", new Vector3(mb.center.x, mb.center.y, mb.min.z))); pts.Add(("MachineMaxZ", new Vector3(mb.center.x, mb.center.y, mb.max.z)));
                foreach (var n in new[] { "ChristmasWorkshop/TreePart_0", "ChristmasWorkshop/TreePart_1", "ChristmasWorkshop/TreePart_2", "ChristmasWorkshop/TreeTopper", "ChristmasWorkshop/TreeTrunk", "ChristmasWorkshop/Window_Frame", "ChristmasWorkshop/Wall_Back", "ChristmasWorkshop/Wall_Left", "ChristmasWorkshop/Wall_Right", "ChristmasWorkshop/Wall_Front_Left", "ChristmasWorkshop/Wall_Front_Right", "ChristmasWorkshop/WorkTable", "ChristmasWorkshop/Wreath", "ChristmasWorkshop/GiftShelf_Unit", "ChristmasWorkshop/SupplyShelf", "Phase08_RoomBackdrop/Backdrop_Back", "WorkTable" })
                {
                    var go = GameObject.Find(n);
                    if (go != null) { var rr = go.GetComponent<Renderer>(); pts.Add((n.Replace("ChristmasWorkshop/", "CW/"), rr != null ? rr.bounds.center : go.transform.position)); }
                }
                foreach (var (label, p) in pts)
                {
                    Vector3 vp = cam.WorldToViewportPoint(p);
                    L("VP " + label.PadRight(36) + " world=" + V(p) + " -> (" + F(vp.x) + "," + F(vp.y) + ",z=" + F(vp.z) + ")");
                }
            }

            // ---- scene object colliders summary (non-trigger, default layer)
            L("");
            L("=== SOLID COLLIDERS (non-trigger, layer != 2) ===");
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (col.isTrigger) continue;
                if (col.gameObject.layer == 2) continue;
                if (col is CharacterController) { L("CC " + GetPath(col.transform) + " pos=" + V(col.transform.position) + " layer=" + col.gameObject.layer); continue; }
                if (col is BoxCollider bc) L("BOX " + GetPath(col.transform) + " pos=" + V(col.transform.position) + " scale=" + V(col.transform.lossyScale) + " size=" + V(bc.size) + " layer=" + col.gameObject.layer);
                else if (col is MeshCollider) L("MESH " + GetPath(col.transform) + " pos=" + V(col.transform.position) + " layer=" + col.gameObject.layer + " bounds=" + V(col.bounds.size));
                else if (col is CapsuleCollider) L("CAPS " + GetPath(col.transform) + " pos=" + V(col.transform.position));
                else if (col is SphereCollider) L("SPHERE " + GetPath(col.transform) + " pos=" + V(col.transform.position));
            }

            // ---- all root objects
            L("");
            L("=== ROOT OBJECTS ===");
            foreach (var root in roots) L("ROOT " + root.name + " active=" + root.activeInHierarchy + " children=" + root.transform.childCount);

            File.WriteAllText(Path.Combine(ReportsDir, "p09_visual_audit.txt"), sb.ToString());
            L("AUDIT_WRITTEN " + Path.Combine(ReportsDir, "p09_visual_audit.txt"));
        }

        private static string GetPath(Transform t, Transform stop = null)
        {
            var parts = new List<string>();
            Transform cur = t;
            while (cur != null && cur != stop)
            {
                parts.Add(cur.name);
                cur = cur.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
