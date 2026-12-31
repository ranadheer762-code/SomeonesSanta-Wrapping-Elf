using System;
using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Owns the overall game state (menu / playing / paused / victory / game over).
    /// Contains no gift logic - the gift state machine stays in GiftState.
    /// </summary>
    public class GameStateManager : MonoBehaviour
    {
        [SerializeField] private GameState state = GameState.MainMenu;

        public GameState State => state;
        public bool IsPlaying => state == GameState.Playing;
        public bool IsPaused => state == GameState.Paused;
        public bool IsFinished => state == GameState.Victory || state == GameState.GameOver;

        /// <summary>(previous, next) on every transition.</summary>
        public event Action<GameState, GameState> StateChanged;

        public void SetState(GameState next)
        {
            if (next == state) return;
            GameState previous = state;
            state = next;
            StateChanged?.Invoke(previous, next);
        }

        public void StartGame() => SetState(GameState.Playing);

        public void Pause()
        {
            if (state == GameState.Playing) SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (state == GameState.Paused) SetState(GameState.Playing);
        }

        public void Win() => SetState(GameState.Victory);

        public void Lose() => SetState(GameState.GameOver);

        /// <summary>Returns to the ready state for a fresh round.</summary>
        public void Restart() => SetState(GameState.Ready);
    }
}
