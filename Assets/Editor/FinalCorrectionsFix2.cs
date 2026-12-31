using System; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement;
public static class FinalCorrectionsFix2 {
    public static void Run() {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/ChristmasWorkshopGame.unity");
        int removed = 0;
        var room = GameObject.Find("Phase09_WorkshopVisuals/Room");
        if (room != null) {
            for (int i = room.transform.childCount - 1; i >= 0; i--) {
                var ch = room.transform.GetChild(i); string n = ch.name;
                if ((n == "TimberPost" || n == "PostBand" || n == "PostBand2") && ch.position.x < -5.5f) { UnityEngine.Object.DestroyImmediate(ch.gameObject); removed++; }
            }
        }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("FC_FIX2_OK removed=" + removed);
    }
}
