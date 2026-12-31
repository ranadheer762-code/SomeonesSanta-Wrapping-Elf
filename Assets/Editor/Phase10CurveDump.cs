using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Phase10.EditorTools
{
    /// <summary>Phase 10 diagnostic: compare every clip curve against the scene rest transform values.</summary>
    public static class Phase10CurveDump
    {
        private static string StageRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity", OpenSceneMode.Single);
            Transform elfRootT = null, catRootT = null;
            foreach (var r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Elf" && elfRootT == null) elfRootT = t;
                    if (t.name == "CatModel" && catRootT == null) catRootT = t;
                }
            var elfRoot = elfRootT != null ? elfRootT.gameObject : null;
            var catRoot = catRootT != null ? catRootT.gameObject : null;
            if (elfRoot == null || catRoot == null) { Debug.LogError("roots missing elf=" + (elfRoot != null) + " cat=" + (catRoot != null)); }
            var sb = new StringBuilder();
            string[] clips =
            {
                "Assets/Models/Animations/Elf_Idle.fbx", "Assets/Models/Animations/Elf_Walking.fbx",
                "Assets/Models/Animations/Elf_Wrapping.fbx", "Assets/Models/Animations/Elf_Happy_Reaction.fbx",
                "Assets/Models/Animations/Cat_Idle_Angry.fbx", "Assets/Models/Animations/Cat_Walking.fbx",
                "Assets/Models/Animations/Cat_Angry_Reaction.fbx", "Assets/Models/Animations/Cat_Alert.fbx",
            };
            foreach (var path in clips)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(path);
                var clip = all.OfType<AnimationClip>().FirstOrDefault();
                if (clip == null) { sb.AppendLine("MISSING clip in " + path); continue; }
                var rootT = clip.name.StartsWith("Elf_") ? elfRoot.transform : catRoot.transform;
                sb.AppendLine("=== " + clip.name + " length=" + clip.length.ToString("F3") + " root=" + rootT.name + " ===");
                var bones = rootT.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve == null || curve.keys.Length == 0) continue;
                    float min = float.MaxValue, max = float.MinValue;
                    foreach (var k in curve.keys) { if (k.value < min) min = k.value; if (k.value > max) max = k.value; }
                    bool varying = max - min > 1e-5f;
                    // resolve rest value from the scene
                    float rest = float.NaN;
                    string leaf = b.path.Contains("/") ? b.path.Substring(b.path.LastIndexOf('/') + 1) : b.path;
                    if (string.IsNullOrEmpty(leaf)) leaf = rootT.name;
                    Transform t;
                    if (bones.TryGetValue(leaf, out t))
                    {
                        switch (b.propertyName)
                        {
                            case "m_LocalPosition.x": rest = t.localPosition.x; break;
                            case "m_LocalPosition.y": rest = t.localPosition.y; break;
                            case "m_LocalPosition.z": rest = t.localPosition.z; break;
                            case "m_LocalRotation.x": rest = t.localRotation.x; break;
                            case "m_LocalRotation.y": rest = t.localRotation.y; break;
                            case "m_LocalRotation.z": rest = t.localRotation.z; break;
                            case "m_LocalRotation.w": rest = t.localRotation.w; break;
                            case "m_LocalScale.x": rest = t.localScale.x; break;
                            case "m_LocalScale.y": rest = t.localScale.y; break;
                            case "m_LocalScale.z": rest = t.localScale.z; break;
                        }
                    }
                    bool mismatch = false;
                    if (!float.IsNaN(rest))
                    {
                        float tol = b.propertyName.Contains("Rotation") ? 0.02f : 0.01f;
                        if (Mathf.Abs(curve.keys[0].value - rest) > tol || Mathf.Abs(min - rest) > tol || Mathf.Abs(max - rest) > tol) mismatch = true;
                    }
                    if (varying || mismatch)
                        sb.AppendLine(string.Format("  {0} {1} :: {2}  min={3:F4} max={4:F4} rest={5:F4}{6}",
                            varying ? "VAR" : "CONST", b.path, b.propertyName, min, max, rest, mismatch ? "   <<< MISMATCH" : ""));
                }
            }
            File.WriteAllText(Path.Combine(StageRoot, "Reports", "P10_curve_dump.txt"), sb.ToString());
            Debug.Log("PHASE10_CURVE_DUMP_DONE");
        }
    }
}
