using UnityEditor;
using UnityEngine;

namespace Phase10.EditorTools
{
    /// <summary>
    /// Phase 10 runtime repair: the Phase 03 animation FBXs are baked from the Blender rig scene where the
    /// armature object sits at the origin, so every clip carries constant object-level tracks for the
    /// armature node (Elf_Armature / Cat_Armature, localPosition.y = 0, localRotation = -90 deg X).
    /// In the game the model prefab places the armature node at its rest offset (Elf_Armature y = 0.95,
    /// Cat_Armature y = 0.74), so as soon as a clip is actually applied (layer weight 1) those tracks pin
    /// the node to the origin and sink the whole character into the floor.
    /// This postprocessor strips every object-level track whose path is the armature node itself, for the
    /// eight Phase 03 character animation FBXs only. Bone tracks are untouched; the scene/prefab rest
    /// transform of the armature node wins.
    /// </summary>
    public class Phase10AnimationImportPostprocessor : AssetPostprocessor
    {
        private const string AnimationRoot = "Assets/Models/Animations/";

        void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(AnimationRoot)) return;
            if (clip == null) return;

            string armatureNode = null;
            if (clip.name.StartsWith("Elf_")) armatureNode = "Elf_Armature";
            else if (clip.name.StartsWith("Cat_")) armatureNode = "Cat_Armature";
            if (armatureNode == null) return;

            int removed = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.path == armatureNode)
                {
                    AnimationUtility.SetEditorCurve(clip, b, null);
                    removed++;
                }
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                if (b.path == armatureNode)
                {
                    AnimationUtility.SetObjectReferenceCurve(clip, b, null);
                    removed++;
                }
            }
            if (removed > 0)
                Debug.Log("[Phase10Import] " + clip.name + ": removed " + removed + " armature-node object tracks (rest transform preserved)");
        }
    }
}
