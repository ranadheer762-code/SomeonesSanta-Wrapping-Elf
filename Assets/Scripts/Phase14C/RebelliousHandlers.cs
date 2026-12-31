using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>Wiggly Puppy: needs 3 QUICK calming pets (E) inside a combo window; if you are too slow
    /// the puppy wiggles free and the counter resets. Wrapping it before it is settled makes it bolt.</summary>
    public class PuppyHandler : SpecialGiftHandler
    {
        public RebelliousGiftVisual visual;
        public int calmHitsRequired = 3;
        public float comboWindow = 1.8f;
        public int Hits { get; private set; }
        private float lastHitTime = -99f;
        private bool warned;

        public override GiftType Type => GiftType.Puppy;
        public override string GiftName => "Wiggly Puppy";
        public override string PrimaryPrompt => IsReady
            ? "E: Puppy is settled"
            : $"E: Settle the wiggly puppy fast ({Hits}/{calmHitsRequired})";

        public override void Interact()
        {
            if (IsReady) { Say("The puppy sits still and wags its tail."); return; }
            if (Time.time - lastHitTime > comboWindow) Hits = 0;
            Hits++;
            lastHitTime = Time.time;
            warned = false;
            if (Hits >= calmHitsRequired)
            {
                State = GiftPreparationState.Prepared;
                if (visual != null) visual.Calm();
                Say("Good puppy! Settled - now press F to wrap it.");
            }
            else Say($"Easy, puppy! Keep petting quickly ({Hits}/{calmHitsRequired})");
        }

        private void Update()
        {
            if (IsReady) return;
            if (Hits > 0 && Time.time - lastHitTime > comboWindow)
            {
                Hits = 0;
                if (!warned) { warned = true; Say("The puppy wiggled free! Pet it 3 times quickly with E!"); }
            }
        }

        public override void OnWrongWrap()
        {
            if (Score != null)
                Score.Penalize(ScoreEvent.RebelEscape, "The puppy wriggled out of the wrapping paper and bolted! (-150)");
            else Say("The puppy escaped!");
            if (visual != null) visual.DetachAndEscape(1f);
            if (Interactable != null) Interactable.FailGift();
        }

        public override void OnWrapped() { if (visual != null) visual.Hide(); }
    }

    /// <summary>Bouncing Ball: keeps bouncing; the player must press E in the low part of each bounce to
    /// catch/stabilise it - twice. Too early/high does nothing but bounce on. Wrapping it loose lets it
    /// boing out of the wrapper.</summary>
    public class BallHandler : SpecialGiftHandler
    {
        public RebelliousGiftVisual visual;
        public int catchesRequired = 2;
        public float lowThreshold = 0.55f;
        public int Catches { get; private set; }

        public override GiftType Type => GiftType.Ball;
        public override string GiftName => "Bouncing Ball";
        public override string PrimaryPrompt => IsReady
            ? "E: Ball is steady"
            : $"E: Catch the bouncing ball when it is low ({Catches}/{catchesRequired})";

        public override void Interact()
        {
            if (IsReady) { Say("The ball rests quietly on the belt."); return; }
            float h = visual != null ? visual.BallHeightNorm : 0f;
            if (h <= lowThreshold)
            {
                Catches++;
                if (Catches >= catchesRequired)
                {
                    State = GiftPreparationState.Prepared;
                    if (visual != null) visual.Stabilise();
                    Say("Got it! The ball is still - press F to wrap it.");
                }
                else Say($"Nice catch! Grab it again ({Catches}/{catchesRequired})");
            }
            else Say("Too high! Press E when the ball is low.");
        }

        public override void OnWrongWrap()
        {
            if (Score != null)
                Score.Penalize(ScoreEvent.RebelEscape, "Boing! The bouncing ball leapt out of the wrapping machine! (-150)");
            else Say("Boing! The ball escaped!");
            if (visual != null) visual.DetachAndEscape(-1f);
            if (Interactable != null) Interactable.FailGift();
        }

        public override void OnWrapped() { if (visual != null) visual.Hide(); }
    }

    /// <summary>Melting Snowman: ready to wrap immediately, but it melts over ~16 s. Wrap it fast:
    /// wrapping in the first half of the melt time earns the quick bonus (+250 vs +200). If it melts
    /// completely it collapses into a puddle and costs 100 points.</summary>
    public class SnowmanHandler : SpecialGiftHandler
    {
        public RebelliousGiftVisual visual;
        public float meltDuration = 16f;
        public float quickFraction = 0.5f;
        public float elapsed;
        private bool melted;
        private bool finished;

        public bool IsQuick => elapsed <= meltDuration * quickFraction;
        public float MeltFraction => meltDuration > 0.01f ? Mathf.Clamp01(elapsed / meltDuration) : 1f;

        public override GiftType Type => GiftType.Snowman;
        public override string GiftName => "Melting Snowman";
        public override string PrimaryPrompt => null;

        private void Start()
        {
            State = GiftPreparationState.Prepared; // ready to wrap at once - the challenge is speed
        }

        public override void Interact() { }

        private void Update()
        {
            if (melted || finished) return;
            // Phase 14C: the melt timer starts when the snowman reaches the wrapping station (ReadyToWrap) -
            // the belt ride from spawn is long, so melting from spawn made the challenge unfair.
            var g = Interactable != null ? Interactable.gift : null;
            if (g != null && g.State == GiftState.ReadyToWrap) elapsed += Time.deltaTime;
            float m = MeltFraction;
            if (visual != null) visual.SetMelt(m);
            if (m >= 1f)
            {
                melted = true;
                if (Score != null) Score.Penalize(ScoreEvent.SnowmanMelted, "The snowman melted into a puddle! (-100)");
                else Say("The snowman melted!");
                if (visual != null) visual.SetMelt(1f);
                if (Interactable != null) Interactable.FailGift();
            }
        }

        public override void OnWrongWrap() { }

        public override void OnWrapped() { finished = true; if (visual != null) visual.Hide(); }
        public override void OnMissed() { finished = true; }
    }
}
