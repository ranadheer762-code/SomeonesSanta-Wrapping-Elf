using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Gameplay;

namespace SomeoneSanta.Phase13
{
    /// <summary>
    /// Phase 13 runtime boot (presentation only, no gameplay-state ownership):
    ///  - loads the wrap style palette (Resources/Phase13GiftStyles) and applies a deterministic
    ///    per-gift look when GameDirector announces a new gift (GiftInitialized),
    ///  - listens to the wrapping machine to play light completion FX (sparkles + gift pop) and a
    ///    small "wrap started" glint,
    ///  - exposes NotifyWrongWrap so the rejection feedback (body flash + red sparks) fires exactly
    ///    where the existing penalty/message code runs.
    /// </summary>
    public class Phase13GiftStyler : MonoBehaviour
    {
        public static Phase13GiftStyler Instance { get; private set; }
        private static bool booted;

        private Phase13GiftStyleSet styleSet;
        private GameDirector director;
        private WrappingMachine machine;

        // ----- sparkle pool (tiny emissive cubes: one shared URP/Unlit material + MPB colours, no textures)
        private struct Spark
        {
            public Transform t;
            public Renderer r;
            public Vector3 vel;
            public float age, life, size, spin, gravity;
        }
        private readonly List<Spark> sparks = new List<Spark>();
        private readonly Stack<Transform> pool = new Stack<Transform>();
        private Material sparkMaterial;
        private MaterialPropertyBlock mpb;
        private MaterialPropertyBlock mpbTag;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (booted) return;
            booted = true;
            var go = new GameObject("Phase13GiftStyler");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Phase13GiftStyler>();
        }

        private IEnumerator Start()
        {
            styleSet = Resources.Load<Phase13GiftStyleSet>("Phase13GiftStyles");
            float t0 = Time.realtimeSinceStartup;
            while (director == null && Time.realtimeSinceStartup - t0 < 20f)
            {
                director = FindAnyObjectByType<GameDirector>();
                if (director == null) yield return null;
            }
            if (director == null) { Debug.LogWarning("[Phase13] GameDirector not found; styler idle"); yield break; }
            director.GiftInitialized += OnGiftInitialized;
            machine = director.machine;
            if (machine != null)
            {
                machine.WrappingStarted += OnWrappingStarted;
                machine.WrappingCompleted += OnWrappingCompleted;
            }
            // Phase 14 fix: URP/Unlit is stripped from player builds (no material references it), so the
            // sparkles use the always-included URP/Lit shader (the same shader as every game material);
            // colour comes from the per-sparkle MaterialPropertyBlock. Keeps the URP-material check green.
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            sparkMaterial = new Material(shader);
            sparkMaterial.name = "Phase13Sparkle";
            if (sparkMaterial.HasProperty("_Surface")) sparkMaterial.SetFloat("_Surface", 0f);
            if (sparkMaterial.HasProperty("_BaseColor")) sparkMaterial.SetColor("_BaseColor", Color.white);
            mpb = new MaterialPropertyBlock();
            mpbTag = new MaterialPropertyBlock();
            Debug.Log("[Phase13] styler ready; styles=" + (styleSet != null && styleSet.styles != null ? styleSet.styles.Length : 0));
        }

        private void OnDestroy()
        {
            if (director != null) director.GiftInitialized -= OnGiftInitialized;
            if (machine != null)
            {
                machine.WrappingStarted -= OnWrappingStarted;
                machine.WrappingCompleted -= OnWrappingCompleted;
            }
            if (Instance == this) Instance = null;
        }

        private void OnGiftInitialized(Gift gift, GiftType type)
        {
            if (gift == null) return;
            var app = gift.GetComponent<GiftAppearance>();
            if (app == null) app = gift.gameObject.AddComponent<GiftAppearance>();
            if (styleSet != null && styleSet.styles != null && styleSet.styles.Length > 0)
            {
                int n = styleSet.styles.Length;
                int idx = Mathf.Abs(gift.GiftId * 3) % n; // coprime step spreads the palette evenly
                app.Apply(gift, styleSet.styles[idx], idx);
            }
        }

        public static void NotifyWrongWrap(Gift gift)
        {
            if (Instance != null) Instance.PlayReject(gift);
        }

        private void OnWrappingStarted(Gift gift)
        {
            if (gift == null) return;
            Burst(gift.transform.position + Vector3.up * 0.45f,
                new[] { new Color(1f, 0.85f, 0.45f), new Color(1f, 0.97f, 0.88f) },
                5, 0.32f, 0.40f, 0.045f, 0.55f, -0.5f);
        }

        private void OnWrappingCompleted(Gift gift)
        {
            if (gift == null) return;
            var app = gift.GetComponent<GiftAppearance>();
            Color[] cols = app != null ? app.SparkleColors() : new[] { new Color(1f, 0.85f, 0.45f), Color.white };
            Burst(gift.transform.position + Vector3.up * 0.40f, cols, 16, 0.55f, 0.62f, 0.055f, 1.15f, -1.0f);
            StartCoroutine(PopGift(gift.transform));
        }

        private void PlayReject(Gift gift)
        {
            if (gift == null) return;
            var app = gift.GetComponent<GiftAppearance>();
            if (app != null) app.Flash(new Color(0.95f, 0.22f, 0.18f), 0.42f, 2);
            Burst(gift.transform.position + Vector3.up * 0.35f,
                new[] { new Color(1f, 0.30f, 0.22f), new Color(1f, 0.55f, 0.25f) },
                9, 0.42f, 0.44f, 0.042f, 1.25f, -1.6f);
        }

        private IEnumerator PopGift(Transform t)
        {
            if (t == null) yield break;
            Vector3 baseScale = t.localScale;
            float dur = 0.26f, time = 0f;
            while (time < dur && t != null)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / dur);
                t.localScale = baseScale * (1f + 0.12f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            if (t != null) t.localScale = baseScale;
        }

        // ------------------------------------------------------------------ sparkles
        private void Burst(Vector3 pos, Color[] colors, int count, float radius, float life, float size, float speed, float gravity)
        {
            if (colors == null || colors.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                Transform t;
                Renderer r;
                if (pool.Count > 0)
                {
                    t = pool.Pop();
                    t.gameObject.SetActive(true);
                    r = t.GetComponent<Renderer>();
                }
                else
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "Phase13Spark";
                    var col = go.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    r = go.GetComponent<Renderer>();
                    if (r != null && sparkMaterial != null) r.sharedMaterial = sparkMaterial;
                    t = go.transform;
                }
                float ang = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
                float rad = radius * (0.35f + Random.value * 0.65f);
                Vector3 offset = new Vector3(Mathf.Cos(ang) * rad * 0.55f, Random.value * 0.25f, Mathf.Sin(ang) * rad * 0.55f);
                t.position = pos + offset;
                t.rotation = Random.rotation;
                Color c = colors[i % colors.Length];
                float bright = 1.15f + Random.value * 0.5f;
                var hdr = new Color(c.r * bright, c.g * bright, c.b * bright, 1f);
                if (r != null)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", hdr);
                    r.SetPropertyBlock(mpb);
                }
                float spin = Random.Range(-540f, 540f);
                Vector3 vel = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * speed * (0.4f + Random.value * 0.7f)
                              + Vector3.up * (speed * (0.7f + Random.value * 0.9f));
                sparks.Add(new Spark { t = t, r = r, vel = vel, age = 0f, life = life * (0.75f + Random.value * 0.5f), size = size * (0.6f + Random.value * 0.8f), spin = spin, gravity = gravity });
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark s = sparks[i];
                s.age += dt;
                if (s.t == null)
                {
                    sparks.RemoveAt(i);
                    continue;
                }
                if (s.age >= s.life)
                {
                    s.t.gameObject.SetActive(false);
                    pool.Push(s.t);
                    sparks.RemoveAt(i);
                    continue;
                }
                float k = s.age / s.life;
                s.vel.y += s.gravity * dt;
                s.t.position += s.vel * dt;
                s.t.Rotate(0f, 0f, s.spin * dt, Space.Self);
                float sc = s.size * (1f - k * k);
                s.t.localScale = new Vector3(sc, sc, sc);
                sparks[i] = s;
            }
        }
    }
}
