using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Phase07;

namespace Phase07.EditorTools
{
    /// <summary>
    /// Phase 07 scene builder. Idempotent: applies UI/audio systems, meshy material repair,
    /// lighting/post-processing, camera framing, play-area colliders and build settings to
    /// the Phase 07 working copy only. The Phase 06 deliverable is never touched.
    /// </summary>
    public static class Phase07Builder
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private const string MatDir = "Assets/Materials/Phase07";
        private const string TexDir = "Assets/Textures/Phase07";
        private static readonly StringBuilder log = new StringBuilder();
        private static readonly Dictionary<string, Material> created = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> polishedMat = new Dictionary<string, Material>();

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string StageRoot => Path.GetFullPath(Path.Combine(ProjectRoot, "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");

        private static void L(string msg)
        {
            log.AppendLine(msg);
            Debug.Log("[Phase07Builder] " + msg);
        }

        [MenuItem("Phase07/Build Phase 07 Scene")]
        public static void BuildAll()
        {
            log.Clear();
            created.Clear();
            polishedMat.Clear();
            try
            {
                Directory.CreateDirectory(ReportsDir);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                L("Unity " + Application.unityVersion + " | colorSpace=" + PlayerSettings.colorSpace + " | pipeline=" + (GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "null"));
                L("Project=" + ProjectRoot);

                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                L("Opened scene " + ScenePath + " roots=" + scene.rootCount);

                EnsureFolders();
                ConfigureAnimationClips();
                ConfigureTextures();
                BuildMaterialsAndAssign();
                PolishNamedMaterials();
                FixRoomAndColliders();
                ConfigureLighting();
                ConfigureCamera();
                ConfigurePostProcessingVolume();
                ConfigureRenderPipeline();
                ConfigureCatCompanion();
                ConfigureGameSystems();
                ConfigureBuildAndPlayerSettings();

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                L("Scene saved=" + saved);

                // Post-save validation summary
                var rig = UnityEngine.Object.FindAnyObjectByType<WorkshopCameraRig>();
                if (rig != null)
                {
                    rig.ApplyFraming();
                    var issues = rig.ValidateFraming();
                    L("CAMERA COVERAGE\n" + rig.BuildCoverageReport());
                    L("CAMERA VALIDATION issues=" + issues.Count + (issues.Count > 0 ? "\n  " + string.Join("\n  ", issues) : ""));
                }
                var cat = UnityEngine.Object.FindAnyObjectByType<CatCompanion>();
                L("CAT COMPANION active=" + (cat != null && cat.gameObject.activeInHierarchy) + " catRoot=" + (cat != null && cat.catRoot != null ? cat.catRoot.name : "null") + " animator=" + (cat != null && cat.animator != null ? cat.animator.runtimeAnimatorController.name : "null"));
                var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Models/Animations" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(c => c != null && !c.name.StartsWith("__preview__")).ToList();
                foreach (var c in clips) L($"CLIP {c.name} len={c.length:F2} loop={c.isLooping}");
                L("BUILD SCENES: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path + (s.enabled ? "" : "(disabled)"))));
                L("PHASE07_BUILD_OK");
                File.WriteAllText(Path.Combine(ReportsDir, "PHASE_07_BUILDER_LOG.txt"), log.ToString());
            }
            catch (Exception ex)
            {
                L("PHASE07_BUILD_FAILED: " + ex);
                File.WriteAllText(Path.Combine(ReportsDir, "PHASE_07_BUILDER_LOG.txt"), log.ToString());
                throw;
            }
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials/Phase07")) AssetDatabase.CreateFolder("Assets/Materials", "Phase07");
        }

        // ------------------------------------------------------------- animation
        private static void ConfigureAnimationClips()
        {
            foreach (string dir in new[] { "Assets/Models/Animations" })
            {
                if (!Directory.Exists(Path.Combine(ProjectRoot, dir))) continue;
                foreach (string file in Directory.GetFiles(Path.Combine(ProjectRoot, dir), "*.fbx"))
                {
                    string rel = dir + "/" + Path.GetFileName(file);
                    var imp = AssetImporter.GetAtPath(rel) as ModelImporter;
                    if (imp == null) continue;
                    var clips = imp.defaultClipAnimations;
                    if (clips == null || clips.Length == 0) continue;
                    bool changed = false;
                    string baseName = Path.GetFileNameWithoutExtension(file);
                    foreach (var c in clips)
                    {
                        if (c.name.StartsWith("__preview__")) continue;
                        if (c.name != baseName) { c.name = baseName; changed = true; }
                        if (!c.loopTime) { c.loopTime = true; changed = true; }
                        if (!c.loopPose) { c.loopPose = true; changed = true; }
                    }
                    if (changed)
                    {
                        imp.clipAnimations = clips;
                        imp.SaveAndReimport();
                        L("Animation loop enabled: " + rel);
                    }
                }
            }
        }

        // -------------------------------------------------------------- textures
        private static void ConfigureTextures()
        {
            string abs = Path.Combine(ProjectRoot, TexDir);
            if (!Directory.Exists(abs)) return;
            foreach (string file in Directory.GetFiles(abs))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                string rel = TexDir + "/" + Path.GetFileName(file);
                var imp = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 1024;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            L("Textures configured in " + TexDir);
        }

        // ------------------------------------------------------------- materials
        private static Texture2D Tex(string fileNoExt)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + fileNoExt + ".png");
            if (t == null) t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + fileNoExt + ".jpg");
            return t;
        }

        private static Material MakeLit(string name, Texture2D baseMap, Color color, float metallic, float smoothness, Color? emission = null, float emissionIntensity = 0f)
        {
            string path = MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            if (baseMap != null)
            {
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            if (emission.HasValue && emissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value * emissionIntensity);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            created[name] = mat;
            return mat;
        }

        private static Material GetBuilt(string name) => created.TryGetValue(name, out var m) ? m : null;

        private static void BuildMaterialsAndAssign()
        {
            // --- Character / creature textures restored from the project's own Meshy GLBs
            var elfMat = MakeLit("Phase07_Elf", Tex("elf_basecolor"), Color.white, 0f, 0.30f);
            var catMat = MakeLit("Phase07_Cat", Tex("cat_basecolor"), Color.white, 0f, 0.32f);

            Assign("Elf/Mesh_0", elfMat);
            Assign("ChristmasWorkshop/Mesh_0", elfMat);
            Assign("ChristmasWorkshop/Mesh_0.001", catMat);
            L("Assigned restored character textures (Elf/Cat)");

            // --- Imported prop groups (FBX lost their original textures and colours)
            var cw = GameObject.Find("ChristmasWorkshop");
            if (cw == null) { L("WARNING: ChristmasWorkshop not found"); return; }

            var propOriginals = new Dictionary<string, Dictionary<int, Material>>();
            var propSlots = new Dictionary<Renderer, string>();

            foreach (Transform child in cw.transform)
            {
                if (!child.name.StartsWith("part_", StringComparison.Ordinal)) continue;
                var rend = child.GetComponent<Renderer>();
                if (rend == null) continue;
                Vector2 p = new Vector2(child.position.x, child.position.z);
                string kind = null;
                if (Vector2.Distance(p, new Vector2(4.0f, -1.0f)) < 0.75f) kind = "wm";
                else if (Vector2.Distance(p, new Vector2(3.0f, -4.0f)) < 0.75f) kind = "cactus";
                else if (Vector2.Distance(p, new Vector2(-1.0f, 2.0f)) < 0.75f) kind = "gift";
                if (kind == null) continue;
                propSlots[rend] = kind;
                if (!propOriginals.TryGetValue(kind, out var dict)) { dict = new Dictionary<int, Material>(); propOriginals[kind] = dict; }
                foreach (var m in rend.sharedMaterials)
                {
                    if (m == null) continue;
                    int idx = MaterialIndex(m.name);
                    if (idx > 0 && !dict.ContainsKey(idx)) dict[idx] = m;
                }
            }

            // Scalar colours recovered from the original embedded material properties
            // (the textures came from the GLBs; these flat-colour materials had no texture).
            var wmColors = new Dictionary<int, Color>
            {
                { 5, new Color(0.42f, 0.98f, 0.54f) }, { 6, new Color(0.42f, 0.65f, 0.91f) },
                { 7, new Color(0.95f, 0.87f, 0.41f) }, { 8, new Color(0.91f, 0.41f, 0.38f) },
            };
            var cactusColors = new Dictionary<int, Color>
            {
                { 2, new Color(0.74f, 0.55f, 0.22f) }, { 3, new Color(0.66f, 0.51f, 0.27f) }, { 4, new Color(0.07f, 0.07f, 0.07f) },
                { 5, new Color(0.97f, 0.97f, 0.96f) }, { 6, new Color(0.17f, 0.23f, 0.20f) }, { 7, new Color(0.24f, 0.42f, 0.11f) },
                { 8, new Color(0.37f, 0.07f, 0.09f) }, { 9, new Color(0.93f, 0.50f, 0.53f) }, { 10, new Color(0.55f, 0.63f, 0.29f) },
                { 11, new Color(0.66f, 0.61f, 0.36f) }, { 12, new Color(0.78f, 0.59f, 0.43f) }, { 13, new Color(0.95f, 0.93f, 0.89f) },
                { 14, new Color(0.70f, 0.07f, 0.11f) }, { 15, new Color(0.97f, 0.96f, 0.95f) }, { 16, new Color(0.74f, 0.06f, 0.10f) },
            };

            // Wrapping machine (18 parts, 12 materials from wrapping_machine_optimised.glb)
            for (int i = 1; i <= 12; i++)
            {
                Texture2D tex = null;
                if (i == 1 || i == 2 || i == 3 || i == 4 || i == 9 || i == 10 || i == 11 || i == 12)
                    tex = Tex("wrapping_machine_material_" + i);
                Color color = Color.white;
                float smooth = 0.34f, metal = 0.05f;
                if (tex == null)
                {
                    color = wmColors.TryGetValue(i, out var c) ? c : Color.white;
                    metal = 0f;
                }
                MakeLit("Phase07_WrappingMachine_Mat" + i, tex, color, metal, smooth);
            }

            // Christmas cactus (16 parts/materials; material_1 has its original texture)
            for (int i = 1; i <= 16; i++)
            {
                Texture2D tex = i == 1 ? Tex("cactus_material_1") : null;
                Color color = tex == null ? (cactusColors.TryGetValue(i, out var cc) ? cc : new Color(0.55f, 0.42f, 0.25f)) : Color.white;
                MakeLit("Phase07_Cactus_Mat" + i, tex, color, 0f, 0.34f);
            }

            // Gift box (3 materials; material_1 has its original texture)
            for (int i = 1; i <= 3; i++)
            {
                Texture2D tex = i == 1 ? Tex("gift_box_material_1") : null;
                Color color = Color.white;
                float metal = 0f;
                if (tex == null)
                {
                    if (i == 2) color = new Color(0.12f, 0.42f, 0.22f);
                    else { color = new Color(0.92f, 0.70f, 0.28f); metal = 0.15f; }
                }
                MakeLit("Phase07_Gift_Mat" + i, tex, color, metal, 0.36f);
            }            var giftMat1 = GetBuilt("Phase07_Gift_Mat1");

            int replacedSlots = 0;
            foreach (var kvp in propSlots)
            {
                Renderer rend = kvp.Key;
                string kind = kvp.Value;
                var orig = rend.sharedMaterials;
                var next = new Material[orig.Length];
                for (int s = 0; s < orig.Length; s++)
                {
                    if (orig[s] == null) { next[s] = null; continue; }
                    int idx = MaterialIndex(orig[s].name);
                    if (kind == "wm") next[s] = GetBuilt("Phase07_WrappingMachine_Mat" + idx) ?? orig[s];
                    else if (kind == "cactus") next[s] = GetBuilt("Phase07_Cactus_Mat" + idx) ?? orig[s];
                    else next[s] = GetBuilt("Phase07_Gift_Mat" + idx) ?? orig[s];
                    replacedSlots++;
                }
                rend.sharedMaterials = next;
            }

            // Two stray gift-box parts with unique material suffixes
            foreach (string nm in new[] { "part_1.002", "part_1.004" })
            {
                var t = cw.transform.Find(nm);
                if (t == null) continue;
                var rend = t.GetComponent<Renderer>();
                if (rend == null) continue;
                var orig = rend.sharedMaterials;
                var next = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++) next[i] = orig[i] != null && orig[i].name.StartsWith("material_1") ? giftMat1 : orig[i];
                rend.sharedMaterials = next;
            }
            L("Re-authored wrapping machine, Christmas cactus and gift box materials; slots replaced=" + replacedSlots);
        }

        private static int MaterialIndex(string matName)
        {
            if (string.IsNullOrEmpty(matName)) return -1;
            string s = matName;
            int dot = s.IndexOf('.');
            if (dot > 0) s = s.Substring(0, dot);
            if (!s.StartsWith("material_", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("Material_", StringComparison.OrdinalIgnoreCase)) return -1;
            int us = s.IndexOf('_');
            if (int.TryParse(s.Substring(us + 1), out int idx)) return idx;
            return -1;
        }

        private static Color OrigColor(Material m)
        {
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        private static float OrigSmooth(Material m) => m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.3f;
        private static float OrigMetal(Material m) => m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;

        private static void PolishNamedMaterials()
        {
            // Named Mat_* materials in the workshop FBX are re-authored as Phase 07 assets.
            var tints = new Dictionary<string, Color>
            {
                { "Mat_Wall_Wood", new Color(0.60f, 0.40f, 0.25f) },
                { "Mat_Wall_Dark", new Color(0.35f, 0.21f, 0.12f) },
                { "Mat_Floor_Wood", new Color(0.50f, 0.32f, 0.19f) },
                { "Mat_Ceiling", new Color(0.84f, 0.78f, 0.68f) },
                { "Mat_Red", new Color(0.72f, 0.08f, 0.11f) },
                { "Mat_Green", new Color(0.08f, 0.40f, 0.20f) },
                { "Mat_Tree", new Color(0.08f, 0.34f, 0.17f) },
                { "Mat_Garland", new Color(0.11f, 0.40f, 0.19f) },
                { "Mat_Wreath", new Color(0.09f, 0.36f, 0.17f) },
                { "Mat_Bow", new Color(0.72f, 0.08f, 0.11f) },
                { "Mat_Stocking", new Color(0.72f, 0.10f, 0.12f) },
                { "Mat_Gold", new Color(0.88f, 0.62f, 0.20f) },
                { "Mat_Star", new Color(1.00f, 0.82f, 0.32f) },
                { "Mat_GiftStorage_0", new Color(0.72f, 0.10f, 0.12f) },
                { "Mat_GiftStorage_1", new Color(0.10f, 0.42f, 0.22f) },
                { "Mat_GiftStorage_2", new Color(0.88f, 0.62f, 0.20f) },
                { "Mat_GiftStorage_3", new Color(0.72f, 0.10f, 0.12f) },
                { "Mat_GiftStorage_4", new Color(0.10f, 0.42f, 0.22f) },
                { "Mat_CandyCane", new Color(0.98f, 0.96f, 0.92f) },
                { "Mat_Glass", new Color(0.55f, 0.72f, 0.92f) },
                { "Mat_WindowFrame", new Color(0.35f, 0.21f, 0.12f) },
                { "Mat_Snow", new Color(0.86f, 0.92f, 1.00f) },
                { "Mat_FairyLight", new Color(1.00f, 0.86f, 0.45f) },
                { "Mat_WorkLight", new Color(1.00f, 0.94f, 0.82f) },
            };
            var emissive = new Dictionary<string, (Color color, float intensity)>
            {
                { "Mat_FairyLight", (new Color(1f, 0.78f, 0.32f), 2.4f) },
                { "Mat_WorkLight", (new Color(1f, 0.88f, 0.65f), 2.0f) },
                { "Mat_Star", (new Color(1f, 0.72f, 0.22f), 1.7f) },
            };
            var smoothOverrides = new Dictionary<string, float>
            {
                { "Mat_Wall_Wood", 0.22f }, { "Mat_Wall_Dark", 0.20f }, { "Mat_Floor_Wood", 0.28f }, { "Mat_Ceiling", 0.10f },
                { "Mat_Red", 0.34f }, { "Mat_Green", 0.34f }, { "Mat_Tree", 0.22f }, { "Mat_Garland", 0.22f }, { "Mat_Wreath", 0.22f },
                { "Mat_Bow", 0.34f }, { "Mat_Stocking", 0.32f }, { "Mat_Gold", 0.52f }, { "Mat_Star", 0.50f },
                { "Mat_CandyCane", 0.42f }, { "Mat_Glass", 0.80f }, { "Mat_Snow", 0.08f }, { "Mat_FairyLight", 0.20f }, { "Mat_WorkLight", 0.20f },
                { "Mat_GiftStorage_0", 0.46f }, { "Mat_GiftStorage_1", 0.46f }, { "Mat_GiftStorage_2", 0.50f }, { "Mat_GiftStorage_3", 0.46f }, { "Mat_GiftStorage_4", 0.46f },
            };

            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int renderersTouched = 0, matsCreated = 0;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                // Never touch runtime gift/material primitives or prefab-only assets.
                if (r.sharedMaterials == null || r.sharedMaterials.Length == 0) continue;
                var orig = r.sharedMaterials;
                var next = new Material[orig.Length];
                bool changed = false;
                for (int i = 0; i < orig.Length; i++)
                {
                    var m = orig[i];
                    if (m == null) { next[i] = null; continue; }
                    if (m.name == "Phase07_Elf" || m.name == "Phase07_Cat" || m.name.StartsWith("Phase07_WrappingMachine_") || m.name.StartsWith("Phase07_Cactus_") || m.name.StartsWith("Phase07_Gift_") || m.name.StartsWith("Phase07_Mat_"))
                    {
                        next[i] = m; continue;
                    }
                    if (!m.name.StartsWith("Mat_", StringComparison.Ordinal)) { next[i] = m; continue; }
                    if (!polishedMat.TryGetValue(m.name, out var pm))
                    {
                        pm = BuildPolishedFrom(m, tints, emissive, smoothOverrides);
                        polishedMat[m.name] = pm;
                        matsCreated++;
                    }
                    next[i] = pm;
                    if (next[i] != m) changed = true;
                }
                if (changed)
                {
                    r.sharedMaterials = next;
                    renderersTouched++;
                }
            }
            L($"Polished named materials created={matsCreated}, renderers updated={renderersTouched}");
        }

        private static Material BuildPolishedFrom(Material orig, Dictionary<string, Color> tints, Dictionary<string, (Color color, float intensity)> emissive, Dictionary<string, float> smoothOverrides)
        {
            string name = "Phase07_" + orig.name;
            Color color = tints.TryGetValue(orig.name, out var t) ? t : OrigColor(orig);
            float smooth = smoothOverrides.TryGetValue(orig.name, out var s) ? s : Mathf.Clamp(OrigSmooth(orig) * 0.8f, 0.12f, 0.55f);
            float metal = Mathf.Clamp01(OrigMetal(orig));
            if (orig.name == "Mat_Gold" || orig.name == "Mat_Star" || orig.name == "Mat_GiftStorage_2") metal = Mathf.Max(metal, 0.20f);
            if (orig.name == "Mat_Glass") metal = 0f;
            Color? em = null; float ei = 0f;
            if (emissive.TryGetValue(orig.name, out var e)) { em = e.color; ei = e.intensity; }
            return MakeLit(name, null, color, metal, smooth, em, ei);
        }

        private static void Assign(string path, Material mat)
        {
            var go = GameObject.Find(path);
            if (go == null) { L("WARN missing renderer path " + path); return; }
            var r = go.GetComponent<Renderer>();
            if (r == null) { L("WARN no renderer at " + path); return; }
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        // ---------------------------------------------------------- room & bounds
        private static void FixRoomAndColliders()
        {
            var floor = GameObject.Find("ChristmasWorkshop/Floor");
            if (floor != null) floor.transform.localScale = new Vector3(1200f, 1200f, 10f);
            var ceiling = GameObject.Find("ChristmasWorkshop/Ceiling");
            if (ceiling != null) ceiling.transform.localScale = new Vector3(1220f, 1220f, 15f);
            L("Room floor/ceiling scaled to cover the 12x12m workshop");

            var old = GameObject.Find("Phase07PlayBounds");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var root = new GameObject("Phase07PlayBounds");
            root.layer = 2; // Ignore Raycast: invisible to our camera validation linecasts, solid for CharacterController.
            AddBox(root.transform, "Bounds_Left", new Vector3(-2.70f, 2f, -3.35f), new Vector3(0.20f, 4f, 4.30f));
            AddBox(root.transform, "Bounds_Right", new Vector3(5.55f, 2f, -3.35f), new Vector3(0.20f, 4f, 4.30f));
            AddBox(root.transform, "Bounds_Back", new Vector3(1.45f, 2f, -5.50f), new Vector3(8.60f, 4f, 0.20f));
            AddBox(root.transform, "Bounds_Front", new Vector3(1.45f, 2f, -1.25f), new Vector3(8.60f, 4f, 0.20f));
            AddBox(root.transform, "Bounds_RackRear", new Vector3(4.95f, 2f, -3.95f), new Vector3(2.10f, 4f, 3.00f));
            L("Play-area boundary colliders created (x -2.6..5.45, z -5.4..-1.35, rack rear blocked)");
        }

        private static void AddBox(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
        }

        // -------------------------------------------------------------- lighting
        private static void ConfigureLighting()
        {
            // Imported Blender helper lights caused the Phase 05/06 overexposure: disable them.
            Disable("ChristmasWorkshop/Sun_Main");
            Disable("ChristmasWorkshop/Accent_Light");
            Disable("ChristmasWorkshop/Fill_Light");
            Disable("ChristmasWorkshop/WorkshopCamera");

            var key = GameObject.Find("DirectionalLight");
            if (key == null) key = new GameObject("DirectionalLight");
            key.SetActive(true);
            key.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var kl = key.GetComponent<Light>();
            if (kl == null) kl = key.AddComponent<Light>();
            kl.type = LightType.Directional;
            kl.color = new Color(1.00f, 0.88f, 0.74f);
            kl.intensity = 1.10f;
            kl.shadows = LightShadows.Soft;
            kl.shadowStrength = 0.78f;
            kl.shadowBias = 0.05f;
            kl.shadowNormalBias = 0.4f;
            kl.shadowNearPlane = 0.2f;
            kl.renderMode = LightRenderMode.ForcePixel;
            EnsureURPLightData(key);

            ConfigurePoint("InteriorLight_A", new Vector3(-2.0f, 3.10f, -3.2f), new Color(1.00f, 0.80f, 0.58f), 2.2f, 9.0f, false);
            ConfigurePoint("InteriorLight_B", new Vector3(4.2f, 3.10f, -2.1f), new Color(1.00f, 0.78f, 0.55f), 1.6f, 8.0f, false);

            // Cool window fill from the front of the room to keep shadows colourful and readable.
            var fill = GameObject.Find("Phase07_WindowFill");
            if (fill == null) fill = new GameObject("Phase07_WindowFill");
            fill.transform.position = new Vector3(-2.8f, 2.8f, 3.6f);
            var fl = fill.GetComponent<Light>();
            if (fl == null) fl = fill.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(0.62f, 0.74f, 1.00f);
            fl.intensity = 1.0f;
            fl.range = 9.0f;
            fl.shadows = LightShadows.None;
            fl.lightmapBakeType = LightmapBakeType.Realtime;
            fl.renderMode = LightRenderMode.ForcePixel;
            EnsureURPLightData(fill);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.34f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.24f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.10f, 0.08f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.5f;
            RenderSettings.fog = false;
            L("Lighting: key directional 1.10 soft shadows; point A 2.2, point B 1.6, window fill 1.0 (no shadows); imported lights disabled");
        }

        private static void Disable(string path)
        {
            var go = GameObject.Find(path);
            if (go != null) go.SetActive(false);
        }

        private static void EnsureURPLightData(GameObject go)
        {
            if (go.GetComponent<UniversalAdditionalLightData>() == null) go.AddComponent<UniversalAdditionalLightData>();
        }

        private static void ConfigurePoint(string path, Vector3 pos, Color color, float intensity, float range, bool shadows)
        {
            var go = GameObject.Find(path);
            if (go == null) return;
            go.SetActive(true);
            go.transform.position = pos;
            var l = go.GetComponent<Light>();
            if (l == null) return;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.renderMode = LightRenderMode.ForcePixel;
        }

        // ---------------------------------------------------------------- camera
        private static void ConfigureCamera()
        {
            var camGo = GameObject.Find("MainCamera");
            if (camGo == null) { L("ERROR MainCamera missing"); return; }
            var cam = camGo.GetComponent<Camera>();
            cam.enabled = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.018f, 0.03f, 1f);
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.fieldOfView = 58f;
            camGo.tag = "MainCamera";

            var oldFollow = camGo.GetComponent<ThirdPersonCamera>();
            if (oldFollow != null) oldFollow.enabled = false;

            var rig = camGo.GetComponent<WorkshopCameraRig>();
            if (rig == null) rig = camGo.AddComponent<WorkshopCameraRig>();
            rig.cam = cam;
            rig.cameraPosition = new Vector3(1.6f, 3.4f, 2.6f);
            rig.lookAtPoint = new Vector3(1.55f, 0.8f, -3.0f);
            rig.fieldOfView = 58f;
            rig.nearClip = 0.1f;
            rig.farClip = 40f;
            rig.viewportMargin = 0.02f;
            rig.roomMin = new Vector3(-5.7f, 0.6f, -5.7f);
            rig.roomMax = new Vector3(5.7f, 3.85f, 5.7f);
            var elfGo = GameObject.Find("Elf");
            rig.elf = elfGo != null ? elfGo.transform : null;
            rig.ApplyFraming();

            var data = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
            data.renderShadows = true;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.dithering = true;
            data.stopNaN = true;
            data.volumeLayerMask = ~0;
            L("Camera framed: pos=(1.6,3.4,2.6) lookAt=(1.55,0.8,-3.0) FOV=58 post-processing=on FXAA=on (fixed composition, no wall clipping)");
        }

        private static void ConfigurePostProcessingVolume()
        {
            var systems = GameObject.Find("GameSystems");
            Transform parent = systems != null ? systems.transform : null;
            var existing = parent != null ? parent.Find("Phase07PostProcessing") : null;
            GameObject go;
            if (existing != null) go = existing.gameObject;
            else
            {
                go = new GameObject("Phase07PostProcessing");
                if (parent != null) go.transform.SetParent(parent, false);
            }
            var vol = go.GetComponent<Volume>();
            if (vol == null) vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 1f;
            var pp = go.GetComponent<Phase07PostProcessing>();
            if (pp == null) pp = go.AddComponent<Phase07PostProcessing>();
            pp.volume = vol;
            pp.postExposure = 0f;
            pp.contrast = 10f;
            pp.saturation = 10f;
            pp.bloomThreshold = 1.05f;
            pp.bloomIntensity = 0.28f;
            pp.bloomScatter = 0.55f;
            pp.vignetteIntensity = 0.22f;
            pp.whiteBalanceTemperature = 4f;
            L("Post-processing volume configured (runtime URP profile: ACES, contrast +10, saturation +10, bloom 0.28, vignette 0.22)");
        }

        private static void ConfigureRenderPipeline()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rp != null)
            {
                var so = new SerializedObject(rp);
                var changed = new List<string>();
                SetInt(so, "m_MainLightShadowmapResolution", 2048, changed);
                SetInt(so, "m_ShadowCascadeCount", 2, changed);
                SetFloat(so, "m_ShadowDistance", 28f, changed);
                SetBool(so, "m_RequireDepthTexture", false, changed);
                SetBool(so, "m_RequireOpaqueTexture", false, changed);
                SetBool(so, "m_SoftShadowsSupported", true, changed);
                SetBool(so, "m_AdditionalLightShadowsSupported", false, changed);
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 4, changed);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rp);
                L("URP asset tuned: " + string.Join(", ", changed));
            }
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (rendererData != null)
            {
                foreach (var f in rendererData.rendererFeatures)
                {
                    if (f != null && f.name.IndexOf("AmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0 && f.isActive)
                    {
                        f.SetActive(false);
                        EditorUtility.SetDirty(f);
                        L("Disabled URP renderer feature: " + f.name + " (integrated-GPU performance)");
                    }
                }
            }
        }

        private static void SetInt(SerializedObject so, string prop, int value, List<string> changed)
        {
            var p = so.FindProperty(prop);
            if (p == null) return;
            p.intValue = value; changed.Add(prop + "=" + value);
        }

        private static void SetBool(SerializedObject so, string prop, bool value, List<string> changed)
        {
            var p = so.FindProperty(prop);
            if (p == null) return;
            p.boolValue = value; changed.Add(prop + "=" + value);
        }

        private static void SetFloat(SerializedObject so, string prop, float value, List<string> changed)
        {
            var p = so.FindProperty(prop);
            if (p == null) return;
            p.floatValue = value; changed.Add(prop + "=" + value);
        }

        // ------------------------------------------------------------------- cat
        private static void ConfigureCatCompanion()
        {
            var comp = UnityEngine.Object.FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            var compGo = comp != null ? comp.gameObject : null;
            if (compGo == null)
            {
                var ct = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == "CatCompanion");
                if (ct != null) compGo = ct.gameObject;
            }
            if (compGo == null) { L("WARN CatCompanion object missing"); return; }
            compGo.SetActive(true);
            if (comp == null) comp = compGo.GetComponent<CatCompanion>();
            if (comp == null) comp = compGo.AddComponent<CatCompanion>();

            var oldModel = compGo.transform.Find("CatModel");
            if (oldModel != null) UnityEngine.Object.DestroyImmediate(oldModel.gameObject);

            // Add Cat_Walking state to the existing CatAnimator controller if missing.
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/CatAnimator.controller");
            var walkClip = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Animations/Cat_Walking.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "Cat_Walking");
            if (controller != null && walkClip != null)
            {
                bool hasWalk = controller.layers.Length > 0 && controller.layers[0].stateMachine.states.Any(s => s.state != null && s.state.motion == walkClip);
                if (!hasWalk)
                {
                    controller.AddMotion(walkClip);
                    EditorUtility.SetDirty(controller);
                    L("CatAnimator: added Walking state (Cat_Walking)");
                }
            }
            else L("WARN CatAnimator or Cat_Walking clip missing");

            // Instantiate the animated cat prefab (same original Meshy cat + rig as the animation FBXs).
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Animations/Cat_Idle_Angry.fbx");
            if (fbx == null) { L("ERROR Cat_Idle_Angry.fbx missing"); return; }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "CatModel";
            model.transform.SetParent(compGo.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = new Vector3(0.36f, 0.36f, 0.36f);

            // Assign restored cat material with the extracted Meshy base-colour texture.
            var catMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Cat.mat");
            if (catMat != null)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(catMat, r.sharedMaterials.Length).ToArray();
            }

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.Normal;

            comp.catRoot = model;
            comp.animator = anim;
            comp.walkState = "Cat_Walking";
            comp.angryState = "Idle_Angry";
            comp.alertState = "Alert";
            comp.reactionState = "Angry_Reaction";
            comp.walkDuration = 1.1f;

            model.SetActive(false);
            EditorUtility.SetDirty(comp);
            L("CatCompanion wired: root active, animated CatModel child (scale 0.36, CatAnimator with Walking/Idle_Angry/Alert/Angry_Reaction), hidden until a cat gift appears");
        }

        // --------------------------------------------------------- game systems
        private static void ConfigureGameSystems()
        {
            var director = UnityEngine.Object.FindAnyObjectByType<GameDirector>();
            var state = UnityEngine.Object.FindAnyObjectByType<GameStateManager>();
            var systems = GameObject.Find("GameSystems");
            if (director == null || state == null || systems == null)
            {
                L("ERROR cannot configure game systems: director=" + (director != null) + " state=" + (state != null) + " systems=" + (systems != null));
                return;
            }

            // Remove the Phase 06 debug HUD.
            var debug = systems.transform.Find("DebugHud");
            if (debug != null)
            {
                UnityEngine.Object.DestroyImmediate(debug.gameObject);
                L("Removed DebugHud object (replaced by Phase 07 GameUI)");
            }

            // Audio object
            var audioT = systems.transform.Find("Phase07Audio");
            GameObject audioGo;
            if (audioT != null) audioGo = audioT.gameObject;
            else { audioGo = new GameObject("Phase07Audio"); audioGo.transform.SetParent(systems.transform, false); }
            var gameAudio = audioGo.GetComponent<GameAudio>();
            if (gameAudio == null) gameAudio = audioGo.AddComponent<GameAudio>();
            var audioDirector = audioGo.GetComponent<Phase07AudioDirector>();
            if (audioDirector == null) audioDirector = audioGo.AddComponent<Phase07AudioDirector>();
            audioDirector.director = director;
            audioDirector.gameState = state;
            audioDirector.score = director.score;
            audioDirector.feedback = director.feedback;
            audioDirector.gameAudio = gameAudio;
            audioDirector.subscribed = false;
            EditorUtility.SetDirty(audioDirector);

            // UI object
            var uiT = systems.transform.Find("Phase07UI");
            GameObject uiGo;
            if (uiT != null) uiGo = uiT.gameObject;
            else { uiGo = new GameObject("Phase07UI"); uiGo.transform.SetParent(systems.transform, false); }
            var ui = uiGo.GetComponent<GameUI>();
            if (ui == null) ui = uiGo.AddComponent<GameUI>();
            ui.director = director;
            ui.gameState = state;
            ui.audioManager = gameAudio;
            EditorUtility.SetDirty(ui);

            // Keep Elf animation controller wired and animator enabled.
            var elfGo = GameObject.Find("Elf");
            if (elfGo != null)
            {
                var anim = elfGo.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.enabled = true;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    if (anim.runtimeAnimatorController == null)
                        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/ElfAnimator.controller");
                }
            }
            L("Phase 07 UI + audio systems added under GameSystems; DebugHud removed");
        }

        private static void ConfigureBuildAndPlayerSettings()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "SomeonesSanta_WrappingElf";
            PlayerSettings.companyName = "SomeoneSanta";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.allowFullscreenSwitch = true;
            L("Build settings scenes: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path)) + " | product=" + PlayerSettings.productName + " 1920x1080 FullScreenWindow");
        }
    }
}
