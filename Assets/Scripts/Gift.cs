using UnityEngine;

namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// A single gift travelling through the wrapping line.
    /// Carries its processing state and the visuals used by the wrapping machine.
    /// </summary>
    public class Gift : MonoBehaviour
    {
        [SerializeField] private int giftId;
        [SerializeField] private GiftState state = GiftState.Waiting;
        [SerializeField] private bool processed;
        [SerializeField] private GameObject paperLayer;
        [SerializeField] private GameObject ribbonRoot;
        [SerializeField] private Vector3 paperTargetScale = Vector3.one;

        public int GiftId => giftId;
        public GiftState State { get => state; set => state = value; }

        /// <summary>True once the wrapping machine has accepted this gift. Prevents double processing.</summary>
        public bool Processed { get => processed; set => processed = value; }

        public bool IsWrapped { get; set; }
        public bool HasRibbon { get; set; }

        public GameObject PaperLayer => paperLayer;
        public GameObject RibbonRoot => ribbonRoot;

        /// <summary>Final scale of the paper layer once wrapping completes.</summary>
        public Vector3 PaperTargetScale => paperTargetScale;

        public void SetId(int id) => giftId = id;

        private void Awake()
        {
            if (paperLayer != null && paperTargetScale == Vector3.one)
                paperTargetScale = paperLayer.transform.localScale;
        }

        public void SetupVisuals(GameObject paper, GameObject ribbon)
        {
            paperLayer = paper;
            ribbonRoot = ribbon;
            if (paper != null) paperTargetScale = paper.transform.localScale;
        }

        public override string ToString() => $"Gift #{giftId} [{state}]";
    }
}
