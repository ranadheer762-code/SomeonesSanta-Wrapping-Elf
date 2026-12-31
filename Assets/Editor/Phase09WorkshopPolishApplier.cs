using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SomeoneSanta.Gameplay;

namespace Phase09.EditorTools
{
    public static class Phase09WorkshopPolishApplier
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private const string PolishRootName = "Phase09_Polish";
        private const string MatDir = "Assets/Materials/Phase07";
        private static readonly StringBuilder log = new StringBuilder();
        private static void L(string m){ log.AppendLine(m); Debug.Log("[P9Polish] "+m); }

        private static string StageRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");

        public static void Apply()
        {
            log.Clear();
            Directory.CreateDirectory(ReportsDir);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Remove previous polish root (idempotent)
            var prev = GameObject.Find(PolishRootName);
            if (prev != null) Object.DestroyImmediate(prev);

            var polish = new GameObject(PolishRootName);

            // 1. Conveyor support + rails
            PolishConveyor(polish.transform);

            // 2. Environment dressing
            AddChristmasTree(polish.transform, new Vector3(-4.6f, 0f, -5.0f));
            AddShelves(polish.transform);
            AddWallDecor(polish.transform);
            AddGarlandStrings(polish.transform);
            AddGiftBoxes(polish.transform);

            // 3. Materials / colors
            PolishMaterials();

            // 4. Lighting palette
            PolishLighting();

            // 5. Elf spawn slightly further from conveyor
            PolishElfSpawn();

            // 6. Gift box presentation on table
            PolishGiftTables();

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            L("Scene saved=" + saved);
            L("PHASE09_WORKSHOP_POLISH_APPLIED");
            File.WriteAllText(Path.Combine(ReportsDir, "PHASE_09_WORKSHOP_POLISH_APPLIER_LOG.txt"), log.ToString());
        }

        // ---------- conveyor ----------
        private static void PolishConveyor(Transform parent)
        {
            var belt = GameObject.Find("BeltSurface");
            if (belt == null) { L("WARN BeltSurface missing"); return; }
            Vector3 bp = belt.transform.position;
            Vector3 bs = belt.transform.localScale; // 7,0.08,0.8
            float len = bs.x; // along X
            float height = bp.y - bs.y*0.5f; // belt bottom
            float legH = height; // to floor
            // 4 support legs
            float[] xs = new float[]{ -len*0.4f, -len*0.15f, len*0.15f, len*0.4f };
            foreach (var x in xs)
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = "Conv_Leg";
                leg.transform.SetParent(parent, false);
                leg.transform.position = new Vector3(bp.x + x, legH*0.5f, bp.z);
                leg.transform.localScale = new Vector3(0.08f, legH*0.5f, 0.08f);
                var r = leg.GetComponent<Renderer>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Roller.mat");
                if (r != null && mat != null) r.sharedMaterial = mat;
                var col = leg.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
            }
            // Side rails
            foreach (float zOff in new float[]{ -bs.z*0.5f - 0.03f, bs.z*0.5f + 0.03f })
            {
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "Conv_Rail";
                rail.transform.SetParent(parent, false);
                rail.transform.position = new Vector3(bp.x, bp.y + bs.y*0.5f + 0.06f, bp.z + zOff);
                rail.transform.localScale = new Vector3(len, 0.06f, 0.04f);
                var r = rail.GetComponent<Renderer>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Roller.mat");
                if (r != null && mat != null) r.sharedMaterial = mat;
                var col = rail.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
            }
            // Cross frame under belt
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Conv_Frame";
            frame.transform.SetParent(parent, false);
            frame.transform.position = new Vector3(bp.x, height - 0.04f, bp.z);
            frame.transform.localScale = new Vector3(len*0.95f, 0.08f, bs.z + 0.1f);
            var fr = frame.GetComponent<Renderer>();
            var fmat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Wall_Dark.mat");
            if (fr != null && fmat != null) fr.sharedMaterial = fmat;
            var fcol = frame.GetComponent<Collider>(); if (fcol != null) Object.DestroyImmediate(fcol);
            L("Conveyor support legs/rails/frame added");
        }

        // ---------- tree ----------
        private static void AddChristmasTree(Transform parent, Vector3 pos)
        {
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "P9_TreeTrunk";
            trunk.transform.SetParent(parent, false);
            trunk.transform.position = new Vector3(pos.x, 0.4f, pos.z);
            trunk.transform.localScale = new Vector3(0.2f, 0.8f, 0.2f);
            var tr = trunk.GetComponent<Renderer>();
            var tmat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Wall_Dark.mat");
            if (tr != null && tmat != null) tr.sharedMaterial = tmat;
            var tcol = trunk.GetComponent<Collider>(); if (tcol != null) Object.DestroyImmediate(tcol);

            float[] sizes = new float[]{ 1.6f, 1.3f, 1.0f };
            float[] ys = new float[]{ 1.0f, 1.7f, 2.3f };
            for (int i=0;i<3;i++)
            {
                var cone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cone.name = "P9_TreeLayer"+i;
                cone.transform.SetParent(parent, false);
                cone.transform.position = new Vector3(pos.x, ys[i], pos.z);
                cone.transform.localScale = new Vector3(sizes[i], sizes[i]*0.7f, sizes[i]);
                var cr = cone.GetComponent<Renderer>();
                var cmat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Tree.mat");
                if (cr != null && cmat != null) cr.sharedMaterial = cmat;
                var ccol = cone.GetComponent<Collider>(); if (ccol != null) Object.DestroyImmediate(ccol);
            }
            // star topper
            var star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            star.name = "P9_TreeStar";
            star.transform.SetParent(parent, false);
            star.transform.position = new Vector3(pos.x, 2.9f, pos.z);
            star.transform.localScale = Vector3.one*0.25f;
            var sr = star.GetComponent<Renderer>();
            var smat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Star.mat");
            if (sr != null && smat != null) sr.sharedMaterial = smat;
            var scol = star.GetComponent<Collider>(); if (scol != null) Object.DestroyImmediate(scol);
            L("Christmas tree added at " + pos);
        }

        // ---------- shelves ----------
        private static void AddShelves(Transform parent)
        {
            // Back wall shelves
            for (int i=0;i<3;i++)
            {
                var shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shelf.name = "P9_Shelf"+i;
                shelf.transform.SetParent(parent, false);
                shelf.transform.position = new Vector3(-3.5f + i*2.5f, 1.6f, -5.8f);
                shelf.transform.localScale = new Vector3(2.0f, 0.08f, 0.6f);
                var r = shelf.GetComponent<Renderer>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Wall_Wood.mat");
                if (r != null && mat != null) r.sharedMaterial = mat;
                var col = shelf.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
            }
            L("Shelves added");
        }

        // ---------- wall decor ----------
        private static void AddWallDecor(Transform parent)
        {
            // Wreaths on back wall
            for (int i=0;i<2;i++)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                w.name = "P9_WallWreath"+i;
                w.transform.SetParent(parent, false);
                w.transform.position = new Vector3(-2.0f + i*4.0f, 2.2f, -5.95f);
                w.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                w.transform.localScale = new Vector3(0.6f, 0.05f, 0.6f);
                var r = w.GetComponent<Renderer>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Wreath.mat");
                if (r != null && mat != null) r.sharedMaterial = mat;
                var col = w.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
            }
            L("Wall decor added");
        }

        // ---------- garlands ----------
        private static void AddGarlandStrings(Transform parent)
        {
            for (int i=0;i<2;i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "P9_Garland"+i;
                g.transform.SetParent(parent, false);
                g.transform.position = new Vector3(0f, 2.6f, -4.0f + i*2.0f);
                g.transform.localScale = new Vector3(8.0f, 0.06f, 0.06f);
                g.transform.rotation = Quaternion.Euler(0f, 0f, 4f);
                var r = g.GetComponent<Renderer>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Phase07_Mat_Garland.mat");
                if (r != null && mat != null) r.sharedMaterial = mat;
                var col = g.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
            }
            L("Garlands added");
        }

        // ---------- gift boxes ----------
        private static void AddGiftBoxes(Transform parent)
        {
            Vector3[] positions = new Vector3[]{ new Vector3(4.6f,0.6f,-2.2f), new Vector3(4.6f,1.2f,-2.2f), new Vector3(5.0f,0.6f,-2.2f) };
            for (int i=0;i<positions.Length;i++)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "P9_GiftBox"+i;
                box.transform.SetParent(parent, false);
                box.transform.position = positions[i];
                box.transform.localScale = Vector3.one*0.35f;
                var r = box.GetComponent<Renderer>();
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + (i%2==0 ? "/Phase07_Mat_GiftStorage_0.mat" : "/Phase07_Mat_GiftStorage_1.mat"));
                if (r != null && mat != null) r.sharedMaterial = mat;
                var col = box.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
            }
            L("Gift boxes added");
        }

        // ---------- materials ----------
        private static void PolishMaterials()
        {
            // Slightly warmer, less brown walls
            SetMat(MatDir + "/Phase07_Mat_Wall_Wood.mat", new Color(0.78f, 0.55f, 0.34f));
            SetMat(MatDir + "/Phase07_Mat_Wall_Dark.mat", new Color(0.50f, 0.32f, 0.20f));
            SetMat(MatDir + "/Phase07_Mat_Floor_Wood.mat", new Color(0.62f, 0.42f, 0.26f));
            // Gift tables: make them read as gift-wrap red/green
            SetMat(MatDir + "/Phase07_Mat_GiftStorage_0.mat", new Color(0.85f, 0.18f, 0.18f));
            SetMat(MatDir + "/Phase07_Mat_GiftStorage_1.mat", new Color(0.18f, 0.62f, 0.30f));
            L("Materials tweaked");
        }
        private static void SetMat(string path, Color c)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { L("WARN missing " + path); return; }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            EditorUtility.SetDirty(mat);
        }

        // ---------- lighting ----------
        private static void PolishLighting()
        {
            var keyGo = GameObject.Find("DirectionalLight");
            if (keyGo != null)
            {
                var l = keyGo.GetComponent<Light>();
                if (l != null) { l.color = new Color(1.00f, 0.92f, 0.80f); l.intensity = 1.30f; l.shadows = LightShadows.Soft; }
            }
            SetPoint("InteriorLight_A", new Vector3(-2.0f, 3.10f, -3.2f), new Color(1.00f, 0.85f, 0.62f), 3.0f, 11f);
            SetPoint("InteriorLight_B", new Vector3(4.2f, 3.10f, -2.1f), new Color(1.00f, 0.82f, 0.60f), 2.6f, 10f);
            SetPoint("Phase07_WindowFill", new Vector3(-2.8f, 2.8f, 3.6f), new Color(0.75f, 0.85f, 1.00f), 1.5f, 11f);
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.55f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.42f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.26f, 0.20f);
            RenderSettings.ambientIntensity = 1.1f;
            L("Lighting tweaked to Christmas palette");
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

        // ---------- elf spawn ----------
        private static void PolishElfSpawn()
        {
            var elf = GameObject.Find("Elf");
            if (elf == null) { L("WARN Elf missing"); return; }
            // Move slightly further from conveyor (less negative z) to reduce overlap
            elf.transform.position = new Vector3(2.2f, 0f, -1.5f);
            EditorUtility.SetDirty(elf);
            L("Elf spawn moved to (2.2,0,-1.5)");
        }

        // ---------- gift tables ----------
        private static void PolishGiftTables()
        {
            foreach (var name in new[]{"GiftBox_Table_1","GiftBox_Table_2"})
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                var r = go.GetComponent<Renderer>();
                if (r == null) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(name.Contains("1") ? MatDir + "/Phase07_Mat_GiftStorage_0.mat" : MatDir + "/Phase07_Mat_GiftStorage_1.mat");
                if (mat != null) r.sharedMaterial = mat;
            }
            L("Gift tables recolored");
        }
    }
}
