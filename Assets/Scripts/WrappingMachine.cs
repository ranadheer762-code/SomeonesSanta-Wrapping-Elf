using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// Wrapping machine: clamps a gift, applies the wrapping-paper layer,
    /// applies the ribbon, then releases the gift. The gift is transformed
    /// in place (paper grows over it, ribbon appears) - it is never replaced
    /// by a different object.
    /// Supports pause/resume for safe interruption recovery.
    /// Phase 08 fix (D9): AbortWrap() cancels an in-flight wrap deterministically
    /// (round restart), and the wrap routine survives its gift being destroyed
    /// mid-wrap instead of throwing and jamming the machine busy flag forever.
    /// Phase 13 presentation upgrade (timings, states and events unchanged):
    ///  - approach : clamp arm comes down, gift is gripped
    ///  - paper    : the paper sheet rises first, then folds around the gift with a soft bulge,
    ///               sway and an eased overshoot (no more uniform pop from zero)
    ///  - ribbon   : cross strips sweep across, then the bow pops in with an elastic overshoot
    ///  - release  : clamp lifts; completion sparkles + gift pop are driven by Phase13GiftStyler
    /// </summary>
    public class WrappingMachine : MonoBehaviour
    {
        [SerializeField] private Transform clampArm;
        [SerializeField] private Transform roller;

        [Header("Timeline (seconds)")]
        [SerializeField] private float approachDuration = 0.4f;
        [SerializeField] private float paperDuration = 0.8f;
        [SerializeField] private float ribbonDuration = 0.4f;

        private bool busy;
        private bool paused;
        private float progress;
        private Gift currentGift;
        private Vector3 armStartCached;

        public bool Busy => busy;
        public bool Paused => paused;
        public float Progress => progress;

        /// <summary>Total length of the wrapping timeline in seconds.</summary>
        public float TotalDuration => approachDuration + paperDuration + ribbonDuration + approachDuration;

        public event Action<Gift> WrappingStarted;
        public event Action<Gift> WrappingCompleted;

        public void Configure(Transform arm, Transform roll)
        {
            clampArm = arm;
            roller = roll;
        }

        public void ConfigureTimings(float approach, float paper, float ribbon)
        {
            approachDuration = Mathf.Max(0.01f, approach);
            paperDuration = Mathf.Max(0.01f, paper);
            ribbonDuration = Mathf.Max(0.01f, ribbon);
        }

        public void Pause()
        {
            if (!busy) return;
            paused = true;
            if (currentGift != null && currentGift.State == GiftState.Wrapping)
                currentGift.State = GiftState.Paused;
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;
            if (currentGift != null && currentGift.State == GiftState.Paused)
                currentGift.State = GiftState.Wrapping;
        }

        /// <summary>
        /// Cancels an in-flight wrap without completing it. Used on round restart:
        /// the gift being wrapped is destroyed with the rest of the line, and the
        /// machine must return to idle so the next round can wrap again.
        /// </summary>
        public void AbortWrap()
        {
            if (!busy && !paused) return;
            StopAllCoroutines();
            if (currentGift != null) RestoreVisuals(currentGift);
            busy = false;
            paused = false;
            progress = 0f;
            currentGift = null;
            if (clampArm != null) clampArm.localPosition = armStartCached;
        }

        private void Update()
        {
            if (busy && !paused && roller != null)
            {
                float speed = 180f;
                if (progress > approachDuration && progress < TotalDuration - approachDuration) speed = 260f;
                roller.Rotate(0f, 0f, speed * Time.deltaTime, Space.Self);
            }
        }

        /// <summary>Starts wrapping. Returns false if the machine is busy or the gift was already processed.</summary>
        public bool StartWrapping(Gift gift)
        {
            if (gift == null || busy || gift.Processed) return false;
            StartCoroutine(WrapRoutine(gift));
            return true;
        }

        // ----- Phase 13 presentation helpers
        private struct BowPart
        {
            public Transform t;
            public Vector3 scale0;
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float SmoothStep(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float BackOut(float t, float s)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            float u = t - 1f;
            return 1f + (s + 1f) * u * u * u + s * u * u;
        }

        private void RestoreVisuals(Gift gift)
        {
            if (gift == null) return;
            if (gift.PaperLayer != null)
            {
                gift.PaperLayer.transform.localRotation = Quaternion.identity;
                gift.PaperLayer.transform.localScale = Vector3.zero;
            }
            if (gift.RibbonRoot != null)
            {
                gift.RibbonRoot.transform.localRotation = Quaternion.identity;
                gift.RibbonRoot.transform.localScale = Vector3.zero;
            }
        }

        private IEnumerator WrapRoutine(Gift gift)
        {
            busy = true;
            paused = false;
            progress = 0f;
            currentGift = gift;
            armStartCached = clampArm != null ? clampArm.localPosition : Vector3.zero;
            gift.Processed = true;
            gift.State = GiftState.Wrapping;
            WrappingStarted?.Invoke(gift);

            float total = TotalDuration;
            Vector3 armDown = armStartCached + Vector3.down * 0.15f;

            // ---- Phase 13: capture the visual parts so the wrap can be choreographed
            Transform paperT = gift.PaperLayer != null ? gift.PaperLayer.transform : null;
            Quaternion paperRot0 = paperT != null ? paperT.localRotation : Quaternion.identity;
            Transform ribbonT = gift.RibbonRoot != null ? gift.RibbonRoot.transform : null;
            Quaternion ribbonRot0 = ribbonT != null ? ribbonT.localRotation : Quaternion.identity;
            Vector3 ribbonScale0 = ribbonT != null ? Vector3.one : Vector3.zero;
            var bows = new List<BowPart>();
            if (ribbonT != null)
            {
                for (int i = 0; i < ribbonT.childCount; i++)
                {
                    var c = ribbonT.GetChild(i);
                    if (c.name.StartsWith("RibbonBow")) bows.Add(new BowPart { t = c, scale0 = c.localScale });
                }
            }

            float tPaper = approachDuration;
            float tRibbon = approachDuration + paperDuration;
            float tRelease = total - approachDuration;

            while (progress < total)
            {
                if (paused)
                {
                    yield return null;
                    continue;
                }

                // Phase 08 fix (D9): the round may have been restarted while we were
                // wrapping; the gift no longer exists. Abort cleanly instead of throwing
                // and leaving the machine busy forever.
                if (gift == null)
                {
                    AbortWrap();
                    yield break;
                }

                progress += Time.deltaTime;

                // ----- clamp arm (same motion as before)
                if (clampArm != null)
                {
                    if (progress < approachDuration)
                        clampArm.localPosition = Vector3.Lerp(armStartCached, armDown, progress / approachDuration);
                    else if (progress > tRelease)
                        clampArm.localPosition = Vector3.Lerp(armDown, armStartCached, (progress - tRelease) / approachDuration);
                    else
                        clampArm.localPosition = armDown;
                }

                // ----- paper sheet: rises, then folds around with a soft bulge + sway
                float pt = Mathf.Clamp01((progress - tPaper) / paperDuration);
                if (paperT != null && pt > 0f)
                {
                    if (!gift.PaperLayer.activeSelf) gift.PaperLayer.SetActive(true);
                    float growY = EaseOutCubic(pt);                                  // sheet rises first
                    float growXZ = SmoothStep(Mathf.Clamp01((pt - 0.22f) / 0.78f));  // then folds around
                    float bulge = 1f + 0.10f * Mathf.Sin(Mathf.Clamp01((pt - 0.28f) / 0.72f) * Mathf.PI);
                    Vector3 target = gift.PaperTargetScale;
                    paperT.localScale = new Vector3(target.x * growXZ * bulge, target.y * growY * (2f - bulge), target.z * growXZ * bulge);
                    float wob = Mathf.Sin(pt * Mathf.PI * 3f) * 0.10f * (1f - pt);
                    paperT.localRotation = paperRot0 * Quaternion.Euler(wob * 0.5f, wob, wob * 0.6f);
                    if (pt >= 1f)
                    {
                        gift.IsWrapped = true;
                        paperT.localScale = target;
                        paperT.localRotation = paperRot0;
                    }
                }

                // ----- ribbon: cross strips sweep across, then the bow pops with overshoot
                float rt = Mathf.Clamp01((progress - tRibbon) / ribbonDuration);
                if (ribbonT != null && rt > 0f)
                {
                    if (!gift.RibbonRoot.activeSelf) gift.RibbonRoot.SetActive(true);
                    float stripsT = Mathf.Clamp01(rt / 0.62f);
                    float strips = BackOut(stripsT, 1.7f);
                    ribbonT.localScale = ribbonScale0 * strips;
                    float rotT = Mathf.Sin(rt * Mathf.PI * 2f) * 0.07f * (1f - rt);
                    ribbonT.localRotation = ribbonRot0 * Quaternion.Euler(0f, rotT, rotT * 0.5f);
                    float bowT = Mathf.Clamp01((rt - 0.36f) / 0.64f);
                    float bs = bowT <= 0f ? 0f : BackOut(bowT, 2.3f);
                    for (int i = 0; i < bows.Count; i++)
                        bows[i].t.localScale = bows[i].scale0 * bs;
                    if (rt >= 1f)
                    {
                        gift.HasRibbon = true;
                        ribbonT.localScale = ribbonScale0;
                        ribbonT.localRotation = ribbonRot0;
                        for (int i = 0; i < bows.Count; i++)
                            bows[i].t.localScale = bows[i].scale0;
                    }
                }

                yield return null;
            }

            if (clampArm != null) clampArm.localPosition = armStartCached;

            if (gift == null)
            {
                AbortWrap();
                yield break;
            }

            // ensure the final wrapped look is exact (guards against a paused frame landing mid-effect)
            if (gift.PaperLayer != null && gift.PaperLayer.activeSelf)
            {
                gift.PaperLayer.transform.localScale = gift.PaperTargetScale;
                gift.PaperLayer.transform.localRotation = paperRot0;
                gift.IsWrapped = true;
            }
            if (gift.RibbonRoot != null && gift.RibbonRoot.activeSelf)
            {
                gift.RibbonRoot.transform.localScale = ribbonScale0;
                gift.RibbonRoot.transform.localRotation = ribbonRot0;
                for (int i = 0; i < bows.Count; i++)
                    bows[i].t.localScale = bows[i].scale0;
                gift.HasRibbon = true;
            }

            gift.State = GiftState.Completed;
            busy = false;
            currentGift = null;
            WrappingCompleted?.Invoke(gift);
        }
    }
}
