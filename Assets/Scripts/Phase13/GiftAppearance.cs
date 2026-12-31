using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Phase13
{
    /// <summary>
    /// Per-gift wrapping appearance (Phase 13 colours; Phase 14 rebuilt 3D present geometry).
    /// Replaces the legacy PaperLayer cube / RibbonRoot cross-boxes & floating bow with the cached
    /// procedural meshes from GiftWrapMeshes: beveled paper box with tiled perimeter UVs, two ribbon
    /// belts that hug the box, a proportionate attached bow on the ribbon cross, and a cream gift tag
    /// with a ribbon-coloured string lying on the top face. Materials stay the shared Phase 09 assets
    /// (+ MaterialPropertyBlock tints); nothing is allocated per gift except the small child objects.
    /// </summary>
    public class GiftAppearance : MonoBehaviour
    {
        public int styleIndex;
        public string styleName = "";
        public Color accentColor = Color.white;

        private Gift gift;
        private Renderer bodyRenderer;
        private MaterialPropertyBlock mpb;
        private Color bodyBaseColor = Color.white;
        private Coroutine flashRoutine;

        public void Apply(Gift targetGift, GiftWrapStyle style, int index)
        {
            gift = targetGift;
            styleIndex = index;
            styleName = style != null ? style.displayName : "";
            accentColor = style != null ? style.accentColor : Color.white;
            mpb = mpb ?? new MaterialPropertyBlock();

            Transform body = transform.Find("Body");
            bodyRenderer = body != null ? body.GetComponent<Renderer>() : GetComponentInChildren<Renderer>();
            if (bodyRenderer != null)
            {
                Material bm = bodyRenderer.material; // instance created by GiftVisuals.Apply
                if (bm != null && bm.HasProperty("_BaseColor")) bodyBaseColor = bm.GetColor("_BaseColor");
            }
            if (style == null) return;

            // 1) paper: beveled box mesh with tiled box-projected UVs (PaperLayer localScale is 0.5 → 0.5 m box)
            if (gift != null && gift.PaperLayer != null)
            {
                var mf = gift.PaperLayer.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = GiftWrapMeshes.PaperBox;
                foreach (var r in gift.PaperLayer.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = style.paperMaterial;
                    r.SetPropertyBlock(null);
                }
            }

            // 2) ribbon root: rebuild children once with the Phase 14 meshes
            if (gift != null && gift.RibbonRoot != null)
            {
                BuildRibbonChildren(gift.RibbonRoot.transform, style);
                ApplyMaterial(gift.RibbonRoot.transform, "RibbonBands", style.ribbonMaterial, style.ribbonTint, style.ribbonMetallic);
                ApplyMaterial(gift.RibbonRoot.transform, "RibbonBow", style.bowMaterial, style.bowTint, style.bowMetallic);
                ApplyMaterial(gift.RibbonRoot.transform, "GiftTag", style.tagMaterial, new Color(1, 1, 1, 0), -1f);
                ApplyMaterial(gift.RibbonRoot.transform, "GiftTagString", style.ribbonMaterial, style.ribbonTint, style.ribbonMetallic);
            }
        }

        private static void ApplyMaterial(Transform parent, string childName, Material mat, Color tint, float metallic)
        {
            Transform c = parent.Find(childName);
            if (c == null) return;
            var r = c.GetComponent<Renderer>();
            if (r == null) return;
            if (mat != null) r.sharedMaterial = mat;
            if (tint.a > 0.01f || metallic >= 0f)
            {
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                if (tint.a > 0.01f) block.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 1f));
                if (metallic >= 0f && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Metallic")) block.SetFloat("_Metallic", metallic);
                r.SetPropertyBlock(block);
            }
            else r.SetPropertyBlock(null);
        }

        private static GameObject MeshChild(Transform parent, string name, Mesh mesh, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static void BuildRibbonChildren(Transform ribbonRoot, GiftWrapStyle style)
        {
            if (ribbonRoot.Find("RibbonBands") != null) return; // already built for this gift
            // remove the legacy prefab pieces (cross boxes + mis-scaled bow)
            var old = new List<GameObject>();
            for (int i = 0; i < ribbonRoot.childCount; i++) old.Add(ribbonRoot.GetChild(i).gameObject);
            foreach (var o in old) Destroy(o);

            // ribbon belts hugging the beveled box (box centre = ribbonRoot origin)
            MeshChild(ribbonRoot, "RibbonBands", GiftWrapMeshes.RibbonBands, Vector3.zero, style.ribbonMaterial);
            // bow sitting on top of the ribbon cross
            MeshChild(ribbonRoot, "RibbonBow", GiftWrapMeshes.Bow, new Vector3(0f, GiftWrapMeshes.BowBaseY, 0f), style.bowMaterial);

            // gift tag card on the top face (clear of both ribbon bands and the bow loops)
            var card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            card.name = "GiftTag";
            var cc = card.GetComponent<Collider>(); if (cc != null) Destroy(cc);
            card.transform.SetParent(ribbonRoot, false);
            card.transform.localPosition = new Vector3(0.155f, GiftWrapMeshes.Half + 0.0035f, 0.095f);
            card.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
            card.transform.localScale = new Vector3(0.085f, 0.006f, 0.105f);
            var cardMf = card.GetComponent<MeshFilter>(); if (cardMf != null) cardMf.sharedMesh = GiftWrapMeshes.TagCard;
            var cardR = card.GetComponent<Renderer>(); if (cardR != null && style.tagMaterial != null) cardR.sharedMaterial = style.tagMaterial;

            // string from the bow knot to the tag
            var str = GameObject.CreatePrimitive(PrimitiveType.Cube);
            str.name = "GiftTagString";
            var sc = str.GetComponent<Collider>(); if (sc != null) Destroy(sc);
            str.transform.SetParent(ribbonRoot, false);
            str.transform.localPosition = new Vector3(0.078f, 0.268f, 0.045f);
            str.transform.localRotation = Quaternion.Euler(0f, 61f, 0f);
            str.transform.localScale = new Vector3(0.005f, 0.003f, 0.17f);
            var strR = str.GetComponent<Renderer>(); if (strR != null && style.ribbonMaterial != null) strR.sharedMaterial = style.ribbonMaterial;
        }

        /// <summary>Flash the gift body (wrong-wrap rejection feedback).</summary>
        public void Flash(Color color, float duration = 0.42f, int pulses = 2)
        {
            if (!isActiveAndEnabled) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine(color, duration, pulses));
        }

        private IEnumerator FlashRoutine(Color color, float duration, int pulses)
        {
            if (bodyRenderer == null) yield break;
            Material bm = bodyRenderer.material;
            if (bm == null || !bm.HasProperty("_BaseColor")) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.PingPong(t / duration * pulses, 1f);
                bm.SetColor("_BaseColor", Color.Lerp(bodyBaseColor, color, k));
                yield return null;
            }
            bm.SetColor("_BaseColor", bodyBaseColor);
            flashRoutine = null;
        }

        /// <summary>Representative sparkle colours for this style.</summary>
        public Color[] SparkleColors()
        {
            Color accent = accentColor;
            Color gold = new Color(1f, 0.82f, 0.42f);
            Color white = new Color(1f, 0.97f, 0.9f);
            return new[] { accent, gold, white };
        }
    }
}
