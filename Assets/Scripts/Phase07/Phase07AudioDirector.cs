using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;
using UnityEngine;

namespace SomeoneSanta.Phase07
{
    public class Phase07AudioDirector : MonoBehaviour
    {
        public GameDirector director;
        public GameStateManager gameState;
        public ScoreSystem score;
        public GameplayFeedback feedback;
        public GameAudio gameAudio;
        public bool subscribed;

        private void Start()
        {
            if (!Resolve()) return;
            Subscribe();
            ApplyState(gameState != null ? gameState.State : GameState.MainMenu, true);
        }

        private void OnDestroy() => Unsubscribe();

        public void Rewire()
        {
            Unsubscribe();
            if (!Resolve()) return;
            Subscribe();
            ApplyState(gameState != null ? gameState.State : GameState.MainMenu, true);
        }

        private bool Resolve()
        {
            if (director == null) director = FindAnyObjectByType<GameDirector>();
            if (gameState == null && director != null) gameState = director.gameState;
            if (score == null && director != null) score = director.score;
            if (feedback == null && director != null) feedback = director.feedback;
            if (gameAudio == null) gameAudio = GetComponent<GameAudio>();
            if (gameAudio == null) gameAudio = FindAnyObjectByType<GameAudio>();
            return director != null && gameState != null && score != null && gameAudio != null;
        }

        private void Subscribe()
        {
            if (subscribed) return;
            gameState.StateChanged += OnStateChanged;
            score.ScoreChanged += OnScoreChanged;
            director.GiftInitialized += OnGiftInitialized;
            if (feedback != null) feedback.MessageShown += OnMessageShown;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (gameState != null) gameState.StateChanged -= OnStateChanged;
            if (score != null) score.ScoreChanged -= OnScoreChanged;
            if (director != null) director.GiftInitialized -= OnGiftInitialized;
            if (feedback != null) feedback.MessageShown -= OnMessageShown;
            subscribed = false;
        }

        private void OnStateChanged(GameState previous, GameState next) => ApplyState(next, false);

        private void ApplyState(GameState next, bool initial)
        {
            switch (next)
            {
                case GameState.MainMenu:
                    gameAudio.SetDucked(false);
                    gameAudio.PlayMusic(MusicTrack.MainMenu);
                    break;

                case GameState.Playing:
                    gameAudio.SetDucked(false);
                    gameAudio.PlayMusic(MusicTrack.Gameplay);
                    break;

                case GameState.Paused:
                    gameAudio.SetDucked(true);
                    break;

                case GameState.Ready:
                    gameAudio.SetDucked(false);
                    break;

                case GameState.Victory:
                    gameAudio.SetDucked(false);
                    gameAudio.StopMusic();
                    gameAudio.PlaySfx(GameSfx.Victory, 1f);
                    break;

                case GameState.GameOver:
                    gameAudio.SetDucked(false);
                    gameAudio.StopMusic();
                    gameAudio.PlaySfx(GameSfx.GameOver, 1f);
                    break;
            }
        }

        private void OnGiftInitialized(Gift gift, GiftType type)
        {
            gameAudio.PlaySfx(GameSfx.GiftDetected, 0.85f);
        }

        private void OnScoreChanged(int delta, string reason)
        {
            if (delta > 0) gameAudio.PlaySfx(GameSfx.WrapSuccess, 0.9f);
            else if (delta < 0 && reason != "CatEscape") gameAudio.PlaySfx(GameSfx.WrapError, 0.9f);
        }

        private void OnMessageShown(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (message.StartsWith("Padding applied")) gameAudio.PlaySfx(GameSfx.CactusPrepare, 0.95f);
            else if (message.StartsWith("Long box applied")) gameAudio.PlaySfx(GameSfx.TrumpetHandle, 0.95f);
            else if (message.StartsWith("The cat hisses") || message.StartsWith("The cat is calm"))
                gameAudio.PlaySfx(GameSfx.CatReaction, 0.95f);
        }
    }
}
