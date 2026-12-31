using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Golden Trumpet: unusual long shape. The player must apply a
    /// suitable long-box packaging before wrapping.
    /// </summary>
    public class TrumpetHandler : SpecialGiftHandler
    {
        public GameObject longBoxVisual;

        public override GiftType Type => GiftType.Trumpet;
        public override string GiftName => "Golden Trumpet";

        public override string PrimaryPrompt =>
            IsReady ? "E: Trumpet already boxed" : "E: Apply long gift box";

        public override void Interact()
        {
            if (IsReady)
            {
                Say("The trumpet is already in its long box.");
                return;
            }

            if (longBoxVisual != null) longBoxVisual.SetActive(true);
            State = GiftPreparationState.Prepared;
            Say("Long box applied - the trumpet fits safely now.");
        }

        public override void OnWrongWrap()
        {
            if (Score != null)
                Score.Penalize(ScoreEvent.IncorrectWrapping, "The trumpet does not fit - use the long box first (-50).");
            else
                Say("The trumpet does not fit - use the long box first.");
        }
    }
}
