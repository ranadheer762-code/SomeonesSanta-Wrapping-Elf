using System;
using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Base class for special gift behaviours (cactus, trumpet, cat).
    /// A handler is attached to a gift when it spawns and owns the
    /// preparation steps required before wrapping is allowed.
    /// </summary>
    public abstract class SpecialGiftHandler : MonoBehaviour
    {
        public ScoreSystem Score { get; set; }
        public GiftInteractable Interactable { get; set; }

        public GiftPreparationState State { get; protected set; } = GiftPreparationState.NeedsPreparation;

        public bool IsReady => State == GiftPreparationState.Prepared;

        /// <summary>Feedback message for the HUD.</summary>
        public event Action<string> Message;

        protected void Say(string message) => Message?.Invoke(message);

        public abstract GiftType Type { get; }
        public abstract string GiftName { get; }

        /// <summary>Prompt shown for the primary (E) interaction.</summary>
        public abstract string PrimaryPrompt { get; }

        /// <summary>Performs the next preparation step.</summary>
        public abstract void Interact();

        /// <summary>The player tried to wrap before preparation finished.</summary>
        public abstract void OnWrongWrap();

        /// <summary>Cleanup after a successful wrap.</summary>
        public virtual void OnWrapped() { }

        /// <summary>Cleanup when the gift was missed (timed out).</summary>
        public virtual void OnMissed() { }
    }
}
