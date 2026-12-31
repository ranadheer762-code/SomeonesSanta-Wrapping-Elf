using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase07;

namespace Phase08.EditorTools
{
    /// <summary>
    /// Phase 08 D7-D10 critical visual defect corrections.
    /// Idempotent: applies the visual corrections to the Phase 08 scene and the shared
    /// material assets. Run after Phase07Builder.BuildAll() (ApplySceneParity) so a scene
    /// re-parity keeps the fixes. Only edits assets inside the Phase 08 working copy.
    ///   D7  Elf mesh/skeleton alignment + player spawn on the camera side of the belt.
    ///   D8  Disable the stray sideways/floating workshop-FBX cat; place the animated
    ///       CatCompanion cat on the visible workshop floor.
    ///   D9  (runtime fix in GiftVisuals.cs): URP Lit marker material instead of the
    ///       built-in Standard default material.
    ///   D10 Workshop enclosure, lighting/ambient/post balance, material readability and
    ///       bringing the imported Meshy wrapping machine to the wrapping station.
    /// </summary>
    public static class Phase08VisualFixApplier
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private const string MatDir = "Assets/Materials/Phase07";
        public const float ElfArmatureLift = 0.95f;           // local Y (world +0.855 m at Elf scale 0.9)
        public const float CatArmatureLift = 0.74f;           // local Y (world +0.266 m at CatModel scale 0.36)
        public static readonly Vector3 ElfSpawn = new Vector3(2.2f, 0f, -1.9f);
        public static readonly Vector3 CatSpawn = new Vector3(-0.9f, 0f, -2.05f);
        public const float CatYaw = 35f;
        public static readonly Vector3 MachineBottom = new Vector3(0.62f, 0f, -4.05f);
        public const float MachineScale = 3.6f;
        public const string BackdropRootName = "Phase08_RoomBackdrop";

        private static readonly StringBuilder log = new StringBuilder();
        private static void L(string msg) { log.AppendLine(msg); Debug.Log("[Phase08VisualFix] " + msg); }

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string StageRoot => Path.GetFullPath(Path.Combine(ProjectRoot, "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");

        public static void Apply()
        {
            log.Clear();
            try
            {
                Directory.CreateDirectory(ReportsDir);
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                D9_VerifyGiftPrefabAndSceneMaterials();
                D10_ConfigureMaterials();
                D10_ConfigureLighting();
                D10_ConfigureCameraAndPost();
                D10_ConfigureBackdrop(scene);
                D10_ConfigureStorageRack();
                D10_BringWrappingMachineToStation();
                D8_FixCat();
                D7_FixElf();
                GroundFloatingDecor();

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                L("Scene saved=" + saved);
                L("PHASE08_VISUAL_FIX_APPLIED");
            }
            catch (System.Exception ex)
            {
                L("PHASE08_VISUAL_FIX_FAILED: " + ex);
                File.WriteAllText(Path.Combine(ReportsDir, "PHASE_08_VISUAL_FIX_APPLIER_LOG.txt"), log.ToString());
                throw;
            }
            File.WriteAllText(Path.Combine(ReportsDir, "PHASE_08_VISUAL_FIX_APPLIER_LOG.txt"), log.ToString());
        }

        // ------------------------------------------------------------------ D9
        private static void D9_VerifyGiftPrefabAndSceneMaterials()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gift.prefab");
            if (prefab != null)
            {
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        L("D9 gift prefab " + r.name + " -> " + (m != null ? m.name + " [" + m.shader.name + "]" : "NULL"));
            }
            // Make sure every project material asset stays on URP.
            int total = 0, bad = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null) continue;
                total++;
                if (mat.shader == null || !mat.shader.name.StartsWith("Universal Render Pipeline"))
                {
                    bad++;
                    L("D9 WARNING non-URP material asset: " + mat.name + " -> " + (mat.shader != null ? mat.shader.name : "null"));
                }
            }
            L($"D9 material assets checked={total} nonURP={bad}");
        }

        // ------------------------------------------------------------------ D10 materials
        private static void D10_ConfigureMaterials()
        {
            // Shared Phase 07 flat-colour materials: lift albedo so surfaces read under the
            // tonemapped exposure instead of crushing to black. Saturation/story preserved.
            SetMat(MatDir + "/Phase07_Mat_Wall_Wood.mat", new Color(0.72f, 0.50f, 0.32f));
            SetMat(MatDir + "/Phase07_Mat_Wall_Dark.mat", new Color(0.46f, 0.29f, 0.18f));
            SetMat(MatDir + "/Phase07_Mat_Floor_Wood.mat", new Color(0.60f, 0.41f, 0.25f));
            SetMat(MatDir + "/Phase07_Mat_Ceiling.mat", new Color(0.92f, 0.87f, 0.78f));
            SetMat(MatDir + "/Phase07_Mat_WindowFrame.mat", new Color(0.48f, 0.31f, 0.19f));
            SetMat(MatDir + "/Phase07_Mat_Garland.mat", new Color(0.14f, 0.48f, 0.23f));
            SetMat(MatDir + "/Phase07_Mat_Tree.mat", new Color(0.12f, 0.42f, 0.21f));
            SetMat(MatDir + "/Phase07_Mat_Wreath.mat", new Color(0.13f, 0.45f, 0.21f));
            SetMat(MatDir + "/Phase07_Mat_GiftStorage_0.mat", new Color(0.80f, 0.14f, 0.15f));
            SetMat(MatDir + "/Phase07_Mat_GiftStorage_1.mat", new Color(0.14f, 0.50f, 0.26f));

            // Conveyor belt: distinct cool slate vs. the warm wooden room.
            SetMat("Assets/Materials/Belt.mat", new Color(0.24f, 0.27f, 0.34f), 0.15f, 0.55f);
            // Rollers are painted steel: keep metallic low so they read without reflection probes.
            SetMat("Assets/Materials/Roller.mat", new Color(0.72f, 0.74f, 0.78f), 0.25f, 0.45f);
            // Wrapping arm: brighter festive red.
            SetMat("Assets/Materials/Arm.mat", new Color(0.90f, 0.16f, 0.12f), 0.15f, 0.45f);
            L("D10 material albedos tuned (room wood, ceiling, belt, rollers, arm)");
        }

        private static void SetMat(string path, Color? baseColor = null, float? metallic = null, float? smoothness = null)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { L("WARN material missing " + path); return; }
            if (baseColor.HasValue)
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor.Value);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor.Value);
                L("MAT " + mat.name + " base=" + baseColor.Value);
            }
            if (metallic.HasValue && mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic.Value);
            if (smoothness.HasValue && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness.Value);
            EditorUtility.SetDirty(mat);
        }

        // ------------------------------------------------------------------ D10 lighting
        private static void D10_ConfigureLighting()
        {
            // Keep exactly the four designed lights (Phase 07 test asserts <=4 active lights,
            // intensity in 0.2..4.0, directional key with soft shadows).
            var keyGo = GameObject.Find("DirectionalLight");
            if (keyGo != null)
            {
                // Shine from the camera/front side DOWN and toward the back wall so the back
                // wall and floor are lit (the old Euler 48,325 back-lit the back wall).
                keyGo.transform.rotation = Quaternion.Euler(52f, 160f, 0f);
                var l = keyGo.GetComponent<Light>();
                if (l != null) { l.color = new Color(1.00f, 0.90f, 0.78f); l.intensity = 1.35f; l.shadows = LightShadows.Soft; }
            }
            SetPoint("InteriorLight_A", new Vector3(-2.0f, 3.10f, -3.2f), new Color(1.00f, 0.82f, 0.60f), 3.2f, 11f);
            SetPoint("InteriorLight_B", new Vector3(4.2f, 3.10f, -2.1f), new Color(1.00f, 0.80f, 0.58f), 2.8f, 10f);
            SetPoint("Phase07_WindowFill", new Vector3(-2.8f, 2.8f, 3.6f), new Color(0.72f, 0.82f, 1.00f), 1.6f, 11f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.53f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.41f, 0.35f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.25f, 0.19f);
            RenderSettings.ambientIntensity = 1.1f;
            RenderSettings.reflectionIntensity = 0.5f;
            RenderSettings.fog = false;
            L("D10 lighting: directional Euler(52,160,0) i=1.35 soft; A=3.2/11; B=2.8/10; fill=1.6/11; ambient trilight raised");
        }

        private static void SetPoint(string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = GameObject.Find(name);
            if (go == null) { L("WARN light missing " + name); return; }
            go.transform.position = pos;
            var l = go.GetComponent<Light>();
            if (l == null) return;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ D10 camera / post
        private static void D10_ConfigureCameraAndPost()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.07f, 0.055f, 0.05f, 1f);
                var rig = cam.GetComponent<WorkshopCameraRig>();
                if (rig != null)
                {
                    rig.playSamples = new[]
                    {
                        ElfSpawn,                          // start (camera side of the conveyor)
                        new Vector3(-2.25f, 0f, -5.0f),    // far-left corner
                        new Vector3(3.4f, 0f, -5.0f),      // far-right
                        new Vector3(-2.25f, 0f, -1.75f),   // near-left
                        new Vector3(5.1f, 0f, -1.75f),     // storage rack approach
                        new Vector3(0.6f, 0f, -2.6f),      // wrapping station
                        new Vector3(-2.2f, 0f, -3.2f),     // conveyor entry
                        new Vector3(4.8f, 0f, -1.85f)      // rack slots
                    };
                    EditorUtility.SetDirty(rig);
                }
            }

            var pp = Object.FindAnyObjectByType<Phase07PostProcessing>(FindObjectsInactive.Include);
            if (pp != null)
            {
                pp.postExposure = 0.30f;
                pp.contrast = 5f;
                pp.saturation = 12f;
                pp.bloomThreshold = 1.10f;
                pp.bloomIntensity = 0.22f;
                pp.bloomScatter = 0.55f;
                pp.vignetteIntensity = 0.10f;
                pp.whiteBalanceTemperature = 6f;
                EditorUtility.SetDirty(pp);
                L("D10 post: exposure +0.30, contrast 5, saturation 12, bloom 0.22/1.10, vignette 0.10, temp 6");
            }
            else L("WARN Phase07PostProcessing missing");
        }

        // ------------------------------------------------------------------ D10 backdrop
        private static void D10_ConfigureBackdrop(UnityEngine.SceneManagement.Scene scene)
        {
            // The imported workshop walls are only 6 x 2 m panels; the camera saw black void
            // around/above them. Add a full 12.4 x 4.2 m warm wooden shell just behind them.
            var existing = GameObject.Find(BackdropRootName);
            if (existing != null) Object.DestroyImmediate(existing);

            var wall = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Wall_Wood.mat");
            var root = new GameObject(BackdropRootName);
            root.layer = 2;
            AddPanel(root.transform, "Back", new Vector3(0f, 2.0f, -6.12f), new Vector3(12.4f, 4.2f, 0.12f), wall);
            AddPanel(root.transform, "Front", new Vector3(0f, 2.0f, 6.12f), new Vector3(12.4f, 4.2f, 0.12f), wall);
            AddPanel(root.transform, "Left", new Vector3(6.12f, 2.0f, 0f), new Vector3(0.12f, 4.2f, 12.4f), wall);
            AddPanel(root.transform, "Right", new Vector3(-6.12f, 2.0f, 0f), new Vector3(0.12f, 4.2f, 12.4f), wall);
            L("D10 backdrop shell added (12.4 x 4.2 m warm wood walls at x/z +-6.12, no colliders)");
        }

        private static void AddPanel(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Backdrop_" + name;
            go.layer = 2;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ D10 rack
        private static void D10_ConfigureStorageRack()
        {
            var rack = GameObject.Find("StorageRack");
            if (rack == null) { L("WARN StorageRack missing"); return; }
            var r = rack.GetComponent<Renderer>();
            var wood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Floor_Wood.mat");
            if (r != null && wood != null)
            {
                r.sharedMaterial = wood;
                L("D10 StorageRack now uses " + wood.name + " (was dark Belt material)");
            }
        }

        // ------------------------------------------------------------------ D10 machine
        private static void D10_BringWrappingMachineToStation()
        {
            var cw = GameObject.Find("ChristmasWorkshop");
            if (cw == null) { L("WARN ChristmasWorkshop missing"); return; }
            var parts = new List<Transform>();
            Bounds b = new Bounds();
            bool first = true;
            foreach (Transform child in cw.transform)
            {
                if (!child.name.StartsWith("part_", System.StringComparison.Ordinal)) continue;
                Vector3 p = child.position;
                if (System.Math.Abs(p.x - 4.0f) > 0.75f || System.Math.Abs(p.z + 1.0f) > 0.75f) continue;
                var r = child.GetComponent<Renderer>();
                if (r == null) continue;
                parts.Add(child);
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            if (parts.Count == 0)
            {
                L("D10 machine parts already at station (no parts found at the old display spot)");
                // Still validate the current group near the station for the report.
                DumpMachineNearStation(cw);
                return;
            }

            Vector3 pivot = new Vector3(b.center.x, b.min.y, b.center.z);
            L($"D10 machine parts found={parts.Count} pivot={pivot:F3} size={b.size:F3}");
            float S = MachineScale;
            Vector3 targetBottom = MachineBottom;
            foreach (var t in parts)
            {
                Vector3 p = t.position;
                Vector3 np = targetBottom + (p - pivot) * S;
                t.localScale = t.localScale * S;
                t.position = np;
                EditorUtility.SetDirty(t);
            }
            Physics.SyncTransforms();
            DumpMachineNearStation(cw);
            L("D10 wrapping machine moved/rescaled to station bottom=" + targetBottom + " scale=" + S);
        }

        private static void DumpMachineNearStation(GameObject cw)
        {
            Bounds b = new Bounds(); bool first = true; int n = 0;
            foreach (Transform child in cw.transform)
            {
                if (!child.name.StartsWith("part_", System.StringComparison.Ordinal)) continue;
                Vector3 p = child.position;
                if (System.Math.Abs(p.x - MachineBottom.x) > 1.6f || System.Math.Abs(p.z - MachineBottom.z) > 1.6f) continue;
                var r = child.GetComponent<Renderer>();
                if (r == null) continue;
                n++;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            L($"D10 station machine bounds n={n} center={b.center:F3} size={b.size:F3} minY={b.min.y:F3} maxY={b.max.y:F3}");
        }

        // ------------------------------------------------------------------ D8 cat
        private static void D8_FixCat()
        {
            // The workshop FBX contains a stray duplicate cat preview (static, lying sideways,
            // floating 0.4-2.4 m above the floor, 2 m tall). The real animated cat is the
            // CatCompanion/CatModel prefab instance. Disable the stray imported copy.
            int disabled = 0;
            var cwRoot = GameObject.Find("ChristmasWorkshop");
            foreach (Transform t in cwRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t.parent == null || t.parent.name != "ChristmasWorkshop") continue;
                if (t.name != "Mesh_0.001" && t.name != "Cat_Armature") continue;
                if (t.name == "Mesh_0.001")
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null) L("D8 stray workshop cat renderer bounds c=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2"));
                }
                t.gameObject.SetActive(false);
                disabled++;
                L("D8 disabled stray workshop object " + t.name);
            }
            L("D8 stray imported cat objects disabled=" + disabled);

            var comp = Object.FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            if (comp != null)
            {
                comp.transform.position = CatSpawn;
                comp.transform.rotation = Quaternion.Euler(0f, CatYaw, 0f);
                EditorUtility.SetDirty(comp);
                var root = comp.catRoot;
                if (root != null)
                {
                    // Rig root correction: the imported cat mesh is bound 0.266 m (0.74 local at
                    // scale 0.36) below its armature root, so the skinned cat rendered half under
                    // the floor. The animation clips bind Cat_Armature/Root and never touch
                    // Cat_Armature itself, so lifting the armature root grounds the whole cat
                    // and keeps all four animation states working.
                    var arm = root.transform.Find("Cat_Armature");
                    if (arm != null)
                    {
                        arm.localPosition = new Vector3(0f, CatArmatureLift, 0f);
                        arm.localRotation = Quaternion.Euler(270f, 0f, 0f);
                        EditorUtility.SetDirty(arm);
                        L("D8 Cat_Armature lifted localPos=" + arm.localPosition + " localEuler=" + arm.localEulerAngles + " (world lift " + (CatArmatureLift * root.transform.localScale.y).ToString("F3") + " m)");
                    }
                    else L("WARN CatModel/Cat_Armature missing");
                }
                L("D8 CatCompanion placed at " + CatSpawn + " yaw=" + CatYaw + "; catRoot=" + (root != null ? root.name + " localPos=" + root.transform.localPosition + " scale=" + root.transform.localScale : "null"));
            }
            else L("WARN CatCompanion missing");
        }

        // ------------------------------------------------------------------ decor
        private static void GroundFloatingDecor()
        {
            // The imported gift-box miniature near the conveyor entry floated 0.37 m in mid-air
            // and could be mistaken for a gameplay gift. Rest it on the workshop floor.
            var decor = GameObject.Find("ChristmasWorkshop/part_1.004");
            if (decor != null)
            {
                var r = decor.GetComponent<Renderer>();
                if (r != null && r.bounds.min.y > 0.05f)
                {
                    Vector3 p = decor.transform.position;
                    float drop = r.bounds.min.y;
                    decor.transform.position = new Vector3(p.x, p.y - drop, p.z);
                    EditorUtility.SetDirty(decor);
                    L("D10 grounded floating imported gift decor part_1.004 by -" + drop.ToString("F3") + " m");
                }
            }
        }

        // ------------------------------------------------------------------ D7 elf
        private static void D7_FixElf()
        {
            var elf = GameObject.Find("Elf");
            if (elf == null) { L("ERROR Elf missing"); return; }
            // Rig root correction: the imported elf mesh is bound 0.855 m (0.95 local at Elf
            // scale 0.9) below its armature root, so the skinned body rendered half under the
            // floor (only the head cleared the belt). The animation clips bind Elf_Armature/Root
            // and never animate Elf_Armature itself, so lifting the armature root grounds the
            // whole rendered body and keeps all animation states working. (Moving the
            // SkinnedMeshRenderer object has no effect: skinned vertices follow the bones.)
            var mesh = elf.transform.Find("Mesh_0");
            if (mesh != null) mesh.localPosition = Vector3.zero;
            var armature = elf.transform.Find("Elf_Armature");
            if (armature != null)
            {
                armature.localPosition = new Vector3(0f, ElfArmatureLift, 0f);
                EditorUtility.SetDirty(armature);
                L("D7 Elf_Armature lifted localPos=" + armature.localPosition + " (world lift " + (ElfArmatureLift * elf.transform.localScale.y).ToString("F3") + " m)");
            }
            else L("ERROR Elf/Elf_Armature missing");

            // Player spawn on the camera side of the conveyor (z > -2.6) so the belt never
            // hides the elf. Keep the CharacterController on the workshop floor.
            elf.transform.position = ElfSpawn;
            elf.transform.rotation = Quaternion.identity;
            var cc = elf.GetComponent<CharacterController>();
            if (cc != null) L($"D7 elf spawn={ElfSpawn} CC height={cc.height} radius={cc.radius} center={cc.center} grounded={cc.isGrounded}");
            EditorUtility.SetDirty(elf);
            Physics.SyncTransforms();

            // Confirm the near-side play strip is clear for the CharacterController.
            int blocked = 0;
            for (float x = -2.0f; x <= 3.6f; x += 0.4f)
            {
                foreach (float z in new[] { -2.15f, -1.95f, -1.75f })
                {
                    var overlaps = Physics.OverlapSphere(new Vector3(x, 0.9f, z), 0.28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    var blocker = System.Array.Find(overlaps, c => c != null && !c.transform.IsChildOf(elf.transform));
                    if (blocker != null)
                    {
                        blocked++;
                        L($"D7 WARN near-strip collision near ({x:F1},{z:F2}) with {blocker.name}");
                    }
                }
            }
            L("D7 near-side play strip blocked samples=" + blocked);
            var hit = Physics.Raycast(new Vector3(ElfSpawn.x, 1.0f, ElfSpawn.z), Vector3.down, out RaycastHit fh, 4f);
            L("D7 floor under spawn=" + (hit ? fh.collider.name + " y=" + fh.point.y.ToString("F3") : "NONE"));
        }
    }
}
