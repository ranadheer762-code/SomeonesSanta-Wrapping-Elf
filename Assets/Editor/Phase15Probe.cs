using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class Phase15Probe
{
    static string OutDir => "X:/Evidence/Phase_15/Measurements";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        DumpController(sb, "Assets/Animations/CatAnimator.controller");
        DumpController(sb, "Assets/Animations/ElfAnimator.controller");

        sb.AppendLine("=== FBX clip assets ===");
        foreach (var fbx in new[] {
            "Assets/Models/Animations/Cat_Walking.fbx", "Assets/Models/Animations/Cat_Running.fbx",
            "Assets/Models/Animations/Cat_Idle_Angry.fbx", "Assets/Models/Animations/Cat_Curious.fbx", "Assets/Models/Animations/Cat_Alert.fbx", "Assets/Models/Animations/Cat_Angry_Reaction.fbx",
            "Assets/Models/Animations/Elf_Idle.fbx", "Assets/Models/Animations/Elf_Walking.fbx", "Assets/Models/Animations/Elf_Wrapping.fbx", "Assets/Models/Animations/Elf_Happy_Reaction.fbx",
            "Assets/Models/Animations/Elf_Running.fbx", "Assets/Models/Animations/Elf_Reaction.fbx", "Assets/Models/Animations/Elf_Reaction.fbx" })
        {
            if (!File.Exists(fbx)) { sb.AppendLine(fbx + " : MISSING FILE"); continue; }
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            {
                var ac = o as AnimationClip;
                if (ac == null || ac.name.StartsWith("__preview__")) continue;
                var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
                sb.AppendLine(string.Format(Inv, "{0} :: clip='{1}' len={2:F4} fps={3:F2} loop={4} events={5} bindings={6}", fbx, ac.name, ac.length, ac.frameRate, ac.isLooping, ac.events.Length, AnimationUtility.GetCurveBindings(ac).Length));
            }
        }

        DumpPaws(sb, "Assets/Models/Animations/Cat_Walking.fbx", "Cat_Walking");
        DumpPaws(sb, "Assets/Models/Animations/Cat_Running.fbx", "Cat_Running");
        DumpPaws(sb, "Assets/Models/Animations/Cat_Idle_Angry.fbx", "Idle_Angry");

        File.WriteAllText(Path.Combine(OutDir, "clip_probe.txt"), sb.ToString());
        Debug.Log("P15_PROBE_OK");
    }

    static string PathOf(Transform t, Transform stop)
    {
        var s = new List<string>();
        while (t != null && t != stop) { s.Insert(0, t.name); t = t.parent; }
        return string.Join("/", s);
    }

    static void DumpController(StringBuilder sb, string path)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        sb.AppendLine("=== CONTROLLER " + path + " ===");
        if (ctrl == null) { sb.AppendLine("MISSING"); return; }
        foreach (var layer in ctrl.layers)
        {
            sb.AppendLine("layer '" + layer.name + "' weight=" + layer.defaultWeight.ToString(Inv) + " blendingMode=" + layer.blendingMode);
            if (layer.stateMachine == null) continue;
            foreach (var cs in layer.stateMachine.states)
            {
                var st = cs.state;
                var clip = st.motion as AnimationClip;
                sb.AppendLine(string.Format(Inv, "  state '{0}' default={1} speed={2:F3} motion={3} clipLen={4:F4} writeDefault={5}", st.name,
                    layer.stateMachine.defaultState == st, st.speed, clip != null ? clip.name + "(" + AssetDatabase.GetAssetPath(clip) + ")" : (st.motion != null ? st.motion.name : "null"),
                    clip != null ? clip.length : -1f, st.writeDefaultValues));
                foreach (var t in st.transitions)
                {
                    string conds = string.Join(" && ", t.conditions.Select(c => c.parameter + " " + c.mode + " " + c.threshold.ToString("F2", Inv)));
                    sb.AppendLine(string.Format(Inv, "      -> '{0}' exitTime={1:F2} hasExit={2} dur={3:F2} hasFixed={4} fixedDur={5:F2} conds=[{6}]", t.destinationState != null ? t.destinationState.name : "?", t.exitTime, t.hasExitTime, t.duration, t.hasFixedDuration, t.offset, conds));
                }
                foreach (var e in layer.stateMachine.anyStateTransitions)
                {
                    if (e.destinationState != st) continue;
                    string conds = string.Join(" && ", e.conditions.Select(c => c.parameter + " " + c.mode + " " + c.threshold.ToString("F2", Inv)));
                    sb.AppendLine("      ANY -> '" + st.name + "' exitTime=" + e.exitTime.ToString("F2", Inv) + " hasExit=" + e.hasExitTime + " dur=" + e.duration.ToString("F2", Inv) + " conds=[" + conds + "]");
                }
            }
            sb.AppendLine("  parameters: " + string.Join(", ", ctrl.parameters.Select(p => p.name + ":" + p.type)));
        }
    }

    static void DumpPaws(StringBuilder sb, string fbx, string clipName)
    {
        sb.AppendLine("=== PAW SAMPLE " + fbx + " clip " + clipName + " ===");
        GameObject root = null;
        try
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            root = UnityEngine.Object.Instantiate(asset);
            root.transform.position = Vector3.zero; root.transform.rotation = Quaternion.identity; root.transform.localScale = Vector3.one;
            AnimationClip clip = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) { var ac = o as AnimationClip; if (ac != null && !ac.name.StartsWith("__preview__")) { clip = ac; break; } }
            if (clip == null) { sb.AppendLine("no clip"); return; }
            var all = root.GetComponentsInChildren<Transform>(true);
            sb.AppendLine("root=" + root.name + " children=" + all.Length + " paths=" + string.Join(" | ", all.Take(40).Select(t => PathOf(t, root.transform))));
            var bindings = AnimationUtility.GetCurveBindings(clip);
            sb.AppendLine("binding paths: " + string.Join(" ; ", bindings.Select(b => b.path + ":" + b.propertyName).Distinct().Take(80)));
            var pawTr = new Dictionary<string, Transform>();
            foreach (var n in new[] { "L_FrontPaw", "R_FrontPaw", "L_RearPaw", "R_RearPaw", "Root", "Spine" })
                pawTr[n] = all.FirstOrDefault(t => t.name == n);
            float len = clip.length; int N = Mathf.RoundToInt(len * 30f);
            sb.AppendLine(string.Format(Inv, "len={0:F4} N={1} frames sampled={2}", len, N, N + 1));
            sb.AppendLine("f,t,LF.x,LF.y,LF.z,RF.x,RF.y,RF.z,LR.x,LR.y,LR.z,RR.x,RR.y,RR.z,Root.x,Root.y,Root.z");
            for (int i = 0; i <= N; i++)
            {
                float t = len * i / N;
                clip.SampleAnimation(root, t);
                var line = new List<string> { i.ToString(), t.ToString("F4", Inv) };
                foreach (var n in new[] { "L_FrontPaw", "R_FrontPaw", "L_RearPaw", "R_RearPaw", "Root" })
                {
                    Vector3 p = pawTr[n] != null ? root.transform.InverseTransformPoint(pawTr[n].position) : Vector3.zero;
                    line.Add(p.x.ToString("F5", Inv)); line.Add(p.y.ToString("F5", Inv)); line.Add(p.z.ToString("F5", Inv));
                }
                sb.AppendLine(string.Join(",", line));
            }
        }
        catch (Exception e) { sb.AppendLine("ERROR " + e); }
        finally { if (root != null) UnityEngine.Object.DestroyImmediate(root); }
    }
}
