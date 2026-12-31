using System.IO; using UnityEditor; using UnityEngine;
public static class Pass02Fix {
    public static void Run() {
        AssetDatabase.Refresh();
        foreach (var path in new[]{"Assets/Models/Animations/Cat_Running.fbx","Assets/Models/Animations/Cat_Curious.fbx"}) {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) { Debug.LogWarning("P02_FIX missing importer " + path); continue; }
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips) { c.loopTime = true; }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            var loaded = AssetDatabase.LoadAllAssetsAtPath(path);
            bool loop = false; float len = 0f;
            foreach (var o in loaded) { var ac = o as AnimationClip; if (ac != null && !ac.name.StartsWith("__preview__")) { loop = ac.isLooping; len = ac.length; } }
            Debug.Log("P02_FIX " + path + " clips=" + clips.Length + " loop=" + loop + " length=" + len.ToString("F3"));
        }
        AssetDatabase.SaveAssets();
        Debug.Log("P02_FIX_OK");
    }
}
