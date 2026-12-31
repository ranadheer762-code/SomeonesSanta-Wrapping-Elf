using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Phase 15 elf animation completion:
///  - Elf_Running.anim : independent 20-frame (0.6667 s) run cycle derived from Elf_Walking
///    (wider arm/leg swing, forward torso lean, stronger bob).
///  - Elf_Reaction.anim: one-shot 1.2 s "oh no!" reaction (reaches after the escaped gift,
///    leans back, shakes head/hands) used on rebellious-gift escape events.
///  - Rebuilds ElfAnimator with Idle / Walking / Running / Wrapping / Happy / Reaction states
///    and clean transitions (Idle<->Walking<->Running, AnyState->Wrapping/Happy/Reaction).
/// </summary>
public static class Phase15ElfBuilder
{
    private const string OutDir = "X:/Evidence/Phase_15/Measurements";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly StringBuilder Log = new StringBuilder();
    private const float Fps = 30f;

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        Log.Length = 0;
        try
        {
            BuildRunning();
            BuildReaction();
            RebuildController();
            Log.AppendLine("ELF_BUILD_OK");
        }
        catch (Exception e)
        {
            Log.AppendLine("ELF_BUILD_FAILED: " + e);
            throw;
        }
        finally
        {
            File.WriteAllText(Path.Combine(OutDir, "elf_build.txt"), Log.ToString());
        }
    }

    // ------------------------------------------------------------------ helpers
    private static AnimationCurve MakeCurve(float[] times, float[] values)
    {
        int n = times.Length;
        var keys = new Keyframe[n];
        for (int i = 0; i < n; i++) keys[i] = new Keyframe(times[i], values[i]);
        for (int i = 0; i < n; i++)
        {
            float slopeIn, slopeOut;
            if (i == 0) { slopeOut = (values[1] - values[0]) / (times[1] - times[0]); slopeIn = slopeOut; }
            else if (i == n - 1) { slopeIn = (values[n - 1] - values[n - 2]) / (times[n - 1] - times[n - 2]); slopeOut = slopeIn; }
            else
            {
                slopeIn = (values[i] - values[i - 1]) / (times[i] - times[i - 1]);
                slopeOut = (values[i + 1] - values[i]) / (times[i + 1] - times[i]);
            }
            keys[i].inTangent = slopeIn; keys[i].outTangent = slopeOut; keys[i].tangentMode = 0;
        }
        var c = new AnimationCurve(); c.keys = keys; return c;
    }

    private static AnimationClip LoadClip(string fbx)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) { var ac = o as AnimationClip; if (ac != null && !ac.name.StartsWith("__preview__")) return ac; }
        return null;
    }

    private static string Leaf(string path) { int i = path.LastIndexOf('/'); return i >= 0 ? path.Substring(i + 1) : path; }

    private static Quaternion QuatPow(Quaternion q, float power)
    {
        float angle; Vector3 axis;
        q.ToAngleAxis(out angle, out axis);
        if (angle > 180f) angle -= 360f;
        if (axis.sqrMagnitude < 1e-8f || Mathf.Abs(angle) < 1e-4f) return Quaternion.identity;
        return Quaternion.AngleAxis(angle * power, axis);
    }

    private static Quaternion MeanQuat(IList<Quaternion> list)
    {
        Quaternion acc = list[0];
        for (int i = 1; i < list.Count; i++)
        {
            var q = list[i];
            if (Quaternion.Dot(acc, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            acc = new Quaternion(acc.x + q.x, acc.y + q.y, acc.z + q.z, acc.w + q.w);
        }
        return Quaternion.Normalize(acc);
    }

    private static Transform FindByPath(Transform root, string path)
    {
        // clip paths like "Elf_Armature/Root/Pelvis/Spine"
        Transform t = root;
        foreach (var part in path.Split('/')) { t = t.Find(part); if (t == null) return null; }
        return t;
    }

    // ------------------------------------------------------------------ RUNNING
    private static void BuildRunning()
    {
        Log.AppendLine("================ ELF_RUNNING ================");
        const string fbx = "Assets/Models/Animations/Elf_Walking.fbx";
        const string outPath = "Assets/Animations/Elf_Running.anim";
        const int N = 20;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var oldClip = LoadClip(fbx);
        float oldLen = oldClip.length, newLen = N / Fps;
        Log.AppendLine(string.Format(Inv, "source '{0}' len={1:F4} bindings={2}; new frames={3} len={4:F4}", oldClip.name, oldLen, AnimationUtility.GetCurveBindings(oldClip).Length, N, newLen));

        if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);
        var clip = new AnimationClip { name = "Elf_Running", frameRate = Fps, legacy = false };
        var settings = AnimationUtility.GetAnimationClipSettings(oldClip);
        settings.loopTime = true; settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        var times = new float[N + 1];
        for (int i = 0; i <= N; i++) times[i] = i / Fps;
        foreach (var b in AnimationUtility.GetCurveBindings(oldClip))
        {
            var src = AnimationUtility.GetEditorCurve(oldClip, b);
            if (src == null || src.keys.Length == 0) continue;
            var vals = new float[N + 1];
            for (int i = 0; i <= N; i++)
                vals[i] = src.Evaluate(Mathf.Min((float)i / N * oldLen, Mathf.Max(0f, oldLen - 1e-4f)));
            AnimationUtility.SetEditorCurve(clip, b, MakeCurve(times, vals));
        }
        AssetDatabase.CreateAsset(clip, outPath);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

        // Amplify selected bone swings + add forward lean + stronger bob
        var inst = UnityEngine.Object.Instantiate(model);
        inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        var bindings = AnimationUtility.GetCurveBindings(clip);
        var rotPaths = bindings.Where(b => b.propertyName.StartsWith("m_LocalRotation")).Select(b => b.path).Distinct().ToList();
        var amp = new Dictionary<string, float>
        {
            { "L_Thigh", 1.22f }, { "R_Thigh", 1.22f }, { "L_LowerLeg", 1.22f }, { "R_LowerLeg", 1.22f },
            { "L_Foot", 1.15f }, { "R_Foot", 1.15f },
            { "L_UpperArm", 1.40f }, { "R_UpperArm", 1.40f }, { "L_Forearm", 1.40f }, { "R_Forearm", 1.40f },
            { "L_Hand", 1.30f }, { "R_Hand", 1.30f },
        };
        // mean pose per amplified path
        var meanQ = new Dictionary<string, Quaternion>();
        foreach (var path in rotPaths)
        {
            if (!amp.ContainsKey(Leaf(path))) continue;
            var list = new List<Quaternion>();
            for (int i = 0; i < N; i++)
            {
                clip.SampleAnimation(inst, i / Fps);
                var tr = FindByPath(inst.transform, path);
                if (tr != null) list.Add(tr.localRotation);
            }
            if (list.Count > 0) meanQ[path] = MeanQuat(list);
        }
        // pelvis bob mean
        float pelvisMeanY = 0f; int pelvisN = 0; Transform pelvis = null; string pelvisPath = rotPaths.FirstOrDefault(p => Leaf(p) == "Pelvis");
        if (pelvisPath != null) pelvis = FindByPath(inst.transform, pelvisPath);

        var newRot = new Dictionary<string, Quaternion[]>();
        var newPelvisY = new float[N + 1];
        float headZBefore = 0f, headZAfter = 0f; int headCount = 0;
        for (int i = 0; i < N; i++)
        {
            float t = i / Fps;
            clip.SampleAnimation(inst, t);
            // amplify
            foreach (var path in rotPaths)
            {
                if (!meanQ.ContainsKey(path)) continue;
                var tr = FindByPath(inst.transform, path);
                if (tr == null) continue;
                Quaternion qBase = meanQ[path];
                Quaternion d = Quaternion.Inverse(qBase) * tr.localRotation;
                tr.localRotation = qBase * QuatPow(d, amp[Leaf(path)]);
                if (!newRot.ContainsKey(path)) newRot[path] = new Quaternion[N + 1];
                newRot[path][i] = tr.localRotation;
            }
            // lean (front = -z): Spine -10 deg, Chest -5 deg, Head +8 deg counter
            Transform spine = FindByPath(inst.transform, pelvisPath != null ? pelvisPath + "/Spine" : "Elf_Armature/Root/Pelvis/Spine");
            Transform chest = spine != null ? spine.Find("Chest") : null;
            Transform head = chest != null ? chest.Find("Neck")?.Find("Head") : null;
            Transform headTr = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Head");
            headZBefore += headTr != null ? headTr.position.z : 0f;
            if (spine != null)
            {
                Quaternion pw = spine.parent.rotation;
                spine.localRotation = Quaternion.Inverse(pw) * Quaternion.AngleAxis(-10f, Vector3.right) * pw * spine.localRotation;
                if (!newRot.ContainsKey(pelvisPath + "/Spine")) newRot[pelvisPath + "/Spine"] = new Quaternion[N + 1];
                newRot[pelvisPath + "/Spine"][i] = spine.localRotation;
            }
            if (chest != null)
            {
                Quaternion pw = chest.parent.rotation;
                chest.localRotation = Quaternion.Inverse(pw) * Quaternion.AngleAxis(-5f, Vector3.right) * pw * chest.localRotation;
                if (!newRot.ContainsKey(pelvisPath + "/Spine/Chest")) newRot[pelvisPath + "/Spine/Chest"] = new Quaternion[N + 1];
                newRot[pelvisPath + "/Spine/Chest"][i] = chest.localRotation;
            }
            if (headTr != null)
            {
                Quaternion pw = headTr.parent.rotation;
                headTr.localRotation = Quaternion.Inverse(pw) * Quaternion.AngleAxis(8f, Vector3.right) * pw * headTr.localRotation;
                string hp = rotPaths.FirstOrDefault(p => Leaf(p) == "Head");
                if (hp != null) { if (!newRot.ContainsKey(hp)) newRot[hp] = new Quaternion[N + 1]; newRot[hp][i] = headTr.localRotation; }
            }
            headZAfter += headTr != null ? headTr.position.z : 0f; headCount++;
            if (pelvis != null) { pelvisMeanY += pelvis.localPosition.y; pelvisN++; newPelvisY[i] = pelvis.localPosition.y; }
        }
        if (pelvis != null) pelvisMeanY /= Mathf.Max(1, pelvisN);
        // write quaternion curves (sign-continuous, loop closed)
        foreach (var kv in newRot)
        {
            var arr = kv.Value; arr[N] = arr[0];
            for (int i = 1; i <= N; i++)
                if (Quaternion.Dot(arr[i - 1], arr[i]) < 0f) arr[i] = new Quaternion(-arr[i].x, -arr[i].y, -arr[i].z, -arr[i].w);
            string[] comps = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            for (int k = 0; k < 4; k++)
            {
                var vals = new float[N + 1];
                for (int i = 0; i <= N; i++) vals[i] = k == 0 ? arr[i].x : k == 1 ? arr[i].y : k == 2 ? arr[i].z : arr[i].w;
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(kv.Key, typeof(Transform), comps[k]), MakeCurve(times, vals));
            }
        }
        if (pelvis != null && pelvisPath != null)
        {
            var vals = new float[N + 1];
            for (int i = 0; i < N; i++) vals[i] = pelvisMeanY + (newPelvisY[i] - pelvisMeanY) * 1.35f;
            vals[N] = vals[0];
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(pelvisPath, typeof(Transform), "m_LocalPosition.y"), MakeCurve(times, vals));
        }
        EditorUtility.SetDirty(clip); AssetDatabase.SaveAssets(); AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        UnityEngine.Object.DestroyImmediate(inst);

        // verify
        var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        var vInst = UnityEngine.Object.Instantiate(model);
        float minHandY = 99f, maxHandY = -99f, minFootZ = 99f, maxFootZ = -99f, maxQDiff = 0f;
        Transform lh = vInst.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "L_Hand");
        Transform rf = vInst.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "R_Foot");
        saved.SampleAnimation(vInst, 0f);
        Quaternion[] q0 = vInst.GetComponentsInChildren<Transform>(true).Select(x => x.localRotation).ToArray();
        Quaternion[] q0Check = null;
        for (int i = 0; i <= N * 4; i++)
        {
            saved.SampleAnimation(vInst, saved.length * i / (N * 4));
            if (lh != null) { minHandY = Mathf.Min(minHandY, lh.position.y); maxHandY = Mathf.Max(maxHandY, lh.position.y); }
            if (rf != null) { minFootZ = Mathf.Min(minFootZ, rf.position.z); maxFootZ = Mathf.Max(maxFootZ, rf.position.z); }
            if (i == N * 4)
            {
                var qN = vInst.GetComponentsInChildren<Transform>(true).Select(x => x.localRotation).ToArray();
                for (int b = 0; b < q0.Length; b++) maxQDiff = Mathf.Max(maxQDiff, Quaternion.Angle(q0[b], qN[b]));
            }
        }
        AnimatorStateInfo si = default;
        Log.AppendLine(string.Format(Inv, "Elf_Running: len={0:F4} looping={1} fps={2} bindings={3} | L_Hand.y range {4:F3}..{5:F3} | R_Foot.z range {6:F3}..{7:F3} | loop closure max angle diff {8:F4} deg | mean head z shift {9:F4}",
            saved.length, saved.isLooping, saved.frameRate, AnimationUtility.GetCurveBindings(saved).Length, minHandY, maxHandY, minFootZ, maxFootZ, maxQDiff, headCount > 0 ? (headZAfter - headZBefore) / headCount : 0f));
        UnityEngine.Object.DestroyImmediate(vInst);
    }

    // ------------------------------------------------------------------ REACTION
    private class Pose
    {
        public Dictionary<string, Vector3> pos = new Dictionary<string, Vector3>();
        public Dictionary<string, Quaternion> rot = new Dictionary<string, Quaternion>();
        public Dictionary<string, Vector3> scale = new Dictionary<string, Vector3>();
    }

    private static Pose CapturePose(Transform root, IEnumerable<string> paths)
    {
        var p = new Pose();
        foreach (var path in paths)
        {
            var tr = FindByPath(root, path); if (tr == null) continue;
            p.pos[path] = tr.localPosition; p.rot[path] = tr.localRotation; p.scale[path] = tr.localScale;
        }
        return p;
    }

    private static void ApplyPose(Transform root, Pose p)
    {
        // parents first: sort by path depth then alphabetically (paths are hierarchical)
        foreach (var path in p.rot.Keys.OrderBy(k => k.Count(c => c == '/')).ThenBy(k => k))
        {
            var tr = FindByPath(root, path); if (tr == null) continue;
            tr.localPosition = p.pos[path]; tr.localRotation = p.rot[path]; tr.localScale = p.scale[path];
        }
    }

    private static void BuildReaction()
    {
        Log.AppendLine("================ ELF_REACTION ================");
        const string idleFbx = "Assets/Models/Animations/Elf_Idle.fbx";
        const string wrapFbx = "Assets/Models/Animations/Elf_Wrapping.fbx";
        const string outPath = "Assets/Animations/Elf_Reaction.anim";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(idleFbx);
        var idleClip = LoadClip(idleFbx);
        var wrapClip = LoadClip(wrapFbx);
        var inst = UnityEngine.Object.Instantiate(model);
        inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        var idleBindings = AnimationUtility.GetCurveBindings(idleClip);
        var idlePaths = idleBindings.Select(b => b.path).Distinct().ToList();
        var wrapPaths = AnimationUtility.GetCurveBindings(wrapClip).Select(b => b.path).Distinct().ToList();
        if (wrapPaths.Any(p => !idlePaths.Contains(p))) { Log.AppendLine("note: wrapping has extra paths: " + string.Join(",", wrapPaths.Except(idlePaths))); }

        idleClip.SampleAnimation(inst, 0f);
        float idleHandZ = inst.GetComponentsInChildren<Transform>(true).First(x => x.name == "L_Hand").position.z;
        Pose idle = CapturePose(inst.transform, idlePaths);
        Log.AppendLine("idle sample: Root w=" + FindByPath(inst.transform, idlePaths.First(p => Leaf(p) == "Root")).position.ToString("F4", Inv) + " Pelvis w=" + FindByPath(inst.transform, idlePaths.First(p => Leaf(p) == "Pelvis")).position.ToString("F4", Inv) + " Head w=" + FindByPath(inst.transform, idlePaths.First(p => Leaf(p) == "Head")).position.ToString("F4", Inv));
        Log.AppendLine("idle captured: Root l=" + idle.pos[idlePaths.First(p => Leaf(p) == "Root")].ToString("F4", Inv) + " Pelvis l=" + idle.pos[idlePaths.First(p => Leaf(p) == "Pelvis")].ToString("F4", Inv) + " Spine l=" + idle.pos[idlePaths.First(p => Leaf(p) == "Spine")].ToString("F4", Inv) + " Head l=" + idle.pos[idlePaths.First(p => Leaf(p) == "Head")].ToString("F4", Inv) + " pelvisParentScale=" + FindByPath(inst.transform, idlePaths.First(p => Leaf(p) == "Pelvis")).parent.localScale.ToString("F2", Inv));
        wrapClip.SampleAnimation(inst, 42f / Fps);
        float wrapHandZ = inst.GetComponentsInChildren<Transform>(true).First(x => x.name == "L_Hand").position.z;
        Pose wrap = CapturePose(inst.transform, wrapPaths);

        string rootP = idlePaths.First(p => Leaf(p) == "Root");
        string pelvisP = idlePaths.First(p => Leaf(p) == "Pelvis");
        string spineP = idlePaths.First(p => Leaf(p) == "Spine");
        string chestP = idlePaths.First(p => Leaf(p) == "Chest");
        string headP = idlePaths.First(p => Leaf(p) == "Head");
        string[] armLeaves = { "L_UpperArm", "L_Forearm", "L_Hand", "R_UpperArm", "R_Forearm", "R_Hand" };
        var armPaths = armLeaves.Select(l => idlePaths.FirstOrDefault(p => Leaf(p) == l)).Where(p => p != null).ToArray();
        string handP = idlePaths.First(p => Leaf(p) == "L_Hand");
        Log.AppendLine("front check: idle L_Hand world z=" + idleHandZ.ToString("F3", Inv) + " wrapping L_Hand world z=" + wrapHandZ.ToString("F3", Inv));

        // ---- shock pose
        Pose shock = new Pose();
        foreach (var path in idlePaths) { shock.pos[path] = idle.pos[path]; shock.rot[path] = idle.rot[path]; shock.scale[path] = idle.scale[path]; }
        foreach (var p in armPaths) shock.rot[p] = wrap.rot[p];
        shock.pos[pelvisP] = idle.pos[pelvisP] + new Vector3(0f, -0.00025f, 0.0005f); // local units are scaled by the rig (x100)
        ApplyPose(inst.transform, shock);
        Log.AppendLine("after apply (before lean): root local=" + FindByPath(inst.transform, rootP).localPosition.ToString("F4", Inv) + " pelvis local=" + FindByPath(inst.transform, pelvisP).localPosition.ToString("F4", Inv) + " head world=" + FindByPath(inst.transform, headP).position.ToString("F4", Inv) + " | idle root local=" + idle.pos[rootP].ToString("F4", Inv) + " idle pelvis local=" + idle.pos[pelvisP].ToString("F4", Inv));
        // lean back + head tilt via world-space X rotation (front = -z, back = +z)
        var spineTr = FindByPath(inst.transform, spineP);
        var chestTr = FindByPath(inst.transform, chestP);
        var headTr = FindByPath(inst.transform, headP);
        spineTr.localRotation = Quaternion.Inverse(spineTr.parent.rotation) * Quaternion.AngleAxis(10f, Vector3.right) * spineTr.parent.rotation * spineTr.localRotation;
        chestTr.localRotation = Quaternion.Inverse(chestTr.parent.rotation) * Quaternion.AngleAxis(6f, Vector3.right) * chestTr.parent.rotation * chestTr.localRotation;
        headTr.localRotation = Quaternion.Inverse(headTr.parent.rotation) * Quaternion.AngleAxis(7f, Vector3.right) * headTr.parent.rotation * headTr.localRotation;
        shock = CapturePose(inst.transform, idlePaths);
        Log.AppendLine("shock: L_Hand world=" + FindByPath(inst.transform, handP).position.ToString("F3", Inv) + " head world=" + FindByPath(inst.transform, headP).position.ToString("F3", Inv));

        // ---- shake variants
        Func<float, float, float, Pose> makeShake = (spineYaw, headYaw, armLift) =>
        {
            ApplyPose(inst.transform, shock);
            var sp = FindByPath(inst.transform, spineP);
            sp.localRotation = Quaternion.Inverse(sp.parent.rotation) * Quaternion.AngleAxis(spineYaw, Vector3.up) * sp.parent.rotation * sp.localRotation;
            var hd = FindByPath(inst.transform, headP);
            hd.localRotation = Quaternion.Inverse(hd.parent.rotation) * Quaternion.AngleAxis(headYaw, Vector3.up) * hd.parent.rotation * hd.localRotation;
            foreach (var ap in armPaths)
            {
                var tr = FindByPath(inst.transform, ap);
                tr.localRotation = Quaternion.Inverse(tr.parent.rotation) * Quaternion.AngleAxis(armLift, Vector3.right) * tr.parent.rotation * tr.localRotation;
            }
            return CapturePose(inst.transform, idlePaths);
        };
        Pose shakeA = makeShake(4f, 10f, 8f);
        Pose shakeB = makeShake(-4f, -10f, -6f);

        // ---- key poses
        var keyTimes = new[] { 0f, 0.20f, 0.42f, 0.54f, 0.66f, 0.78f, 0.88f, 1.20f };
        var keyPoses = new[] { idle, shock, shakeA, shakeB, shakeA, shakeB, shock, idle };
        int K = keyTimes.Length;

        if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);
        var clip = new AnimationClip { name = "Elf_Reaction", frameRate = Fps, legacy = false };
        var settings = AnimationUtility.GetAnimationClipSettings(idleClip);
        settings.loopTime = false; settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, outPath);

        foreach (var path in idlePaths)
        {
            // which channels does the idle clip bind for this path?
            var props = new HashSet<string>(idleBindings.Where(b => b.path == path).Select(b => b.propertyName));
            string[] posC = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
            string[] rotC = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            string[] sclC = { "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" };
            for (int k = 0; k < 3; k++)
            {
                if (!props.Contains(posC[k])) continue;
                var vals = new float[K];
                for (int j = 0; j < K; j++) { Vector3 v = keyPoses[j].pos[path]; vals[j] = k == 0 ? v.x : k == 1 ? v.y : v.z; }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), posC[k]), MakeCurve(keyTimes, vals));
            }
            for (int k = 0; k < 4; k++)
            {
                if (!props.Contains(rotC[k])) continue;
                var vals = new float[K];
                Quaternion prev = Quaternion.identity; bool hasPrev = false;
                for (int j = 0; j < K; j++)
                {
                    Quaternion q = keyPoses[j].rot[path];
                    if (hasPrev && Quaternion.Dot(prev, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev = q; hasPrev = true;
                    vals[j] = k == 0 ? q.x : k == 1 ? q.y : k == 2 ? q.z : q.w;
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), rotC[k]), MakeCurve(keyTimes, vals));
            }
            for (int k = 0; k < 3; k++)
            {
                if (!props.Contains(sclC[k])) continue;
                var vals = new float[K];
                for (int j = 0; j < K; j++) { Vector3 v = keyPoses[j].scale[path]; vals[j] = k == 0 ? v.x : k == 1 ? v.y : v.z; }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), sclC[k]), MakeCurve(keyTimes, vals));
            }
        }
        EditorUtility.SetDirty(clip); AssetDatabase.SaveAssets(); AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

        // verify (world/root-space readback)
        idleClip.SampleAnimation(inst, 0f);
        Vector3 hand0 = FindByPath(inst.transform, idlePaths.First(p => Leaf(p) == "L_Hand")).position;
        Vector3 head0 = FindByPath(inst.transform, headP).position;
        var all0 = inst.GetComponentsInChildren<Transform>(true).Select(t => t.localRotation).ToArray();
        var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        if (saved == null) { Log.AppendLine("VERIFY FAILED: saved clip missing; exists on disk=" + File.Exists(outPath) + " fileExists=" + AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath)); }
        saved.SampleAnimation(inst, 0.30f);
        Vector3 handShock = FindByPath(inst.transform, idlePaths.First(p => Leaf(p) == "L_Hand")).position;
        Vector3 headShock = FindByPath(inst.transform, headP).position;
        saved.SampleAnimation(inst, 1.20f);
        var all1 = inst.GetComponentsInChildren<Transform>(true).Select(t => t.localRotation).ToArray();
        float maxEndDiff = 0f;
        for (int b = 0; b < all0.Length; b++) maxEndDiff = Mathf.Max(maxEndDiff, Quaternion.Angle(all0[b], all1[b]));
        Log.AppendLine(string.Format(Inv, "Elf_Reaction: len={0:F4} looping={1} fps={2} bindings={3} keys={4} | L_Hand idle {5} -> shock {6} (dy {7:F3}, dz {8:F3}) | Head z {9:F3} -> {10:F3} | end-vs-start max angle {11:F4}",
            saved.length, saved.isLooping, saved.frameRate, AnimationUtility.GetCurveBindings(saved).Length, K, hand0.ToString("F3", Inv), handShock.ToString("F3", Inv), handShock.y - hand0.y, handShock.z - hand0.z, head0.z, headShock.z, maxEndDiff));
        UnityEngine.Object.DestroyImmediate(inst);
    }

    // ------------------------------------------------------------------ CONTROLLER
    private static void RebuildController()
    {
        Log.AppendLine("================ ELF ANIMATOR REBUILD ================");
        const string ctrlPath = "Assets/Animations/ElfAnimator.controller";
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (ctrl == null) throw new Exception("ElfAnimator.controller missing");
        var sm = ctrl.layers[0].stateMachine;

        // remove existing any-state transitions, state transitions, states
        foreach (var t in sm.anyStateTransitions.ToArray()) sm.RemoveAnyStateTransition(t);
        foreach (var cs in sm.states.ToArray())
        {
            foreach (var t in cs.state.transitions.ToArray()) cs.state.RemoveTransition(t);
            sm.RemoveState(cs.state);
        }
        // parameters
        Action<string, AnimatorControllerParameterType> ensureParam = (name, type) =>
        {
            if (!ctrl.parameters.Any(p => p.name == name)) ctrl.AddParameter(name, type);
        };
        ensureParam("Speed", AnimatorControllerParameterType.Float);
        ensureParam("Wrap", AnimatorControllerParameterType.Trigger);
        ensureParam("Happy", AnimatorControllerParameterType.Trigger);
        ensureParam("WalkAnimSpeed", AnimatorControllerParameterType.Float);
        ensureParam("RunAnimSpeed", AnimatorControllerParameterType.Float);
        ensureParam("Running", AnimatorControllerParameterType.Bool);
        ensureParam("Reaction", AnimatorControllerParameterType.Trigger);

        AnimationClip Clip(string path) { var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(path); if (c == null) throw new Exception("missing clip " + path); return c; }
        var idle = sm.AddState("Idle", new Vector3(300, 0, 0)); idle.motion = Clip("Assets/Models/Animations/Elf_Idle.fbx");
        var walk = sm.AddState("Walking", new Vector3(560, -40, 0)); walk.motion = Clip("Assets/Models/Animations/Elf_Walking.fbx"); walk.speed = 1f; walk.speedParameterActive = true; walk.speedParameter = "WalkAnimSpeed";
        var run = sm.AddState("Running", new Vector3(560, 80, 0)); run.motion = Clip("Assets/Animations/Elf_Running.anim"); run.speed = 1f; run.speedParameterActive = true; run.speedParameter = "RunAnimSpeed";
        var wrap = sm.AddState("Wrapping", new Vector3(560, 200, 0)); wrap.motion = Clip("Assets/Models/Animations/Elf_Wrapping.fbx");
        var happy = sm.AddState("Happy", new Vector3(300, 200, 0)); happy.motion = Clip("Assets/Models/Animations/Elf_Happy_Reaction.fbx");
        var reaction = sm.AddState("Reaction", new Vector3(300, 320, 0)); reaction.motion = Clip("Assets/Animations/Elf_Reaction.anim");
        sm.defaultState = idle;

        AnimatorStateTransition ST(AnimatorState from, AnimatorState to, float dur, bool hasExit, float exitT, params (AnimatorConditionMode mode, float thr, string param)[] conds)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = hasExit; t.exitTime = exitT; t.duration = dur; t.hasFixedDuration = true; t.offset = 0f; t.interruptionSource = TransitionInterruptionSource.None;
            foreach (var c in conds) t.AddCondition(c.mode, c.thr, c.param);
            return t;
        }
        void Any(AnimatorState to, float dur, params (AnimatorConditionMode mode, float thr, string param)[] conds)
        {
            var t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false; t.exitTime = 0.75f; t.duration = dur; t.hasFixedDuration = true; t.offset = 0f; t.canTransitionToSelf = false;
            foreach (var c in conds) t.AddCondition(c.mode, c.thr, c.param);
        }
        var GT = AnimatorConditionMode.Greater; var LT = AnimatorConditionMode.Less; var IS = AnimatorConditionMode.If; var NOT = AnimatorConditionMode.IfNot;

        // Idle <-> Walking <-> Running
        ST(idle, run, 0.15f, false, 0.9f, (GT, 0.12f, "Speed"), (IS, 0f, "Running"));
        ST(idle, walk, 0.15f, false, 0.9f, (GT, 0.12f, "Speed"));
        ST(walk, run, 0.12f, false, 0.9f, (GT, 0.12f, "Speed"), (IS, 0f, "Running"));
        ST(run, walk, 0.15f, false, 0.9f, (GT, 0.12f, "Speed"), (NOT, 0f, "Running"));
        ST(walk, idle, 0.15f, false, 0.9f, (LT, 0.08f, "Speed"));
        ST(run, idle, 0.18f, false, 0.9f, (LT, 0.08f, "Speed"));
        // Wrapping / Happy / Reaction
        Any(wrap, 0.10f, (IS, 0f, "Wrap"));
        ST(wrap, idle, 0.10f, true, 0.90f);
        Any(happy, 0.10f, (IS, 0f, "Happy"));
        ST(happy, idle, 0.10f, true, 0.90f);
        Any(reaction, 0.08f, (IS, 0f, "Reaction"));
        ST(reaction, idle, 0.15f, true, 0.82f);

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Log.AppendLine("states: " + string.Join(", ", sm.states.Select(s => s.state.name + "[" + (s.state.motion ? s.state.motion.name : "null") + "]" + (s.state.speedParameterActive ? " speed=" + s.state.speedParameter : " speed=" + s.state.speed.ToString("F2", Inv)))));
        Log.AppendLine("params: " + string.Join(", ", ctrl.parameters.Select(p => p.name + ":" + p.type)));
        foreach (var cs in sm.states)
        {
            foreach (var t in cs.state.transitions)
                Log.AppendLine(string.Format(Inv, "  {0} -> {1} exit={2} hasExit={3} dur={4:F2} conds=[{5}]", cs.state.name, t.destinationState != null ? t.destinationState.name : "?", t.exitTime, t.hasExitTime, t.duration, string.Join(" && ", t.conditions.Select(c => c.parameter + " " + c.mode + " " + c.threshold.ToString("F2", Inv)))));
        }
        foreach (var t in sm.anyStateTransitions)
            Log.AppendLine(string.Format(Inv, "  ANY -> {0} dur={1:F2} self={2} conds=[{3}]", t.destinationState != null ? t.destinationState.name : "?", t.duration, t.canTransitionToSelf, string.Join(" && ", t.conditions.Select(c => c.parameter + " " + c.mode + " " + c.threshold.ToString("F2", Inv)))));
    }
}

