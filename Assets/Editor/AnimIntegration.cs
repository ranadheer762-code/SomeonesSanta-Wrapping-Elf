using System.IO; using System.Linq; using UnityEditor; using UnityEditor.Animations; using UnityEngine;
public static class AnimIntegration {
    static AnimationClip Clip(string path) {
        var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        return all.FirstOrDefault(c => c.name.Contains("Scene") || c.name.Contains("Armature")) ?? all.FirstOrDefault();
    }
    static void AddState(AnimatorController ctl, string name, AnimationClip clip, float speed) {
        if (ctl == null || clip == null) { Debug.LogWarning("ANIM_INT missing " + name); return; }
        var sm = ctl.layers[0].stateMachine;
        foreach (var ch in sm.states) if (ch.state.name == name) { ch.state.motion = clip; ch.state.speed = speed; Debug.Log("ANIM_INT updated " + name + " -> " + clip.name); return; }
        var st = sm.AddState(name); st.motion = clip; st.speed = speed;
        Debug.Log("ANIM_INT added " + name + " -> " + clip.name + " speed=" + speed);
    }
    public static void Run() {
        AssetDatabase.Refresh();
        var cat = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/CatAnimator.controller");
        var elf = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/ElfAnimator.controller");
        AddState(cat, "Cat_Running", Clip("Assets/Models/Animations/Cat_Running.fbx"), 1f);
        AddState(cat, "Cat_Curious", Clip("Assets/Models/Animations/Cat_Curious.fbx"), 1f);
        var walk = Clip("Assets/Models/Animations/Elf_Walking.fbx");
        AddState(elf, "Running", walk, 5.62f); // cadence-scaled run: 2.6 m/s target -> same stride at 2.22x walk cadence (documented limitation: no separately authored run cycle)
        AssetDatabase.SaveAssets();
        Debug.Log("ANIM_INT_OK catStates=" + cat.layers[0].stateMachine.states.Length + " elfStates=" + elf.layers[0].stateMachine.states.Length);
    }
}
