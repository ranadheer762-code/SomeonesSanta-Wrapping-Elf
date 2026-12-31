using UnityEngine;

namespace SomeoneSanta.Phase13
{
    /// <summary>One coherent gift wrapping look: paper pattern + ribbon colour + bow + tag.</summary>
    [System.Serializable]
    public class GiftWrapStyle
    {
        public string displayName = "Classic Red & Gold";
        public Material paperMaterial;
        public Material ribbonMaterial;
        public Color ribbonTint = new Color(1f, 1f, 1f, 0f); // alpha 0 = no tint (material's own colour)
        public float ribbonMetallic = -1f;                  // < 0 = leave material unchanged
        public Material bowMaterial;
        public Color bowTint = new Color(1f, 1f, 1f, 0f);
        public float bowMetallic = -1f;
        public Material tagMaterial;
        public Color accentColor = Color.white;             // sparkle / HUD accent colour for this style
    }

    /// <summary>Runtime list of wrap styles (asset: Assets/Resources/Phase13GiftStyles.asset).</summary>
    public class Phase13GiftStyleSet : ScriptableObject
    {
        public GiftWrapStyle[] styles;
    }
}
