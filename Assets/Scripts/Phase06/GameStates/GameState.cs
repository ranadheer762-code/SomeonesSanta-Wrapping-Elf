namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Overall game flow states. Deliberately separate from GiftState,
    /// which tracks individual gifts.
    /// </summary>
    public enum GameState
    {
        MainMenu = 0,
        Ready = 1,
        Playing = 2,
        Paused = 3,
        Victory = 4,
        GameOver = 5
    }
}
