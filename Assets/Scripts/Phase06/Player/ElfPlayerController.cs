using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Camera-relative movement for the wrapping elf using a CharacterController.
    /// The Move() method is public so tests can drive movement without input.
    /// Phase 13: short acceleration / deceleration ramp (responsive but not snappy), the planar speed
    /// is exposed (CurrentSpeed) so the walk animation cadence follows the real velocity, and the
    /// default walk speed was matched to the re-authored walk stride (see PHASE_13 report).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class ElfPlayerController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 1.25f;
        [SerializeField] private float sprintMultiplier = 1.6f;
        [SerializeField] private float turnSpeed = 12f;
        [SerializeField] private float gravity = -12f;
        [SerializeField] private float acceleration = 16f;
        [SerializeField] private float deceleration = 26f;

        private CharacterController controller;
        private float verticalVelocity;
        private Vector3 planarVelocity;

        public bool ControlEnabled { get; set; } = true;

        /// <summary>When false, Update does not poll input (tests drive Move directly).</summary>
        public bool InputEnabled { get; set; } = true;

        public Vector2 MoveInput { get; private set; }
        public float MoveSpeed { get => moveSpeed; set => moveSpeed = Mathf.Max(0f, value); }
        public float SprintMultiplier { get => sprintMultiplier; set => sprintMultiplier = Mathf.Max(1f, value); }
        /// <summary>Phase 15: Shift sprint. False unless a sprinting Move() was applied this frame.</summary>
        public bool IsSprinting { get; private set; }
        /// <summary>Full sprint planar speed in m/s (moveSpeed * sprintMultiplier).</summary>
        public float RunSpeed => moveSpeed * sprintMultiplier;
        public CharacterController Controller => controller;

        /// <summary>Current planar (XZ) speed in m/s.</summary>
        public float CurrentSpeed => planarVelocity.magnitude;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        /// <summary>Clears residual motion (round restart / menu).</summary>
        public void ResetMotion()
        {
            planarVelocity = Vector3.zero;
            MoveInput = Vector2.zero;
            verticalVelocity = 0f;
            IsSprinting = false;
        }

        private void Update()
        {
            if (!ControlEnabled || !InputEnabled)
            {
                // Phase 10: when gameplay control is off (pause/menu/victory/game over) the elf must
                // relax to Idle instead of holding the last walk input. While ControlEnabled is true
                // but InputEnabled is false, tests/drivers call Move() directly and keep MoveInput.
                if (!ControlEnabled)
                {
                    MoveInput = Vector2.zero;
                    planarVelocity = Vector3.zero;
                    IsSprinting = false;
                }
                return;
            }
            Move(InputCompat.Move(), InputCompat.SprintHeld());
        }

        /// <summary>Applies a movement input (x = strafe, y = forward) relative to the camera yaw.</summary>
        public void Move(Vector2 input) => Move(input, false);

        /// <summary>Applies a movement input; sprint = true runs at moveSpeed * sprintMultiplier (Elf_Running).</summary>
        public void Move(Vector2 input, bool sprint)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            MoveInput = Vector2.ClampMagnitude(input, 1f);
            bool moving = MoveInput.sqrMagnitude > 0.0001f;
            IsSprinting = sprint && moving;

            // Camera-relative direction on the XZ plane.
            float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;
            Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 direction = yawRotation * new Vector3(MoveInput.x, 0f, MoveInput.y);

            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
            }

            // Phase 13: planar velocity ramps toward the target velocity instead of snapping.
            Vector3 targetVelocity = direction * moveSpeed * (IsSprinting ? sprintMultiplier : 1f);
            bool wantsMove = targetVelocity.sqrMagnitude > 0.0001f;
            float rate = (wantsMove ? acceleration : deceleration) * Time.deltaTime;
            planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, rate);

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -1f;
            else verticalVelocity += gravity * Time.deltaTime;

            Vector3 motion = planarVelocity + Vector3.up * verticalVelocity;
            controller.Move(motion * Time.deltaTime);
        }
    }
}
