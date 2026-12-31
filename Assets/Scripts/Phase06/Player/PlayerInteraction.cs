using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Finds the nearest IInteractable around the player and routes
    /// E (primary) / F (wrap) presses to it. Input polling is skipped when
    /// the game is not playing (controlled by GameDirector via Enabled).
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private float interactionRadius = 2.5f;

        private readonly Collider[] hits = new Collider[32];

        public bool InputEnabled { get; set; } = true;
        public IInteractable Current { get; private set; }
        public float InteractionRadius { get => interactionRadius; set => interactionRadius = Mathf.Max(0.5f, value); }

        private void Update()
        {
            Current = FindNearest();
            if (!InputEnabled || Current == null) return;

            if (InputCompat.PrimaryPressed()) TryPrimary();
            if (InputCompat.WrapPressed()) TryWrap();
        }

        public void Refresh() => Current = FindNearest();

        public IInteractable FindNearest()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, interactionRadius, hits);
            IInteractable best = null;
            float bestDistance = float.MaxValue;
            // A gift that has reached the wrapping station (ReadyToWrap) is preferred over
            // gifts that are still travelling/queued on the belt, so the player can prepare and
            // wrap the station gift from beside the machine instead of having to stand in front
            // of it (keeps the wrapping station visible from the gameplay camera).
            IInteractable bestReady = null;
            float bestReadyDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit == null) continue;
                IInteractable candidate = hit.GetComponentInParent<IInteractable>();
                if (candidate == null) continue;

                float distance = Vector3.Distance(transform.position, candidate.InteractionPoint.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }

                GiftInteractable giftInter = candidate as GiftInteractable;
                if (giftInter != null && giftInter.gift != null && giftInter.gift.State == GiftState.ReadyToWrap)
                {
                    if (distance < bestReadyDistance)
                    {
                        bestReadyDistance = distance;
                        bestReady = candidate;
                    }
                }
            }
            return bestReady != null ? bestReady : best;
        }

        public bool TryPrimary()
        {
            if (Current == null || !Current.CanPrimary) return false;
            Current.PrimaryInteract();
            return true;
        }

        public bool TryWrap()
        {
            if (Current == null) return false;
            Current.WrapInteract();
            return true;
        }
    }
}
