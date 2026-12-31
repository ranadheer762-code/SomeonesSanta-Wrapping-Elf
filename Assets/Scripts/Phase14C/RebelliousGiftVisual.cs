using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    public enum RebelKind { Puppy, Ball, Snowman }

    /// <summary>
    /// Phase 14 Continuation: original procedural models for the three new rebellious gifts
    /// (Puppy, Bouncing Ball, Melting Snowman) + their character animation. These are ORIGINAL
    /// procedural meshes built from Unity primitives (provenance: procedural — NOT Meshy-generated;
    /// the Meshy asset briefs are in Meshy_Asset_Briefs/ awaiting user generation). They replace the
    /// coloured gift box visually while keeping the Gift / PaperLayer / RibbonRoot wrap pipeline
    /// intact (on successful wrap the model hides and the wrapped present shows).
    /// Model root sits on the belt (gift-local ground y = -0.225 + lift compensation for the
    /// Phase 14C gift scale).
    /// </summary>
    public class RebelliousGiftVisual : MonoBehaviour
    {
        public RebelKind kind;
        private Transform model;
        private Transform tail;
        private GameObject puddle;
        private float animT;
        private bool agitated = true;
        private bool stabilised;
        private float melt;
        private float liftLocal;
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static Material stripeMat;

        /// <summary>Bounce height fraction 0 (ground) … 1 (apex) for the ball timing mechanic.</summary>
        public float BallHeightNorm { get; private set; }

        private const float GroundLocal = -0.225f;
        private const float BallRadius = 0.185f;
        private const float BallHop = 0.26f;
        private const float BallPeriod = 0.78f;

        private static Material Mat(string key, Color c, float smooth = 0.3f, float metal = 0f)
        {
            Material m;
            if (mats.TryGetValue(key, out m)) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(sh);
            m.name = "P14C_" + key;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            mats[key] = m;
            return m;
        }

        private static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go.transform;
        }

        public static RebelliousGiftVisual Attach(Gift gift, RebelKind k)
        {
            if (gift == null) return null;
            // Hide the coloured box + raw-gift decor by disabling ONLY their renderers.
            // IMPORTANT: the gift's BoxCollider lives on the "Body" child - deactivating Body would remove the
            // collider from physics and make the gift impossible to interact with (found in Phase 14C demo run).
            Transform body = gift.transform.Find("Body");
            if (body != null) { var br = body.GetComponent<Renderer>(); if (br != null) br.enabled = false; }
            foreach (var n in new[] { "DecorRibbonA", "DecorRibbonB", "DecorBowLoopL", "DecorBowLoopR", "DecorBowKnot" })
            {
                var d = gift.transform.Find(n);
                if (d == null) continue;
                var dr = d.GetComponent<Renderer>();
                if (dr != null) dr.enabled = false;
            }
            var rootGo = new GameObject("RebelliousModel");
            rootGo.transform.SetParent(gift.transform, false);
            var v = rootGo.AddComponent<RebelliousGiftVisual>();
            v.kind = k;
            float s = Mathf.Max(0.01f, gift.transform.localScale.x);
            v.liftLocal = 0.225f * (s - 1f) / s; // keeps the model on the belt when the gift is scaled (P4)
            rootGo.transform.localPosition = new Vector3(0f, GroundLocal + v.liftLocal, 0f);
            v.Build();
            return v;
        }

        private void Build()
        {
            var modelGo = new GameObject("Model_" + kind);
            model = modelGo.transform;
            model.SetParent(transform, false);
            model.localPosition = Vector3.zero;
            switch (kind)
            {
                case RebelKind.Puppy: BuildPuppy(); break;
                case RebelKind.Ball: BuildBall(); break;
                case RebelKind.Snowman: BuildSnowman(); break;
            }
        }

        // ------------------------------------------------------------------ PUPPY
        private void BuildPuppy()
        {
            var fur = Mat("PuppyFur", new Color(0.62f, 0.40f, 0.22f), 0.25f);
            var furDark = Mat("PuppyFurDark", new Color(0.38f, 0.23f, 0.12f), 0.25f);
            var cream = Mat("PuppyCream", new Color(0.96f, 0.88f, 0.74f), 0.25f);
            var black = Mat("PuppyBlack", new Color(0.05f, 0.05f, 0.06f), 0.45f);
            var pink = Mat("PuppyPink", new Color(0.92f, 0.42f, 0.48f), 0.3f);
            var collar = Mat("PuppyCollar", new Color(0.80f, 0.10f, 0.12f), 0.45f);
            // body & belly
            Part(model, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.17f, 0f), Vector3.zero, new Vector3(0.38f, 0.21f, 0.23f), fur);
            Part(model, PrimitiveType.Sphere, "Belly", new Vector3(0.01f, 0.145f, 0.085f), Vector3.zero, new Vector3(0.24f, 0.16f, 0.12f), cream);
            // head (slightly offset forward/right so it reads like a sitting puppy looking at the elf)
            Part(model, PrimitiveType.Sphere, "Head", new Vector3(0.11f, 0.335f, 0.045f), Vector3.zero, new Vector3(0.205f, 0.195f, 0.195f), fur);
            Part(model, PrimitiveType.Sphere, "Muzzle", new Vector3(0.11f, 0.30f, 0.135f), Vector3.zero, new Vector3(0.115f, 0.085f, 0.10f), cream);
            Part(model, PrimitiveType.Sphere, "Nose", new Vector3(0.11f, 0.315f, 0.19f), Vector3.zero, new Vector3(0.038f, 0.032f, 0.032f), black);
            Part(model, PrimitiveType.Sphere, "EyeL", new Vector3(0.055f, 0.375f, 0.12f), Vector3.zero, new Vector3(0.034f, 0.038f, 0.03f), black);
            Part(model, PrimitiveType.Sphere, "EyeR", new Vector3(0.165f, 0.375f, 0.12f), Vector3.zero, new Vector3(0.034f, 0.038f, 0.03f), black);
            Part(model, PrimitiveType.Sphere, "EarL", new Vector3(0.015f, 0.425f, 0.03f), new Vector3(0f, 0f, 28f), new Vector3(0.075f, 0.115f, 0.04f), furDark);
            Part(model, PrimitiveType.Sphere, "EarR", new Vector3(0.205f, 0.425f, 0.03f), new Vector3(0f, 0f, -28f), new Vector3(0.075f, 0.115f, 0.04f), furDark);
            Part(model, PrimitiveType.Cube, "Tongue", new Vector3(0.11f, 0.268f, 0.178f), new Vector3(18f, 0f, 0f), new Vector3(0.045f, 0.016f, 0.045f), pink);
            Part(model, PrimitiveType.Sphere, "Collar", new Vector3(0.08f, 0.268f, 0.03f), new Vector3(0f, 0f, 0f), new Vector3(0.17f, 0.04f, 0.15f), collar);
            // legs
            Part(model, PrimitiveType.Capsule, "LegFL", new Vector3(0.085f, 0.075f, 0.085f), Vector3.zero, new Vector3(0.06f, 0.075f, 0.06f), fur);
            Part(model, PrimitiveType.Capsule, "LegFR", new Vector3(0.135f, 0.075f, 0.085f), Vector3.zero, new Vector3(0.06f, 0.075f, 0.06f), fur);
            Part(model, PrimitiveType.Capsule, "LegRL", new Vector3(-0.07f, 0.07f, -0.07f), Vector3.zero, new Vector3(0.06f, 0.07f, 0.06f), fur);
            Part(model, PrimitiveType.Capsule, "LegRR", new Vector3(0.08f, 0.07f, -0.07f), Vector3.zero, new Vector3(0.06f, 0.07f, 0.06f), fur);
            // tail (wagging pivot at the rear)
            var tailPivot = new GameObject("TailPivot");
            tail = tailPivot.transform;
            tail.SetParent(model, false);
            tail.localPosition = new Vector3(-0.16f, 0.225f, -0.02f);
            Part(tail, PrimitiveType.Capsule, "Tail", new Vector3(-0.075f, 0.055f, 0f), new Vector3(0f, 0f, 52f), new Vector3(0.045f, 0.085f, 0.045f), fur);
        }

        // ------------------------------------------------------------------ BALL
        private void BuildBall()
        {
            if (stripeMat == null)
            {
                var tex = new Texture2D(64, 16, TextureFormat.RGBA32, false);
                Color[] cols =
                {
                    new Color(0.95f, 0.42f, 0.10f), new Color(0.98f, 0.97f, 0.94f),
                    new Color(0.10f, 0.52f, 0.62f), new Color(0.98f, 0.97f, 0.94f),
                    new Color(0.98f, 0.78f, 0.16f), new Color(0.98f, 0.97f, 0.94f),
                };
                for (int y = 0; y < tex.height; y++)
                    for (int x = 0; x < tex.width; x++)
                        tex.SetPixel(x, y, cols[(x * cols.Length / tex.width) % cols.Length]);
                tex.Apply();
                tex.wrapMode = TextureWrapMode.Repeat;
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                stripeMat = new Material(sh);
                stripeMat.name = "P14C_BallStripes";
                if (stripeMat.HasProperty("_BaseMap")) stripeMat.SetTexture("_BaseMap", tex);
                if (stripeMat.HasProperty("_BaseColor")) stripeMat.SetColor("_BaseColor", Color.white);
                if (stripeMat.HasProperty("_Smoothness")) stripeMat.SetFloat("_Smoothness", 0.72f);
            }
            var ball = Part(model, PrimitiveType.Sphere, "Ball", new Vector3(0f, BallRadius, 0f), Vector3.zero, Vector3.one * (BallRadius * 2f), stripeMat);
            ball.name = "Ball";
        }

        // ------------------------------------------------------------------ SNOWMAN
        private void BuildSnowman()
        {
            var snow = Mat("Snow", new Color(0.93f, 0.96f, 1.0f), 0.12f);
            var coal = Mat("Coal", new Color(0.06f, 0.06f, 0.07f), 0.35f);
            var carrot = Mat("Carrot", new Color(0.95f, 0.45f, 0.08f), 0.3f);
            var stick = Mat("Stick", new Color(0.32f, 0.20f, 0.10f), 0.2f);
            var scarf = Mat("Scarf", new Color(0.80f, 0.10f, 0.12f), 0.35f);
            var hat = Mat("Hat", new Color(0.07f, 0.07f, 0.09f), 0.3f);
            Part(model, PrimitiveType.Sphere, "Base", new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.36f, 0.33f, 0.36f), snow);
            Part(model, PrimitiveType.Sphere, "Middle", new Vector3(0f, 0.39f, 0f), Vector3.zero, new Vector3(0.26f, 0.25f, 0.26f), snow);
            Part(model, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.565f, 0f), Vector3.zero, new Vector3(0.195f, 0.19f, 0.195f), snow);
            Part(model, PrimitiveType.Sphere, "EyeL", new Vector3(-0.045f, 0.60f, 0.082f), Vector3.zero, new Vector3(0.028f, 0.03f, 0.025f), coal);
            Part(model, PrimitiveType.Sphere, "EyeR", new Vector3(0.045f, 0.60f, 0.082f), Vector3.zero, new Vector3(0.028f, 0.03f, 0.025f), coal);
            Part(model, PrimitiveType.Cylinder, "Nose", new Vector3(0f, 0.565f, 0.125f), new Vector3(90f, 0f, 0f), new Vector3(0.038f, 0.06f, 0.038f), carrot);
            for (int i = 0; i < 3; i++)
            {
                Part(model, PrimitiveType.Sphere, "Mouth" + i, new Vector3((i - 1) * 0.038f, 0.525f - (i == 1 ? 0.018f : 0f), 0.083f), Vector3.zero, Vector3.one * 0.022f, coal);
                Part(model, PrimitiveType.Sphere, "Button" + i, new Vector3(0f, 0.445f - i * 0.065f, 0.122f), Vector3.zero, Vector3.one * 0.026f, coal);
            }
            Part(model, PrimitiveType.Capsule, "ArmL", new Vector3(-0.195f, 0.44f, 0f), new Vector3(0f, 0f, 65f), new Vector3(0.022f, 0.10f, 0.022f), stick);
            Part(model, PrimitiveType.Capsule, "ArmR", new Vector3(0.195f, 0.44f, 0f), new Vector3(0f, 0f, -65f), new Vector3(0.022f, 0.10f, 0.022f), stick);
            Part(model, PrimitiveType.Sphere, "Scarf", new Vector3(0f, 0.487f, 0f), Vector3.zero, new Vector3(0.235f, 0.055f, 0.21f), scarf);
            Part(model, PrimitiveType.Cube, "ScarfTail", new Vector3(0.075f, 0.43f, 0.115f), new Vector3(0f, 0f, -14f), new Vector3(0.055f, 0.13f, 0.03f), scarf);
            Part(model, PrimitiveType.Sphere, "HatBrim", new Vector3(0f, 0.635f, 0f), Vector3.zero, new Vector3(0.20f, 0.03f, 0.20f), hat);
            Part(model, PrimitiveType.Cylinder, "HatTop", new Vector3(0f, 0.70f, 0f), Vector3.zero, new Vector3(0.125f, 0.055f, 0.125f), hat);
            // melt puddle (hidden until the snowman starts collapsing)
            puddle = Part(model, PrimitiveType.Sphere, "Puddle", new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.4f, 0.012f, 0.4f), snow).gameObject;
            puddle.SetActive(false);
        }

        // ------------------------------------------------------------------ behaviour
        public void Calm() { agitated = false; }
        public void Stabilise() { stabilised = true; agitated = false; BallHeightNorm = 0f; }

        public void Hide()
        {
            if (model != null) model.gameObject.SetActive(false);
        }

        /// <summary>Snowman melt 0..1 (visual collapse + puddle).</summary>
        public void SetMelt(float m)
        {
            melt = Mathf.Clamp01(m);
            if (model == null) return;
            float e = melt * melt * (3f - 2f * melt);
            model.localScale = new Vector3(1f + 0.26f * e, Mathf.Lerp(1f, 0.50f, e), 1f + 0.26f * e);
            if (puddle != null)
            {
                bool show = melt > 0.5f;
                if (puddle.activeSelf != show) puddle.SetActive(show);
                if (show) puddle.transform.localScale = new Vector3(0.30f + 0.42f * e, 0.012f, 0.30f + 0.42f * e);
            }
        }

        private void Update()
        {
            animT += Time.deltaTime;
            if (model == null) return;
            switch (kind)
            {
                case RebelKind.Puppy:
                    if (agitated)
                    {
                        model.localRotation = Quaternion.Euler(0f, 13f * Mathf.Sin(animT * 15f), 15f * Mathf.Sin(animT * 21f));
                        model.localPosition = new Vector3(0f, 0.045f * Mathf.Abs(Mathf.Sin(animT * 11f)), 0f);
                        if (tail != null) tail.localRotation = Quaternion.Euler(0f, 42f * Mathf.Sin(animT * 30f), 0f);
                    }
                    else
                    {
                        model.localRotation = Quaternion.Euler(3f * Mathf.Sin(animT * 2.4f), 0f, 2f * Mathf.Sin(animT * 1.7f));
                        model.localPosition = new Vector3(0f, 0.010f * (0.5f - 0.5f * Mathf.Cos(animT * 3.2f)), 0f);
                        if (tail != null) tail.localRotation = Quaternion.Euler(0f, 20f * Mathf.Sin(animT * 8f), 0f);
                    }
                    break;
                case RebelKind.Ball:
                    if (!stabilised)
                    {
                        float ph = (animT / BallPeriod) * Mathf.PI; // half-cycle = one hop
                        float h = Mathf.Abs(Mathf.Sin(ph));
                        BallHeightNorm = h;
                        model.localPosition = new Vector3(0.05f * Mathf.Sin(animT * 2.3f), h * BallHop, 0f);
                        float squash = Mathf.Lerp(0.86f, 1.0f, Mathf.Clamp01(h * 3f));
                        model.localScale = new Vector3(2f - squash, squash, 2f - squash);
                        model.localRotation = Quaternion.Euler(0f, 90f * Mathf.Sin(animT * 2.7f), 24f * Mathf.Sin(animT * 4.0f));
                    }
                    else
                    {
                        BallHeightNorm = 0f;
                        model.localPosition = new Vector3(0f, 0f, 0f);
                        model.localRotation = Quaternion.Euler(0f, 0f, 3f * Mathf.Sin(animT * 6f) * Mathf.Exp(-animT * 0.8f));
                        model.localScale = Vector3.one;
                    }
                    break;
                case RebelKind.Snowman:
                    {
                        float shiver = Mathf.Clamp01(1f - melt * 2.5f);
                        model.localRotation = Quaternion.Euler(0f, 0f, (2.2f * Mathf.Sin(animT * 34f) * shiver) + 9f * melt);
                        break;
                    }
            }
        }

        /// <summary>Funny escape: the model hops out of the wrapping area, spinning, then disappears.</summary>
        public void DetachAndEscape(float dirX)
        {
            if (model == null) return;
            transform.SetParent(null, true);
            StartCoroutine(EscapeRoutine(dirX));
        }

        private IEnumerator EscapeRoutine(float dirX)
        {
            Vector3 start = model.position;
            Vector3 startLocal = model.localPosition;
            float dur = 0.85f, t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                model.localPosition = startLocal + new Vector3(dirX * 1.5f * k, 0.95f * Mathf.Sin(k * Mathf.PI) + 0.12f * k, -0.35f * k);
                model.localRotation = Quaternion.Euler(0f, 0f, dirX * 540f * k);
                model.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, k);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
