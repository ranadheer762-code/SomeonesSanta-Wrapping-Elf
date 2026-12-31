using System; using System.Collections.Generic; using System.Linq; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement;
public static class FinalCorrectionsFix {
    const string MatDir = "Assets/Materials/Phase09/";
    static System.Random rng = new System.Random(1414);
    static Material M(string n) { var m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + n + ".mat"); if (m == null) Debug.LogWarning("FC missing mat " + n); return m; }
    static void Kill(GameObject go) { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
    static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null) {
        var go = GameObject.CreatePrimitive(t); go.name = name; var c = go.GetComponent<Collider>(); if (c != null) UnityEngine.Object.DestroyImmediate(c);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.rotation = rot ?? Quaternion.identity; go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>(); if (r != null && mat != null) r.sharedMaterial = mat;
        return go;
    }
    static GameObject Group(string name, Transform parent, Vector3 pos) { var g = new GameObject(name); if (parent != null) g.transform.SetParent(parent, false); g.transform.position = pos; return g; }

    public static void Run() {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity");
        int removed = 0, added = 0;
        var mPine = M("P9_Garland_Pine"); var mWrap1 = M("P9_Wrap_RedGold"); var mWrap2 = M("P9_Wrap_GreenCream"); var mWrap3 = M("P9_Wrap_GoldGreen"); var mWrap4 = M("P9_Wrap_CreamRed"); var mWrap5 = M("P9_Wrap_BlueSnow");
        var mRibG = M("P9_Ribbon_Green"); var mRibC = M("P9_Ribbon_Cream"); var mRibR = M("P9_Ribbon_Red"); var mRibGo = M("P9_Ribbon_Gold");
        var mBowR = M("P9_Bow_Red"); var mBulbR = M("P9_Bulb_Red"); var mBulbG = M("P9_Bulb_Gold"); var mGold = M("P9_Trim_Gold"); var mWood = M("P9_Wood_Beam");

        // ---------- A. floating green bars + disc above the gift supply rack (SideWall swags / wreaths) ----------
        var side = GameObject.Find("Phase09_WorkshopVisuals/SideWall");
        if (side != null) {
            for (int i = side.transform.childCount - 1; i >= 0; i--) {
                var ch = side.transform.GetChild(i); string n = ch.name;
                if (n.StartsWith("SideSwag_") || n.StartsWith("SideWreath") || n.StartsWith("SideBauble") || n == "SideDecor_Fixed") { Kill(ch.gameObject); removed++; }
            }
        }
        var vis = GameObject.Find("Phase09_WorkshopVisuals");
        var sideFix = Group("SideDecor_Fixed", vis != null ? vis.transform : null, Vector3.zero);
        // properly wall-mounted pine wreath centered above the gift storage rack (wall surface x~5.86, rack centered z=-2.20)
        Vector3 wc = new Vector3(5.79f, 3.02f, -2.20f);
        for (int i = 0; i < 18; i++) {
            float a = i / 18f * Mathf.PI * 2f; float r = 0.40f + (float)(rng.NextDouble() - 0.5) * 0.03f;
            Vector3 p = new Vector3(wc.x - 0.02f + (float)(rng.NextDouble() - 0.5) * 0.03f, wc.y + Mathf.Cos(a) * r, wc.z + Mathf.Sin(a) * r);
            float s = 0.23f + (float)rng.NextDouble() * 0.05f;
            Prim(PrimitiveType.Sphere, "Wreath_Pine", sideFix.transform, p, new Vector3(0.19f, s, s), mPine, Quaternion.Euler((float)(rng.NextDouble() * 60 - 30), 90f, (float)(rng.NextDouble() * 60 - 30))); added++;
        }
        for (int i = 0; i < 9; i++) {
            float a = (i + 0.5f) / 9f * Mathf.PI * 2f;
            Vector3 p = new Vector3(wc.x - 0.12f, wc.y + Mathf.Cos(a) * 0.40f, wc.z + Mathf.Sin(a) * 0.40f);
            Prim(PrimitiveType.Sphere, "Wreath_Bauble", sideFix.transform, p, Vector3.one * (i % 2 == 0 ? 0.075f : 0.06f), i % 2 == 0 ? mBulbR : mBulbG); added++;
        }
        var wbow = Group("Wreath_Bow", sideFix.transform, new Vector3(wc.x - 0.13f, wc.y - 0.42f, wc.z));
        Prim(PrimitiveType.Sphere, "BowKnot", wbow.transform, wbow.transform.position + new Vector3(0, 0, 0), new Vector3(0.08f, 0.09f, 0.10f), mBowR);
        Prim(PrimitiveType.Sphere, "BowLoopL", wbow.transform, wbow.transform.position + new Vector3(0, 0.07f, 0.13f), new Vector3(0.07f, 0.16f, 0.24f), mBowR, Quaternion.Euler(24f, 0, 0));
        Prim(PrimitiveType.Sphere, "BowLoopR", wbow.transform, wbow.transform.position + new Vector3(0, 0.07f, -0.13f), new Vector3(0.07f, 0.16f, 0.24f), mBowR, Quaternion.Euler(-24f, 0, 0));
        Prim(PrimitiveType.Cube, "BowTailL", wbow.transform, wbow.transform.position + new Vector3(0, -0.12f, 0.07f), new Vector3(0.025f, 0.22f, 0.07f), mBowR, Quaternion.Euler(-14f, 0, 0));
        Prim(PrimitiveType.Cube, "BowTailR", wbow.transform, wbow.transform.position + new Vector3(0, -0.12f, -0.07f), new Vector3(0.025f, 0.22f, 0.07f), mBowR, Quaternion.Euler(14f, 0, 0)); added += 5;
        Prim(PrimitiveType.Cube, "Wreath_Hanger", sideFix.transform, new Vector3(5.84f, 3.50f, wc.z), new Vector3(0.05f, 0.18f, 0.05f), mGold); added++;
        Prim(PrimitiveType.Cube, "Wreath_Ribbon", sideFix.transform, new Vector3(5.80f, 3.455f, wc.z), new Vector3(0.03f, 0.10f, 0.07f), mRibR); added++;

        // ---------- B. upper (back-wall +X / screen-left) garland: replace Phase07 pipe-like rods with a real pine garland ----------
        foreach (var n in new[]{"Garland_0","Garland_1","Garland_2","Garland_3","Garland_4","Garland_5"}) { var g = GameObject.Find("ChristmasWorkshop/" + n); if (g != null) { Kill(g); removed++; } }
        var oldG = GameObject.Find("Phase09_WorkshopVisuals/Garland_Back_Left"); if (oldG != null) { Kill(oldG); removed++; }
        var gar = Group("Garland_Back_Left", vis != null ? vis.transform : null, Vector3.zero);
        Vector3 A = new Vector3(5.58f, 3.74f, -5.72f), B = new Vector3(0.92f, 3.68f, -5.72f);
        int N = 40; float sagMax = 0.25f;
        Func<float, Vector3> P = t => { Vector3 p = Vector3.Lerp(A, B, t); p.y -= sagMax * Mathf.Sin(Mathf.PI * t); return p; };
        // rope core
        for (int i = 0; i < N; i++) {
            Vector3 p0 = P(i / (float)N), p1 = P((i + 1) / (float)N); Vector3 d = p1 - p0; float len = d.magnitude;
            Prim(PrimitiveType.Cylinder, "Core", gar.transform, (p0 + p1) * 0.5f + Vector3.back * 0.005f, new Vector3(0.055f, len * 0.55f, 0.055f), mWood, Quaternion.FromToRotation(Vector3.up, d.normalized)); added++;
        }
        // foliage puffs
        for (int i = 0; i <= N; i++) {
            float t = i / (float)N; Vector3 p = P(t); Vector3 T = (P(Mathf.Min(1f, t + 0.02f)) - P(Mathf.Max(0f, t - 0.02f))).normalized; Vector3 S = Vector3.Cross(T, Vector3.forward).normalized;
            float env = 0.78f + 0.22f * Mathf.Sin(Mathf.PI * t);
            for (int k = 0; k < 3; k++) {
                Vector3 off = S * ((k == 0 ? 0f : (k == 1 ? 1f : -1f)) * (0.065f + (float)rng.NextDouble() * 0.03f) * (k == 0 ? 0.4f : 1f)) + Vector3.back * ((float)rng.NextDouble() * 0.055f);
                Vector3 pos = p + off * env;
                float w = (0.25f + (float)rng.NextDouble() * 0.08f) * env;
                Prim(PrimitiveType.Sphere, "Puff", gar.transform, pos, new Vector3(w, w * 0.80f, w * 0.72f), mPine, Quaternion.Euler(0, (float)(rng.NextDouble() * 40 - 20), (float)(rng.NextDouble() * 90))); added++;
            }
        }
        // ornaments
        Material[] orn = { mBulbR, mBulbG, mGold };
        int oi = 0;
        for (int i = 4; i < N - 2; i += 5) {
            float t = i / (float)N; Vector3 p = P(t); Vector3 T = (P(t + 0.02f) - P(t - 0.02f)).normalized; Vector3 S = Vector3.Cross(T, Vector3.forward).normalized;
            Vector3 pos = p - S * 0.115f + Vector3.back * 0.065f;
            Prim(PrimitiveType.Sphere, "Ornament", gar.transform, pos, Vector3.one * (0.085f + (oi % 2 == 0 ? 0.015f : 0f)), orn[oi % 3]); added++; oi++;
        }
        // wall attachment clips (reaching to the wall surface z=-5.86) + anchor ribbons
        foreach (float t in new[]{0f, 0.25f, 0.5f, 0.75f, 1f}) {
            Vector3 p = P(t); Vector3 T = (P(Mathf.Min(1f, t + 0.02f)) - P(Mathf.Max(0f, t - 0.02f))).normalized; Vector3 S = Vector3.Cross(T, Vector3.forward).normalized;
            Prim(PrimitiveType.Cube, "Hook", gar.transform, p + S * 0.16f + Vector3.back * 0.06f, new Vector3(0.055f, 0.055f, 0.22f), mGold); added++;
        }
        Prim(PrimitiveType.Cube, "AnchorRibbon_L", gar.transform, new Vector3(A.x, A.y + 0.08f, -5.80f), new Vector3(0.06f, 0.24f, 0.02f), mRibR); added++;
        Prim(PrimitiveType.Cube, "AnchorRibbon_R", gar.transform, new Vector3(B.x, B.y + 0.08f, -5.80f), new Vector3(0.06f, 0.24f, 0.02f), mRibR); added++;
        // bows at both anchors and mound centre
        foreach (float t in new[]{0.06f, 0.5f, 0.94f}) {
            Vector3 p = P(t); Vector3 T = (P(t + 0.02f) - P(t - 0.02f)).normalized; Vector3 S = Vector3.Cross(T, Vector3.forward).normalized;
            Vector3 c = p + S * 0.135f + Vector3.back * 0.075f;
            Prim(PrimitiveType.Sphere, "GarBowKnot", gar.transform, c, new Vector3(0.075f, 0.07f, 0.06f), mBowR);
            Prim(PrimitiveType.Sphere, "GarBowLoopL", gar.transform, c + new Vector3(-0.115f, 0.025f, 0f), new Vector3(0.20f, 0.115f, 0.07f), mBowR, Quaternion.Euler(0, 0, 16f));
            Prim(PrimitiveType.Sphere, "GarBowLoopR", gar.transform, c + new Vector3(0.115f, 0.025f, 0f), new Vector3(0.20f, 0.115f, 0.07f), mBowR, Quaternion.Euler(0, 0, -16f));
            Prim(PrimitiveType.Cube, "GarBowTailL", gar.transform, c + new Vector3(-0.05f, -0.085f, 0f), new Vector3(0.05f, 0.14f, 0.02f), mBowR, Quaternion.Euler(0, 0, 14f));
            Prim(PrimitiveType.Cube, "GarBowTailR", gar.transform, c + new Vector3(0.05f, -0.085f, 0f), new Vector3(0.05f, 0.14f, 0.02f), mBowR, Quaternion.Euler(0, 0, -14f)); added += 5;
        }

        // ---------- C. gift storage rack: populate the empty bottom & middle shelves (and centre top) ----------
        var rackD = GameObject.Find("Phase09_WorkshopVisuals/StorageRackDressing");
        if (rackD != null) {
            var extra = Group("ShelfStock_Fixed", rackD.transform, Vector3.zero);
            // bottom board top y=0.675 ; middle board top y=1.575 ; top board top y=2.125 ; boards span x 3.95..6.25, z -2.50..-1.90 (wall x~5.86)
            float b0 = 0.676f, b1 = 1.576f, b2 = 2.126f;
            Present("B_P1", extra.transform, new Vector3(4.22f, b0, -2.22f), new Vector3(0.34f, 0.26f, 0.30f), -5f, mWrap1, mRibGo);
            Present("B_P2", extra.transform, new Vector3(4.60f, b0, -2.18f), new Vector3(0.26f, 0.34f, 0.26f), 4f, mWrap2, mRibC);
            Present("B_P3", extra.transform, new Vector3(4.99f, b0, -2.24f), new Vector3(0.38f, 0.20f, 0.30f), 2f, mWrap4, mRibR);
            Present("B_P3b", extra.transform, new Vector3(4.99f, b0 + 0.20f, -2.22f), new Vector3(0.22f, 0.16f, 0.20f), 8f, mWrap3, mRibR);
            Present("B_P4", extra.transform, new Vector3(5.38f, b0, -2.20f), new Vector3(0.30f, 0.30f, 0.28f), -3f, mWrap5, mRibGo);
            Present("B_P5", extra.transform, new Vector3(5.70f, b0, -2.22f), new Vector3(0.18f, 0.24f, 0.22f), 6f, mWrap2, mRibR);
            Present("M_P1", extra.transform, new Vector3(4.18f, b1, -2.20f), new Vector3(0.28f, 0.40f, 0.28f), 3f, mWrap3, mRibR);
            Present("M_P2", extra.transform, new Vector3(4.54f, b1, -2.22f), new Vector3(0.34f, 0.24f, 0.30f), -4f, mWrap5, mRibC);
            Present("M_P2b", extra.transform, new Vector3(4.54f, b1 + 0.24f, -2.20f), new Vector3(0.20f, 0.15f, 0.20f), 10f, mWrap4, mRibR);
            Present("M_P3", extra.transform, new Vector3(4.93f, b1, -2.20f), new Vector3(0.32f, 0.36f, 0.28f), -2f, mWrap1, mRibGo);
            Present("M_P4", extra.transform, new Vector3(5.32f, b1, -2.22f), new Vector3(0.30f, 0.28f, 0.28f), 5f, mWrap2, mRibR);
            Present("M_P5", extra.transform, new Vector3(5.66f, b1, -2.20f), new Vector3(0.20f, 0.34f, 0.24f), -6f, mWrap3, mRibGo);
            Present("T_P1", extra.transform, new Vector3(4.62f, b2, -2.36f), new Vector3(0.20f, 0.18f, 0.18f), 4f, mWrap4, mRibGo);
            Present("T_P2", extra.transform, new Vector3(5.10f, b2, -2.36f), new Vector3(0.26f, 0.20f, 0.18f), -3f, mWrap2, mRibC);
            Present("T_P3", extra.transform, new Vector3(5.56f, b2, -2.36f), new Vector3(0.18f, 0.22f, 0.18f), 5f, mWrap5, mRibR);
            added += 15;
        }
        // remove legacy orphan shelf slab / dividers / floating static presents near the left wall
        foreach (var n in new[]{"GiftShelf_Unit","GiftShelf_Div","GiftShelf_Div.001","GiftStorage_0","GiftStorage_1","GiftStorage_2","GiftStorage_3","GiftStorage_4"}) {
            var g = GameObject.Find("ChristmasWorkshop/" + n); if (g != null) { Kill(g); removed++; }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FC_FIX_OK removed=" + removed + " added=" + added);
    }

    static void Present(string name, Transform parent, Vector3 bottomCenter, Vector3 size, float yaw, Material body, Material ribbon) {
        var g = Group(name, parent, bottomCenter); g.transform.rotation = Quaternion.Euler(0, yaw, 0);
        Prim(PrimitiveType.Cube, "Body", g.transform, bottomCenter + new Vector3(0, size.y * 0.5f, 0), size, body, g.transform.rotation);
        Prim(PrimitiveType.Cube, "RibbonA", g.transform, bottomCenter + new Vector3(0, size.y * 0.5f, 0), new Vector3(size.x + 0.014f, size.y + 0.012f, size.z * 0.20f), ribbon, g.transform.rotation);
        Prim(PrimitiveType.Cube, "RibbonB", g.transform, bottomCenter + new Vector3(0, size.y * 0.5f, 0), new Vector3(size.x * 0.20f, size.y + 0.012f, size.z + 0.014f), ribbon, g.transform.rotation);
        float m = Mathf.Max(size.x, Mathf.Max(size.y, size.z)); float top = bottomCenter.y + size.y;
        Quaternion rot = g.transform.rotation;
        Prim(PrimitiveType.Sphere, "BowKnot", g.transform, new Vector3(bottomCenter.x, top + 0.035f, bottomCenter.z), new Vector3(0.22f * m, 0.15f * m, 0.14f * m), ribbon, rot);
        Prim(PrimitiveType.Sphere, "BowLoopL", g.transform, new Vector3(bottomCenter.x, top + 0.05f, bottomCenter.z) + rot * new Vector3(-0.30f * m, 0, 0), new Vector3(0.50f * m, 0.26f * m, 0.16f * m), ribbon, rot * Quaternion.Euler(0, 0, 20f));
        Prim(PrimitiveType.Sphere, "BowLoopR", g.transform, new Vector3(bottomCenter.x, top + 0.05f, bottomCenter.z) + rot * new Vector3(0.30f * m, 0, 0), new Vector3(0.50f * m, 0.26f * m, 0.16f * m), ribbon, rot * Quaternion.Euler(0, 0, -20f));
    }
}
