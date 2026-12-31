using UnityEngine;

namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// Conveyor belt drive: configurable speed, start/stop controls and
    /// belt-surface UV scrolling so the belt visually moves under the gifts.
    /// Gift translation is driven by WrappingLineManager using the same speed,
    /// so gifts never slide relative to the belt surface.
    /// </summary>
    public class ConveyorSystem : MonoBehaviour
    {
        [SerializeField] private float speed = 1.0f;   // metres per second
        [SerializeField] private bool running = true;
        [SerializeField] private Renderer beltRenderer;
        [SerializeField] private Transform[] rollers;
        [SerializeField] private float uvScale = 1.0f;

        /// <summary>Accumulated belt travel in metres, also used to scroll the belt texture.</summary>
        public float BeltOffset { get; private set; }

        public float Speed
        {
            get => speed;
            set => speed = Mathf.Max(0f, value);
        }

        public bool IsRunning => running;

        public void SetBeltRenderer(Renderer renderer) => beltRenderer = renderer;

        public void SetRollers(Transform[] rollerTransforms) => rollers = rollerTransforms;

        public void StartBelt() => running = true;

        public void StopBelt() => running = false;

        private void Update()
        {
            if (!running) return;

            float delta = speed * Time.deltaTime;
            BeltOffset += delta;

            if (beltRenderer != null)
            {
                Material mat = beltRenderer.material;
                if (mat != null && mat.HasProperty("_BaseMap"))
                    mat.SetTextureOffset("_BaseMap", new Vector2(BeltOffset * uvScale, 0f));
                else if (mat != null)
                    mat.mainTextureOffset = new Vector2(BeltOffset * uvScale, 0f);
            }

            // Rollers spin with the belt (radius assumed 0.15 m).
            if (rollers != null)
            {
                float degrees = delta / 0.15f * Mathf.Rad2Deg;
                foreach (Transform roller in rollers)
                {
                    if (roller != null) roller.Rotate(degrees, 0f, 0f, Space.Self);
                }
            }
        }
    }
}
