using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Drives the Elf Animator from the player state.
    /// Falls back gracefully when no Animator/clips are assigned.
    /// Parameters: Speed (float, MoveInput magnitude), Wrap (trigger), Happy (trigger),
    /// WalkAnimSpeed (float), RunAnimSpeed (float, Phase 15), Running (bool, Phase 15), Reaction (trigger, Phase 15).
    /// Phase 13: WalkAnimSpeed (float) is set to the walking clip's playback multiplier that matches the
    /// current planar speed (full speed = walkAnimSpeedFull), so the planted foot does not slide during
    /// acceleration, steady walking and deceleration. The Walking state's speed is driven by this
    /// parameter (speedParameterActive on the state in ElfAnimator).
    /// Phase 15: shift-sprint plays the independent Elf_Running clip through the Running state with its own
    /// RunAnimSpeed parameter; rebellious-gift escapes play the one-shot Elf_Reaction clip (never while wrapping).
    /// </summary>
    public class ElfAnimationController : MonoBehaviour
    {
        public Animator animator;
        public ElfPlayerController player;

        /// <summary>Walking clip playback multiplier at full walk speed (1.967 s clip, 0.809 m stride, 1.25 m/s).</summary>
        public float walkAnimSpeedFull = 3.04f;

        /// <summary>Running clip (20-frame / 0.667 s cycle) playback multiplier at full sprint speed (2.0 m/s).</summary>
        public float runAnimSpeedFull = 1.35f;

        /// <summary>Minimum gap after a wrap trigger during which an escape reaction is suppressed (no animation conflict).</summary>
        public float wrapReactionGuard = 0.35f;

        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int WrapTrigger = Animator.StringToHash("Wrap");
        private static readonly int HappyTrigger = Animator.StringToHash("Happy");
        private static readonly int ReactionTrigger = Animator.StringToHash("Reaction");
        private static readonly int IdleState = Animator.StringToHash("Idle");
        private static readonly int WalkingState = Animator.StringToHash("Walking");
        private static readonly int RunningState = Animator.StringToHash("Running");
        private static readonly int WrappingState = Animator.StringToHash("Wrapping");
        private static readonly int WalkAnimSpeedParam = Animator.StringToHash("WalkAnimSpeed");
        private static readonly int RunAnimSpeedParam = Animator.StringToHash("RunAnimSpeed");
        private static readonly int RunningParam = Animator.StringToHash("Running");

        private float lastWrapRequestTime = -100f;
        private bool reactionRequested;
        private bool wrapRequested;

        public string CurrentStateName =>
            animator != null && animator.runtimeAnimatorController != null
                ? animator.GetCurrentAnimatorStateInfo(0).IsName("Idle") ? "Idle"
                    : animator.GetCurrentAnimatorStateInfo(0).IsName("Walking") ? "Walking"
                    : animator.GetCurrentAnimatorStateInfo(0).IsName("Running") ? "Running"
                    : animator.GetCurrentAnimatorStateInfo(0).IsName("Wrapping") ? "Wrapping"
                    : animator.GetCurrentAnimatorStateInfo(0).IsName("Happy") ? "Happy"
                    : animator.GetCurrentAnimatorStateInfo(0).IsName("Reaction") ? "Reaction"
                    : animator.GetCurrentAnimatorClipInfo(0).Length > 0 ? animator.GetCurrentAnimatorClipInfo(0)[0].clip.name : string.Empty
                : string.Empty;

        /// <summary>True while the wrapping animation is playing or a wrap was requested this frame / just now.</summary>
        public bool IsWrappingAnimationActive =>
            (HasAnimator && animator.GetCurrentAnimatorStateInfo(0).IsName("Wrapping")) || wrapRequested;

        /// <summary>True when the last PlayReaction() request was accepted (for tests/diagnostics).</summary>
        public bool LastReactionRequested => reactionRequested;

        private bool HasAnimator => animator != null && animator.runtimeAnimatorController != null;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (player == null) player = GetComponent<ElfPlayerController>();
        }

        private void Update()
        {
            if (!HasAnimator || player == null) return;
            animator.SetFloat(SpeedParam, player.MoveInput.magnitude);
            float frac = player.MoveSpeed > 0.01f ? Mathf.Clamp(player.CurrentSpeed / player.MoveSpeed, 0f, 1.25f) : 0f;
            animator.SetFloat(WalkAnimSpeedParam, frac * walkAnimSpeedFull);
            float runNorm = player.RunSpeed > 0.01f ? Mathf.Clamp(player.CurrentSpeed / player.RunSpeed, 0f, 1.05f) : 0f;
            animator.SetFloat(RunAnimSpeedParam, runNorm * runAnimSpeedFull);
            bool running = player.IsSprinting && player.CurrentSpeed > 0.1f;
            animator.SetBool(RunningParam, running);
        }

        private void LateUpdate()
        {
            wrapRequested = false;
        }

        public void PlayWrap()
        {
            if (!HasAnimator) return;
            lastWrapRequestTime = Time.unscaledTime;
            wrapRequested = true;
            reactionRequested = false;
            animator.ResetTrigger(ReactionTrigger);
            animator.SetTrigger(WrapTrigger);
        }

        public void PlayHappy()
        {
            if (!HasAnimator) return;
            animator.SetTrigger(HappyTrigger);
        }

        /// <summary>
        /// Phase 15: one-shot "oh no!" reaction on rebellious-gift escape events. Suppressed while wrapping
        /// (or within a short guard window after a wrap trigger) so it never conflicts with a wrapping action.
        /// Returns true when the reaction trigger was sent.
        /// </summary>
        public bool PlayReaction()
        {
            reactionRequested = false;
            if (!HasAnimator) return false;
            if (IsWrappingAnimationActive) return false;
            if (Time.unscaledTime - lastWrapRequestTime < wrapReactionGuard) return false;
            if (Time.timeScale <= 0f) return false;
            animator.SetTrigger(ReactionTrigger);
            reactionRequested = true;
            return true;
        }

        /// <summary>
        /// Phase 10: called when a fresh round starts so a restart from Victory/GameOver/Pause
        /// never leaves the elf stuck in a transient Wrapping/Happy state.
        /// </summary>
        public void ResetForNewRound()
        {
            reactionRequested = false;
            if (!HasAnimator) return;
            animator.ResetTrigger(WrapTrigger);
            animator.ResetTrigger(HappyTrigger);
            animator.ResetTrigger(ReactionTrigger);
            animator.SetFloat(SpeedParam, 0f);
            animator.SetFloat(WalkAnimSpeedParam, 0f);
            animator.SetFloat(RunAnimSpeedParam, 0f);
            animator.SetBool(RunningParam, false);
            animator.Play(IdleState, 0, 0f);
            animator.Update(0f);
        }
    }
}
