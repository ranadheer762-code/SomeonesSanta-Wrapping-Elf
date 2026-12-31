using System.Collections;
using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Controls the Angry Christmas Cat model. Uses the Phase 03 cat animations through an
    /// Animator when one is configured; degrades gracefully otherwise.
    /// Phase 10 mapping: Idle_Angry (default / angry rest), Cat_Walking (walks into place on
    /// reveal), Angry_Reaction (angry reaction when calmed / escaped, returns to Idle_Angry),
    /// Alert (edge-triggered when the player comes close, returns to Idle_Angry).
    /// </summary>
    public class CatCompanion : MonoBehaviour
    {
        public GameObject catRoot;
        public Animator animator;
        public Transform player;

        public string walkState = "Cat_Walking";
        public string angryState = "Idle_Angry";
        public string alertState = "Alert";
        public string reactionState = "Angry_Reaction";
        public float walkDuration = 1.1f;

        /// <summary>Distance the cat walks in from during the reveal (Phase 15: 0.30 m = 1.50 s at the planted WalkSpeed).</summary>
        public float walkDistance = 0.30f;
        /// <summary>Player proximity that triggers a single Alert animation (edge-triggered).</summary>
        public float alertRadius = 2.4f;
        public float alertDuration = 1.2f;
        public float reactionDuration = 1.4f;

        private Coroutine walkRoutine;
        private string lastPlayedState = "";
        private float transientReturnAt = -1f;
        private bool playerNearby;
        private float suppressAlertsUntil;
        private Vector3 restLocalPosition;
        private bool restCaptured;

        public bool IsVisible => catRoot != null && catRoot.activeSelf;
        public string LastPlayedState => lastPlayedState;
        public bool IsWalking => walkRoutine != null;

        private void Awake()
        {
            CaptureRest();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (catRoot == null && animator != null) catRoot = animator.gameObject;
        }

        private void CaptureRest()
        {
            if (restCaptured || catRoot == null) return;
            restLocalPosition = catRoot.transform.localPosition;
            restCaptured = true;
        }

        private void Update()
        {
            if (!IsVisible) return;
            if (player == null)
            {
                var pc = FindFirstObjectByType<ElfPlayerController>();
                if (pc != null) player = pc.transform;
            }
            if (player == null) return;

            // Auto-return transient states (reaction / alert) to the angry idle.
            if (transientReturnAt > 0f && Time.time >= transientReturnAt && walkRoutine == null)
            {
                transientReturnAt = -1f;
                if (Time.time >= suppressAlertsUntil)
                {
                    Play(angryState, -1f);
                }
            }

            // Edge-triggered proximity alert: fires once when the player enters the radius,
            // re-arms after leaving (with hysteresis), never interrupts a walk/reaction/escape.
            Vector3 a = catRoot != null ? catRoot.transform.position : transform.position;
            Vector3 b = player.position;
            float dx = a.x - b.x, dz = a.z - b.z;
            float distSq = dx * dx + dz * dz;
            if (playerNearby)
            {
                if (distSq > (alertRadius + 0.3f) * (alertRadius + 0.3f)) playerNearby = false;
            }
            else if (distSq <= alertRadius * alertRadius && walkRoutine == null && transientReturnAt < 0f
                     && Time.time >= suppressAlertsUntil && lastPlayedState == angryState)
            {
                playerNearby = true;
                Play(alertState, alertDuration);
            }
        }

        public void Show()
        {
            CaptureRest();
            if (catRoot != null) catRoot.SetActive(true);
            CancelInvoke(nameof(Hide));
            transientReturnAt = -1f;
            suppressAlertsUntil = 0f;

            // Prime proximity so a cat spawning next to the elf does not alert immediately.
            if (player != null && catRoot != null)
            {
                Vector3 a = catRoot.transform.position, b = player.position;
                float dx = a.x - b.x, dz = a.z - b.z;
                playerNearby = dx * dx + dz * dz <= alertRadius * alertRadius;
            }
            else
            {
                playerNearby = false;
            }

            if (isActiveAndEnabled && !string.IsNullOrEmpty(walkState) && walkDuration > 0f)
            {
                if (walkRoutine != null) StopCoroutine(walkRoutine);
                walkRoutine = StartCoroutine(WalkThenIdle());
            }
            else
            {
                Play(angryState);
            }
        }

        private IEnumerator WalkThenIdle()
        {
            Play(walkState);
            Transform root = catRoot.transform;
            Vector3 rest = restLocalPosition;
            Vector3 heading = transform.forward;
            heading.y = 0f;
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.forward;
            heading.Normalize();
            Vector3 startLocal = rest - heading * walkDistance;
            // Phase 15: constant speed matched to the planted Cat_Walking ground speed
            // (CatGait.WalkSpeed = 0.2006 m/s at animator speed 1.0) so the stance paws stay planted while the cat walks in.
            if (animator != null) animator.speed = 1f;
            float speed = CatGait.WalkSpeed;
            float dur = Mathf.Max(0.05f, walkDistance / speed);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur); // linear: no ease that would desync paws from the gait
                root.localPosition = Vector3.Lerp(startLocal, rest, k);
                yield return null;
            }
            root.localPosition = rest;
            walkRoutine = null;
            Play(angryState);
        }

        private void StopWalk()
        {
            if (walkRoutine != null)
            {
                StopCoroutine(walkRoutine);
                walkRoutine = null;
                if (restCaptured && catRoot != null) catRoot.transform.localPosition = restLocalPosition;
            }
        }

        public void Hide()
        {
            StopWalk();
            transientReturnAt = -1f;
            suppressAlertsUntil = 0f;
            playerNearby = false;
            CancelInvoke(nameof(Hide));
            if (catRoot != null)
            {
                if (restCaptured) catRoot.transform.localPosition = restLocalPosition;
                catRoot.SetActive(false);
            }
            lastPlayedState = "";
        }

        /// <summary>Phase 10: angry reaction when the player calms the cat, then back to Idle_Angry.</summary>
        public void ReactToCalming(int hits)
        {
            StopWalk();
            Play(reactionState, reactionDuration);
        }

        /// <summary>Final calming stage: the cat settles and perks up (Alert), then back to Idle_Angry.</summary>
        public void SetCalm()
        {
            StopWalk();
            Play(alertState, alertDuration);
        }

        public void Escape()
        {
            StopWalk();
            Play(reactionState);
            transientReturnAt = -1f;
            suppressAlertsUntil = Time.time + 2.1f;
            CancelInvoke(nameof(Hide));
            Invoke(nameof(Hide), 2f);
        }

        private void Play(string stateName, float returnAfter = -1f)
        {
            transientReturnAt = returnAfter > 0f ? Time.time + returnAfter : -1f;
            if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(stateName))
            {
                animator.Play(stateName, 0, 0f);
                lastPlayedState = stateName;
            }
            else
            {
                lastPlayedState = "";
            }
        }
    }
}
