using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Per-gift visuals: body tint per gift type plus optional preparation
    /// markers (padding, long box, carrier). All child visuals are created
    /// without colliders so they never disturb trigger detection.
    /// </summary>
    public class GiftVisuals : MonoBehaviour
    {
        public Renderer bodyRenderer;
        public GameObject typeIcon;

        public static readonly Color NormalColor = new Color(0.75f, 0.55f, 0.35f);
        public static readonly Color CactusColor = new Color(0.18f, 0.55f, 0.20f);
        public static readonly Color TrumpetColor = new Color(0.95f, 0.78f, 0.15f);
        public static readonly Color CatColor = new Color(0.45f, 0.45f, 0.50f);

        public static Color ColorFor(GiftType type)
        {
            switch (type)
            {
                case GiftType.Cactus: return CactusColor;
                case GiftType.Trumpet: return TrumpetColor;
                case GiftType.Cat: return CatColor;
                default: return NormalColor;
            }
        }

        public void Apply(GiftType type)
        {
            if (bodyRenderer != null)
            {
                var mat = bodyRenderer.material;
                if (mat != null && mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", ColorFor(type));
                else if (mat != null)
                    mat.color = ColorFor(type);
            }
        }

        /// <summary>
        /// Phase 08 D9 fix: builds the marker material explicitly from the URP Lit shader.
        /// GameObject.CreatePrimitive() ships with the built-in Standard Default-Material,
        /// which URP cannot render (it showed as bright magenta / pink).
        /// </summary>
        public static Material CreateUrpMarkerMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            mat.name = "GiftMarker_URP_Lit";
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            return mat;
        }

        /// <summary>Creates a collider-free child cube used as a preparation marker.</summary>
        public static GameObject CreateMarker(Transform parent, string name, Vector3 localPos, Vector3 localScale, Color color)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = name;
            var collider = marker.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = localPos;
            marker.transform.localScale = localScale;

            var renderer = marker.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                // Replace the built-in default material with a URP-compatible one.
                renderer.sharedMaterial = CreateUrpMarkerMaterial(color);
            }
            marker.SetActive(false);
            return marker;
        }
    }
}
