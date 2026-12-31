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
using SomeoneSanta.Phase07;

namespace Phase09.EditorTools
{
    /// <summary>
    /// Phase 09 ADDITIONAL visual polish (screenshot-defect corrections).
    /// Idempotent: rebuilds the "Phase09_WorkshopVisuals" dressing root and re-applies
    /// deterministic transforms / materials to existing objects. Only edits the Phase 09
    /// working copy. Never touches gameplay scripts, prefabs' gameplay data, scoring,
    /// timers or Phase 01-08 deliverables.
    /// </summary>
    public static class Phase09AdditionalPolishApplier
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private const string NewRoot = "Phase09_WorkshopVisuals";
        private const string OldRoot = "Phase09_Polish";
        private const string MatDir = "Assets/Materials/Phase09";
        private const string TexDir = "Assets/Textures/Phase09";
        private const string MeshDir = "Assets/Meshes/Phase09";

        private static readonly StringBuilder log = new StringBuilder();
        private static Transform root;
        private static System.Random rnd;
        private static Mesh coneMesh, torusMesh, starMesh;

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string StageRoot => Path.GetFullPath(Path.Combine(ProjectRoot, "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");
        private static string TexAbs => Path.Combine(ProjectRoot, TexDir.Replace('/', Path.DirectorySeparatorChar));

        private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        private static string V(Vector3 v) => "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")";
        private static void L(string s) { log.AppendLine(s); Debug.Log("[P9Visual] " + s); }

        // material palette
        private static Material mPlaster, mWainscot, mBeam, mShelf, mFloor, mGreen, mRed, mGold, mCream,
            mMetalGreen, mBelt, mTree, mTrunk, mWindow, mRug, mFabricRed, mSignWork, mSignStation, mSignGifts,
            mWrapRed, mWrapGreen, mWrapCream, mWrapGold, mWrapBlue, mRibbonGold, mRibbonRed, mRibbonCream,
            mRibbonGreen, mBowRed, mBowGold, mGarland, mBulbWarm, mBulbRed, mBulbGreen, mBulbGold, mSnow,
            mBaubleBlue, mCopper, mRollerSteel, mTreeGreen, mWindowFrame, mMouthDark, mMachineInterior, mMachineLamp;

        [MenuItem("Phase09/Apply Additional Visual Polish")]
        public static void Apply()
        {
            log.Clear();
            rnd = new System.Random(20261225);
            Directory.CreateDirectory(ReportsDir);
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                ConfigureTextureImporters();
                EnsureFolders();

                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                L("Opened " + ScenePath + " roots=" + scene.rootCount);

                var old = GameObject.Find(OldRoot);
                if (old != null) { UnityEngine.Object.DestroyImmediate(old); L("Removed previous " + OldRoot); }
                var prevNew = GameObject.Find(NewRoot);
                if (prevNew != null) UnityEngine.Object.DestroyImmediate(prevNew);

                LoadMeshes();
                BuildMaterials();

                RetuneRoomMaterials();
                RetuneExistingDecor();
                RetuneMachine();
                RetuneRackAndConveyorMaterials();
                RetuneGiftMarkersAndPrefab();
                RetuneGiftPrefabDecor();
                CleanLeakedSceneDecor(scene);
                RetuneElfAndBounds();
                RelocateForegroundWorkbench();
                RetuneLightingAndPost();

                var rootGo = new GameObject(NewRoot);
                rootGo.transform.position = Vector3.zero;
                rootGo.transform.rotation = Quaternion.identity;
                rootGo.transform.localScale = Vector3.one;
                root = rootGo.transform;

                BuildRoomShell();
                BuildSideWall();
                BuildWindow();
                BuildWallShelvesAndSign();
                BuildWreathAndGarlands();
                BuildTree();
                BuildStorageRackDressing();
                BuildConveyorDressing();
                BuildWrappingStation();
                BuildFloorAndMiscProps();
                BuildFairyLights();

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                L("Scene saved=" + saved);

                ValidateAndReport();
                L("PHASE09_ADDITIONAL_VISUAL_POLISH_APPLIED");
            }
            catch (Exception ex)
            {
                L("PHASE09_ADDITIONAL_VISUAL_POLISH_FAILED: " + ex);
                File.WriteAllText(Path.Combine(ReportsDir, "PHASE_09_ADDITIONAL_POLISH_APPLIER_LOG.txt"), log.ToString());
                throw;
            }
            File.WriteAllText(Path.Combine(ReportsDir, "PHASE_09_ADDITIONAL_POLISH_APPLIER_LOG.txt"), log.ToString());
        }

        // ================================================================ setup
        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials/Phase09")) AssetDatabase.CreateFolder("Assets/Materials", "Phase09");
            if (!AssetDatabase.IsValidFolder("Assets/Meshes")) AssetDatabase.CreateFolder("Assets", "Meshes");
            if (!AssetDatabase.IsValidFolder("Assets/Meshes/Phase09")) AssetDatabase.CreateFolder("Assets/Meshes", "Phase09");
        }

        private static void ConfigureTextureImporters()
        {
            if (!Directory.Exists(TexAbs)) { L("WARN texture folder missing: " + TexAbs); return; }
            var clamp = new HashSet<string> { "window_winter", "sign_workshop", "sign_station", "sign_gifts", "rug_runner" };
            foreach (string abs in Directory.GetFiles(TexAbs, "*.png"))
            {
                string name = Path.GetFileNameWithoutExtension(abs);
                string rel = TexDir + "/" + name + ".png";
                var ti = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (ti == null) { AssetDatabase.ImportAsset(rel, ImportAssetOptions.ForceSynchronousImport); ti = AssetImporter.GetAtPath(rel) as TextureImporter; }
                if (ti == null) { L("WARN cannot import " + rel); continue; }
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 1024;
                ti.wrapMode = clamp.Contains(name) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 4;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.SaveAndReimport();
            }
            L("Texture importers configured (" + Directory.GetFiles(TexAbs, "*.png").Length + " textures)");
        }

        private static Texture2D Tex(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + name + ".png");
            if (t == null) L("WARN texture missing: " + name);
            return t;
        }

        private static Material MakeMat(string name, Color baseColor, string texName, float metallic, float smoothness,
            float tileX = 1f, float tileY = 1f, Color? emission = null, float emissionIntensity = 0f, bool emissionFromMap = false)
        {
            string path = MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }
            if (!mat.shader.name.StartsWith("Universal Render Pipeline")) mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            Texture2D tex = string.IsNullOrEmpty(texName) ? null : Tex(texName);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            mat.SetFloat("_Smoothness", Mathf.Clamp01(smoothness));
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetTextureScale("_BaseMap", new Vector2(tileX, tileY));
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            if (emission.HasValue && emissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value * emissionIntensity);
                if (emissionFromMap && tex != null) mat.SetTexture("_EmissionMap", tex); else mat.SetTexture("_EmissionMap", null);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.SetTexture("_EmissionMap", null);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildMaterials()
        {
            mPlaster = MakeMat("P9_Wall_Plaster", Color.white, "wall_plaster", 0f, 0.10f, 6f, 1.4f);
            mWainscot = MakeMat("P9_Wainscot_Wood", Color.white, "wood_planks_wall", 0f, 0.22f, 4f, 1f);
            mBeam = MakeMat("P9_Wood_Beam", new Color(0.58f, 0.37f, 0.21f), null, 0f, 0.24f);
            mShelf = MakeMat("P9_Wood_Shelf", new Color(1.02f, 0.96f, 0.86f), "floor_planks", 0f, 0.25f, 1.6f, 1f);
            mFloor = MakeMat("P9_Floor_Planks", Color.white, "floor_planks", 0f, 0.26f, 6f, 6f);
            mGreen = MakeMat("P9_Trim_Green", new Color(0.055f, 0.27f, 0.13f), null, 0.05f, 0.32f);
            mRed = MakeMat("P9_Trim_Red", new Color(0.62f, 0.06f, 0.07f), null, 0.05f, 0.34f);
            mGold = MakeMat("P9_Trim_Gold", new Color(0.90f, 0.67f, 0.25f), null, 0.55f, 0.62f);
            mCream = MakeMat("P9_Cream", new Color(0.95f, 0.90f, 0.78f), null, 0f, 0.30f);
            mMetalGreen = MakeMat("P9_Metal_Green", new Color(0.11f, 0.34f, 0.20f), null, 0.22f, 0.44f);
            mBelt = MakeMat("P9_Belt_Rubber", new Color(0.95f, 0.92f, 0.86f), "belt_rubber", 0f, 0.33f, 3f, 1f);
            mTree = MakeMat("P9_Tree_Needles", Color.white, "tree_needles", 0f, 0.22f, 2f, 2f);
            mTreeGreen = MakeMat("P9_Tree_Cone", new Color(0.985f, 0.99f, 0.96f), "tree_needles", 0f, 0.24f, 1.5f, 1.5f);
            mTrunk = MakeMat("P9_Tree_Trunk", new Color(0.30f, 0.17f, 0.08f), null, 0f, 0.24f);
            mWindow = MakeMat("P9_Window_Night", Color.white, "window_winter", 0f, 0.10f, 1f, 1f, new Color(1f, 0.97f, 0.92f), 1.30f, true);
            mWindowFrame = MakeMat("P9_Window_Frame", new Color(0.94f, 0.89f, 0.78f), null, 0f, 0.30f);
            mRug = MakeMat("P9_Rug_Runner", Color.white, "rug_runner", 0f, 0.08f, 1f, 1f);
            mMouthDark = MakeMat("P9_Mouth_Dark", new Color(0.035f, 0.07f, 0.055f), null, 0.10f, 0.30f);
            mMachineInterior = MakeMat("P9_Machine_Interior", new Color(0.06f, 0.24f, 0.14f), null, 0f, 0.28f, 1f, 1f, new Color(0.40f, 0.95f, 0.55f), 0.14f);
            mMachineLamp = MakeMat("P9_Machine_Lamp", new Color(1f, 0.88f, 0.62f), null, 0f, 0.20f, 1f, 1f, new Color(1f, 0.80f, 0.48f), 2.0f);
            mFabricRed = MakeMat("P9_Fabric_Red", Color.white, "fabric_red", 0f, 0.14f, 2f, 2f);
            mSignWork = MakeMat("P9_Sign_Workshop", Color.white, "sign_workshop", 0f, 0.22f, 1f, 1f, new Color(1f, 0.96f, 0.86f), 0.55f, true);
            mSignStation = MakeMat("P9_Sign_Station", Color.white, "sign_station", 0f, 0.22f, 1f, 1f, new Color(1f, 0.96f, 0.86f), 0.55f, true);
            mSignGifts = MakeMat("P9_Sign_Gifts", Color.white, "sign_gifts", 0f, 0.22f, 1f, 1f, new Color(1f, 0.96f, 0.86f), 0.50f, true);
            mWrapRed = MakeMat("P9_Wrap_RedGold", Color.white, "gift_wrap_red_gold", 0f, 0.28f, 1f, 1f);
            mWrapGreen = MakeMat("P9_Wrap_GreenCream", Color.white, "gift_wrap_green_cream", 0f, 0.28f, 1f, 1f);
            mWrapCream = MakeMat("P9_Wrap_CreamRed", Color.white, "gift_wrap_cream_red", 0f, 0.28f, 1f, 1f);
            mWrapGold = MakeMat("P9_Wrap_GoldGreen", Color.white, "gift_wrap_gold_green", 0f, 0.32f, 1f, 1f);
            mWrapBlue = MakeMat("P9_Wrap_BlueSnow", Color.white, "gift_wrap_blue_snow", 0f, 0.28f, 1f, 1f);
            mRibbonGold = MakeMat("P9_Ribbon_Gold", new Color(0.93f, 0.72f, 0.28f), null, 0.35f, 0.55f);
            mRibbonRed = MakeMat("P9_Ribbon_Red", new Color(0.70f, 0.05f, 0.07f), null, 0f, 0.42f);
            mRibbonCream = MakeMat("P9_Ribbon_Cream", new Color(0.94f, 0.89f, 0.76f), null, 0f, 0.40f);
            mRibbonGreen = MakeMat("P9_Ribbon_Green", new Color(0.05f, 0.30f, 0.15f), null, 0f, 0.40f);
            mBowRed = MakeMat("P9_Bow_Red", new Color(0.78f, 0.07f, 0.09f), null, 0f, 0.44f);
            mBowGold = MakeMat("P9_Bow_Gold", new Color(0.93f, 0.72f, 0.28f), null, 0.35f, 0.55f);
            mGarland = MakeMat("P9_Garland_Pine", new Color(0.95f, 1f, 0.95f), "tree_needles", 0f, 0.20f, 2f, 1f);
            mBulbWarm = MakeMat("P9_Bulb_Warm", new Color(1f, 0.87f, 0.60f), null, 0f, 0.2f, 1, 1, new Color(1f, 0.80f, 0.46f), 2.6f);
            mBulbRed = MakeMat("P9_Bulb_Red", new Color(1f, 0.32f, 0.26f), null, 0f, 0.2f, 1, 1, new Color(1f, 0.16f, 0.12f), 2.2f);
            mBulbGreen = MakeMat("P9_Bulb_Green", new Color(0.45f, 1f, 0.50f), null, 0f, 0.2f, 1, 1, new Color(0.18f, 1f, 0.34f), 1.8f);
            mBulbGold = MakeMat("P9_Bulb_Gold", new Color(1f, 0.80f, 0.34f), null, 0.2f, 0.45f, 1, 1, new Color(1f, 0.68f, 0.24f), 1.9f);
            mSnow = MakeMat("P9_Snow", new Color(0.93f, 0.96f, 1f), null, 0f, 0.15f);
            mBaubleBlue = MakeMat("P9_Bauble_Blue", new Color(0.10f, 0.28f, 0.62f), null, 0.4f, 0.75f);
            mCopper = MakeMat("P9_Copper", new Color(0.75f, 0.42f, 0.22f), null, 0.6f, 0.5f);
            mRollerSteel = MakeMat("P9_Roller_Steel", new Color(0.72f, 0.74f, 0.78f), null, 0.25f, 0.48f);
            L("Phase09 materials ready (" + AssetDatabase.FindAssets("t:Material", new[] { MatDir }).Length + " assets)");
        }

        // ================================================================ meshes
        private static void LoadMeshes()
        {
            coneMesh = LoadOrCreateMesh("Cone", BuildConeMesh);
            torusMesh = LoadOrCreateMesh("Torus", BuildTorusMesh);
            starMesh = LoadOrCreateMesh("Star", BuildStarMesh);
        }

        private static Mesh LoadOrCreateMesh(string name, Func<Mesh> build)
        {
            string path = MeshDir + "/" + name + ".asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            m = build();
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            L("Created mesh asset " + path);
            return m;
        }

        private static Mesh BuildConeMesh()
        {
            int seg = 24;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c, 0f, s)); uv.Add(new Vector2(i / (float)seg, 0f));
                v.Add(new Vector3(c * 0.03f, 1f, s * 0.03f)); uv.Add(new Vector2(i / (float)seg, 1f));
            }
            for (int i = 0; i < seg; i++)
            {
                int b0 = i * 2, t0 = i * 2 + 1, b1 = (i + 1) * 2, t1 = (i + 1) * 2 + 1;
                tris.Add(b0); tris.Add(t1); tris.Add(b1);
                tris.Add(b0); tris.Add(t0); tris.Add(t1);
            }
            int center = v.Count;
            v.Add(Vector3.zero); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < seg; i++)
            {
                int b0 = i * 2, b1 = (i + 1) * 2;
                tris.Add(center); tris.Add(b0); tris.Add(b1);
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildTorusMesh()
        {
            int maj = 28, min = 12;
            float R = 0.5f, r = 0.105f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= maj; i++)
            {
                float u = i / (float)maj * Mathf.PI * 2f;
                for (int j = 0; j <= min; j++)
                {
                    float w = j / (float)min * Mathf.PI * 2f;
                    float rr = R + r * Mathf.Cos(w);
                    v.Add(new Vector3(Mathf.Cos(u) * rr, r * Mathf.Sin(w), Mathf.Sin(u) * rr));
                    uv.Add(new Vector2(i / (float)maj * 4f, j / (float)min));
                }
            }
            int row = min + 1;
            for (int i = 0; i < maj; i++)
            {
                for (int j = 0; j < min; j++)
                {
                    int a = i * row + j, b = i * row + j + 1, c = (i + 1) * row + j, d = (i + 1) * row + j + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildStarMesh()
        {
            int pts = 10;
            float outer = 0.5f, inner = 0.215f, hz = 0.06f;
            var poly = new List<Vector2>();
            for (int i = 0; i < pts; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI * 2f / pts;
                float r = (i % 2 == 0) ? outer : inner;
                poly.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            Action<Vector3, Vector3, Vector3> tri = (a, b, c) =>
            {
                int n = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                uv.Add(new Vector2(0.5f + a.x, 0.5f + a.y)); uv.Add(new Vector2(0.5f + b.x, 0.5f + b.y)); uv.Add(new Vector2(0.5f + c.x, 0.5f + c.y));
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
            };
            Vector3 front = new Vector3(0, 0, hz), back = new Vector3(0, 0, -hz);
            for (int i = 0; i < pts; i++)
            {
                Vector2 p0 = poly[i], p1 = poly[(i + 1) % pts];
                Vector3 f0 = new Vector3(p0.x, p0.y, hz), f1 = new Vector3(p1.x, p1.y, hz);
                Vector3 b0 = new Vector3(p0.x, p0.y, -hz), b1 = new Vector3(p1.x, p1.y, -hz);
                tri(front, f0, f1);
                tri(back, b1, b0);
                tri(f0, b0, b1);
                tri(f0, b1, f1);
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ================================================================ helpers
        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = 2;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, Vector3? euler = null)
            => Prim(PrimitiveType.Cube, name, parent, center, size, mat, euler);

        private static GameObject Sphere(string name, Transform parent, Vector3 center, Vector3 scale, Material mat, Vector3? euler = null)
            => Prim(PrimitiveType.Sphere, name, parent, center, scale, mat, euler);

        private static GameObject Cyl(string name, Transform parent, Vector3 center, float radius, float length, Material mat, Vector3? euler = null)
            => Prim(PrimitiveType.Cylinder, name, parent, center, new Vector3(radius * 2f, length * 0.5f, radius * 2f), mat, euler);

        private static GameObject MeshObj(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void Bulb(Transform parent, string name, Vector3 pos, float r, Material mat)
            => Sphere(name, parent, pos, Vector3.one * (r * 2f), mat);

        private static void BowLocal(Transform parent, Vector3 top, float w, Material mat)
        {
            Sphere("BowKnot", parent, top + new Vector3(0, 0.06f * w, 0), new Vector3(0.24f * w, 0.17f * w, 0.18f * w), mat);
            Sphere("BowLoopL", parent, top + new Vector3(-0.30f * w, 0.11f * w, 0), new Vector3(0.52f * w, 0.30f * w, 0.22f * w), mat, new Vector3(0, 0, 18f));
            Sphere("BowLoopR", parent, top + new Vector3(0.30f * w, 0.11f * w, 0), new Vector3(0.52f * w, 0.30f * w, 0.22f * w), mat, new Vector3(0, 0, -18f));
            Box("BowTailL", parent, top + new Vector3(-0.12f * w, -0.10f * w, 0.02f * w), new Vector3(0.12f * w, 0.38f * w, 0.03f * w), mat, new Vector3(0, 0, 14f));
            Box("BowTailR", parent, top + new Vector3(0.12f * w, -0.10f * w, 0.02f * w), new Vector3(0.12f * w, 0.38f * w, 0.03f * w), mat, new Vector3(0, 0, -14f));
        }

        private static GameObject Present(string name, Transform parent, Vector3 bottomCenter, Vector3 size, float yaw, Material body, Material ribbon, bool bow = true)
        {
            var g = new GameObject(name);
            g.layer = 2;
            g.transform.SetParent(parent, false);
            g.transform.position = bottomCenter;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Box("Body", g.transform, new Vector3(0f, size.y * 0.5f, 0f), size, body);
            Box("RibbonA", g.transform, new Vector3(0f, size.y * 0.5f, 0f), new Vector3(size.x * 0.20f, size.y + 0.016f, size.z + 0.018f), ribbon);
            Box("RibbonB", g.transform, new Vector3(0f, size.y * 0.5f, 0f), new Vector3(size.x + 0.018f, size.y + 0.016f, size.z * 0.20f), ribbon);
            if (bow) BowLocal(g.transform, new Vector3(0f, size.y + 0.004f, 0f), Mathf.Max(size.x, size.z) * 0.92f, ribbon);
            return g;
        }

        private static void Swag(Transform parent, string name, Vector3 a, Vector3 b, float sag, float puff, int bulbCount, bool bulbs, Material bulbMat)
        {
            var g = Group(name, parent);
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(4, Mathf.RoundToInt(len / (puff * 0.62f)));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                float s = puff * (0.9f + 0.2f * (float)rnd.NextDouble());
                Sphere("Puff", g, p, new Vector3(s, s * 0.64f, s * 0.64f), mGarland);
            }
            if (bulbs)
            {
                for (int i = 0; i < bulbCount; i++)
                {
                    float t = (i + 0.5f) / bulbCount;
                    Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t) + puff * 0.34f);
                    Material bm = (i % 4 == 1) ? mBulbRed : (i % 4 == 3 ? mBulbGold : mBulbWarm);
                    Bulb(g, "Bulb", p, 0.028f, bm);
                }
            }
        }

        private static void SetExistingMat(string path, Material mat, bool allSlots = false)
        {
            var go = GameObject.Find(path);
            if (go == null) { L("WARN existing object missing: " + path); return; }
            var r = go.GetComponent<Renderer>();
            if (r == null) return;
            if (allSlots && r.sharedMaterials.Length > 0)
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            else r.sharedMaterial = mat;
        }

        private static void SetExistingPos(string path, Vector3 pos)
        {
            var go = GameObject.Find(path);
            if (go == null) { L("WARN existing object missing: " + path); return; }
            go.transform.position = pos;
            EditorUtility.SetDirty(go);
        }

        // ============================================================ existing edits
        private static void RetuneRoomMaterials()
        {
            // Backdrop shell + imported panels -> warm cream plaster
            for (int i = 0; i < 4; i++)
            {
                string n = new[] { "Back", "Front", "Left", "Right" }[i];
                SetExistingMat("Phase08_RoomBackdrop/Backdrop_" + n, mPlaster);
            }
            foreach (string wall in new[] { "Wall_Back", "Wall_Left", "Wall_Right", "Wall_Front_Left", "Wall_Front_Right" })
                SetExistingMat("ChristmasWorkshop/" + wall, mPlaster);

            // Floor: align rendered top with the collider floor (was 5 cm above y=0) and re-skin.
            var floorGo = GameObject.Find("ChristmasWorkshop/Floor");
            if (floorGo != null)
            {
                floorGo.transform.position = new Vector3(0f, -0.05f, 0f);
                var r = floorGo.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mFloor;
                EditorUtility.SetDirty(floorGo);
                L("Floor visual lowered to y=-0.05 (top at 0) and re-skinned with planks");
            }
            SetExistingMat("ChristmasWorkshop/Ceiling", MakeMat("P9_Ceiling", new Color(0.95f, 0.92f, 0.84f), "wall_plaster", 0f, 0.10f, 4f, 4f));
            // Restore table gift-box materials expected by Phase 07 tests and story colours
            SetExistingMat("ChristmasWorkshop/GiftBox_Table_1", AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Phase07/Phase07_Mat_Green.mat"));
            SetExistingMat("ChristmasWorkshop/GiftBox_Table_2", AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Phase07/Phase07_Mat_Red.mat"));
            L("Room shell materials retuned (plaster walls, plank floor, cream ceiling)");
        }

        private static void RetuneExistingDecor()
        {
            // Imported back-wall wreath: slightly smaller and lowered so it clears the top-centre HUD band.
            var wreath = GameObject.Find("ChristmasWorkshop/Wreath");
            if (wreath != null)
            {
                if (wreath.transform.lossyScale.x > 55f) wreath.transform.localScale = wreath.transform.localScale * 0.85f;
                wreath.transform.position = new Vector3(0.35f, 1.98f, -5.80f);
                EditorUtility.SetDirty(wreath);
            }
            var wbow = GameObject.Find("ChristmasWorkshop/WreathBow");
            if (wbow != null)
            {
                if (wbow.transform.lossyScale.x > 13f) wbow.transform.localScale = wbow.transform.localScale * 0.85f;
                wbow.transform.position = new Vector3(0.35f, 2.08f, -5.73f);
                EditorUtility.SetDirty(wbow);
            }
            for (int i = 0; i < 6; i++)
            {
                var g = GameObject.Find("ChristmasWorkshop/Garland_" + i);
                if (g == null) continue;
                var p = g.transform.position;
                g.transform.position = new Vector3(p.x, 3.66f, -5.72f);
                EditorUtility.SetDirty(g);
            }
            // Original far-side storage cubes -> decorated wrap materials
            Material[] wraps = { mWrapRed, mWrapGreen, mWrapGold, mWrapCream, mWrapBlue };
            for (int i = 0; i < 5; i++) SetExistingMat("ChristmasWorkshop/GiftStorage_" + i, wraps[i % wraps.Length]);
            L("Wreath recentred/shrunk & lowered; garlands raised; GiftStorage cubes re-wrapped");
        }

        private static void RetuneMachine()
        {
            var cw = GameObject.Find("ChristmasWorkshop");
            if (cw == null) { L("ERROR ChristmasWorkshop missing"); return; }
            var parts = new List<Transform>();
            Bounds b = new Bounds(); bool first = true;
            foreach (Transform child in cw.transform)
            {
                if (!child.name.StartsWith("part_", StringComparison.Ordinal)) continue;
                var r = child.GetComponent<Renderer>(); if (r == null) continue;
                Vector3 p = child.position;
                if (Mathf.Abs(p.x - 0.62f) > 1.6f || Mathf.Abs(p.z + 4.05f) > 1.6f) continue;
                parts.Add(child);
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            if (parts.Count == 0) { L("WARN wrapping machine parts not found at station"); return; }
            L("Machine before: parts=" + parts.Count + " center=" + V(b.center) + " size=" + V(b.size) + " min=" + V(b.min) + " max=" + V(b.max));
            const float targetH = 1.76f;
            Vector3 anchor = new Vector3(b.center.x, b.min.y, b.max.z);
            Vector3 target = new Vector3(0.62f, 0f, -3.34f);
            float s = targetH / Mathf.Max(0.01f, b.size.y);
            bool need = Mathf.Abs(s - 1f) > 0.002f || (anchor - target).magnitude > 0.003f;
            if (need)
            {
                foreach (var t in parts)
                {
                    Vector3 p = t.position;
                    t.localScale = t.localScale * s;
                    t.position = target + (p - anchor) * s;
                    EditorUtility.SetDirty(t);
                }
                Physics.SyncTransforms();
                L("Machine rescaled by " + F(s) + " about front-bottom anchor -> target height " + F(targetH) + ", front z=-3.34");
            }
            else L("Machine already at target presentation size");
            // recompute and log
            Bounds nb = new Bounds(); bool nf = true;
            foreach (var t in parts)
            {
                var r = t.GetComponent<Renderer>(); if (r == null) continue;
                if (nf) { nb = r.bounds; nf = false; } else nb.Encapsulate(r.bounds);
            }
            L("Machine after: center=" + V(nb.center) + " size=" + V(nb.size) + " min=" + V(nb.min) + " max=" + V(nb.max));
        }

        private static void RetuneRackAndConveyorMaterials()
        {
            SetExistingMat("StorageRack", mShelf);
            SetExistingMat("BeltSurface", mBelt);
            var belt = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Belt.mat");
            if (belt != null)
            {
                belt.SetTexture("_BaseMap", Tex("belt_rubber"));
                belt.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
                belt.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.86f));
                belt.SetFloat("_Metallic", 0f);
                belt.SetFloat("_Smoothness", 0.34f);
                EditorUtility.SetDirty(belt);
            }
            SetExistingMat("WrappingMachine/ClampArm", AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Arm.mat"));
            SetExistingMat("WrappingMachine/MachineRoller", AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Roller.mat"));
            for (int i = 0; i < 7; i++)
            {
                var rgo = GameObject.Find("Roller_" + i);
                if (rgo == null) continue;
                var r = rgo.GetComponent<Renderer>();
                var rm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Roller.mat");
                if (r != null && rm != null) r.sharedMaterial = rm;
            }
            // Gift prefab materials: kraft-stars unwrapped box + red/gold wrapping paper.
            var gb = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/GiftBox.mat");
            if (gb != null)
            {
                gb.SetTexture("_BaseMap", Tex("gift_present_body"));
                gb.SetColor("_BaseColor", Color.white);
                gb.SetFloat("_Smoothness", 0.30f);
                gb.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(gb);
            }
            var wp = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WrappingPaper.mat");
            if (wp != null)
            {
                wp.SetTexture("_BaseMap", Tex("paper_red_gold"));
                wp.SetColor("_BaseColor", Color.white);
                wp.SetFloat("_Smoothness", 0.34f);
                wp.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(wp);
            }
            L("Rack/belt/roller/gift materials retuned");
        }

        private static void RetuneGiftMarkersAndPrefab()
        {
            // Gift body is a 0.45 cube centred on the marker; belt top is at y=0.66.
            // Putting markers at y=0.885 rests the gift exactly on the belt surface.
            foreach (string n in new[] { "Entry", "WrapPoint", "Exit" })
            {
                var go = GameObject.Find(n);
                if (go == null) { L("WARN missing " + n); continue; }
                var p = go.transform.position;
                go.transform.position = new Vector3(p.x, 0.885f, p.z);
                EditorUtility.SetDirty(go);
            }
            // Wrapped paper layer is a 0.50 cube: shift it up 2.5 cm so its bottom aligns with the box bottom.
            string prefabPath = "Assets/Prefabs/Gift.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab != null)
            {
                var paper = prefab.transform.Find("PaperLayer");
                if (paper != null) paper.localPosition = new Vector3(0f, 0.025f, 0f);
                var ribbon = prefab.transform.Find("RibbonRoot");
                if (ribbon != null) ribbon.localPosition = new Vector3(0f, 0.025f, 0f);
                PrefabUtility.SavePrefabAsset(prefab);
                L("Gift prefab: paper/ribbon layers offset +0.025 y (aligned to box bottom)");
            }
            L("Entry/WrapPoint/Exit raised to y=0.885 (gift base rests on belt top y=0.66)");
        }



        private static void CleanLeakedSceneDecor(UnityEngine.SceneManagement.Scene scene)
        {
            // Defensive cleanup: creating prefab-decoration primitives while editing the Gift
            // prefab can leave stray root objects at the world origin in the active scene.
            // Those were visible as a large gold/red bow at the bottom of the gameplay camera.
            var trash = new List<GameObject>();
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                if (rootGo == null) continue;
                foreach (var t in rootGo.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    string n = t.name;
                    if (n.StartsWith("Decor") || n.StartsWith("RibbonBow")) trash.Add(t.gameObject);
                }
            }
            /// only remove the top-most matches in each branch
            var set = new HashSet<GameObject>(trash);
            int removed = 0;
            foreach (var go in trash)
            {
                if (go == null) continue;
                Transform pt = go.transform.parent;
                if (pt != null && set.Contains(pt.gameObject)) continue;
                UnityEngine.Object.DestroyImmediate(go);
                removed++;
            }
            L("Scene decor cleanup: removed " + removed + " leaked prefab-decoration object(s) from the active scene");
        }

        private static GameObject PrefabPrim(PrimitiveType type, Transform parent, string name, Vector3 lp, Vector3 ls, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = ls;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            go.layer = 0;
            return go;
        }

        private static void RetuneGiftPrefabDecor()
        {
            const string path = "Assets/Prefabs/Gift.prefab";
            var contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) { L("WARN Gift.prefab could not be loaded"); return; }
            try
            {
                var toRemove = new List<GameObject>();
                foreach (var t in contents.GetComponentsInChildren<Transform>(true))
                {
                    if (t == contents.transform) continue;
                    if (t.name.StartsWith("Decor") || t.name.StartsWith("RibbonBow")) toRemove.Add(t.gameObject);
                }
                foreach (var go in toRemove) UnityEngine.Object.DestroyImmediate(go);

                var paper = contents.transform.Find("PaperLayer");
                if (paper != null) paper.localPosition = new Vector3(0f, 0.025f, 0f);
                var rr = contents.transform.Find("RibbonRoot");
                if (rr != null) rr.localPosition = new Vector3(0f, 0.025f, 0f);

                // Permanent present dressing on the unwrapped body (gold cross ribbon + red bow).
                // Everything stays inside the 0.50 wrapped-paper envelope, so the paper closes over it.
                PrefabPrim(PrimitiveType.Cube, contents.transform, "DecorRibbonA", Vector3.zero, new Vector3(0.075f, 0.47f, 0.47f), mRibbonGold);
                PrefabPrim(PrimitiveType.Cube, contents.transform, "DecorRibbonB", Vector3.zero, new Vector3(0.47f, 0.47f, 0.075f), mRibbonGold);
                PrefabPrim(PrimitiveType.Sphere, contents.transform, "DecorBowKnot", new Vector3(0f, 0.243f, 0f), new Vector3(0.06f, 0.045f, 0.05f), mBowRed);
                PrefabPrim(PrimitiveType.Sphere, contents.transform, "DecorBowLoopL", new Vector3(-0.058f, 0.247f, 0f), new Vector3(0.125f, 0.05f, 0.062f), mBowRed, new Vector3(0f, 0f, 20f));
                PrefabPrim(PrimitiveType.Sphere, contents.transform, "DecorBowLoopR", new Vector3(0.058f, 0.247f, 0f), new Vector3(0.125f, 0.05f, 0.062f), mBowRed, new Vector3(0f, 0f, -20f));
                // Bow on the animated wrapping-ribbon layer (RibbonRoot scales 0 -> 0.5 while wrapping).
                if (rr != null)
                {
                    PrefabPrim(PrimitiveType.Sphere, rr, "RibbonBowKnot", new Vector3(0f, 0.55f, 0f), new Vector3(0.11f, 0.075f, 0.085f), mBowGold);
                    PrefabPrim(PrimitiveType.Sphere, rr, "RibbonBowLoopL", new Vector3(-0.10f, 0.57f, 0f), new Vector3(0.24f, 0.11f, 0.10f), mBowGold, new Vector3(0f, 0f, 18f));
                    PrefabPrim(PrimitiveType.Sphere, rr, "RibbonBowLoopR", new Vector3(0.10f, 0.57f, 0f), new Vector3(0.24f, 0.11f, 0.10f), mBowGold, new Vector3(0f, 0f, -18f));
                    PrefabPrim(PrimitiveType.Cube, rr, "RibbonBowTailL", new Vector3(-0.055f, 0.475f, 0.03f), new Vector3(0.055f, 0.17f, 0.025f), mBowGold, new Vector3(0f, 0f, 14f));
                    PrefabPrim(PrimitiveType.Cube, rr, "RibbonBowTailR", new Vector3(0.055f, 0.475f, 0.03f), new Vector3(0.055f, 0.17f, 0.025f), mBowGold, new Vector3(0f, 0f, -14f));
                }
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                L("Gift prefab decorated & saved via prefab contents (Decor ribbons/bow + RibbonBow on wrap layer)");
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        private static void RetuneElfAndBounds()
        {
            // Spawn keeps 0.85 m from the belt edge, is clear of the front boundary wall
            // (capsule radius 0.30) and stays inside the 2.5 m wrapping-station interaction radius.
            var elf = GameObject.Find("Elf");
            if (elf != null)
            {
                elf.transform.position = new Vector3(2.55f, 0f, -1.80f);
                elf.transform.rotation = Quaternion.identity;
                EditorUtility.SetDirty(elf);
                L("Elf spawn -> (2.55,0,-1.80) (clear of machine; dist to WrapPoint 2.45 < 2.5)");
            }
            var bf = GameObject.Find("Phase07PlayBounds/Bounds_Front");
            if (bf != null)
            {
                bf.transform.position = new Vector3(1.45f, 2f, -1.10f);
                EditorUtility.SetDirty(bf);
                L("PlayBounds/Bounds_Front moved to z=-1.10 (inner face -1.20) so the spawn capsule is clear");
            }
            var cam = Camera.main;
            if (cam != null)
            {
                var rig = cam.GetComponent<WorkshopCameraRig>();
                if (rig != null)
                {
                    rig.cameraPosition = new Vector3(1.6f, 3.4f, 2.6f);
                    rig.lookAtPoint = new Vector3(1.55f, 0.8f, -3.0f);
                    rig.fieldOfView = 58f;
                    rig.elf = elf != null ? elf.transform : rig.elf;
                    rig.ApplyFraming();
                    EditorUtility.SetDirty(rig);
                }
            }
        }

        private static void SetLight(string name, Color color, float intensity, float range, bool directional = false, Vector3? euler = null, Vector3? pos = null)
        {
            var go = GameObject.Find(name);
            if (go == null) { L("WARN light missing " + name); return; }
            if (pos.HasValue) go.transform.position = pos.Value;
            if (euler.HasValue) go.transform.rotation = Quaternion.Euler(euler.Value);
            var l = go.GetComponent<Light>();
            if (l == null) return;
            l.color = color; l.intensity = intensity;
            if (!directional) l.range = range;
            EditorUtility.SetDirty(go);
        }


        private static void RelocateForegroundWorkbench()
        {
            // The imported wrapping bench (table, legs, table gift boxes, ribbon spool, paper roll,
            // supply shelf) sat at z~1 directly in front of the camera and read as cut-off brown
            // blocks filling the bottom-right of the gameplay frame. Slide the set behind the
            // camera plane (z>2.6) so the foreground shows the festive runner rug instead.
            string[] names =
            {
                "WorkTable", "TableLeg_-1.0_-0.6", "TableLeg_-1.0_0.6", "TableLeg_1.0_-0.6", "TableLeg_1.0_0.6",
                "GiftBox_Table_1", "GiftBox_Table_2", "RibbonSpool", "WrappingPaper", "SupplyShelf"
            };
            int moved = 0;
            foreach (string n in names)
            {
                var go = GameObject.Find("ChristmasWorkshop/" + n);
                if (go == null) { L("WARN bench object missing: " + n); continue; }
                Vector3 p = go.transform.position;
                if (p.z < 2.6f)
                {
                    go.transform.position = new Vector3(p.x, p.y, p.z + 2.9f);
                    EditorUtility.SetDirty(go);
                    moved++;
                }
            }
            L("Foreground wrapping bench relocated behind camera (+2.9 z): " + moved + " objects");
        }

        private static void RetuneLightingAndPost()
        {
            SetLight("DirectionalLight", new Color(1.00f, 0.95f, 0.88f), 1.35f, 10f, true, new Vector3(52f, 160f, 0f));
            var dl = GameObject.Find("DirectionalLight"); if (dl != null) { var dlc = dl.GetComponent<Light>(); if (dlc != null) { dlc.shadowStrength = 0.82f; dlc.shadowBias = 0.05f; } }
            SetLight("InteriorLight_A", new Color(1.00f, 0.92f, 0.82f), 2.40f, 11f, false, null, new Vector3(-2.0f, 3.10f, -3.2f));
            SetLight("InteriorLight_B", new Color(1.00f, 0.93f, 0.85f), 2.30f, 10.0f, false, null, new Vector3(4.6f, 2.85f, -1.7f));
            SetLight("Phase07_WindowFill", new Color(0.80f, 0.87f, 1.00f), 1.95f, 12f, false, null, new Vector3(-2.2f, 3.0f, 3.4f));

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.64f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.54f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.30f, 0.26f);
            RenderSettings.ambientIntensity = 1.18f;
            RenderSettings.reflectionIntensity = 0.6f;
            RenderSettings.fog = false;

            var pp = UnityEngine.Object.FindAnyObjectByType<Phase07PostProcessing>(FindObjectsInactive.Include);
            if (pp != null)
            {
                pp.postExposure = 0.36f;
                pp.contrast = 7f;
                pp.saturation = 8f;
                pp.bloomThreshold = 1.05f;
                pp.bloomIntensity = 0.24f;
                pp.bloomScatter = 0.55f;
                pp.vignetteIntensity = 0.10f;
                pp.whiteBalanceTemperature = 0f;
                EditorUtility.SetDirty(pp);
            }
            L("Lighting/post retuned: key 1.35 (1.0,0.95,0.88) shadowStrength 0.82, A 2.40, B 2.10, fill 1.95 cool, neutral ambient/WB, exposure 0.36");
        }

        // ============================================================ new dressing
        private static void BuildRoomShell()
        {
            var g = Group("Room", root);
            // Plaster overlay to unify the old 6x2 wall panel and the 12.4x4.2 backdrop
            Box("Wall_Plaster_Upper", g, new Vector3(0f, 2.60f, -5.90f), new Vector3(12.40f, 2.84f, 0.08f), mPlaster);
            Box("Wainscot", g, new Vector3(0f, 0.59f, -5.91f), new Vector3(12.40f, 1.18f, 0.10f), mWainscot);
            Box("ChairRail", g, new Vector3(0f, 1.22f, -5.825f), new Vector3(12.40f, 0.10f, 0.17f), mBeam);
            Box("Baseboard", g, new Vector3(0f, 0.075f, -5.83f), new Vector3(12.40f, 0.15f, 0.16f), mBeam);
            Box("CrownBeam", g, new Vector3(0f, 3.92f, -5.83f), new Vector3(12.40f, 0.14f, 0.14f), mBeam);
            foreach (float x in new[] { 5.95f, 2.88f, -3.05f, -5.95f })
            {
                Box("TimberPost", g, new Vector3(x, 2.0f, -5.82f), new Vector3(0.20f, 4.0f, 0.13f), mBeam);
                Box("PostBand", g, new Vector3(x, 1.27f, -5.755f), new Vector3(0.22f, 0.06f, 0.035f), mGold);
                Box("PostBand2", g, new Vector3(x, 3.00f, -5.755f), new Vector3(0.22f, 0.06f, 0.035f), mGold);
            }
            Box("Floor_Planks", g, new Vector3(0f, -0.007f, 0f), new Vector3(12.2f, 0.02f, 12.2f), mFloor);
            Box("Rug_Runner", g, new Vector3(0.50f, 0.010f, -2.95f), new Vector3(5.60f, 0.014f, 3.10f), mRug);
            L("Room shell built: plaster/wainscot/beams/floor planks/runner rug");
        }


        private static void BuildSideWall()
        {
            // View-left wall (world +X). The imported wall panel sits at x=5.9 for z>=-3;
            // this paneled section unifies the corner up to z=-2.4 and carries festive dressing.
            var g = Group("SideWall", root);
            Box("Side_Plaster", g, new Vector3(5.90f, 2.60f, -4.25f), new Vector3(0.08f, 2.84f, 3.70f), mPlaster);
            Box("Side_Wainscot", g, new Vector3(5.895f, 0.59f, -4.25f), new Vector3(0.11f, 1.18f, 3.70f), mWainscot);
            Box("Side_ChairRail", g, new Vector3(5.835f, 1.22f, -4.25f), new Vector3(0.17f, 0.10f, 3.70f), mBeam);
            Box("Side_Crown", g, new Vector3(5.84f, 3.92f, -4.25f), new Vector3(0.14f, 0.14f, 3.70f), mBeam);
            foreach (float z in new[] { -4.45f, -2.52f })
            {
                Box("Side_Post", g, new Vector3(5.84f, 2.0f, z), new Vector3(0.13f, 4.0f, 0.20f), mBeam);
                Box("Side_PostBand", g, new Vector3(5.77f, 1.27f, z), new Vector3(0.035f, 0.06f, 0.22f), mGold);
            }
            // two wreaths on the side wall (torus facing -X)
            foreach (float z in new[] { -3.85f, -3.02f })
            {
                float rad = 1.05f;
                MeshObj("SideWreath", g, torusMesh, new Vector3(5.79f, 2.38f, z), Vector3.one * rad, mGarland, new Vector3(0f, 0f, 90f));
                var bow = Group("SideWreathBow", g);
                bow.position = new Vector3(5.75f, 1.96f, z);
                bow.rotation = Quaternion.Euler(0f, 90f, 0f);
                BowLocal(bow, Vector3.zero, 0.34f, mBowRed);
                Sphere("SideBaubleA", g, new Vector3(5.71f, 2.70f, z + 0.30f), Vector3.one * 0.11f, mGold);
                Sphere("SideBaubleB", g, new Vector3(5.71f, 2.10f, z - 0.32f), Vector3.one * 0.10f, mCream);
            }
            // garland swag + warm bulbs above the wreaths
            Swag(g, "SideSwag_A", new Vector3(5.80f, 2.88f, -5.98f), new Vector3(5.80f, 2.82f, -4.05f), 0.22f, 0.15f, 3, true, mBulbWarm);
            Swag(g, "SideSwag_B", new Vector3(5.80f, 2.82f, -4.05f), new Vector3(5.80f, 2.88f, -2.46f), 0.22f, 0.15f, 3, true, mBulbWarm);
            L("Side wall dressing built (wainscot, posts, 2 wreaths, garland swags)");
        }

        private static void BuildWindow()
        {
            var g = Group("Window", root);
            // Narrowed and moved to world x=-1.50 so the whole window + curtains + valance sit in
            // screen x ~0.61..0.78, clear of the top-right HUD panel (x >= 0.792 at 1920/1650 widths)
            // and clear of the centre wreath.
            float cx = -1.50f, cy = 2.46f;
            Box("Glass", g, new Vector3(cx, cy, -5.842f), new Vector3(1.44f, 1.52f, 0.02f), mWindow);
            Box("Frame_Top", g, new Vector3(cx, 3.26f, -5.80f), new Vector3(1.66f, 0.11f, 0.14f), mWindowFrame);
            Box("Frame_Bottom", g, new Vector3(cx, 1.665f, -5.785f), new Vector3(1.78f, 0.11f, 0.26f), mWindowFrame);
            Box("Frame_Left", g, new Vector3(cx - 0.775f, cy, -5.80f), new Vector3(0.11f, 1.70f, 0.14f), mWindowFrame);
            Box("Frame_Right", g, new Vector3(cx + 0.775f, cy, -5.80f), new Vector3(0.11f, 1.70f, 0.14f), mWindowFrame);
            Box("Mullion_V", g, new Vector3(cx, cy, -5.815f), new Vector3(0.05f, 1.50f, 0.05f), mWindowFrame);
            Box("Mullion_H", g, new Vector3(cx, cy, -5.815f), new Vector3(1.42f, 0.05f, 0.05f), mWindowFrame);
            Box("Curtain_L", g, new Vector3(cx - 1.02f, 2.46f, -5.77f), new Vector3(0.16f, 1.80f, 0.08f), mFabricRed);
            Box("Curtain_R", g, new Vector3(cx + 1.02f, 2.46f, -5.77f), new Vector3(0.16f, 1.80f, 0.08f), mFabricRed);
            Box("Valance", g, new Vector3(cx, 3.45f, -5.77f), new Vector3(2.10f, 0.18f, 0.10f), mFabricRed);
            Box("Tieback_L", g, new Vector3(cx - 1.02f, 2.12f, -5.72f), new Vector3(0.19f, 0.05f, 0.11f), mGold);
            Box("Tieback_R", g, new Vector3(cx + 1.02f, 2.12f, -5.72f), new Vector3(0.19f, 0.05f, 0.11f), mGold);
            Sphere("SillSnow_L", g, new Vector3(cx - 0.60f, 1.765f, -5.74f), new Vector3(0.34f, 0.10f, 0.20f), mSnow);
            Sphere("SillSnow_R", g, new Vector3(cx + 0.60f, 1.765f, -5.74f), new Vector3(0.28f, 0.09f, 0.20f), mSnow);
            Present("Sill_Gift_1", g, new Vector3(cx - 0.38f, 1.72f, -5.75f), new Vector3(0.17f, 0.13f, 0.14f), 8f, mWrapRed, mRibbonGold);
            Present("Sill_Gift_2", g, new Vector3(cx + 0.30f, 1.72f, -5.75f), new Vector3(0.14f, 0.16f, 0.14f), -6f, mWrapGreen, mRibbonCream);
            L("Window built at wall x=-1.50 (screen x ~0.61..0.78, clear of top-right HUD & wreath)");
        }

        private static void BuildWallShelvesAndSign()
        {
            var g = Group("WallShelves", root);
            float cx = 4.55f;
            float[] shelfY = { 1.49f, 2.39f };
            foreach (float sy in shelfY)
            {
                Box("ShelfBoard", g, new Vector3(cx, sy, -5.70f), new Vector3(2.60f, 0.06f, 0.34f), mShelf);
                foreach (float bx in new[] { 3.47f, 4.55f, 5.63f })
                {
                    Box("Bracket_V", g, new Vector3(bx, sy - 0.17f, -5.835f), new Vector3(0.07f, 0.28f, 0.05f), mBeam);
                    Box("Bracket_H", g, new Vector3(bx, sy - 0.06f, -5.70f), new Vector3(0.07f, 0.05f, 0.30f), mBeam);
                }
            }
            float b1 = 1.52f, b2 = 2.42f;
            // Lower shelf — large decorated presents with bold wrap patterns, wide ribbons and big bows
            Present("Shelf1_P1", g, new Vector3(3.43f, b1, -5.68f), new Vector3(0.32f, 0.28f, 0.26f), -4f, mWrapRed, mRibbonGold);
            Present("Shelf1_P2", g, new Vector3(3.75f, b1, -5.68f), new Vector3(0.26f, 0.38f, 0.24f), 3f, mWrapGreen, mRibbonCream);
            Present("Shelf1_P3", g, new Vector3(4.05f, b1, -5.68f), new Vector3(0.30f, 0.22f, 0.26f), 0f, mWrapCream, mRibbonRed);
            Present("Shelf1_P3b", g, new Vector3(4.04f, b1 + 0.22f, -5.68f), new Vector3(0.20f, 0.15f, 0.20f), 10f, mWrapGold, mRibbonGreen);
            Present("Shelf1_P4", g, new Vector3(4.46f, b1, -5.68f), new Vector3(0.40f, 0.34f, 0.28f), -3f, mWrapGold, mRibbonRed);
            Present("Shelf1_P5", g, new Vector3(4.88f, b1, -5.68f), new Vector3(0.26f, 0.42f, 0.24f), 6f, mWrapBlue, mRibbonCream);
            Present("Shelf1_P6", g, new Vector3(5.24f, b1, -5.68f), new Vector3(0.32f, 0.25f, 0.26f), 0f, mWrapGreen, mRibbonGold);
            Present("Shelf1_P6b", g, new Vector3(5.23f, b1 + 0.25f, -5.68f), new Vector3(0.21f, 0.16f, 0.21f), -8f, mWrapRed, mRibbonGold);
            Present("Shelf1_P7", g, new Vector3(5.62f, b1, -5.68f), new Vector3(0.30f, 0.36f, 0.24f), 4f, mWrapCream, mRibbonGreen);
            // Upper shelf — kept below the sign frame (top <= 2.66) so the sign reads cleanly
            Present("Shelf2_P1", g, new Vector3(3.43f, b2, -5.68f), new Vector3(0.30f, 0.22f, 0.24f), 2f, mWrapCream, mRibbonRed);
            Present("Shelf2_P2", g, new Vector3(3.74f, b2, -5.68f), new Vector3(0.24f, 0.14f, 0.22f), -5f, mWrapGold, mRibbonGold);
            Present("Shelf2_P2b", g, new Vector3(3.73f, b2 + 0.14f, -5.68f), new Vector3(0.18f, 0.09f, 0.17f), 8f, mWrapGreen, mRibbonCream);
            Present("Shelf2_P3", g, new Vector3(4.07f, b2, -5.68f), new Vector3(0.32f, 0.23f, 0.24f), 0f, mWrapGreen, mRibbonGold);
            Present("Shelf2_P4", g, new Vector3(4.48f, b2, -5.68f), new Vector3(0.28f, 0.22f, 0.24f), -4f, mWrapRed, mRibbonCream);
            Present("Shelf2_P5", g, new Vector3(4.86f, b2, -5.68f), new Vector3(0.32f, 0.23f, 0.26f), 5f, mWrapBlue, mRibbonGold);
            Present("Shelf2_P6", g, new Vector3(5.22f, b2, -5.68f), new Vector3(0.26f, 0.22f, 0.24f), -3f, mWrapGold, mRibbonGreen);
            Present("Shelf2_P7", g, new Vector3(5.58f, b2, -5.68f), new Vector3(0.32f, 0.23f, 0.24f), 0f, mWrapRed, mRibbonGold);
            // Main workshop sign: 1024x300 two-line texture on a 2.40 x 0.72 m board.
            // Frame outer world x 3.20..5.74 -> screen x 0.222..0.390 (clear of the score HUD
            // ending at 0.192 and the centre HUD strip starting at 0.408), y 2.65..3.51 -> top 0.064..0.174.
            var sg = Group("Sign_Workshop", g);
            float sx = 4.47f;
            Box("Board", sg, new Vector3(sx, 3.08f, -5.80f), new Vector3(2.40f, 0.72f, 0.07f), mSignWork);
            Box("Frame_Top", sg, new Vector3(sx, 3.48f, -5.79f), new Vector3(2.54f, 0.065f, 0.10f), mGold);
            Box("Frame_Bottom", sg, new Vector3(sx, 2.68f, -5.79f), new Vector3(2.54f, 0.065f, 0.10f), mGold);
            Box("Frame_Left", sg, new Vector3(sx - 1.22f, 3.08f, -5.79f), new Vector3(0.065f, 0.72f, 0.10f), mGold);
            Box("Frame_Right", sg, new Vector3(sx + 1.22f, 3.08f, -5.79f), new Vector3(0.065f, 0.72f, 0.10f), mGold);
            L("Wall shelves + 15 decorated presents + two-line SANTA'S WORKSHOP sign built (frame screen x ~0.222..0.390)");
        }

        private static void BuildWreathAndGarlands()
        {
            var g = Group("WreathSwags", root);
            // Swags stay low enough (world y <= 2.68) that they pass below the top-centre HUD progress strip.
            Swag(g, "Swag_Left", new Vector3(2.86f, 2.52f, -5.76f), new Vector3(0.35f, 2.34f, -5.75f), 0.26f, 0.18f, 4, true, mBulbWarm);
            Swag(g, "Swag_Right", new Vector3(0.35f, 2.34f, -5.75f), new Vector3(-0.30f, 2.50f, -5.76f), 0.15f, 0.14f, 2, true, mBulbWarm);
            MeshObj("WallStar_1", g, starMesh, new Vector3(1.35f, 2.25f, -5.835f), Vector3.one * 0.24f, mGold);
            MeshObj("WallStar_2", g, starMesh, new Vector3(2.22f, 2.25f, -5.835f), Vector3.one * 0.22f, mGold);
            L("Wreath swags + wall stars built");
        }

        private static void BuildTree()
        {
            var g = Group("ChristmasTree", root);
            // Moved inward from x=-5.05 to x=-4.72 so the whole tree (canopy, star, presents)
            // sits comfortably inside the frame: screen x ~0.85..0.955, y(top) ~0.27..0.52.
            Vector3 tp = new Vector3(-4.72f, 0f, -4.95f);
            Cyl("Skirt", g, tp + new Vector3(0, 0.012f, 0), 0.54f, 0.024f, mFabricRed);
            Cyl("Trunk", g, tp + new Vector3(0, 0.21f, 0), 0.09f, 0.42f, mTrunk);
            float[] baseY = { 0.36f, 0.70f, 1.00f, 1.26f, 1.48f, 1.66f };
            float[] H = { 0.58f, 0.50f, 0.44f, 0.36f, 0.30f, 0.18f };
            float[] R = { 0.56f, 0.48f, 0.40f, 0.31f, 0.23f, 0.15f };
            int[] baubles = { 5, 4, 4, 3, 3, 2 };
            Material[] baubleMats = { mBowRed, mGold, mCream, mBaubleBlue };
            for (int i = 0; i < baseY.Length; i++)
            {
                MeshObj("Tier_" + i, g, coneMesh, tp + new Vector3(0, baseY[i], 0), new Vector3(R[i], H[i], R[i]), mTreeGreen);
                for (int k = 0; k < baubles[i]; k++)
                {
                    float frac = 0.34f + 0.56f * ((k * 0.37f + i * 0.21f) % 1f);
                    float ang = (k / (float)baubles[i]) * Mathf.PI * 2f + i * 0.9f + 0.4f;
                    float rs = R[i] * (1f - frac * 0.93f) * 0.98f;
                    Vector3 pos = tp + new Vector3(Mathf.Cos(ang) * rs, baseY[i] + frac * H[i], Mathf.Sin(ang) * rs);
                    float br = 0.044f + 0.016f * (float)rnd.NextDouble();
                    Sphere("Bauble", g, pos, Vector3.one * (br * 2f), baubleMats[(k + i) % baubleMats.Length]);
                }
                for (int k = 0; k < 2; k++)
                {
                    float frac = 0.28f + 0.52f * ((k * 0.47f + i * 0.23f) % 1f);
                    float ang = (k / 2f) * Mathf.PI * 2f + i * 1.3f + 1.1f;
                    float rs = R[i] * (1f - frac * 0.93f) * 1.0f;
                    Vector3 pos = tp + new Vector3(Mathf.Cos(ang) * rs, baseY[i] + frac * H[i], Mathf.Sin(ang) * rs);
                    Bulb(g, "TreeLight", pos, 0.026f, (k + i) % 3 == 0 ? mBulbRed : mBulbWarm);
                }
            }
            MeshObj("StarTopper", g, starMesh, tp + new Vector3(0, 1.90f, 0), Vector3.one * 0.20f, mBulbGold);
            Present("Tree_P1", g, tp + new Vector3(-0.31f, 0.02f, 0.49f), new Vector3(0.36f, 0.26f, 0.30f), 12f, mWrapRed, mRibbonGold);
            Present("Tree_P2", g, tp + new Vector3(0.15f, 0.02f, 0.59f), new Vector3(0.30f, 0.24f, 0.26f), -8f, mWrapGreen, mRibbonCream);
            Present("Tree_P2b", g, tp + new Vector3(0.16f, 0.26f, 0.59f), new Vector3(0.18f, 0.14f, 0.18f), 15f, mWrapCream, mRibbonRed);
            Present("Tree_P3", g, tp + new Vector3(0.43f, 0.02f, 0.33f), new Vector3(0.26f, 0.32f, 0.24f), 6f, mWrapGold, mRibbonRed);
            Present("Tree_P4", g, tp + new Vector3(-0.39f, 0.02f, 0.13f), new Vector3(0.24f, 0.20f, 0.22f), 20f, mWrapBlue, mRibbonGold);
            Present("Tree_P5", g, tp + new Vector3(0.05f, 0.02f, 0.37f), new Vector3(0.20f, 0.17f, 0.20f), -14f, mWrapCream, mRibbonGreen);
            L("Christmas tree built at " + V(tp) + " (moved inward; fully inside camera, below top-right HUD)");
        }

        private static void BuildStorageRackDressing()
        {
            var g = Group("StorageRackDressing", root);
            Box("Plinth", g, new Vector3(5.10f, 0.05f, -2.20f), new Vector3(2.46f, 0.10f, 0.64f), mBeam);
            Box("Side_L", g, new Vector3(3.94f, 1.075f, -2.20f), new Vector3(0.08f, 2.16f, 0.62f), mShelf);
            Box("Side_R", g, new Vector3(6.26f, 1.075f, -2.20f), new Vector3(0.08f, 2.16f, 0.62f), mShelf);
            Box("Shelf_Bottom", g, new Vector3(5.10f, 0.65f, -2.20f), new Vector3(2.30f, 0.05f, 0.60f), mShelf);
            Box("Shelf_Middle", g, new Vector3(5.10f, 1.55f, -2.20f), new Vector3(2.30f, 0.05f, 0.60f), mShelf);
            Box("Shelf_Top", g, new Vector3(5.10f, 2.10f, -2.20f), new Vector3(2.30f, 0.05f, 0.60f), mShelf);
            Box("Divider", g, new Vector3(5.10f, 1.3875f, -2.20f), new Vector3(0.05f, 1.42f, 0.58f), mShelf);
            Box("Pediment", g, new Vector3(5.10f, 2.17f, -2.20f), new Vector3(2.48f, 0.08f, 0.68f), mBeam);
            Sphere("Finial_L", g, new Vector3(3.94f, 2.32f, -2.20f), Vector3.one * 0.14f, mGold);
            Sphere("Finial_R", g, new Vector3(6.26f, 2.32f, -2.20f), Vector3.one * 0.14f, mGold);
            // GIFTS sign
            var sg = Group("Sign_Gifts", g);
            Box("Board", sg, new Vector3(5.10f, 2.42f, -2.12f), new Vector3(1.06f, 0.30f, 0.05f), mSignGifts);
            Box("Frame_Top", sg, new Vector3(5.10f, 2.585f, -2.11f), new Vector3(1.14f, 0.04f, 0.07f), mGold);
            Box("Frame_Bottom", sg, new Vector3(5.10f, 2.255f, -2.11f), new Vector3(1.14f, 0.04f, 0.07f), mGold);
            Box("Frame_Left", sg, new Vector3(4.55f, 2.42f, -2.11f), new Vector3(0.04f, 0.30f, 0.07f), mGold);
            Box("Frame_Right", sg, new Vector3(5.65f, 2.42f, -2.11f), new Vector3(0.04f, 0.30f, 0.07f), mGold);
            Box("Post_L", sg, new Vector3(4.70f, 2.245f, -2.13f), new Vector3(0.05f, 0.14f, 0.05f), mBeam);
            Box("Post_R", sg, new Vector3(5.50f, 2.245f, -2.13f), new Vector3(0.05f, 0.14f, 0.05f), mBeam);
            // presents on the top shelf
            Present("RackTop_P1", g, new Vector3(4.26f, 2.15f, -2.18f), new Vector3(0.30f, 0.22f, 0.26f), 6f, mWrapRed, mRibbonGold);
            Present("RackTop_P2", g, new Vector3(5.84f, 2.15f, -2.18f), new Vector3(0.28f, 0.26f, 0.24f), -6f, mWrapGreen, mRibbonCream);
            // ribbon bow on the pediment centre
            var bow = Group("RackBow", g);
            bow.position = new Vector3(5.10f, 2.21f, -1.83f);
            BowLocal(bow, Vector3.zero, 0.34f, mBowRed);
            // warm bulbs along the top shelf front
            for (int i = 0; i < 8; i++)
                Bulb(g, "RackBulb", new Vector3(4.02f + i * 0.31f, 2.145f, -1.895f), 0.022f, i % 3 == 1 ? mBulbRed : mBulbWarm);
            L("Storage rack dressed (shelves at slot heights 0.675/1.575, sides, sign, top presents)");
        }

        private static void BuildConveyorDressing()
        {
            var g = Group("ConveyorDressing", root);
            float yFront = -2.54f, yBack = -3.46f;
            // Side frame beams + gold trim
            Box("Frame_Front", g, new Vector3(0.20f, 0.56f, yFront), new Vector3(7.10f, 0.16f, 0.08f), mRed);
            Box("Frame_Back", g, new Vector3(0.20f, 0.56f, yBack), new Vector3(7.10f, 0.16f, 0.08f), mMetalGreen);
            Box("Frame_Front_Gold", g, new Vector3(0.20f, 0.655f, yFront), new Vector3(7.10f, 0.03f, 0.09f), mGold);
            Box("Frame_Back_Gold", g, new Vector3(0.20f, 0.655f, yBack), new Vector3(7.10f, 0.03f, 0.09f), mGold);
            Box("Stretcher", g, new Vector3(0.20f, 0.16f, -3.0f), new Vector3(6.90f, 0.06f, 0.06f), mMetalGreen);
            // Leg bents
            foreach (float x in new[] { -3.0f, -1.35f, 0.30f, 1.95f, 3.45f })
            {
                foreach (float z in new[] { -2.72f, -3.28f })
                {
                    Box("LegPost", g, new Vector3(x, 0.25f, z), new Vector3(0.08f, 0.50f, 0.08f), mMetalGreen);
                    Box("FootPlate", g, new Vector3(x, 0.015f, z), new Vector3(0.18f, 0.03f, 0.18f), mGold);
                }
                Box("LegBrace", g, new Vector3(x, 0.22f, -3.0f), new Vector3(0.06f, 0.06f, 0.64f), mMetalGreen);
                Box("LegTop", g, new Vector3(x, 0.50f, -3.0f), new Vector3(0.09f, 0.08f, 0.86f), mMetalGreen);
            }
            // End drums (visible rollers)
            Cyl("EndRoller_Entry", g, new Vector3(-3.31f, 0.62f, -3.0f), 0.11f, 0.86f, mRollerSteel, new Vector3(90f, 0f, 0f));
            Cyl("EndRoller_Exit", g, new Vector3(3.72f, 0.62f, -3.0f), 0.11f, 0.86f, mRollerSteel, new Vector3(90f, 0f, 0f));
            // Near-side guard rail
            foreach (float x in new[] { -3.15f, -2.06f, -0.97f, 0.12f, 1.21f, 2.30f, 3.39f })
            {
                Box("RailPost_F", g, new Vector3(x, 0.72f, -2.50f), new Vector3(0.045f, 0.18f, 0.045f), mRed);
                Box("RailPost_B", g, new Vector3(x, 0.72f, -3.50f), new Vector3(0.045f, 0.18f, 0.045f), mRed);
            }
            Cyl("GuardRail_Front", g, new Vector3(0.20f, 0.80f, -2.50f), 0.03f, 6.90f, mRed, new Vector3(0f, 0f, 90f));
            // far-side rail in two segments (clear of the wrapping machine footprint)
            Cyl("GuardRail_BackL", g, new Vector3(-2.25f, 0.80f, -3.50f), 0.03f, 2.20f, mRed, new Vector3(0f, 0f, 90f));
            Cyl("GuardRail_BackR", g, new Vector3(2.55f, 0.80f, -3.50f), 0.03f, 1.90f, mRed, new Vector3(0f, 0f, 90f));
            // Control box at the entry side
            var cb = Group("ControlBox", g);
            Box("Body", cb, new Vector3(-2.85f, 0.42f, -2.50f), new Vector3(0.32f, 0.26f, 0.16f), mMetalGreen);
            Box("Fascia", cb, new Vector3(-2.85f, 0.42f, -2.415f), new Vector3(0.26f, 0.19f, 0.02f), mCream);
            Cyl("Btn_Start", cb, new Vector3(-2.925f, 0.44f, -2.40f), 0.032f, 0.025f, mBulbGreen, new Vector3(90f, 0f, 0f));
            Cyl("Btn_Stop", cb, new Vector3(-2.845f, 0.44f, -2.40f), 0.032f, 0.025f, mBulbRed, new Vector3(90f, 0f, 0f));
            Cyl("Gauge", cb, new Vector3(-2.76f, 0.42f, -2.40f), 0.055f, 0.025f, mGold, new Vector3(90f, 0f, 0f));
            Cyl("GaugeFace", cb, new Vector3(-2.76f, 0.42f, -2.385f), 0.042f, 0.022f, mCream, new Vector3(90f, 0f, 0f));
            // Exit-side motor + wheel
            Box("Motor", g, new Vector3(3.42f, 0.34f, -3.20f), new Vector3(0.30f, 0.28f, 0.30f), mMetalGreen);
            Cyl("Wheel", g, new Vector3(3.42f, 0.40f, -2.50f), 0.10f, 0.05f, mGold, new Vector3(90f, 0f, 0f));
            Cyl("WheelHub", g, new Vector3(3.42f, 0.40f, -2.47f), 0.035f, 0.05f, mRed, new Vector3(90f, 0f, 0f));
            // Infeed bridge from belt into the machine mouth
            Box("InfeedBridge", g, new Vector3(0.62f, 0.648f, -3.52f), new Vector3(1.10f, 0.03f, 0.34f), mMetalGreen);
            Box("InfeedBridge_Gold", g, new Vector3(0.62f, 0.666f, -3.53f), new Vector3(1.14f, 0.015f, 0.03f), mGold);
            L("Conveyor dressing built (frame, 5 leg bents, end drums, guard rails, control box, motor)");
        }

        private static void BuildWrappingStation()
        {
            var g = Group("WrappingStation", root);
            float zP = -3.42f;
            // Arch posts
            foreach (float x in new[] { 1.58f, -0.34f })
            {
                Box("ArchPost", g, new Vector3(x, 1.03f, zP), new Vector3(0.10f, 2.06f, 0.10f), mRed);
                Box("ArchPlinth", g, new Vector3(x, 0.06f, zP), new Vector3(0.18f, 0.12f, 0.18f), mGold);
                Box("ArchBand", g, new Vector3(x, 1.30f, zP), new Vector3(0.125f, 0.045f, 0.125f), mGold);
                Sphere("ArchFinial", g, new Vector3(x, 2.14f, zP), Vector3.one * 0.11f, mGold);
            }
            Box("ArchBeam", g, new Vector3(0.62f, 2.04f, zP), new Vector3(2.22f, 0.12f, 0.12f), mRed);
            Box("ArchBeam_Gold", g, new Vector3(0.62f, 2.04f, zP), new Vector3(2.24f, 0.035f, 0.128f), mGold);
            // WRAPPING STATION sign on the beam front
            var sg = Group("Sign_Station", g);
            Box("Board", sg, new Vector3(0.62f, 2.04f, -3.335f), new Vector3(1.34f, 0.34f, 0.05f), mSignStation);
            Box("Frame_Top", sg, new Vector3(0.62f, 2.225f, -3.33f), new Vector3(1.42f, 0.035f, 0.065f), mGold);
            Box("Frame_Bottom", sg, new Vector3(0.62f, 1.855f, -3.33f), new Vector3(1.42f, 0.035f, 0.065f), mGold);
            Box("Frame_Left", sg, new Vector3(-0.075f, 2.04f, -3.33f), new Vector3(0.035f, 0.34f, 0.065f), mGold);
            Box("Frame_Right", sg, new Vector3(1.315f, 2.04f, -3.33f), new Vector3(0.035f, 0.34f, 0.065f), mGold);
            // Cantilever arm + actuator housing carrying the clamp arm
            Box("Cantilever", g, new Vector3(0.60f, 1.93f, -3.11f), new Vector3(0.12f, 0.10f, 0.62f), mRed);
            Box("Cantilever_Band", g, new Vector3(0.60f, 1.93f, -2.95f), new Vector3(0.135f, 0.115f, 0.045f), mGold);
            Box("ActuatorHousing", g, new Vector3(0.60f, 1.65f, -3.0f), new Vector3(0.22f, 0.30f, 0.22f), mMetalGreen);
            Box("ActuatorCollar", g, new Vector3(0.60f, 1.49f, -3.0f), new Vector3(0.26f, 0.04f, 0.26f), mGold);
            Cyl("PistonRod", g, new Vector3(0.60f, 1.465f, -3.0f), 0.025f, 0.06f, mRollerSteel);
            // Roller bracket to the arch post
            Box("RollerArm", g, new Vector3(1.31f, 1.05f, -3.0f), new Vector3(0.56f, 0.06f, 0.06f), mMetalGreen);
            Cyl("RollerPivot", g, new Vector3(1.045f, 1.05f, -3.0f), 0.055f, 0.07f, mGold, new Vector3(0f, 0f, 90f));
            // Machine mouth framing directly behind the belt wrap point (ties conveyor -> gift -> machine)
            Box("Mouth_Recess", g, new Vector3(0.62f, 0.94f, -3.348f), new Vector3(1.06f, 0.92f, 0.012f), mMachineInterior);
            Box("Mouth_JambL", g, new Vector3(0.07f, 0.94f, -3.325f), new Vector3(0.08f, 0.96f, 0.06f), mRed);
            Box("Mouth_JambR", g, new Vector3(1.17f, 0.94f, -3.325f), new Vector3(0.08f, 0.96f, 0.06f), mRed);
            Box("Mouth_Lintel", g, new Vector3(0.62f, 1.43f, -3.325f), new Vector3(1.26f, 0.08f, 0.06f), mGold);
            // Working wrapping-machine interior (shallow relief, z <= -3.29 so it never blocks the
            // gift path: the wrapped gift's back face is at z = -3.25).
            var mg = Group("MachineInterior", g);
            Box("BackPanel", mg, new Vector3(0.62f, 0.945f, -3.352f), new Vector3(1.06f, 0.92f, 0.02f), mMachineInterior);
            Box("SidePanelL", mg, new Vector3(0.25f, 0.97f, -3.338f), new Vector3(0.26f, 0.80f, 0.014f), mCream);
            Box("SidePanelR", mg, new Vector3(0.99f, 0.97f, -3.338f), new Vector3(0.26f, 0.80f, 0.014f), mCream);
            // wrapping-paper roll across the top with a hanging sheet and gold hem
            Cyl("PaperRoll", mg, new Vector3(0.62f, 1.30f, -3.335f), 0.068f, 0.84f, mWrapRed, new Vector3(0f, 0f, 90f));
            Cyl("PaperRollCapL", mg, new Vector3(0.20f, 1.30f, -3.335f), 0.046f, 0.035f, mGold, new Vector3(0f, 0f, 90f));
            Cyl("PaperRollCapR", mg, new Vector3(1.04f, 1.30f, -3.335f), 0.046f, 0.035f, mGold, new Vector3(0f, 0f, 90f));
            Box("PaperSheet", mg, new Vector3(0.62f, 1.155f, -3.336f), new Vector3(0.54f, 0.19f, 0.012f), mWrapRed);
            Box("PaperSheetHem", mg, new Vector3(0.62f, 1.068f, -3.332f), new Vector3(0.54f, 0.022f, 0.014f), mGold);
            // internal guide rollers at the mouth sides with gold collars
            Cyl("GuideRollerL", mg, new Vector3(0.16f, 0.98f, -3.322f), 0.042f, 0.62f, mRollerSteel);
            Cyl("GuideRollerR", mg, new Vector3(1.08f, 0.98f, -3.322f), 0.042f, 0.62f, mRollerSteel);
            Cyl("GuideCollarL", mg, new Vector3(0.16f, 1.30f, -3.322f), 0.050f, 0.03f, mGold);
            Cyl("GuideCollarR", mg, new Vector3(1.08f, 1.30f, -3.322f), 0.050f, 0.03f, mGold);
            // infeed rollers along the bottom of the opening
            Cyl("InfeedRollerA", mg, new Vector3(0.62f, 0.705f, -3.326f), 0.028f, 0.94f, mRollerSteel, new Vector3(0f, 0f, 90f));
            Cyl("InfeedRollerB", mg, new Vector3(0.62f, 0.770f, -3.326f), 0.028f, 0.94f, mRollerSteel, new Vector3(0f, 0f, 90f));
            // ribbon spools with strands running down to the infeed rollers
            Cyl("RibbonSpoolL", mg, new Vector3(0.26f, 1.16f, -3.330f), 0.085f, 0.035f, mRibbonGold, new Vector3(90f, 0f, 0f));
            Cyl("RibbonSpoolR", mg, new Vector3(0.965f, 1.16f, -3.330f), 0.085f, 0.035f, mRibbonRed, new Vector3(90f, 0f, 0f));
            Cyl("RibbonSpoolHubL", mg, new Vector3(0.26f, 1.16f, -3.325f), 0.030f, 0.045f, mCream, new Vector3(90f, 0f, 0f));
            Cyl("RibbonSpoolHubR", mg, new Vector3(0.965f, 1.16f, -3.325f), 0.030f, 0.045f, mCream, new Vector3(90f, 0f, 0f));
            Box("RibbonStrandL", mg, new Vector3(0.275f, 0.985f, -3.334f), new Vector3(0.028f, 0.30f, 0.010f), mRibbonGold);
            Box("RibbonStrandR", mg, new Vector3(0.965f, 0.985f, -3.334f), new Vector3(0.028f, 0.30f, 0.010f), mRibbonRed);
            // warm work-light strip + bulbs + gold star emblem on the hanging sheet
            Box("LampStrip", mg, new Vector3(0.62f, 1.378f, -3.332f), new Vector3(0.86f, 0.022f, 0.020f), mMachineLamp);
            Bulb(mg, "InteriorBulbL", new Vector3(0.165f, 1.345f, -3.330f), 0.028f, mBulbWarm);
            Bulb(mg, "InteriorBulbR", new Vector3(1.075f, 1.345f, -3.330f), 0.028f, mBulbWarm);
            Box("CenterStripeL", mg, new Vector3(0.38f, 0.98f, -3.340f), new Vector3(0.028f, 0.72f, 0.010f), mGold);
            Box("CenterStripeR", mg, new Vector3(0.86f, 0.98f, -3.340f), new Vector3(0.028f, 0.72f, 0.010f), mGold);
            MeshObj("InteriorStar", mg, starMesh, new Vector3(0.62f, 0.99f, -3.302f), Vector3.one * 0.26f, mBulbGold);
            // Big bow on the arch beam centre
            var bow = Group("ArchBow", g);
            bow.position = new Vector3(0.62f, 2.115f, -3.34f);
            BowLocal(bow, Vector3.zero, 0.52f, mBowRed);
            // Small garland along the beam underside flanking the sign
            // Paper-roll stand beside the machine (screen-left of station)
            var sr = Group("PaperRollStand", g);
            Box("Base", sr, new Vector3(2.38f, 0.03f, -4.35f), new Vector3(0.42f, 0.06f, 0.42f), mBeam);
            Box("Post", sr, new Vector3(2.38f, 0.62f, -4.35f), new Vector3(0.07f, 1.18f, 0.07f), mBeam);
            Material[] rolls = { mWrapRed, mWrapGreen, mWrapGold };
            for (int i = 0; i < 3; i++)
            {
                float y = 0.56f + i * 0.30f;
                Cyl("Peg", sr, new Vector3(2.44f, y, -4.35f), 0.025f, 0.44f, mRollerSteel, new Vector3(0f, 0f, 90f));
                Cyl("PaperRoll", sr, new Vector3(2.52f, y, -4.35f), 0.095f, 0.42f, rolls[i], new Vector3(0f, 0f, 90f));
            }
            // Ribbon spool caddy on the floor near the station right post
            var caddy = Group("RibbonCaddy", g);
            Box("Base", caddy, new Vector3(-1.20f, 0.03f, -3.72f), new Vector3(0.36f, 0.06f, 0.30f), mBeam);
            Box("Post", caddy, new Vector3(-1.20f, 0.30f, -3.72f), new Vector3(0.06f, 0.54f, 0.06f), mBeam);
            Cyl("Spool_Red", caddy, new Vector3(-1.09f, 0.42f, -3.72f), 0.075f, 0.10f, mRibbonRed, new Vector3(0f, 0f, 90f));
            Cyl("Spool_Gold", caddy, new Vector3(-1.29f, 0.34f, -3.72f), 0.075f, 0.10f, mRibbonGold, new Vector3(0f, 0f, 90f));
            Cyl("Spool_Cream", caddy, new Vector3(-1.09f, 0.22f, -3.72f), 0.065f, 0.10f, mRibbonCream, new Vector3(0f, 0f, 90f));
            L("Wrapping station built (arch, sign, actuator housing, roller bracket, mouth frame, working interior diorama, paper roll stand, ribbon caddy)");
        }

        private static void BuildFloorAndMiscProps()
        {
            var g = Group("FloorProps", root);
            // Decorated gift pile against the back wall between the window post and the tree
            // (outside the playable strip x > -2.6 so the elf can never walk into it).
            Present("Pile_P1", g, new Vector3(-3.58f, 0.004f, -5.30f), new Vector3(0.34f, 0.28f, 0.30f), 8f, mWrapCream, mRibbonRed);
            Present("Pile_P1b", g, new Vector3(-3.57f, 0.284f, -5.28f), new Vector3(0.20f, 0.15f, 0.18f), -12f, mWrapRed, mRibbonGold);
            Present("Pile_P2", g, new Vector3(-3.28f, 0.004f, -5.10f), new Vector3(0.26f, 0.22f, 0.24f), -6f, mWrapGreen, mRibbonGold);
            Present("Pile_P3", g, new Vector3(-3.34f, 0.004f, -5.42f), new Vector3(0.22f, 0.30f, 0.22f), 4f, mWrapGold, mRibbonGreen);
            Present("Pile_P4", g, new Vector3(-3.72f, 0.004f, -5.05f), new Vector3(0.24f, 0.20f, 0.22f), 14f, mWrapBlue, mRibbonCream);
            L("Floor props built (decorated gift pile between window post and tree)");
        }

        private static void BuildFairyLights()
        {
            var g = Group("StringLights", root);
            // String-light swags across the top of the back wall
            float[] hooks = { -5.60f, -4.20f, -2.80f, -1.40f, 0.00f, 1.40f, 2.80f, 4.20f, 5.60f };
            for (int i = 0; i < hooks.Length - 1; i++)
            {
                Vector3 a = new Vector3(hooks[i], 3.84f, -5.71f);
                Vector3 b = new Vector3(hooks[i + 1], 3.84f, -5.71f);
                int n = 3;
                for (int k = 1; k <= n + 1; k++)
                {
                    float t = k / (float)(n + 2);
                    Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (0.24f * 4f * t * (1f - t));
                    Material bm = ((i + k) % 5 == 1) ? mBulbRed : (((i + k) % 5 == 3) ? mBulbGreen : (k % 2 == 0 ? mBulbWarm : mBulbGold));
                    Bulb(g, "TopBulb", p, 0.032f, bm);
                }
                // little clips
                Sphere("Clip", g, a, Vector3.one * 0.06f, mGold);
            }
            Sphere("Clip", g, new Vector3(hooks[hooks.Length - 1], 3.84f, -5.71f), Vector3.one * 0.06f, mGold);
            // Window frame lights (window centre world x=-1.50, half width 1.05)
            for (int i = 0; i < 9; i++)
            {
                float x = -2.55f + i * 0.2625f;
                Bulb(g, "WindowBulb_Top", new Vector3(x, 3.36f, -5.74f), 0.028f, (i % 3 == 1) ? mBulbRed : mBulbWarm);
            }
            for (int i = 0; i < 4; i++)
            {
                float y = 1.92f + i * 0.32f;
                Bulb(g, "WindowBulb_L", new Vector3(-2.54f, y, -5.72f), 0.026f, mBulbWarm);
                Bulb(g, "WindowBulb_R", new Vector3(-0.46f, y, -5.72f), 0.026f, mBulbGold);
            }
            // Arch lights
            for (int i = 0; i < 7; i++)
            {
                float x = -0.20f + i * 0.275f;
                Bulb(g, "ArchBulb", new Vector3(x, 2.11f, -3.35f), 0.026f, (i % 2 == 0) ? mBulbWarm : mBulbGold);
            }
            L("String lights built");
        }

        // ============================================================ validation
        private static (float x, float y, float z) Vp(Camera cam, float aspect, Vector3 p)
        {
            Vector3 v = cam.worldToCameraMatrix.MultiplyPoint(p);
            float tv = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float th = tv * aspect;
            float depth = -v.z;
            if (depth <= 0.0001f) return (99f, 99f, depth);
            return (0.5f + 0.5f * (v.x / (depth * th)), 0.5f + 0.5f * (v.y / (depth * tv)), depth);
        }

        private static void ValidateAndReport()
        {
            var cam = Camera.main;
            if (cam == null) { L("ERROR MainCamera missing"); return; }
            var rig = cam.GetComponent<WorkshopCameraRig>();
            if (rig != null)
            {
                rig.ApplyFraming();
                var issues = rig.ValidateFraming();
                L("ValidateFraming (current editor aspect " + F(cam.aspect) + ") issues=" + issues.Count + (issues.Count > 0 ? "\n  " + string.Join("\n  ", issues) : ""));
            }
            // 16:9 / 4:3 viewport checks for the campaign-critical landmarks
            var pts = new List<(string, Vector3)>();
            foreach (string n in new[] { "Entry", "WrapPoint", "Exit", "Elf", "StorageRack" })
            {
                var go = GameObject.Find(n);
                if (go != null) pts.Add((n, go.transform.position));
            }
            for (int i = 0; i < 4; i++) { var go = GameObject.Find("GiftStorage/Slot_" + i); if (go != null) pts.Add(("Slot_" + i, go.transform.position)); }
            var rackGo = GameObject.Find("StorageRack");
            if (rackGo != null)
            {
                var rb = rackGo.GetComponent<Renderer>().bounds;
                pts.Add(("RackTopLeft", new Vector3(rb.min.x, rb.max.y, rb.center.z)));
                pts.Add(("RackTopRight", new Vector3(rb.max.x, rb.max.y, rb.center.z)));
                pts.Add(("RackBottomLeft", new Vector3(rb.min.x, rb.min.y, rb.center.z)));
                pts.Add(("RackBottomRight", new Vector3(rb.max.x, rb.min.y, rb.center.z)));
            }
            foreach (float a in new[] { 16f / 9f, 4f / 3f })
            {
                var bad = new List<string>();
                foreach (var (n, p) in pts)
                {
                    var v = Vp(cam, a, p);
                    if (v.z <= 0.1f || v.x < 0.02f || v.x > 0.98f || v.y < 0.02f || v.y > 0.98f)
                        bad.Add(n + " " + V(p) + " -> (" + F(v.x) + "," + F(v.y) + ")");
                }
                L("Framing " + F(a) + " aspect bad=" + bad.Count + (bad.Count > 0 ? " :: " + string.Join(" | ", bad) : ""));
            }
            // all renderers URP / no null materials
            int rends = 0, badMat = 0; var nonUrp = new HashSet<string>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                rends++;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { badMat++; continue; }
                    if (m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline")) nonUrp.Add(m.name);
                }
            }
            var newRootGo = GameObject.Find(NewRoot);
            int newRends = newRootGo != null ? newRootGo.GetComponentsInChildren<Renderer>(true).Length : 0;
            L("Renderers total=" + rends + " new=" + newRends + " nullMaterials=" + badMat + " nonUrp=" + nonUrp.Count + (nonUrp.Count > 0 ? " [" + string.Join(",", nonUrp) + "]" : ""));
            // light summary
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                L("LIGHT " + l.name + " type=" + l.type + " color=(" + F(l.color.r) + "," + F(l.color.g) + "," + F(l.color.b) + ") i=" + F(l.intensity) + " range=" + F(l.range) + " shadows=" + l.shadows);
            // machine bounds
            Bounds mb = new Bounds(); bool first = true; int mp = 0;
            var cw = GameObject.Find("ChristmasWorkshop");
            if (cw != null)
                foreach (Transform c in cw.transform)
                {
                    if (!c.name.StartsWith("part_")) continue;
                    var r = c.GetComponent<Renderer>(); if (r == null) continue;
                    if (Mathf.Abs(c.position.x - 0.62f) > 1.6f || Mathf.Abs(c.position.z + 4.05f) > 1.6f) continue;
                    if (first) { mb = r.bounds; first = false; } else mb.Encapsulate(r.bounds);
                    mp++;
                }
            L("MachineCheck parts=" + mp + " center=" + V(mb.center) + " size=" + V(mb.size) + " min=" + V(mb.min) + " max=" + V(mb.max));
            var elf = GameObject.Find("Elf");
            if (elf != null)
            {
                var wrap = GameObject.Find("WrapPoint");
                float d = wrap != null ? Vector3.Distance(elf.transform.position, wrap.transform.position) : -1f;
                L("ElfCheck pos=" + V(elf.transform.position) + " distToWrap=" + F(d));
            }
            L("Palette check: wall=" + mPlaster.name + " wainscot=" + mWainscot.name + " floor=" + mFloor.name + " belt=" + mBelt.name + " tree=" + mTreeGreen.name + " window=" + mWindow.name);
        }
    }
}
