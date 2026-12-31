namespace SomeoneSanta.WrappingLine
{
    /// <summary>
    /// Processing states for a gift travelling through the wrapping line.
    /// Happy path: Waiting -> Detected -> Positioning -> ReadyToWrap -> Wrapping
    ///             -> Completed -> Released -> Stored.
    /// Error handling: Paused / Recovering / Error.
    /// </summary>
    public enum GiftState
    {
        Waiting,
        Detected,
        Positioning,
        ReadyToWrap,
        Wrapping,
        Completed,
        Released,
        Stored,
        Paused,
        Recovering,
        Error
    }
}
