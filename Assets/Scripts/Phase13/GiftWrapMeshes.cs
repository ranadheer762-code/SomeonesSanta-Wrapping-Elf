using System.Collections.Generic;
using UnityEngine;

namespace SomeoneSanta.Phase13
{
    /// <summary>
    /// Phase 14 fix for the wrapped-present geometry. Procedural, cached meshes (built once, shared by
    /// every gift; no new textures/materials):
    ///  - PaperBox  : unit cube (±0.5) with evenly bevelled edges/corners and box-projected, TILED UVs
    ///                (2 pattern repeats per face, perimeter-mapped around the four sides so the motif
    ///                pattern runs continuously around the box; used on PaperLayer whose localScale is
    ///                0.5 → final box edge 0.5 m, pattern tile 0.25 m).
    ///  - RibbonBands: two crossing ribbon belts swept around the beveled box (band 0.075 wide, 8 mm
    ///                proud of the paper) — they hug the geometry on all faces instead of crossing boxes.
    ///  - Bow       : two loops + knot + two tails on the top face, ~0.30 m wide on the 0.5 m box
    ///                (origin at the bow base, placed on top of the ribbon cross).
    /// All coordinates are in the gift-root space used by Gift.prefab / RibbonRoot (box centre = origin,
    /// box half-size Half = 0.25).
    /// </summary>
    public static class GiftWrapMeshes
    {
        public const float Half = 0.25f;
        public const float PaperBevel = 0.018f;
        public const float RibbonWidth = 0.075f;
        public const float RibbonGap = 0.004f;
        public const float RibbonThick = 0.008f;
        public const float BowBaseY = Half + RibbonGap + RibbonThick; // 0.262 : sits on the ribbon cross

        private static Mesh paperBox;
        private static Mesh ribbonBands;
        private static Mesh bow;
        private static Mesh tagCard;

        /// <summary>Unit beveled cube for PaperLayer (scale 0.5 applied by the prefab transform).</summary>
        public static Mesh PaperBox { get { if (paperBox == null) paperBox = BuildPaperBox(0.5f, 0.035f, 8, 0.5f); return paperBox; } }

        /// <summary>Two ribbon belts hugging the 0.5 m wrapped box (ribbon-root space, box centre = origin).</summary>
        public static Mesh RibbonBands { get { if (ribbonBands == null) ribbonBands = BuildRibbonBands(); return ribbonBands; } }

        /// <summary>Bow mesh, origin at the base centre (place at local y = BowBaseY).</summary>
        public static Mesh Bow { get { if (bow == null) bow = BuildBow(); return bow; } }

        /// <summary>Slightly bevelled gift-tag card (0.085 x 0.006 x 0.105) — one shared mesh for the tag.</summary>
        public static Mesh TagCard { get { if (tagCard == null) tagCard = BuildPaperBox(0.5f, 0.12f, 3, 0.5f); return tagCard; } }

        // ------------------------------------------------------------------ helpers
        private static void Quad(List<int> tris, int a, int b, int c, int d, Vector3 pA, Vector3 pB, Vector3 pC, Vector3 n)
        {
            Vector3 cr = Vector3.Cross(pB - pA, pC - pA);
            if (Vector3.Dot(cr, n) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
            else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
        }

        private static void QuadAuto(List<int> tris, int a, int b, int c, int d, Vector3 pA, Vector3 pB, Vector3 pC, Vector3 outwardHint)
        {
            Quad(tris, a, b, c, d, pA, pB, pC, outwardHint);
        }

        // ------------------------------------------------------------------ paper box
        private static Mesh BuildPaperBox(float h, float r, int n, float tile)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // face definitions: axis normal, origin offset, sampling axes (a → u dir, b → v dir) + uv mode
            // mode 0: top/bottom planar ; 1: vertical sides perimeter-mapped around the box
            AddFace(verts, norms, uvs, tris, h, r, n, tile, Vector3.up, new Vector3(1, 0, 0), new Vector3(0, 0, 1), false);
            AddFace(verts, norms, uvs, tris, h, r, n, tile, Vector3.down, new Vector3(1, 0, 0), new Vector3(0, 0, -1), false);
            AddFace(verts, norms, uvs, tris, h, r, n, tile, Vector3.forward, new Vector3(1, 0, 0), new Vector3(0, 1, 0), true, 0);
            AddFace(verts, norms, uvs, tris, h, r, n, tile, Vector3.right, new Vector3(0, 0, -1), new Vector3(0, 1, 0), true, 1);
            AddFace(verts, norms, uvs, tris, h, r, n, tile, Vector3.back, new Vector3(-1, 0, 0), new Vector3(0, 1, 0), true, 2);
            AddFace(verts, norms, uvs, tris, h, r, n, tile, Vector3.left, new Vector3(0, 0, 1), new Vector3(0, 1, 0), true, 3);

            var mesh = new Mesh { name = "P14_PaperBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFace(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            float h, float r, int n, float tile, Vector3 normalAxis, Vector3 axU, Vector3 axV, bool vertical, int sideIndex = 0)
        {
            int baseIndex = verts.Count;
            float inner = h - r;
            for (int iv = 0; iv <= n; iv++)
            {
                for (int iu = 0; iu <= n; iu++)
                {
                    float a = -h + 2f * h * (iu / (float)n);
                    float b = -h + 2f * h * (iv / (float)n);
                    Vector3 q = normalAxis * h + axU * a + axV * b;          // point on the sharp cube
                    Vector3 innerP = new Vector3(Mathf.Clamp(q.x, -inner, inner), Mathf.Clamp(q.y, -inner, inner), Mathf.Clamp(q.z, -inner, inner));
                    Vector3 d = q - innerP;
                    Vector3 nn = d.sqrMagnitude > 1e-12f ? d.normalized : normalAxis;
                    verts.Add(innerP + nn * r);
                    norms.Add(nn);
                    Vector2 uv;
                    if (vertical)
                    {
                        // perimeter coordinate s (0..8h) around the four sides → continuous pattern wrap
                        float s;
                        if (sideIndex == 0) s = q.x + h;                    // front (+Z): x
                        else if (sideIndex == 1) s = 2f * h + (h - q.z);   // right (+X): z
                        else if (sideIndex == 2) s = 4f * h + (h - q.x);   // back (−Z): x
                        else s = 6f * h + (q.z + h);                       // left (−X): z
                        uv = new Vector2(s / tile, q.y / tile + 3f);
                    }
                    else
                    {
                        uv = new Vector2(q.x / tile, q.z / tile);
                    }
                    uvs.Add(uv);
                }
            }
            for (int iv = 0; iv < n; iv++)
            {
                for (int iu = 0; iu < n; iu++)
                {
                    int i00 = baseIndex + iv * (n + 1) + iu;
                    int i10 = i00 + 1;
                    int i01 = i00 + n + 1;
                    int i11 = i01 + 1;
                    Vector3 nrm = norms[i00] + norms[i10] + norms[i11] + norms[i01];
                    Quad(tris, i00, i10, i11, i01, verts[i00], verts[i10], verts[i11], nrm.sqrMagnitude > 1e-9f ? nrm.normalized : normalAxis);
                }
            }
        }

        // ------------------------------------------------------------------ ribbon bands
        private static Mesh BuildRibbonBands()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float half = Half + RibbonGap;            // path radius (rounded rectangle hugging the paper)
            float cornerR = PaperBevel * 0.72f;       // follows the beveled corners
            float w = RibbonWidth * 0.5f;
            var path = RoundRect(half, cornerR, 6);

            // belt A : path in the YZ plane, swept along X
            SweepBelt(path, verts, norms, uvs, tris, p => new Vector3(0f, p.x, p.y), n => new Vector3(0f, n.x, n.y), Vector3.right, w);
            // belt B : path in the XY plane, swept along Z
            SweepBelt(path, verts, norms, uvs, tris, p => new Vector3(p.x, p.y, 0f), n => new Vector3(n.x, n.y, 0f), Vector3.forward, w);

            var mesh = new Mesh { name = "P14_RibbonBands" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static List<Vector2> RoundRectPoints(float half, float r, int segs)
        {
            var pts = new List<Vector2>();
            float c = half - r;
            // four quarter arcs : (+a,+a) → (−a,+a) → (−a,−a) → (+a,−a) CCW
            float[] cx = { c, -c, -c, c };
            float[] cy = { c, c, -c, -c };
            for (int k = 0; k < 4; k++)
            {
                float a0 = k * Mathf.PI * 0.5f;
                for (int i = 0; i <= segs; i++)
                {
                    float ang = a0 + (i / (float)segs) * Mathf.PI * 0.5f;
                    pts.Add(new Vector2(cx[k] + Mathf.Cos(ang) * r, cy[k] + Mathf.Sin(ang) * r));
                }
            }
            return pts;
        }

        private struct PathPt { public Vector2 p; public Vector2 n; }

        private static List<PathPt> RoundRect(float half, float r, int segs)
        {
            var pts = new List<PathPt>();
            float c = half - r;
            float[] cx = { c, -c, -c, c };
            float[] cy = { c, c, -c, -c };
            for (int k = 0; k < 4; k++)
            {
                float a0 = k * Mathf.PI * 0.5f;
                for (int i = 0; i <= segs; i++)
                {
                    float ang = a0 + (i / (float)segs) * Mathf.PI * 0.5f;
                    Vector2 n = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    Vector2 p = new Vector2(cx[k], cy[k]) + n * r;
                    pts.Add(new PathPt { p = p, n = n });
                }
            }
            return pts;
        }

        /// <summary>Sweeps a rectangular strip (width 2w along dir, thickness RibbonThick outward) around a closed path.</summary>
        private static void SweepBelt(List<PathPt> path, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            System.Func<Vector2, Vector3> to3D, System.Func<Vector2, Vector3> nrm3D, Vector3 dir, float w)
        {
            int N = path.Count;
            float t = RibbonThick;
            // four strips around the section: outer(t), side +w, inner(0), side -w
            // per strip add 2 verts per section
            Vector3[] stripNormals = { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };
            for (int strip = 0; strip < 4; strip++)
            {
                int baseIndex = verts.Count;
                Vector3 stripN = Vector3.zero;
                for (int i = 0; i < N; i++)
                {
                    Vector3 P = to3D(path[i].p);
                    Vector3 Nn = nrm3D(path[i].n);
                    Vector3 A, B; Vector3 n;
                    switch (strip)
                    {
                        case 0: A = P + Nn * t - dir * w; B = P + Nn * t + dir * w; n = Nn; break;            // outer face
                        case 1: A = P + Nn * t + dir * w; B = P + dir * w; n = dir; break;                     // +w side wall
                        case 2: A = P - dir * w; B = P + dir * w; n = -Nn; break;                              // inner face (hidden)
                        default: A = P - dir * w; B = P + Nn * t - dir * w; n = -dir; break;                   // -w side wall
                    }
                    stripN = n;
                    verts.Add(A); norms.Add(n); uvs.Add(new Vector2(0f, i * 0.1f));
                    verts.Add(B); norms.Add(n); uvs.Add(new Vector2(0.1f, i * 0.1f));
                }
                for (int i = 0; i < N; i++)
                {
                    int j = (i + 1) % N;
                    int a0 = baseIndex + i * 2, b0 = a0 + 1, a1 = baseIndex + j * 2, b1 = a1 + 1;
                    Quad(tris, a0, b0, b1, a1, verts[a0], verts[b0], verts[b1], stripN);
                }
            }
        }

        // ------------------------------------------------------------------ bow
        private static Mesh BuildBow()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();

            // --- two loops (elliptical ribbon tubes), left/right of the knot
            for (int side = -1; side <= 1; side += 2)
            {
                int baseIndex = verts.Count;
                int segT = 16, segP = 8;
                float a = 0.068f, b = 0.038f;      // elliptical loop radii in X (out) and Z
                float cx = side * 0.072f;
                for (int i = 0; i < segT; i++)
                {
                    float th = (i / (float)segT) * Mathf.PI * 2f;
                    Vector3 ring = new Vector3(cx + side * a * Mathf.Cos(th), 0.028f + 0.016f * Mathf.Cos(th), b * Mathf.Sin(th));
                    Vector3 radial = new Vector3(side * Mathf.Cos(th), 0f, Mathf.Sin(th));
                    for (int j = 0; j < segP; j++)
                    {
                        float ph = (j / (float)segP) * Mathf.PI * 2f;
                        Vector3 off = radial * (Mathf.Cos(ph) * 0.008f) + Vector3.up * (Mathf.Sin(ph) * 0.019f);
                        verts.Add(ring + off);
                    }
                }
                for (int i = 0; i < segT; i++)
                {
                    int i2 = (i + 1) % segT;
                    for (int j = 0; j < segP; j++)
                    {
                        int j2 = (j + 1) % segP;
                        int a0 = baseIndex + i * segP + j, b0 = baseIndex + i2 * segP + j;
                        int a1 = baseIndex + i * segP + j2, b1 = baseIndex + i2 * segP + j2;
                        tris.Add(a0); tris.Add(b0); tris.Add(b1);
                        tris.Add(a0); tris.Add(b1); tris.Add(a1);
                    }
                }
            }

            // --- knot : ellipsoid
            {
                int baseIndex = verts.Count;
                int lat = 8, lon = 12;
                Vector3 c = new Vector3(0f, 0.036f, 0f);
                Vector3 rad = new Vector3(0.031f, 0.026f, 0.026f);
                for (int i = 0; i <= lat; i++)
                {
                    float phi = Mathf.PI * (i / (float)lat) - Mathf.PI * 0.5f;
                    for (int j = 0; j <= lon; j++)
                    {
                        float th = Mathf.PI * 2f * (j / (float)lon);
                        Vector3 d = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th));
                        verts.Add(c + Vector3.Scale(d, rad));
                    }
                }
                for (int i = 0; i < lat; i++)
                {
                    for (int j = 0; j < lon; j++)
                    {
                        int a0 = baseIndex + i * (lon + 1) + j, b0 = a0 + lon + 1;
                        int a1 = a0 + 1, b1 = b0 + 1;
                        if (i == 0) { tris.Add(a0); tris.Add(b0); tris.Add(a1); }
                        else if (i == lat - 1) { tris.Add(a0); tris.Add(b0); tris.Add(a1); }
                        else { tris.Add(a0); tris.Add(b0); tris.Add(a1); tris.Add(a1); tris.Add(b0); tris.Add(b1); }
                    }
                }
            }

            // --- two tails lying on the top face, angled towards the front corners
            for (int side = -1; side <= 1; side += 2)
            {
                int baseIndex = verts.Count;
                Vector2 dir2 = new Vector2(side * 0.42f, 1f).normalized;
                Vector2 perp2 = new Vector2(-dir2.y, dir2.x);
                int segs = 6;
                float len = 0.145f, w = 0.024f, th = 0.0035f;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float along = 0.012f + len * u;
                    float bend = 0.018f * Mathf.Sin(u * Mathf.PI) * side;
                    Vector2 c2 = new Vector2(side * 0.012f, 0.014f) + dir2 * along + perp2 * bend;
                    float y = 0.030f * (1f - Mathf.Clamp01(u * 2.2f)) + th + 0.006f * (1f - u);
                    float halfW = w * (0.85f + 0.25f * u);
                    Vector3 c3 = new Vector3(c2.x, y, c2.y);
                    Vector3 sideV = new Vector3(perp2.x, 0f, perp2.y) * halfW;
                    // 4 verts per section: top-left, top-right, bottom-left, bottom-right
                    verts.Add(c3 + sideV + Vector3.up * th);
                    verts.Add(c3 - sideV + Vector3.up * th);
                    verts.Add(c3 + sideV - Vector3.up * th * 0.5f);
                    verts.Add(c3 - sideV - Vector3.up * th * 0.5f);
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = baseIndex + i * 4, b = a + 4;
                    // top face
                    tris.Add(a); tris.Add(a + 1); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(b);
                    // bottom face
                    tris.Add(a + 2); tris.Add(b + 2); tris.Add(b + 3);
                    tris.Add(a + 2); tris.Add(b + 3); tris.Add(a + 3);
                    // sides
                    tris.Add(a); tris.Add(b); tris.Add(b + 2);
                    tris.Add(a); tris.Add(b + 2); tris.Add(a + 2);
                    tris.Add(a + 1); tris.Add(a + 3); tris.Add(b + 3);
                    tris.Add(a + 1); tris.Add(b + 3); tris.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = "P14_Bow" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
