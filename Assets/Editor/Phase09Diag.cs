using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Phase09.EditorTools
{
    public static class Phase09Diag
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity", OpenSceneMode.Single);
            var sb = new StringBuilder();
            string[] roots = { "Phase09_WorkshopVisuals/Sign_Workshop", "Phase09_WorkshopVisuals/WallShelves", "Phase09_WorkshopVisuals/Window" };
            foreach (string p in roots)
            {
                var t = GameObject.Find(p);
                if (t == null) { sb.AppendLine("MISSING " + p); continue; }
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    var m = r.sharedMaterial;
                    Texture tex = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    sb.AppendLine($"REND {p}/{r.name} bounds={r.bounds.center}/{r.bounds.size} mat={(m != null ? m.name : "null")} shader={(m != null && m.shader != null ? m.shader.name : "null")} baseColor={(m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")} tex={(tex != null ? tex.name + " " + tex.width + "x" + tex.height + " " + tex.graphicsFormat : "null")} em={(m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")}");
                    if (r.name == "Board")
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            var uv = mf.sharedMesh.uv;
                            sb.AppendLine("   mesh=" + mf.sharedMesh.name + " verts=" + mf.sharedMesh.vertexCount + " uvCount=" + uv.Length + " bounds=" + mf.sharedMesh.bounds.size);
                            if (uv.Length > 0)
                            {
                                Vector2 mn = uv[0], mx = uv[0];
                                foreach (var u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
                                sb.AppendLine("   uv range " + mn + " .. " + mx);
                            }
                        }
                    }
                }
            }
            // read back texture pixels through a blit
            foreach (string tn in new[] { "sign_workshop", "window_winter", "wall_plaster", "floor_planks", "gift_wrap_red_gold" })
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Phase09/" + tn + ".png");
                if (tex == null) { sb.AppendLine("TEX MISSING " + tn); continue; }
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var t2 = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false);
                t2.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                t2.Apply();
                Color c1 = t2.GetPixel(tex.width / 2, tex.height / 2);
                Color c2 = t2.GetPixel(tex.width / 4, tex.height / 4);
                Color c3 = t2.GetPixel(tex.width / 2, tex.height / 4);
                sb.AppendLine($"TEX {tn} {tex.width}x{tex.height} fmt={tex.graphicsFormat} center={c1} q2={c2} q3={c3}");
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(t2);
            }
            sb.AppendLine("DIAG_DONE");
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "..")), "Reports", "p09_diag.txt"), sb.ToString());
            Debug.Log("[P9Diag] " + sb);
        }
    }
}
