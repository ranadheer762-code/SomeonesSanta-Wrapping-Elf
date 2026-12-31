using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Bridges a spawned Gift to the player interaction system.
    /// E (primary) prepares special gifts; F (wrap) requests wrapping.
    /// A wrong wrap attempt is penalised by the special handler.
    /// </summary>
    public class GiftInteractable : MonoBehaviour, IInteractable
    {
        public Gift gift;
        public SpecialGiftHandler handler;
        public GameDirector director;

        /// <summary>Set when the player asked to wrap; the line gate opens only for this gift.</summary>
        public bool WrapRequested { get; private set; }

        public bool Failed { get; private set; }

        public Transform InteractionPoint => transform;

        public bool CanPrimary => handler != null && !handler.IsReady;

        public string PrimaryPrompt
        {
            get
            {
                if (handler == null || handler.IsReady) return null;
                return handler.PrimaryPrompt;
            }
        }

        public string WrapPrompt
        {
            get
            {
                if (Failed) return null;
                if (handler == null || handler.IsReady) return "F: Wrap gift";
                return "F: Wrap now (not prepared!)";
            }
        }

        public void PrimaryInteract()
        {
            if (Failed || handler == null || handler.IsReady) return;
            handler.Interact();
        }

        public void WrapInteract()
        {
            if (Failed) return;

            if (handler != null && !handler.IsReady)
            {
                handler.OnWrongWrap();
                // Phase 13: presentation-only rejection feedback (gift flash + sparks); no state change.
                SomeoneSanta.Phase13.Phase13GiftStyler.NotifyWrongWrap(gift);
                return;
            }

            WrapRequested = true;
        }

        /// <summary>Marks the gift as failed (e.g. the cat escaped) so it is removed from play.</summary>
        public void FailGift()
        {
            Failed = true;
            if (director != null) director.OnGiftFailed(this);
        }

        public void ResetInteraction()
        {
            WrapRequested = false;
        }
    }
}
