using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase13;

namespace Phase13.EditorTools
{
    /// <summary>
    /// Phase 13 setup (run once in batchmode before building):
    ///  1. (re)imports the Phase 13 scripts + the re-authored animation FBXs (asset refresh)
    ///  2. creates Assets/Resources/Phase13GiftStyles.asset — the wrap colour palette (uses the
    ///     existing Phase 09 wrap / ribbon / bow / cream materials; no new textures or materials)
    ///  3. configures ElfAnimator: adds the float parameter "WalkAnimSpeed" and makes the Walking
    ///     state's speed follow it (value = clip playback multiplier matching the real planar speed)
    ///  4. tunes the scene's Elf components: moveSpeed 1.25 m/s (matched to the new 0.809 m stride at
    ///     3.04x clip speed), acceleration 16, deceleration 26, turnSpeed 12, walkAnimSpeedFull 3.04
    ///  5. saves scene + assets and logs the outcome.
    /// </summary>
    public static class Phase13EditorTools
    {
        private const string StyleAssetPath = "Assets/Resources/Phase13GiftStyles.asset";
        private const string MatRoot = "Assets/Materials/Phase09/";
        private const string ScenePath = "Assets/Scenes/ChristmasWorkshopGame.unity";
        private static readonly StringBuilder log = new StringBuilder();
        private static void L(string s) { log.AppendLine(s); Debug.Log("[P13Setup] " + s); }

        private static Material M(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + name + ".mat");
            if (m == null) L("MISSING material " + name);
            return m;
        }

        private static GiftWrapStyle Style(string name, string paper, string ribbon, Color ribbonTint, float ribbonMetallic,
            string bow, Color bowTint, float bowMetallic, Color accent)
        {
            return new GiftWrapStyle
            {
                displayName = name,
                paperMaterial = M(paper),
                ribbonMaterial = M(ribbon),
                ribbonTint = ribbonTint,
                ribbonMetallic = ribbonMetallic,
                bowMaterial = M(bow),
                bowTint = bowTint,
                bowMetallic = bowMetallic,
                tagMaterial = M("P9_Cream"),
                accentColor = accent,
            };
        }

        public static void Run()
        {
            log.Clear();
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Reports")));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // ---------- 1) wrap style palette
            var noTint = new Color(1f, 1f, 1f, 0f);
            var set = ScriptableObject.CreateInstance<Phase13GiftStyleSet>();
            set.styles = new[]
            {
                Style("Classic Red & Gold", "P9_Wrap_RedGold", "P9_Ribbon_Gold", noTint, -1f, "P9_Bow_Gold", noTint, -1f,
                    new Color(1f, 0.82f, 0.42f)),
                Style("Evergreen & Holly", "P9_Wrap_GreenCream", "P9_Ribbon_Red", noTint, -1f, "P9_Bow_Red", noTint, -1f,
                    new Color(0.95f, 0.35f, 0.30f)),
                Style("Royal Blue & Silver", "P9_Wrap_BlueSnow", "P9_Ribbon_Cream", new Color(0.80f, 0.83f, 0.90f, 1f), 0.5f,
                    "P9_Bow_Gold", new Color(0.82f, 0.85f, 0.92f, 1f), 0.5f, new Color(0.55f, 0.70f, 1.0f)),
                Style("Golden & Crimson", "P9_Wrap_GoldGreen", "P9_Ribbon_Red", noTint, -1f, "P9_Bow_Red", noTint, -1f,
                    new Color(1f, 0.80f, 0.35f)),
                Style("Snow White & Pine", "P9_Wrap_CreamRed", "P9_Ribbon_Green", noTint, -1f, "P9_Bow_Gold", new Color(0.12f, 0.45f, 0.25f, 1f), 0.15f,
                    new Color(0.85f, 0.95f, 0.85f)),
                Style("Red & Evergreen", "P9_Wrap_RedGold", "P9_Ribbon_Green", noTint, -1f, "P9_Bow_Red", noTint, -1f,
                    new Color(0.90f, 0.30f, 0.30f)),
                Style("Blue & Crimson", "P9_Wrap_BlueSnow", "P9_Ribbon_Red", noTint, -1f, "P9_Bow_Red", noTint, -1f,
                    new Color(0.50f, 0.65f, 1.0f)),
            };
            if (AssetDatabase.LoadAssetAtPath<Phase13GiftStyleSet>(StyleAssetPath) != null)
                AssetDatabase.DeleteAsset(StyleAssetPath);
            AssetDatabase.CreateAsset(set, StyleAssetPath);
            L("created style set with " + set.styles.Length + " styles -> " + StyleAssetPath);
            foreach (var st in set.styles)
                L("  style '" + st.displayName + "' paper=" + (st.paperMaterial != null ? st.paperMaterial.name : "null") +
                  " ribbon=" + (st.ribbonMaterial != null ? st.ribbonMaterial.name : "null") +
                  " bow=" + (st.bowMaterial != null ? st.bowMaterial.name : "null"));

            // ---------- 2) ElfAnimator: WalkAnimSpeed parameter drives the Walking state speed
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/ElfAnimator.controller");
            if (ctrl == null) L("MISSING ElfAnimator controller");
            else
            {
                const string paramName = "WalkAnimSpeed";
                bool has = false;
                var ps = ctrl.parameters;
                foreach (var p in ps) if (p.name == paramName) has = true;
                if (!has)
                {
                    ctrl.AddParameter(paramName, AnimatorControllerParameterType.Float);
                    ps = ctrl.parameters;
                    foreach (var p in ps) if (p.name == paramName) { p.defaultFloat = 3.04f; }
                    ctrl.parameters = ps;
                    L("added float parameter " + paramName + " (default 3.04)");
                }
                foreach (var layer in ctrl.layers)
                {
                    if (layer.stateMachine == null) continue;
                    foreach (var cs in layer.stateMachine.states)
                    {
                        if (cs.state.name == "Walking")
                        {
                            cs.state.speed = 3.04f;
                            cs.state.speedParameterActive = true;
                            cs.state.speedParameter = paramName;
                            L("Walking state speed=" + cs.state.speed + " speedParameterActive=" + cs.state.speedParameterActive + " speedParameter=" + cs.state.speedParameter);
                        }
                    }
                }
                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();
                var vctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/ElfAnimator.controller");
                foreach (var layer in vctrl.layers)
                    foreach (var cs in layer.stateMachine.states)
                        if (cs.state.name == "Walking")
                            L("verify Walking: speedField=" + cs.state.speed + " paramActive=" + cs.state.speedParameterActive + " param=" + cs.state.speedParameter);
            }

            // ---------- 3) scene tuning (Elf player speed / ramps / anim speed)
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var elf = GameObject.Find("Elf");
            if (elf == null) L("Elf GameObject not found in scene");
            else
            {
                var pc = elf.GetComponent<ElfPlayerController>();
                if (pc != null)
                {
                    var so = new SerializedObject(pc);
                    SetFloat(so, "moveSpeed", 1.25f);
                    SetFloat(so, "acceleration", 16f);
                    SetFloat(so, "deceleration", 26f);
                    SetFloat(so, "turnSpeed", 12f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(pc);
                    L("ElfPlayerController: moveSpeed=1.25 acceleration=16 deceleration=26 turnSpeed=12");
                }
                var ac = elf.GetComponent<ElfAnimationController>();
                if (ac != null)
                {
                    var so = new SerializedObject(ac);
                    SetFloat(so, "walkAnimSpeedFull", 3.04f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(ac);
                    L("ElfAnimationController: walkAnimSpeedFull=3.04");
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Reports", "p13_setup_log.txt")), log.ToString());
            L("PHASE13_EDITOR_SETUP_DONE");
        }

        private static void SetFloat(SerializedObject so, string prop, float value)
        {
            var p = so.FindProperty(prop);
            if (p == null) { L("  (no serialized property '" + prop + "' on " + so.targetObject.GetType().Name + ")"); return; }
            p.floatValue = value;
        }
    }
}
