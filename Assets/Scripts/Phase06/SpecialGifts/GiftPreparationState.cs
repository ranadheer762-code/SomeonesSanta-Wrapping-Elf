namespace SomeoneSanta.Gameplay
{
    /// <summary>Preparation progress for a special gift before it may be wrapped.</summary>
    public enum GiftPreparationState
    {
        None = 0,           // no handler / not started
        NeedsPreparation = 1,
        Prepared = 2,
        Failed = 3
    }
}
