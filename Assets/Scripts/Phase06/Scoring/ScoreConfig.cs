using System;

namespace SomeoneSanta.Gameplay
{
    /// <summary>All scoreable events in the game.</summary>
    public enum ScoreEvent
    {
        NormalGiftWrapped,
        CactusHandled,
        TrumpetHandled,
        CatHandled,
        IncorrectWrapping,
        MissedGift,
        CatEscape,
        PuppyHandled,
        BallHandled,
        SnowmanHandled,
        SnowmanQuickHandled,
        SnowmanMelted,
        RebelEscape
    }

    /// <summary>Configurable point values.</summary>
    [Serializable]
    public class ScoreConfig
    {
        public int normalGift = 100;
        public int cactusHandled = 200;
        public int trumpetHandled = 200;
        public int catHandled = 300;
        public int incorrectWrapping = -50;
        public int missedGift = -100;
        public int catEscape = -150;
        // Phase 14C rebellious gifts (existing values above unchanged)
        public int puppyHandled = 300;
        public int ballHandled = 250;
        public int snowmanHandled = 200;
        public int snowmanQuickHandled = 250;
        public int snowmanMelted = -100;
        public int rebelEscape = -150;

        public int PointsFor(ScoreEvent evt)
        {
            switch (evt)
            {
                case ScoreEvent.NormalGiftWrapped: return normalGift;
                case ScoreEvent.CactusHandled: return cactusHandled;
                case ScoreEvent.TrumpetHandled: return trumpetHandled;
                case ScoreEvent.CatHandled: return catHandled;
                case ScoreEvent.IncorrectWrapping: return incorrectWrapping;
                case ScoreEvent.MissedGift: return missedGift;
                case ScoreEvent.CatEscape: return catEscape;
                case ScoreEvent.PuppyHandled: return puppyHandled;
                case ScoreEvent.BallHandled: return ballHandled;
                case ScoreEvent.SnowmanHandled: return snowmanHandled;
                case ScoreEvent.SnowmanQuickHandled: return snowmanQuickHandled;
                case ScoreEvent.SnowmanMelted: return snowmanMelted;
                case ScoreEvent.RebelEscape: return rebelEscape;
                default: return 0;
            }
        }
    }
}
