using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>Anything the player can act on with the interaction keys.</summary>
    public interface IInteractable
    {
        Transform InteractionPoint { get; }
        string PrimaryPrompt { get; }
        string WrapPrompt { get; }
        bool CanPrimary { get; }
        void PrimaryInteract();
        void WrapInteract();
    }
}
