using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Angry Christmas Cat: refuses to be wrapped. The player must calm it
    /// with several interactions, then place it in a carrier.
    /// Wrapping an uncalmed cat makes it escape (penalty).
    /// </summary>
    public class CatHandler : SpecialGiftHandler
    {
        public int calmHitsRequired = 3;
        public CatCompanion companion;

        private int calmHits;

        public int CalmHits => calmHits;

        public override GiftType Type => GiftType.Cat;
        public override string GiftName => "Angry Christmas Cat";

        public override string PrimaryPrompt =>
            IsReady ? "E: Cat is calm - wrap it" : $"E: Calm the cat ({calmHits}/{calmHitsRequired})";

        public override void Interact()
        {
            if (IsReady)
            {
                Say("The cat is calm. You can wrap it now.");
                return;
            }

            calmHits++;
            if (companion != null) companion.ReactToCalming(calmHits);

            if (calmHits >= calmHitsRequired)
            {
                State = GiftPreparationState.Prepared;
                if (companion != null) companion.SetCalm();
                Say("The cat is calm - place it in the carrier and wrap.");
            }
            else
            {
                Say($"The cat hisses... keep calming it ({calmHits}/{calmHitsRequired}).");
            }
        }

        public override void OnWrongWrap()
        {
            if (Score != null)
                Score.Penalize(ScoreEvent.CatEscape, "The cat escaped the wrapping machine (-150)!");
            else
                Say("The cat escaped the wrapping machine!");

            if (companion != null) companion.Escape();

            if (Interactable != null) Interactable.FailGift();
        }

        public override void OnWrapped()
        {
            if (companion != null) companion.Hide();
        }

        public override void OnMissed()
        {
            if (companion != null) companion.Hide();
        }
    }
}
