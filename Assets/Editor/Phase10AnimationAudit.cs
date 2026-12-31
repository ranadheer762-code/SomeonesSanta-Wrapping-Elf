using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Phase10.EditorTools
{
    /// <summary>Phase 10 animation asset audit: clips, bindings, avatars, controllers, scene wiring.</summary>
    public static class Phase10AnimationAudit
    {
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private static readonly StringBuilder sb = new StringBuilder();
        private static string StageRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");
        private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        private static void L(string s) { sb.AppendLine(s); Debug.Log("[P10Audit] " + s); }

        public static void Run()
        {
            sb.Clear();
            Directory.CreateDirectory(ReportsDir);
            L("=== PHASE 10 ANIMATION AUDIT " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===");
            L("Unity " + Application.unityVersion);

            // ---------- 1) animation FBXs ----------
            string[] animFbx =
            {
                "Assets/Models/Animations/Elf_Idle.fbx",
                "Assets/Models/Animations/Elf_Walking.fbx",
                "Assets/Models/Animations/Elf_Wrapping.fbx",
                "Assets/Models/Animations/Elf_Happy_Reaction.fbx",
                "Assets/Models/Animations/Cat_Idle_Angry.fbx",
                "Assets/Models/Animations/Cat_Walking.fbx",
                "Assets/Models/Animations/Cat_Angry_Reaction.fbx",
                "Assets/Models/Animations/Cat_Alert.fbx",
            };
            var clips = new List<AnimationClip>();
            L("");
            L("=== 1) ANIMATION FBX ASSETS ===");
            foreach (string path in animFbx)
            {
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
                {
                    L("FBX MISSING: " + path);
                    continue;
                }
                L("--- " + Path.GetFileName(path) + " ---");
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null)
                {
                    L("  import: animationType=" + importer.animationType + " avatarSetup=" + importer.avatarSetup
                      + " importAnimation=" + importer.importAnimation + " resampleCurves=" + importer.resampleCurves
                      + " optimizeGameObjects=" + importer.optimizeGameObjects + " importBlendShapes=" + importer.importBlendShapes
                      + " meshCompression=" + importer.meshCompression + " isReadable=" + importer.isReadable);
                    foreach (var ci in importer.clipAnimations)
                    {
                        L("  clipImport: name='" + ci.name + "' take='" + ci.takeName + "' first=" + ci.firstFrame + " last=" + ci.lastFrame
                          + " loopTime=" + ci.loopTime + " loopPose=" + ci.loopPose + " keepOrientation=" + ci.keepOriginalOrientation
                          + " keepY=" + ci.keepOriginalPositionY + " keepXZ=" + ci.keepOriginalPositionXZ + " heightFromFeet=" + ci.heightFromFeet
                          + " lockRootRot=" + ci.lockRootRotation + " lockRootY=" + ci.lockRootHeightY + " lockRootXZ=" + ci.lockRootPositionXZ);
                    }
                    var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                    L("  avatar asset: " + (av != null ? av.name + " isValid=" + av.isValid + " isHuman=" + av.isHuman : "none"));
                }
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        clips.Add(clip);
                        DumpClip(clip, path);
                    }
                }
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null)
                {
                    var trs = go.GetComponentsInChildren<Transform>(true);
                    L("  hierarchy (" + trs.Length + " transforms): " + string.Join(", ", trs.Take(12).Select(t => GetPath(t, go.transform))));
                    if (trs.Length > 12) L("    ... and " + (trs.Length - 12) + " more");
                }
            }

            // ---------- 2) other model FBXs ----------
            L("");
            L("=== 2) CHARACTER MODEL FBXs / PREFABS ===");
            foreach (string path in new[] { "Assets/Models/elf_character.fbx" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { L("MODEL MISSING: " + path); continue; }
                var trs = go.GetComponentsInChildren<Transform>(true);
                L("--- " + Path.GetFileName(path) + " : " + trs.Length + " transforms ---");
                L("  " + string.Join(", ", trs.Take(14).Select(t => GetPath(t, go.transform))));
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (a is Avatar av) L("  avatar: " + av.name + " isValid=" + av.isValid + " isHuman=" + av.isHuman);
                    if (a is AnimationClip c && !c.name.StartsWith("__preview__")) L("  embedded clip: " + c.name + " len=" + F(c.length));
                }
            }

            // ---------- 3) controllers ----------
            L("");
            L("=== 3) ANIMATOR CONTROLLERS ===");
            foreach (string path in new[] { "Assets/Animations/ElfAnimator.controller", "Assets/Animations/CatAnimator.controller" })
            {
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (ctrl == null) { L("CONTROLLER MISSING: " + path); continue; }
                L("--- " + ctrl.name + " (" + path + ") ---");
                foreach (var p in ctrl.parameters)
                    L("  param: " + p.name + " type=" + p.type + (p.type == AnimatorControllerParameterType.Float ? " default=" + F(p.defaultFloat) : p.type == AnimatorControllerParameterType.Int ? " default=" + p.defaultInt : " default=" + p.defaultBool));
                foreach (var layer in ctrl.layers)
                {
                    L("  layer '" + layer.name + "' defaultWeight=" + F(layer.defaultWeight) + " blendingMode=" + layer.blendingMode + " ikPass=" + layer.iKPass);
                    var sm = layer.stateMachine;
                    if (sm == null) continue;
                    L("    defaultState=" + (sm.defaultState != null ? sm.defaultState.name : "null"));
                    foreach (var cs in sm.states)
                    {
                        var st = cs.state;
                        var m = st.motion;
                        AnimationClip mClip = m as AnimationClip;
                        string motionInfo = m == null ? "NULL" : m.name + " [" + m.GetType().Name + "]" + (mClip != null ? " len=" + F(mClip.length) : "");
                        L("    state '" + st.name + "' motion=" + motionInfo + " speed=" + F(st.speed) + " writeDefaultValues=" + st.writeDefaultValues + " tag='" + st.tag + "'");
                        foreach (var ct in st.transitions)
                        {
                            var d = ct.destinationState;
                            L("      -> '" + (d != null ? d.name : (ct.isExit ? "EXIT" : "?")) + "' hasExitTime=" + ct.hasExitTime + " exitTime=" + F(ct.exitTime)
                              + " duration=" + F(ct.duration) + " hasFixedDuration=" + ct.hasFixedDuration + " offset=" + F(ct.offset)
                              + " canTransitionToSelf=" + ct.canTransitionToSelf + " mute=" + ct.mute + " solo=" + ct.solo
                              + " conditions=[" + string.Join(", ", ct.conditions.Select(c => c.mode + ":" + c.parameter + (c.mode == AnimatorConditionMode.If || c.mode == AnimatorConditionMode.IfNot ? "" : " " + F(c.threshold)))) + "]");
                        }
                    }
                    foreach (var any in sm.anyStateTransitions)
                        L("    ANY->'" + (any.destinationState != null ? any.destinationState.name : "?") + "' exitTime=" + any.hasExitTime + " dur=" + F(any.duration) + " cond=[" + string.Join(", ", any.conditions.Select(c => c.mode + ":" + c.parameter + (c.mode == AnimatorConditionMode.If || c.mode == AnimatorConditionMode.IfNot ? "" : " " + F(c.threshold)))) + "]");
                    foreach (var et in sm.entryTransitions)
                        L("    ENTRY->'" + (et.destinationState != null ? et.destinationState.name : "?") + "'");
                }
            }

            // ---------- 4) binding path compatibility vs scene ----------
            L("");
            L("=== 4) CLIP BINDING PATH COMPATIBILITY ===");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject elf = GameObject.Find("Elf");
            GameObject catRoot = null;
            var cc = UnityEngine.Object.FindAnyObjectByType<SomeoneSanta.Gameplay.CatCompanion>(FindObjectsInactive.Include);
            if (cc != null) catRoot = cc.catRoot;
            L("Scene Elf: " + (elf != null ? GetPath(elf.transform) : "MISSING") + " | catRoot: " + (catRoot != null ? GetPath(catRoot.transform) : "MISSING"));
            if (catRoot != null)
            {
                var trs = catRoot.GetComponentsInChildren<Transform>(true);
                L("Cat hierarchy (" + trs.Length + "): " + string.Join(", ", trs.Take(16).Select(t => GetPath(t, catRoot.transform))));
            }
            foreach (var clip in clips)
            {
                bool isElf = clip.name.StartsWith("Elf", StringComparison.OrdinalIgnoreCase);
                Transform rootT = isElf ? (elf != null ? elf.transform : null) : (catRoot != null ? catRoot.transform : null);
                var bindings = AnimationUtility.GetCurveBindings(clip);
                var pBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                int found = 0, missing = 0;
                var missingPaths = new HashSet<string>();
                foreach (var b in bindings)
                {
                    if (rootT != null && rootT.Find(b.path) != null) found++;
                    else { missing++; if (missingPaths.Count < 8) missingPaths.Add(b.path); }
                }
                int pFound = 0, pMissing = 0;
                foreach (var b in pBindings)
                {
                    if (rootT != null && rootT.Find(b.path) != null) pFound++; else pMissing++;
                }
                L("CLIP " + clip.name + ": curves=" + bindings.Length + " matched=" + found + " missing=" + missing
                  + " | objRefCurves=" + pBindings.Length + " matched=" + pFound + " missing=" + pMissing
                  + (missingPaths.Count > 0 ? " | missing e.g. [" + string.Join(" ; ", missingPaths) + "]" : ""));
                // animated property summary
                var groups = bindings.GroupBy(b => b.type + "." + b.propertyName).Select(g => g.Key + " x" + g.Count());
                L("   bindings: " + string.Join(", ", groups));
            }

            // ---------- 5) scene wiring ----------
            L("");
            L("=== 5) SCENE COMPONENT WIRING ===");
            foreach (string name in new[] { "Elf", "CatCompanion" })
            {
                var go = GameObject.Find(name);
                if (go == null) { L("MISSING GO " + name); continue; }
                L("GO " + name + " active=" + go.activeInHierarchy);
                foreach (var c in go.GetComponents<Component>())
                {
                    L("   component: " + (c == null ? "NULL" : c.GetType().FullName));
                }
                var an = go.GetComponent<Animator>();
                if (an != null)
                    L("   Animator: controller=" + (an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "NULL") + " avatar=" + (an.avatar != null ? an.avatar.name : "NULL") + " applyRootMotion=" + an.applyRootMotion + " cullingMode=" + an.cullingMode + " updateMode=" + an.updateMode + " enabled=" + an.enabled);
            }
            var eac = UnityEngine.Object.FindAnyObjectByType<SomeoneSanta.Gameplay.ElfAnimationController>(FindObjectsInactive.Include);
            if (eac != null) L("ElfAnimationController: animator=" + (eac.animator != null ? eac.animator.name : "NULL") + " player=" + (eac.player != null ? eac.player.name : "NULL"));
            if (cc != null) L("CatCompanion: animator=" + (cc.animator != null ? cc.animator.name : "NULL") + " catRoot=" + (cc.catRoot != null ? cc.catRoot.name : "NULL") + " states=" + cc.walkState + "/" + cc.angryState + "/" + cc.alertState + "/" + cc.reactionState + " walkDuration=" + F(cc.walkDuration));
            var dir = UnityEngine.Object.FindAnyObjectByType<SomeoneSanta.Gameplay.GameDirector>(FindObjectsInactive.Include);
            if (dir != null) L("GameDirector: elfAnimation=" + (dir.elfAnimation != null ? dir.elfAnimation.name : "NULL") + " catCompanion=" + (dir.catCompanion != null ? dir.catCompanion.name : "NULL") + " player=" + (dir.player != null ? dir.player.name : "NULL"));

            // ---------- 6) prefab instance info for catRoot ----------
            if (catRoot != null)
            {
                L("catRoot prefab? " + (PrefabUtility.IsPartOfPrefabInstance(catRoot) ? "yes instance of " + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(catRoot) : "no"));
            }

            File.WriteAllText(Path.Combine(ReportsDir, "P10_animation_audit.txt"), sb.ToString());
            L("AUDIT_WRITTEN " + Path.Combine(ReportsDir, "P10_animation_audit.txt"));
        }

        private static void DumpClip(AnimationClip clip, string path)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            int animatedCurves = 0;
            float maxDelta = 0f;
            string maxDeltaBinding = "";
            var types = new HashSet<string>();
            foreach (var b in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2) continue;
                float min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < curve.length; i++) { float v = curve.keys[i].value; if (v < min) min = v; if (v > max) max = v; }
                float d = max - min;
                if (d > 1e-4f) animatedCurves++;
                if (d > maxDelta) { maxDelta = d; maxDeltaBinding = b.path + ":" + b.propertyName; }
                types.Add(b.type.Name);
            }
            L("  clip '" + clip.name + "' length=" + F(clip.length) + " frameRate=" + F(clip.frameRate) + " isLooping=" + clip.isLooping
              + " legacy=" + clip.legacy + " humanMotion=" + clip.isHumanMotion + " empty=" + clip.empty
              + " | floatCurves=" + bindings.Length + " animatedCurves=" + animatedCurves
              + " maxDelta=" + F(maxDelta) + " (" + maxDeltaBinding + ")"
              + " | loopTime=" + settings.loopTime + " loopBlend=" + settings.loopBlend
              + " keepOri=" + settings.keepOriginalOrientation + " keepY=" + settings.keepOriginalPositionY + " keepXZ=" + settings.keepOriginalPositionXZ
              + " heightFromFeet=" + settings.heightFromFeet + " cycleOffset=" + F(settings.cycleOffset)
              + " | valueTypes=" + string.Join(",", types.OrderBy(x => x)));
        }

        private static string GetPath(Transform t, Transform stop = null)
        {
            var parts = new List<string>();
            Transform cur = t;
            while (cur != null && cur != stop) { parts.Add(cur.name); cur = cur.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
