using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class Phase15ElfProbe
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Run()
    {
        string outDir = "X:/Evidence/Phase_15/Measurements";
        Directory.CreateDirectory(outDir);
        var sb = new StringBuilder();
        foreach (var fbx in new[] { "Assets/Models/Animations/Elf_Idle.fbx", "Assets/Models/Animations/Elf_Walking.fbx", "Assets/Models/Animations/Elf_Wrapping.fbx", "Assets/Models/Animations/Elf_Happy_Reaction.fbx", "Assets/Models/Animations/ElfJump.fbx" })
        {
            if (!File.Exists(fbx)) { sb.AppendLine(fbx + " MISSING"); continue; }
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            AnimationClip clip = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) { var ac = o as AnimationClip; if (ac != null && !ac.name.StartsWith("__preview__")) { clip = ac; break; } }
            if (asset == null || clip == null) { sb.AppendLine(fbx + " no clip"); continue; }
            var inst = UnityEngine.Object.Instantiate(asset);
            var all = inst.GetComponentsInChildren<Transform>(true);
            sb.AppendLine("=== " + fbx + " clip=" + clip.name + " len=" + clip.length.ToString("F4", Inv) + " fps=" + clip.frameRate.ToString("F2", Inv) + " loop=" + clip.isLooping);
            sb.AppendLine("hierarchy: " + string.Join(" | ", all.Select(t => (t.parent != null ? t.parent.name + ">" : "") + t.name)));
            var bindings = AnimationUtility.GetCurveBindings(clip);
            sb.AppendLine("paths: " + string.Join(" | ", bindings.Select(b => b.path.Replace("Armature/", "") + ":" + b.propertyName).Distinct().Take(120)));
            var bonePaths = new List<string>();
            foreach (var b in bindings)
            {
                string leaf = b.path.Substring(b.path.LastIndexOf('/') + 1);
                if (!bonePaths.Contains(leaf)) bonePaths.Add(leaf);
            }
            sb.AppendLine("animated leaves: " + string.Join(",", bonePaths));

            // Determine facing: nose/head relative to root, and positions per frame for key transforms
            string[] watch = { "Root", "Hips", "Spine", "Chest", "Head", "Neck", "L_Foot", "R_Foot", "L_Toe", "R_Toe", "L_Thigh", "R_Thigh", "L_UpperArm", "R_UpperArm", "L_Hand", "R_Hand", "L_Forearm", "R_Forearm", "L_Shin", "R_Shin" };
            var trs = watch.Select(n => all.FirstOrDefault(t => t.name == n)).ToArray();
            sb.AppendLine("available watch: " + string.Join(",", watch.Select((n, i) => trs[i] != null ? n : null).Where(x => x != null)));
            int N = Mathf.RoundToInt(clip.length * 30f);
            sb.AppendLine("frame:" + string.Join(",", watch.Select((n, i) => trs[i] != null ? n + ".x/y/z" : null).Where(x => x != null)));
            for (int i = 0; i <= N; i += Mathf.Max(1, N / 24))
            {
                float t = clip.length * i / N;
                clip.SampleAnimation(inst, t);
                var parts = new List<string> { i.ToString() };
                for (int w = 0; w < watch.Length; w++)
                {
                    if (trs[w] == null) continue;
                    Vector3 p = inst.transform.InverseTransformPoint(trs[w].position);
                    parts.Add(p.x.ToString("F3", Inv) + "/" + p.y.ToString("F3", Inv) + "/" + p.z.ToString("F3", Inv));
                }
                sb.AppendLine(string.Join(",", parts));
            }
            UnityEngine.Object.DestroyImmediate(inst);
        }
        File.WriteAllText(Path.Combine(outDir, "elf_probe.txt"), sb.ToString());
        Debug.Log("P15_ELF_PROBE_OK");
    }
}
