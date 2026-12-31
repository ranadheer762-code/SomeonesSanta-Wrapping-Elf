using UnityEngine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Temporary debug HUD (IMGUI) for Phase 06: shows score, timer, level,
    /// interaction prompts and feedback, and offers start/pause/restart buttons.
    /// The final polished UI is a later phase.
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        public GameDirector director;
        public PlayerInteraction player;

        private GUIStyle labelStyle;

        private void OnGUI()
        {
            if (director == null) return;

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            }

            GUILayout.BeginArea(new Rect(10, 10, 380, 520), GUI.skin.box);
            GUILayout.Label("SOMEONESANTA - WORKSHOP (debug HUD)", labelStyle);
            GUILayout.Label($"State:  {(director.gameState != null ? director.gameState.State.ToString() : "-")}", labelStyle);
            GUILayout.Label($"Score:  {(director.score != null ? director.score.TotalScore : 0)} / {Mathf.RoundToInt(director.victoryScore)}", labelStyle);
            GUILayout.Label($"Time:   {(director.timer != null ? Mathf.CeilToInt(director.timer.Remaining) : 0)} s", labelStyle);

            string levelName = director.difficulty != null && director.difficulty.Current != null
                ? director.difficulty.Current.name
                : "-";
            GUILayout.Label($"Level:  {levelName}", labelStyle);

            GUILayout.Space(6);

            IInteractable current = player != null ? player.Current : null;
            if (current != null)
            {
                if (!string.IsNullOrEmpty(current.PrimaryPrompt)) GUILayout.Label($"[E] {current.PrimaryPrompt}", labelStyle);
                if (!string.IsNullOrEmpty(current.WrapPrompt)) GUILayout.Label($"[F] {current.WrapPrompt}", labelStyle);
            }
            else
            {
                GUILayout.Label("(walk close to a gift to interact)", labelStyle);
            }

            GUILayout.Space(6);

            if (director.feedback != null)
            {
                foreach (var message in director.feedback.Messages)
                    GUILayout.Label("- " + message.text, labelStyle);
            }

            GUILayout.Space(10);
            GameStateManager state = director.gameState;
            if (state != null)
            {
                switch (state.State)
                {
                    case GameState.MainMenu:
                    case GameState.Ready:
                        if (GUILayout.Button("Start game")) state.StartGame();
                        break;
                    case GameState.Playing:
                        if (GUILayout.Button("Pause")) state.Pause();
                        break;
                    case GameState.Paused:
                        if (GUILayout.Button("Resume")) state.Resume();
                        break;
                    case GameState.Victory:
                    case GameState.GameOver:
                        if (GUILayout.Button("Restart")) state.Restart();
                        break;
                }
            }

            GUILayout.EndArea();
        }
    }
}
