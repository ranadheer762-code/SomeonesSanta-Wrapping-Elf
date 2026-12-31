using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Phase10.EditorTools
{
    /// <summary>Phase 10 animation integration fixer: controller layer weights, walk speed, clip import ranges.</summary>
    public static class Phase10AnimationFix
    {
        private static readonly StringBuilder log = new StringBuilder();
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private static string StageRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string ReportsDir => Path.Combine(StageRoot, "Reports");
        private static void L(string s) { log.AppendLine(s); Debug.Log("[P10Fix] " + s); }

        public static void Run()
        {
            log.Clear();
            Directory.CreateDirectory(ReportsDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // ---------- 1) Controller repairs ----------
            foreach (string path in new[] { "Assets/Animations/ElfAnimator.controller", "Assets/Animations/CatAnimator.controller" })
            {
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (ctrl == null) { L("MISSING controller " + path); continue; }
                var layers = ctrl.layers;
                for (int i = 0; i < layers.Length; i++)
                {
                    L(ctrl.name + " layer[" + i + "] '" + layers[i].name + "' defaultWeight " + layers[i].defaultWeight + " -> 1");
                    layers[i].defaultWeight = 1f;
                }
                ctrl.layers = layers;
                if (ctrl.name == "ElfAnimator")
                {
                    foreach (var layer in ctrl.layers)
                    {
                        if (layer.stateMachine == null) continue;
                        foreach (var cs in layer.stateMachine.states)
                        {
                            if (cs.state.name == "Walking")
                            {
                                cs.state.speed = 2.8f;
                                L("ElfAnimator.Walking speed set to 2.8 (stride-matched to 2.5 m/s movement, 1.31 m stride/cycle)");
                            }
                        }
                        // Hysteresis on Idle<->Walking so partial input / slerp slowdown does not flicker.
                        foreach (var cs in layer.stateMachine.states)
                        {
                            if (cs.state.name == "Idle" || cs.state.name == "Walking")
                            {
                                bool walking = cs.state.name == "Walking";
                                foreach (var t in cs.state.transitions)
                                {
                                    bool isSpeedCondition = false;
                                    foreach (var c in t.conditions)
                                        if (c.parameter == "Speed") isSpeedCondition = true;
                                    if (!isSpeedCondition) continue;
                                    var conds = new AnimatorCondition[1];
                                    conds[0] = new AnimatorCondition
                                    {
                                        mode = walking ? AnimatorConditionMode.Less : AnimatorConditionMode.Greater,
                                        parameter = "Speed",
                                        threshold = walking ? 0.08f : 0.12f,
                                    };
                                    t.conditions = conds;
                                    L("ElfAnimator " + (walking ? "Walking->" : "Idle->") + t.destinationState.name + " condition " + conds[0].mode + " Speed " + conds[0].threshold);
                                }
                            }
                        }
                    }
                    EditorUtility.SetDirty(ctrl);
                }
                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();
                // verify
                var verify = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                foreach (var layer in verify.layers)
                    L("  verify " + verify.name + " layer '" + layer.name + "' defaultWeight=" + layer.defaultWeight);
            }

            // ---------- 2) Clip import frame ranges for the repaired FBXs ----------
            var lastFrames = new Dictionary<string, int>
            {
                { "Assets/Models/Animations/Elf_Idle.fbx", 60 },
                { "Assets/Models/Animations/Elf_Walking.fbx", 60 },
                { "Assets/Models/Animations/Elf_Wrapping.fbx", 90 },
                { "Assets/Models/Animations/Elf_Happy_Reaction.fbx", 60 },
                { "Assets/Models/Animations/Cat_Idle_Angry.fbx", 60 },
                { "Assets/Models/Animations/Cat_Walking.fbx", 60 },
                { "Assets/Models/Animations/Cat_Angry_Reaction.fbx", 60 },
                { "Assets/Models/Animations/Cat_Alert.fbx", 45 },
            };
            foreach (var kv in lastFrames)
            {
                var importer = AssetImporter.GetAtPath(kv.Key) as ModelImporter;
                if (importer == null) { L("MISSING importer " + kv.Key); continue; }
                var clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    L(kv.Key + ": no explicit clipAnimations (auto range) -> will use full take");
                    importer.SaveAndReimport();
                    continue;
                }
                for (int i = 0; i < clips.Length; i++)
                {
                    L(kv.Key + " clip[" + i + "] name='" + clips[i].name + "' take='" + clips[i].takeName + "' frames " + clips[i].firstFrame + ".." + clips[i].lastFrame + " -> 1.." + kv.Value + " loop=" + clips[i].loopTime);
                    clips[i].firstFrame = 1f;
                    clips[i].lastFrame = kv.Value;
                    clips[i].loopTime = true;
                    clips[i].loopPose = true;
                }
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(ReportsDir, "P10_animation_fix_log.txt"), log.ToString());
            L("PHASE10_ANIMATION_FIX_DONE");
        }
    }
}
