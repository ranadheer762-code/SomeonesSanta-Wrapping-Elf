using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase07;

namespace SomeoneSanta.Phase07.Tests
{
    public class Phase07ScreenshotTest
    {
        private Scene testScene;
        private Scene gameScene;
        private GameUI ui;
        private GameDirector director;
        private GameStateManager state;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            testScene = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync("ChristmasWorkshopGame", LoadSceneMode.Additive);
            gameScene = SceneManager.GetSceneByName("ChristmasWorkshopGame");
            SceneManager.SetActiveScene(gameScene);
            Screen.SetResolution(1920, 1080, false);
            yield return null;
            yield return null;
            ui = UnityEngine.Object.FindObjectOfType<GameUI>();
            director = UnityEngine.Object.FindObjectOfType<GameDirector>();
            state = UnityEngine.Object.FindObjectOfType<GameStateManager>();
            Assert.IsNotNull(ui, "GameUI must exist in scene");
            Assert.IsNotNull(director, "GameDirector must exist in scene");
            Assert.IsNotNull(state, "GameStateManager must exist in scene");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (testScene.IsValid() && testScene.isLoaded) SceneManager.SetActiveScene(testScene);
            if (gameScene.IsValid() && gameScene.isLoaded) yield return SceneManager.UnloadSceneAsync(gameScene);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CaptureAllScreens()
        {
            yield return Shot("00_main_menu.png");

            Click(ui.GetButton("Play")); yield return null; yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("01_gameplay_hud.png");

            Click(ui.GetButton("HudPause")); yield return null; yield return Shot("02_pause.png");
            Click(ui.GetButton("PauseResume")); yield return null; yield return new WaitForSecondsRealtime(0.1f);

            Click(ui.GetButton("Instructions")); yield return null; yield return Shot("03_instructions.png");
            Click(ui.GetButton("InstructionsBack")); yield return null;

            Click(ui.GetButton("Settings")); yield return null; yield return Shot("04_settings.png");
            ui.MusicSlider.value = 0.5f; ui.SfxSlider.value = 0.8f; ui.MuteToggle.isOn = false; yield return null;
            Click(ui.GetButton("SettingsBack")); yield return null;

            director.score.AwardForGift(null, ScoreEvent.NormalGiftWrapped); state.Win(); yield return null; yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("05_victory.png");
            Click(ui.GetButton("VictoryPlayAgain")); yield return null; yield return new WaitForSecondsRealtime(0.3f);

            Click(ui.GetButton("HudPause")); yield return null; yield return new WaitForSecondsRealtime(0.1f);
            Click(ui.GetButton("PauseMainMenu")); yield return null; yield return new WaitForSecondsRealtime(0.5f);

            director.score.AwardForGift(null, ScoreEvent.NormalGiftWrapped); state.Lose(); yield return null; yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("06_game_over.png");
            Click(ui.GetButton("GameOverMainMenu")); yield return null; yield return new WaitForSecondsRealtime(0.5f);

            Assert.IsTrue(ui.IsScreenActive(GameScreen.MainMenu));
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            // Phase 08 fix: ScreenCapture does not create directories and resolves relative
            // paths inside the player's *_Data folder. Build an absolute path that exists
            // in both editor (project/Screenshots/Build) and player (*_Data/Screenshots/Build).
            string baseDir = Application.isEditor
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/Build"))
                : Path.Combine(Application.dataPath, "Screenshots/Build");
            Directory.CreateDirectory(baseDir);
            string path = Path.Combine(baseDir, name);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float t = 0f;
            while (!File.Exists(path) && t < 3f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private void Click(Button b) { b.onClick.Invoke(); }
    }
}
