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
/// Phase 15: re-authors Cat_Walking / Cat_Running into exact 50/50 stance/swing clips with
/// linearly planted paw joints (paw bone head) and identical stance phases to the runtime
/// gait sampler (LF/RR [0,0.5), RF/LR [0.5,1)). All other curves are the original clips
/// resampled to an even frame count. Writes diagnostics to Evidence/Phase_15/Measurements.
/// </summary>
public static class Phase15CatClipBuilder
{
    private const string OutDir = "X:/Evidence/Phase_15/Measurements";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly StringBuilder Log = new StringBuilder();

    private class PawDef
    {
        public string name;
        public float x, groundY, frontZ, rearZ, lift, startPhase;
    }

    /// <summary>One-off: rename the planted clip assets so the runtime clip names are Cat_Walking / Cat_Running
    /// (the AnimationClip asset name follows the file name). GUIDs and controller references are preserved.</summary>
    public static void RenameClips()
    {
        string a = AssetDatabase.MoveAsset("Assets/Animations/Cat_Walking_Planted.anim", "Assets/Animations/Cat_Walking.anim");
        string b = AssetDatabase.MoveAsset("Assets/Animations/Cat_Running_Planted.anim", "Assets/Animations/Cat_Running.anim");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        var w = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Cat_Walking.anim");
        var r = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Cat_Running.anim");
        File.WriteAllText(Path.Combine(OutDir, "cat_clip_rename.txt"), "moveA='" + a + "' moveB='" + b + "' walk=" + (w != null ? w.name + "/" + w.length.ToString("F4", Inv) : "null") + " run=" + (r != null ? r.name + "/" + r.length.ToString("F4", Inv) : "null"));
        Debug.Log("P15_CAT_RENAME_DONE");
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        Log.Length = 0;
        try
        {
            var walkPaws = new[]
            {
                new PawDef { name = "L_FrontPaw", x = 0.36931f, groundY = 0.38064f, frontZ = -0.45f, rearZ = -0.19f, lift = 0.085f, startPhase = 0.0f },
                new PawDef { name = "R_FrontPaw", x = -0.36931f, groundY = 0.38064f, frontZ = -0.45f, rearZ = -0.19f, lift = 0.085f, startPhase = 0.5f },
                new PawDef { name = "L_RearPaw",  x = 0.25011f, groundY = 0.27406f, frontZ = 0.30f,  rearZ = 0.56f,  lift = 0.075f, startPhase = 0.5f },
                new PawDef { name = "R_RearPaw",  x = -0.25011f, groundY = 0.27405f, frontZ = 0.30f,  rearZ = 0.56f,  lift = 0.075f, startPhase = 0.0f },
            };
            var runPaws = new[]
            {
                new PawDef { name = "L_FrontPaw", x = 0.36931f, groundY = 0.38064f, frontZ = -0.45f, rearZ = -0.19f, lift = 0.125f, startPhase = 0.0f },
                new PawDef { name = "R_FrontPaw", x = -0.36931f, groundY = 0.38064f, frontZ = -0.45f, rearZ = -0.19f, lift = 0.125f, startPhase = 0.5f },
                new PawDef { name = "L_RearPaw",  x = 0.25011f, groundY = 0.27406f, frontZ = 0.30f,  rearZ = 0.56f,  lift = 0.105f, startPhase = 0.5f },
                new PawDef { name = "R_RearPaw",  x = -0.25011f, groundY = 0.27405f, frontZ = 0.30f,  rearZ = 0.56f,  lift = 0.105f, startPhase = 0.0f },
            };

            Build("Assets/Models/Animations/Cat_Walking.fbx", "Assets/Animations/Cat_Walking.anim", 28, "Cat_Walking", walkPaws);
            Build("Assets/Models/Animations/Cat_Running.fbx", "Assets/Animations/Cat_Running.anim", 16, "Cat_Running", runPaws);

            // Wire into the controller
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/CatAnimator.controller");
            var walkAsset = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Cat_Walking.anim");
            var runAsset = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Cat_Running.anim");
            foreach (var cs in ctrl.layers[0].stateMachine.states)
            {
                if (cs.state.name == "Cat_Walking") cs.state.motion = walkAsset;
                if (cs.state.name == "Cat_Running") cs.state.motion = runAsset;
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Log.AppendLine("CONTROLLER WIRED: Cat_Walking -> " + walkAsset.name + " (" + walkAsset.length.ToString("F4", Inv) + "s), Cat_Running -> " + runAsset.name + " (" + runAsset.length.ToString("F4", Inv) + "s)");
            Log.AppendLine("CAT_CLIP_BUILD_OK");
        }
        catch (Exception e)
        {
            Log.AppendLine("CAT_CLIP_BUILD_FAILED: " + e);
            throw;
        }
        finally
        {
            File.WriteAllText(Path.Combine(OutDir, "cat_clip_build.txt"), Log.ToString());
        }
    }

    private static void Build(string fbx, string outPath, int frames, string clipName, PawDef[] paws)
    {
        Log.AppendLine("================ BUILD " + outPath + " from " + fbx + " frames=" + frames + " ================");
        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        AnimationClip oldClip = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) { var ac = o as AnimationClip; if (ac != null && !ac.name.StartsWith("__preview__")) { oldClip = ac; break; } }
        if (modelAsset == null || oldClip == null) throw new Exception("missing fbx/clip " + fbx);
        float oldLen = oldClip.length;
        float newLen = frames / 30f;
        Log.AppendLine(string.Format(Inv, "old clip '{0}' len={1:F4} fps={2:F2} bindings={3}; new len={4:F4} fps=30", oldClip.name, oldLen, oldClip.frameRate, AnimationUtility.GetCurveBindings(oldClip).Length, newLen));

        // 1) Remove any previous output and create a new clip asset
        if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);
        var clip = new AnimationClip { name = clipName, frameRate = 30f, legacy = false };
        var settings = AnimationUtility.GetAnimationClipSettings(oldClip);
        settings.loopTime = true;
        settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        // 2) Resample every original curve onto the new even frame grid
        int n = frames;
        var times = new float[n + 1];
        for (int i = 0; i <= n; i++) times[i] = i / 30f;
        var oldBindings = AnimationUtility.GetCurveBindings(oldClip);
        var pawPaths = new Dictionary<string, string>();
        foreach (var pd in paws)
        {
            string match = null;
            foreach (var b in oldBindings)
            {
                int idx = b.path.LastIndexOf('/');
                string leaf = idx >= 0 ? b.path.Substring(idx + 1) : b.path;
                if (leaf == pd.name) { match = b.path; break; }
            }
            if (match == null) throw new Exception("paw path not found for " + pd.name);
            pawPaths[pd.name] = match;
        }
        int resampled = 0;
        foreach (var b in oldBindings)
        {
            string leaf = b.path.Substring(b.path.LastIndexOf('/') + 1);
            if (pawPaths.Values.Contains(b.path) && b.propertyName.StartsWith("m_LocalPosition")) continue; // replaced below
            var src = AnimationUtility.GetEditorCurve(oldClip, b);
            if (src == null || src.keys.Length == 0) continue;
            var vals = new float[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float tOld = Mathf.Min((float)i / n * oldLen, Mathf.Max(0f, oldLen - 1e-4f));
                vals[i] = src.Evaluate(tOld);
            }
            AnimationUtility.SetEditorCurve(clip, b, MakeCurve(times, vals));
            resampled++;
        }
        Log.AppendLine("resampled body curves: " + resampled);
        AssetDatabase.CreateAsset(clip, outPath);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

        // 3) Compute paw local-position curves at 60 Hz from the world-space target trajectories
        const int sub = 2; // 60 Hz keys
        int m = n * sub;
        var pTimes = new float[m + 1];
        for (int i = 0; i <= m; i++) pTimes[i] = i / (30f * sub);
        var instance = UnityEngine.Object.Instantiate(modelAsset);
        instance.transform.position = Vector3.zero;
        instance.transform.rotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        var all = instance.GetComponentsInChildren<Transform>(true);
        var localVals = new Dictionary<string, float[][]>();
        foreach (var pd in paws) localVals[pd.name] = new float[3][];
        for (int i = 0; i <= m; i++)
        {
            float t = pTimes[i];
            float phase = Mathf.Repeat(t / newLen, 1f);
            clip.SampleAnimation(instance, t);
            foreach (var pd in paws)
            {
                var paw = all.FirstOrDefault(tr => tr.name == pd.name);
                if (paw == null || paw.parent == null) throw new Exception("paw transform missing " + pd.name);
                Vector3 target = PawTarget(pd, phase);
                Vector3 world = instance.transform.TransformPoint(target);
                Vector3 lp = paw.parent.InverseTransformPoint(world);
                for (int k = 0; k < 3; k++)
                {
                    if (localVals[pd.name][k] == null) localVals[pd.name][k] = new float[m + 1];
                    localVals[pd.name][k][i] = k == 0 ? lp.x : (k == 1 ? lp.y : lp.z);
                }
            }
        }
        foreach (var pd in paws)
        {
            string path = pawPaths[pd.name];
            string[] comps = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };
            for (int k = 0; k < 3; k++)
            {
                var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), comps[k]);
                AnimationUtility.SetEditorCurve(clip, binding, MakeCurve(pTimes, localVals[pd.name][k]));
            }
        }
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        UnityEngine.Object.DestroyImmediate(instance);

        // 4) Verify: re-sample the saved clip at 120 Hz and report root-space paw deviation from design
        var verify = UnityEngine.Object.Instantiate(modelAsset);
        verify.transform.position = Vector3.zero; verify.transform.rotation = Quaternion.identity; verify.transform.localScale = Vector3.one;
        var vAll = verify.GetComponentsInChildren<Transform>(true);
        var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        float maxDev = 0f, maxStanceDev = 0f, maxPosDev = 0f;
        float[] maxSlipStance = new float[4];
        int steps = n * 4;
        var pawTr = paws.Select(pd => vAll.FirstOrDefault(tr => tr.name == pd.name)).ToArray();
        var t0Pos = new Vector3[4]; var armed = new bool[4];
        for (int i = 0; i <= steps; i++)
        {
            float t = newLen * i / steps;
            float phase = Mathf.Repeat(t / newLen, 1f);
            saved.SampleAnimation(verify, t);
            for (int p = 0; p < paws.Length; p++)
            {
                var pd = paws[p];
                Vector3 got = verify.transform.InverseTransformPoint(pawTr[p].position);
                Vector3 want = PawTarget(pd, phase);
                float dev = new Vector2(got.x - want.x, got.z - want.z).magnitude + Mathf.Abs(got.y - want.y);
                if (dev > maxDev) maxDev = dev;
                float pp = Mathf.Repeat(phase - pd.startPhase, 1f);
                bool inStance = pp < 0.5f;
                // world-locked check: in stance, paw local + body advance must cancel
                if (inStance)
                {
                    if (!armed[p]) { armed[p] = true; t0Pos[p] = got; }
                    Vector3 rel = new Vector3(got.x - t0Pos[p].x, got.y - t0Pos[p].y, got.z - t0Pos[p].z);
                    // body moves forward (-z) by 0.52 root units per full cycle => 0.52*pp within this stance
                    float drift = (got.z - t0Pos[p].z) - 0.52f * pp;
                    float slip = new Vector2(rel.x, drift).magnitude;
                    if (slip > maxSlipStance[p]) maxSlipStance[p] = slip;
                    maxStanceDev = Mathf.Max(maxStanceDev, dev);
                }
                else { armed[p] = false; }
                maxPosDev = Mathf.Max(maxPosDev, dev);
            }
        }
        UnityEngine.Object.DestroyImmediate(verify);
        Log.AppendLine(string.Format(Inv, "VERIFY {0}: len={1:F4} isLooping={2} frameRate={3} max design deviation (root units, all phases)={4:F4} ({5:F2} mm armature) ; stance slip from linear key targets={6:F4}",
            saved.name, saved.length, saved.isLooping, saved.frameRate, maxDev, maxDev * 1000f,
            string.Join(",", maxSlipStance.Select(v => v.ToString("F4", Inv)))));
        Log.AppendLine("bindings now: " + AnimationUtility.GetCurveBindings(saved).Length);
    }

    private static Vector3 PawTarget(PawDef pd, float phase)
    {
        float p = Mathf.Repeat(phase - pd.startPhase, 1f);
        if (p < 0.5f)
        {
            float u = p / 0.5f;
            return new Vector3(pd.x, pd.groundY, Mathf.Lerp(pd.frontZ, pd.rearZ, u));
        }
        else
        {
            float s = (p - 0.5f) / 0.5f;
            float e = s * s * (3f - 2f * s);
            return new Vector3(pd.x, pd.groundY + pd.lift * Mathf.Sin(Mathf.PI * s), Mathf.Lerp(pd.rearZ, pd.frontZ, e));
        }
    }

    private static AnimationCurve MakeCurve(float[] times, float[] values)
    {
        int n = times.Length;
        var curve = new AnimationCurve();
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
            keys[i].inTangent = slopeIn; keys[i].outTangent = slopeOut;
            keys[i].tangentMode = 0;
        }
        curve.keys = keys;
        return curve;
    }
}

