using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Christmas Cactus: has dangerous spikes. The player must apply
    /// protective padding before the gift may be wrapped.
    /// </summary>
    public class CactusHandler : SpecialGiftHandler
    {
        public GameObject paddingVisual;

        public override GiftType Type => GiftType.Cactus;
        public override string GiftName => "Christmas Cactus";

        public override string PrimaryPrompt =>
            IsReady ? "E: Cactus already padded" : "E: Apply protective padding";

        public override void Interact()
        {
            if (IsReady)
            {
                Say("The cactus is already padded.");
                return;
            }

            if (paddingVisual != null) paddingVisual.SetActive(true);
            State = GiftPreparationState.Prepared;
            Say("Padding applied - the cactus is safe to wrap.");
        }

        public override void OnWrongWrap()
        {
            if (Score != null)
                Score.Penalize(ScoreEvent.IncorrectWrapping, "Ouch! Cactus spikes - apply padding first (-50).");
            else
                Say("Ouch! Cactus spikes - apply padding first.");
        }
    }
}
