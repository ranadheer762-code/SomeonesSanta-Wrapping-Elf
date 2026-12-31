using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase07;

namespace SomeoneSanta.Phase07.Tests
{
    /// <summary>
    /// Phase 07 PlayMode tests: they load the real ChristmasWorkshopGame scene additively,
    /// exercise the professional UI flow, validate layout (no clipped/overflowing text, no
    /// overlapping controls), audio configuration/controls, camera framing, animations and
    /// visual/material setup, then unload the scene cleanly.
    /// </summary>
    public class Phase07UiAudioTests
    {
        private Scene testScene;
        private Scene gameScene;
        private GameObject eventSystemHolder;

        private GameUI ui;
        private GameDirector director;
        private GameStateManager state;
        private GameAudio audio;
        private CatCompanion cat;
        private WorkshopCameraRig rig;
        private ElfPlayerController player;
        private PlayerInteraction interaction;

        private float oldMusic, oldSfx;
        private int oldMute;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            oldMusic = PlayerPrefs.GetFloat(GameAudio.MusicPrefKey, 0.55f);
            oldSfx = PlayerPrefs.GetFloat(GameAudio.SfxPrefKey, 0.8f);
            oldMute = PlayerPrefs.GetInt(GameAudio.MutePrefKey, 0);

            testScene = SceneManager.GetActiveScene();
            // An EventSystem may already exist in the test runner scene; keep it so we can remove ours cleanly.
            var existing = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var holder = new GameObject("Phase07TestEventSystemHolder");
            foreach (var es in existing)
            {
                if (es != null && es.gameObject != holder) es.gameObject.transform.SetParent(holder.transform, true);
            }
            eventSystemHolder = holder;

            yield return SceneManager.LoadSceneAsync("ChristmasWorkshopGame", LoadSceneMode.Additive);
            gameScene = SceneManager.GetSceneByName("ChristmasWorkshopGame");
            SceneManager.SetActiveScene(gameScene);
            yield return null;
            yield return null;

            ui = Object.FindAnyObjectByType<GameUI>();
            director = Object.FindAnyObjectByType<GameDirector>();
            state = Object.FindAnyObjectByType<GameStateManager>();
            audio = GameAudio.Instance != null ? GameAudio.Instance : Object.FindAnyObjectByType<GameAudio>();
            cat = Object.FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            rig = Object.FindAnyObjectByType<WorkshopCameraRig>();
            player = Object.FindAnyObjectByType<ElfPlayerController>();
            interaction = Object.FindAnyObjectByType<PlayerInteraction>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (audio != null)
            {
                audio.SetDucked(false);
                audio.StopMusic();
            }
            yield return null;
            if (testScene.IsValid() && testScene.isLoaded) SceneManager.SetActiveScene(testScene);
            if (gameScene.IsValid() && gameScene.isLoaded) yield return SceneManager.UnloadSceneAsync(gameScene);
            if (eventSystemHolder != null) Object.Destroy(eventSystemHolder);
            PlayerPrefs.SetFloat(GameAudio.MusicPrefKey, oldMusic);
            PlayerPrefs.SetFloat(GameAudio.SfxPrefKey, oldSfx);
            PlayerPrefs.SetInt(GameAudio.MutePrefKey, oldMute);
            PlayerPrefs.Save();
            yield return null;
        }

        private IEnumerator WaitReal(float seconds) => new WaitForSecondsRealtime(seconds);

        private void Click(string id)
        {
            var b = ui.GetButton(id);
            Assert.IsNotNull(b, "Missing button " + id);
            b.onClick.Invoke();
        }

        private void AssertLayoutClean(string label)
        {
            var issues = ui.ValidateLayout();
            Assert.AreEqual(0, issues.Count, label + " layout issues:\n  " + string.Join("\n  ", issues));
        }

        // ------------------------------------------------------------------ tests
        [UnityTest]
        public IEnumerator MainMenu_ShowsTitleButtonsAndStartsGameplay()
        {
            Assert.IsNotNull(ui, "GameUI missing from scene");
            Assert.IsTrue(ui.IsBuilt, "GameUI must build its UGUI canvas");
            Assert.AreEqual(GameScreen.MainMenu, ui.CurrentScreen);
            string title = ui.TitleText.Replace("\n", " ").ToUpperInvariant();
            Assert.IsTrue(title.Contains("SANTA'S NEWEST WRAPPING ELF"), "Title was: " + title);
            foreach (string id in new[] { "Play", "Instructions", "Settings", "Exit" })
            {
                Assert.IsNotNull(ui.GetButton(id), "Missing main menu button: " + id);
                Assert.IsTrue(ui.GetButton(id).interactable, "Button not interactable: " + id);
            }
            Assert.IsNotNull(EventSystem.current, "EventSystem must exist");
            Assert.IsNotNull(EventSystem.current.currentSelectedGameObject, "Main menu should focus the first button for keyboard navigation");
            Assert.IsTrue(ui.IsScreenActive(GameScreen.MainMenu));
            Assert.IsFalse(ui.IsScreenActive(GameScreen.Hud));
            Assert.AreEqual(GameScreen.MainMenu, ui.CurrentScreen);
            AssertLayoutClean("Main Menu");

            Assert.IsNotNull(audio, "GameAudio missing");
            Assert.AreEqual(0, audio.ValidateConfiguration().Count, "Audio configuration: " + string.Join("; ", audio.ValidateConfiguration()));
            Assert.AreEqual(MusicTrack.MainMenu, audio.CurrentTrack, "Menu music track should play on startup");
            Assert.IsTrue(audio.IsMusicPlaying);
            Assert.IsNull(GameObject.Find("GameSystems/DebugHud"), "Debug HUD must be removed");

            Assert.IsNotNull(state);
            Assert.IsFalse(player.ControlEnabled && player.InputEnabled, "Player controls should be disabled on the main menu");
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.IsNotNull(Camera.main, "Main camera missing");
            Assert.IsNotNull(Camera.main.GetComponent<UniversalAdditionalCameraData>());
            Assert.IsTrue(Camera.main.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing, "Camera post-processing must be enabled");

            Click("Play");
            yield return null;
            yield return WaitReal(0.35f);
            Assert.AreEqual(GameState.Playing, state.State, "Play must start gameplay");
            Assert.AreEqual(GameScreen.Hud, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Hud));
            Assert.IsFalse(ui.IsScreenActive(GameScreen.MainMenu));
            Assert.IsTrue(player.ControlEnabled, "Player controls enabled");
            Assert.IsTrue(player.InputEnabled, "Player interaction enabled");
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentTrack, "Gameplay music track should play");
            Assert.IsTrue(audio.IsMusicPlaying);
            Assert.AreEqual("0", ui.ScoreTextDisplayed);
            Assert.AreEqual("0", ui.GiftsTextDisplayed);
            Assert.IsTrue(ui.LevelTextDisplayed.Contains("LEVEL 1"), ui.LevelTextDisplayed);
            AssertLayoutClean("Gameplay HUD");
        }

        [UnityTest]
        public IEnumerator InstructionsAndSettings_NavigateAndControlAudio()
        {
            Click("Instructions");
            yield return null;
            Assert.AreEqual(GameScreen.Instructions, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Instructions));
            Assert.IsFalse(ui.IsScreenActive(GameScreen.MainMenu));

            var texts = ui.GetComponentsInChildren<Text>(false).Select(t => t.text).ToList();
            string all = string.Join("\n", texts);
            foreach (string expected in new[] { "WASD", "E", "F", "Cactus", "Trumpet", "Cat", "calm" })
                Assert.IsTrue(all.ToLowerInvariant().Contains(expected.ToLowerInvariant()), "Instructions mention: " + expected);
            Assert.IsTrue(all.Contains("Press E to add protective padding"), "Cactus padding instructions");
            Assert.IsTrue(all.Contains("long gift box"), "Trumpet long box instructions");
            Assert.IsTrue(all.Contains("three times to calm"), "Cat calming instructions");
            Assert.IsTrue(ui.GoalTextDisplayed.Contains("1,200") && ui.GoalTextDisplayed.Contains("03:00"), "Goal text: " + ui.GoalTextDisplayed);
            AssertLayoutClean("Instructions");

            Click("InstructionsBack");
            yield return null;
            Assert.AreEqual(GameScreen.MainMenu, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.MainMenu));

            Click("Settings");
            yield return null;
            Assert.AreEqual(GameScreen.Settings, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Settings));
            Assert.IsNotNull(ui.MusicSlider);
            Assert.IsNotNull(ui.SfxSlider);
            Assert.IsNotNull(ui.MuteToggle);
            Assert.AreEqual(audio.MusicVolume, ui.MusicSlider.value, 0.001f);
            Assert.AreEqual(audio.SfxVolume, ui.SfxSlider.value, 0.001f);

            ui.MusicSlider.value = 0.33f;
            ui.SfxSlider.value = 0.70f;
            ui.MuteToggle.isOn = true;
            yield return null;
            Assert.AreEqual(0.33f, audio.MusicVolume, 0.01f, "Music slider updates GameAudio");
            Assert.AreEqual(0.70f, audio.SfxVolume, 0.01f, "SFX slider updates GameAudio");
            Assert.IsTrue(audio.Muted, "Mute toggle updates GameAudio");
            Assert.AreEqual(0f, audio.EffectiveMusicGain, 0.0001f);
            Assert.AreEqual(0f, audio.EffectiveSfxGain, 0.0001f);
            Assert.AreEqual(0.33f, PlayerPrefs.GetFloat(GameAudio.MusicPrefKey), 0.01f, "Music setting persisted");
            Assert.AreEqual(1, PlayerPrefs.GetInt(GameAudio.MutePrefKey), "Mute setting persisted");
            AssertLayoutClean("Settings");

            ui.MuteToggle.isOn = false;
            yield return null;
            Assert.IsFalse(audio.Muted);
            Assert.Greater(audio.EffectiveMusicGain, 0f);
            Assert.Greater(audio.EffectiveSfxGain, 0f);

            Click("SettingsBack");
            yield return null;
            Assert.AreEqual(GameScreen.MainMenu, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.MainMenu));
        }

        [UnityTest]
        public IEnumerator PauseMenu_PausesTimerConveyorAndMusicDuck_ThenResumesOrRestarts()
        {
            Click("Play");
            yield return null;
            yield return WaitReal(0.6f);
            Assert.AreEqual(GameState.Playing, state.State);
            float timerBefore = director.timer.Remaining;
            Assert.Less(timerBefore, director.timer.Duration, "Timer should be counting down");

            Click("HudPause");
            yield return null;
            yield return WaitReal(0.1f);
            Assert.AreEqual(GameState.Paused, state.State);
            Assert.AreEqual(GameScreen.Pause, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Pause));
            Assert.AreEqual(0f, Time.timeScale, 0.0001f, "Pause freezes time");
            Assert.IsFalse(player.ControlEnabled, "Player controls disabled while paused");
            Assert.IsTrue(audio.IsDucked, "Music ducks while paused");
            AssertLayoutClean("Pause");

            float timerPaused = director.timer.Remaining;
            float beltPaused = director.conveyor.BeltOffset;
            yield return WaitReal(0.45f);
            Assert.AreEqual(timerPaused, director.timer.Remaining, 0.02f, "Timer must not tick while paused");
            Assert.AreEqual(beltPaused, director.conveyor.BeltOffset, 0.0001f, "Conveyor must not move while paused");

            Click("PauseResume");
            yield return null;
            yield return WaitReal(0.3f);
            Assert.AreEqual(GameState.Playing, state.State, "Resume returns to gameplay");
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            Assert.IsFalse(audio.IsDucked, "Music unducks on resume");
            Assert.Less(director.timer.Remaining, timerPaused, "Timer resumes ticking");
            Assert.IsTrue(player.ControlEnabled);
            AssertLayoutClean("HUD after resume");

            // Restart from the pause menu resets score and returns directly to gameplay.
            director.score.AwardForGift(null, ScoreEvent.NormalGiftWrapped);
            Assert.Greater(director.score.TotalScore, 0);
            Click("HudPause");
            yield return null;
            yield return WaitReal(0.1f);
            Click("PauseRestart");
            yield return null;
            yield return WaitReal(0.35f);
            Assert.AreEqual(GameState.Playing, state.State, "Pause -> Restart returns to gameplay");
            Assert.AreEqual(0, director.score.TotalScore, "Restart resets the score");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Restart restores timeScale");
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Hud));
            Assert.IsFalse(ui.IsScreenActive(GameScreen.Pause));
            Assert.Greater(director.timer.Remaining, 170f, "Timer restarted");
        }

        [UnityTest]
        public IEnumerator VictoryAndGameOver_ShowFinalScoreAndRestartOrReturnToMenu()
        {
            Click("Play");
            yield return null;
            yield return WaitReal(0.2f);
            director.score.AwardForGift(null, ScoreEvent.NormalGiftWrapped);
            int total = director.score.TotalScore;
            Assert.Greater(total, 0);
            int victorySfx = audio.GetPlayCount(GameSfx.Victory);
            state.Win();
            yield return null;
            yield return WaitReal(0.2f);
            Assert.AreEqual(GameState.Victory, state.State);
            Assert.AreEqual(GameScreen.Victory, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Victory));
            Assert.AreEqual(total.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), ui.VictoryScoreDisplayed, "Victory shows final score");
            Assert.Greater(audio.GetPlayCount(GameSfx.Victory), victorySfx, "Victory sound played");
            Assert.IsFalse(audio.IsMusicPlaying, "Gameplay music stops on victory");
            AssertLayoutClean("Victory");

            Click("VictoryPlayAgain");
            yield return null;
            yield return WaitReal(0.35f);
            Assert.AreEqual(GameState.Playing, state.State, "Play Again restarts gameplay");
            Assert.AreEqual(0, director.score.TotalScore, "Score reset after Play Again");
            Assert.AreEqual(GameScreen.Hud, ui.CurrentScreen);
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentTrack);
            Assert.IsTrue(player.ControlEnabled);

            // Game over flow
            Click("HudPause");
            yield return null;
            yield return WaitReal(0.1f);
            Click("PauseResume");
            yield return null;
            director.score.AwardForGift(null, ScoreEvent.NormalGiftWrapped);
            state.Lose();
            yield return null;
            yield return WaitReal(0.2f);
            Assert.AreEqual(GameState.GameOver, state.State);
            Assert.AreEqual(GameScreen.GameOver, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.GameOver));
            Assert.AreEqual(director.score.TotalScore.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), ui.GameOverScoreDisplayed);
            Assert.GreaterOrEqual(audio.GetPlayCount(GameSfx.GameOver), 1, "Game Over sound played");
            AssertLayoutClean("Game Over");

            Click("GameOverRetry");
            yield return null;
            yield return WaitReal(0.3f);
            Assert.AreEqual(GameState.Playing, state.State, "Try Again restarts gameplay");
            Assert.AreEqual(0, director.score.TotalScore);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.Hud));

            // Game over -> Main Menu
            Click("HudPause");
            yield return null;
            yield return WaitReal(0.1f);
            Click("PauseMainMenu");
            yield return null;
            yield return WaitReal(0.4f);
            Assert.AreEqual(GameState.MainMenu, state.State, "Main Menu button returns to title");
            Assert.AreEqual(GameScreen.MainMenu, ui.CurrentScreen);
            Assert.IsTrue(ui.IsScreenActive(GameScreen.MainMenu));
            Assert.IsFalse(player.ControlEnabled, "Player controls disabled on return to menu");
            Assert.AreEqual(1f, Time.timeScale, 0.001f, "TimeScale restored on main menu");
            Assert.AreEqual(MusicTrack.MainMenu, audio.CurrentTrack, "Menu music resumes");
            Assert.IsFalse(audio.IsDucked);
            AssertLayoutClean("Main Menu after round trip");
        }

        [UnityTest]
        public IEnumerator UiLayout_IsCleanOnEveryScreen_AndScalerIsConfiguredFor1080p()
        {
            Assert.IsNotNull(ui.Canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, ui.Canvas.renderMode);
            var scaler = ui.Canvas.GetComponent<CanvasScaler>();
            Assert.IsNotNull(scaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(new Vector2(1920f, 1080f), scaler.referenceResolution);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, scaler.screenMatchMode);
            Assert.AreEqual(0f, ui.Canvas.pixelPerfect ? 1f : 0f);
            Assert.IsNotNull(ui.Canvas.GetComponent<GraphicRaycaster>());

            AssertLayoutClean("Main Menu");
            Click("Instructions"); yield return null; AssertLayoutClean("Instructions");
            Click("InstructionsBack"); yield return null;
            Click("Settings"); yield return null; AssertLayoutClean("Settings");
            Click("SettingsBack"); yield return null;
            Click("Play"); yield return null; yield return WaitReal(0.2f); AssertLayoutClean("HUD");

            // Populate the HUD with a real gift prompt and feedback lines, then re-check.
            director.ForcedNextType = GiftType.Cat;
            var gift = director.line.SpawnGift();
            yield return null;
            yield return null;
            Assert.IsNotNull(gift);
            gift.transform.position = new Vector3(0.55f, 0.85f, -3.0f);
            yield return null;
            yield return WaitReal(0.15f);
            Assert.IsNotNull(interaction.Current, "Gift should be in interaction range");
            Assert.IsTrue(ui.LastPromptDisplayed.Contains("E: Calm the cat"), "Prompt: " + ui.LastPromptDisplayed);
            Assert.IsFalse(ui.LastPromptDisplayed.Contains("E: E:") || ui.LastPromptDisplayed.Contains("F: F:"), "No duplicate key prefix: " + ui.LastPromptDisplayed);
            Assert.IsTrue(ui.CurrentGiftInstruction.Contains("Angry cat"), "Instruction: " + ui.CurrentGiftInstruction);
            AssertLayoutClean("HUD with special-gift prompt");

            Click("HudPause"); yield return null; AssertLayoutClean("Pause");
            Click("PauseResume"); yield return null; yield return WaitReal(0.1f);
            director.score.AwardForGift(null, ScoreEvent.NormalGiftWrapped);
            state.Win(); yield return null; AssertLayoutClean("Victory");
            Click("VictoryPlayAgain"); yield return null; yield return WaitReal(0.2f);
            Click("HudPause"); yield return null; yield return WaitReal(0.05f);
            state.Lose(); yield return null; AssertLayoutClean("Game Over");
            Click("GameOverMainMenu"); yield return null; yield return WaitReal(0.2f);
            AssertLayoutClean("Main Menu final");
        }

        [UnityTest]
        public IEnumerator AudioSystem_ClipsResolved_SettingsMuteCooldownAndTransitions()
        {
            Assert.IsNotNull(audio);
            Assert.AreEqual(0, audio.ValidateConfiguration().Count, "Audio config issues: " + string.Join("; ", audio.ValidateConfiguration()));
            foreach (GameSfx cue in System.Enum.GetValues(typeof(GameSfx)))
                Assert.IsTrue(audio.HasClip(cue), "Missing clip for " + cue);
            Assert.AreEqual(MusicTrack.MainMenu, audio.CurrentTrack);
            Assert.IsTrue(audio.IsMusicPlaying);

            // UI click via real button
            int clicksBefore = audio.GetPlayCount(GameSfx.UiClick);
            Click("Instructions");
            yield return null;
            Assert.Greater(audio.GetPlayCount(GameSfx.UiClick), clicksBefore, "Button click plays UI click");
            Click("InstructionsBack");
            yield return null;

            // Cooldown prevents overlapping repeated audio spam
            int detectedBefore = audio.GetPlayCount(GameSfx.GiftDetected);
            bool first = audio.PlaySfx(GameSfx.GiftDetected);
            bool second = audio.PlaySfx(GameSfx.GiftDetected);
            Assert.IsTrue(first, "First cue plays");
            Assert.IsFalse(second, "Immediate repeat must be blocked by cooldown");
            Assert.AreEqual(detectedBefore + 1, audio.GetPlayCount(GameSfx.GiftDetected));
            yield return WaitReal(0.18f);
            Assert.IsTrue(audio.PlaySfx(GameSfx.GiftDetected), "Cue plays again after cooldown");

            // Volume + mute
            audio.SetMusicVolume(0.5f);
            audio.SetSfxVolume(0.6f);
            Assert.AreEqual(0.5f, audio.MusicVolume, 0.001f);
            Assert.AreEqual(0.6f, audio.SfxVolume, 0.001f);
            Assert.AreEqual(0.25f, audio.EffectiveMusicGain, 0.001f, "Volume slider squared for musical taper");
            Assert.AreEqual(0.36f, audio.EffectiveSfxGain, 0.001f);
            audio.SetMuted(true);
            Assert.IsTrue(audio.Muted);
            Assert.AreEqual(0f, audio.EffectiveMusicGain, 0.0001f);
            Assert.AreEqual(0f, audio.EffectiveSfxGain, 0.0001f);
            audio.SetMuted(false);
            Assert.Greater(audio.EffectiveMusicGain, 0f);

            // Track transitions
            Click("Play");
            yield return null;
            yield return WaitReal(0.3f);
            Assert.AreEqual(MusicTrack.Gameplay, audio.CurrentTrack, "Play switches to gameplay music");
            Assert.IsTrue(audio.IsMusicPlaying);
            Click("HudPause");
            yield return null;
            yield return WaitReal(0.1f);
            Assert.IsTrue(audio.IsDucked, "Pause ducks gameplay music");
            Click("PauseResume");
            yield return null;
            yield return WaitReal(0.1f);
            Assert.IsFalse(audio.IsDucked);
            state.Lose();
            yield return null;
            yield return WaitReal(0.2f);
            Assert.AreEqual(MusicTrack.None, audio.CurrentTrack);
            Assert.IsFalse(audio.IsMusicPlaying, "Music stops on Game Over");
            Click("GameOverMainMenu");
            yield return null;
            yield return WaitReal(0.4f);
            Assert.AreEqual(MusicTrack.MainMenu, audio.CurrentTrack);
            Assert.IsTrue(audio.IsMusicPlaying, "Main menu music starts again");
        }

        [UnityTest]
        public IEnumerator CameraFraming_AndPlayBounds_AreCorrect()
        {
            Assert.IsNotNull(rig, "WorkshopCameraRig missing");
            Assert.IsNotNull(Camera.main);
            var cam = Camera.main;
            Assert.IsTrue(cam.CompareTag("MainCamera"));
            var issues = rig.ValidateFraming();
            Assert.AreEqual(0, issues.Count, "Camera framing issues:\n  " + string.Join("\n  ", issues));

            // Key gameplay objects are inside the viewport and in front of the camera.
            var expectations = new Dictionary<string, Vector3>
            {
                { "Elf", new Vector3(0.5f, 0.9f, -3.8f) },
                { "WrapPoint", new Vector3(0.6f, 1.0f, -3.0f) },
                { "Entry", new Vector3(-3.0f, 1.0f, -3.0f) },
                { "Exit", new Vector3(3.4f, 1.0f, -3.0f) },
                { "GiftStorage/Slot_0", new Vector3(4.6f, 0.9f, -2.2f) },
                { "GiftStorage/Slot_1", new Vector3(5.6f, 0.9f, -2.2f) },
                { "GiftStorage/Slot_2", new Vector3(4.6f, 1.8f, -2.2f) },
                { "GiftStorage/Slot_3", new Vector3(5.6f, 1.8f, -2.2f) },
                { "StorageRack", new Vector3(5.1f, 1.0f, -2.35f) },
            };
            foreach (var kvp in expectations)
            {
                var go = GameObject.Find(kvp.Key);
                Assert.IsNotNull(go, "Scene object missing: " + kvp.Key);
                Vector3 vp = cam.WorldToViewportPoint(go.transform.position);
                Assert.Greater(vp.z, 0.2f, kvp.Key + " must be in front of the camera");
                Assert.IsTrue(WorkshopCameraRig.InFrame(vp), $"{kvp.Key} outside frame: ({vp.x:F2},{vp.y:F2})");
            }

            // Camera stays inside the room and does not overlap geometry.
            Vector3 cp = cam.transform.position;
            Assert.IsTrue(cp.x > -5.7f && cp.x < 5.7f && cp.y > 1f && cp.y < 3.85f && cp.z > -5.7f && cp.z < 5.7f, "Camera inside room: " + cp);
            Assert.IsFalse(Physics.CheckSphere(cp, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Camera near-volume must be clear");

            // Old follow camera disabled.
            var follow = cam.GetComponent<ThirdPersonCamera>();
            if (follow != null) Assert.IsFalse(follow.enabled, "Legacy ThirdPersonCamera must be disabled");
            var workshopCam = GameObject.Find("ChristmasWorkshop/WorkshopCamera");
            if (workshopCam != null) Assert.IsFalse(workshopCam.activeInHierarchy, "Imported workshop preview camera must be disabled");

            // Play area boundary colliders exist and keep the player inside the framed space and off the rack rear.
            var bounds = GameObject.Find("Phase07PlayBounds");
            Assert.IsNotNull(bounds, "Play bounds missing");
            Assert.AreEqual(5, bounds.GetComponentsInChildren<BoxCollider>().Length);
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(1.5f, 1f, -3f), Vector3.forward, out RaycastHit frontHit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) == false,
                "Invisible bounds must be on Ignore Raycast layer");
            Assert.IsTrue(Physics.Raycast(new Vector3(1.5f, 1f, -3f), Vector3.back, out RaycastHit frontHit2, 4f, ~0, QueryTriggerInteraction.Collide), "Wall in front of the camera must block the view");
            Assert.AreEqual("Bounds_Back", frontHit2.collider.name);
            Assert.IsTrue(Physics.Raycast(new Vector3(1.5f, 3f, -3f), Vector3.left, out RaycastHit leftHit, 8f, ~0, QueryTriggerInteraction.Collide));
            Assert.AreEqual("Bounds_Left", leftHit.collider.name);
            Assert.IsTrue(Physics.Raycast(new Vector3(-1.5f, 3f, -2.0f), Vector3.right, out RaycastHit rightHit, 8f, ~0, QueryTriggerInteraction.Collide));
            Assert.AreEqual("Bounds_Right", rightHit.collider.name);
            Assert.IsTrue(Physics.Raycast(new Vector3(1.5f, 1f, -3f), Vector3.right, out RaycastHit rackHit, 8f, ~0, QueryTriggerInteraction.Collide));
            Assert.AreEqual("Bounds_RackRear", rackHit.collider.name, "Rear of the storage rack must be blocked");

            // Floor under the play area
            Assert.IsTrue(Physics.Raycast(new Vector3(0.5f, 1.2f, -3.8f), Vector3.down, out RaycastHit floorHit, 4f), "Floor collider must exist beneath the start position");
            Assert.Greater(floorHit.point.y, -0.2f);
            Assert.IsNotNull(player);
            yield return null;
            yield return WaitReal(0.3f);
            Assert.Greater(player.transform.position.y, -0.2f, "Elf must not fall through the floor");
        }

        [UnityTest]
        public IEnumerator Animations_ElfAndCat_AllStatesExistAndPlayWithRealMotion()
        {
            var elfGo = GameObject.Find("Elf");
            Assert.IsNotNull(elfGo);
            var elfAnim = elfGo.GetComponent<Animator>();
            Assert.IsNotNull(elfAnim);
            Assert.IsNotNull(elfAnim.runtimeAnimatorController, "Elf animator controller missing");
            Assert.IsTrue(elfAnim.enabled);
            foreach (string stateName in new[] { "Idle", "Walking", "Wrapping", "Happy" })
            {
                var st = elfAnim.runtimeAnimatorController.animationClips;
                Assert.IsNotNull(st);
            }
            // Generic controller states and non-null motions, looping enabled.
            // Phase 08 fix: UnityEditor.Animations does not exist in player test builds;
            // the structural check runs in the Editor, a clip-name check covers players.
#if UNITY_EDITOR
            var elfController = elfAnim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            if (elfController != null)
            {
                var states = elfController.layers[0].stateMachine.states;
                foreach (string s in new[] { "Idle", "Walking", "Wrapping", "Happy" })
                {
                    var found = states.FirstOrDefault(x => x.state.name == s);
                    Assert.IsNotNull(found.state, "ElfAnimator state missing: " + s);
                    var clip = found.state.motion as AnimationClip;
                    Assert.IsNotNull(clip, "ElfAnimator motion missing for: " + s);
                    Assert.IsTrue(clip.isLooping, "Elf clip must loop: " + clip.name);
                }
            }
#else
            foreach (string s in new[] { "Idle", "Walking", "Wrapping", "Happy" })
                Assert.IsTrue(elfAnim.runtimeAnimatorController.animationClips.Any(c => c.name == s || c.name.Contains(s)),
                    "Elf clip missing in player build: " + s);
#endif
            foreach (var clip in elfAnim.runtimeAnimatorController.animationClips)
            {
                // Phase 15: Elf_Running is a dedicated 20-frame (0.667 s) run cycle; walk/idle/wrap/happy/reaction keep >= 1.2 s.
                Assert.IsTrue(clip.length > 0.6f, "Unexpectedly short elf clip: " + clip.name);
                Assert.IsFalse(string.IsNullOrEmpty(clip.name) || clip.name == "Scene", "Elf clip should keep its meaningful name: " + clip.name);
            }

            Transform spine = FindDeep(elfGo.transform, "Spine");
            Transform head = FindDeep(elfGo.transform, "Head");
            Assert.IsNotNull(spine, "Elf spine bone missing");
            Assert.IsNotNull(head, "Elf head bone missing");

            yield return WaitReal(0.35f);
            Assert.IsTrue(elfAnim.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "Elf should idle at rest, got " + CurrentClip(elfAnim));
            var idleBones = elfGo.GetComponentsInChildren<Transform>().Where(b => b.name == "Spine" || b.name == "Chest" || b.name == "Pelvis" || b.name == "Neck" || b.name == "Head").ToArray();
            Assert.Greater(idleBones.Length, 0, "Elf idle bones found");
            var idleState0 = idleBones.ToDictionary(b => b, b => new { pos = b.position, rot = b.rotation });
            yield return WaitReal(1.0f);
            float maxIdleMotion = idleBones.Max(b => { var s = idleState0[b]; return Mathf.Max(Quaternion.Angle(s.rot, b.rotation), Vector3.Magnitude(b.position - s.pos) * 50f); });
            Assert.Greater(maxIdleMotion, 0.02f, "Elf Idle must animate (not a T-pose / frozen rig), max bone motion was " + maxIdleMotion);

            var prefab = Resources.Load<GameObject>("ElfAnimated");
            Assert.IsNotNull(prefab, "ElfAnimated prefab must exist in Resources");
            var testElf = Object.Instantiate(prefab);
            var testAnim = testElf.GetComponentInChildren<Animator>();
            Assert.IsNotNull(testAnim, "Prefab animator must exist");
            Assert.IsNotNull(testAnim.runtimeAnimatorController, "Prefab animator controller must be assigned");
            var testPlayer = testElf.GetComponentInChildren<ElfPlayerController>();
            Assert.IsNotNull(testPlayer, "Prefab player controller must exist");
            testPlayer.InputEnabled = false;
            testPlayer.Move(new Vector2(0f, 1f));
            yield return null;
            yield return null;
            Assert.IsTrue(testAnim.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "Prefab elf must start in Idle");
            float elapsed = 0f;
            while (!testAnim.GetCurrentAnimatorStateInfo(0).IsName("Walking") && elapsed < 2f)
            {
                testPlayer.Move(new Vector2(0f, 1f));
                elapsed += Time.deltaTime;
                yield return null;
            }
            Assert.IsTrue(testAnim.GetCurrentAnimatorStateInfo(0).IsName("Walking"), "Prefab elf should enter Walking, got " + CurrentClip(testAnim));
            Object.Destroy(testElf);
            elfAnim.SetFloat("Speed", 0f);
            yield return WaitReal(0.4f);

            elfAnim.SetTrigger("Wrap");
            yield return WaitReal(0.15f);
            Assert.IsTrue(elfAnim.GetCurrentAnimatorStateInfo(0).IsName("Wrapping"), "Elf should enter Wrapping, got " + CurrentClip(elfAnim));
            yield return WaitReal(0.6f);
            var wrapInfo = elfAnim.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(wrapInfo.IsName("Wrapping"), "Elf should remain in Wrapping, got " + CurrentClip(elfAnim));
            Assert.Greater(wrapInfo.normalizedTime, 0.05f, "Wrap animation must play (normalizedTime=" + wrapInfo.normalizedTime + ")");
            var wrapClip = elfAnim.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == "Elf_Wrapping");
            Assert.IsNotNull(wrapClip, "Elf_Wrapping clip must exist");
            Assert.Greater(wrapClip.length, 1.0f, "Wrap clip must have duration");

            elfAnim.SetTrigger("Happy");
            yield return WaitReal(0.15f);
            Assert.IsTrue(elfAnim.GetCurrentAnimatorStateInfo(0).IsName("Happy"), "Elf should enter Happy, got " + CurrentClip(elfAnim));
            yield return WaitReal(0.6f);
            var happyInfo = elfAnim.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(happyInfo.IsName("Happy"), "Elf should remain in Happy, got " + CurrentClip(elfAnim));
            Assert.Greater(happyInfo.normalizedTime, 0.05f, "Happy reaction animation must play (normalizedTime=" + happyInfo.normalizedTime + ")");
            var happyClip = elfAnim.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == "Elf_Happy_Reaction");
            Assert.IsNotNull(happyClip, "Elf_Happy_Reaction clip must exist");
            Assert.Greater(happyClip.length, 1.0f, "Happy clip must have duration");

            // --------------------------------------------------------------- cat
            Assert.IsNotNull(cat, "CatCompanion missing");
            Assert.IsTrue(cat.gameObject.activeInHierarchy, "CatCompanion object must be active so it can reveal the cat");
            Assert.IsNotNull(cat.catRoot, "CatCompanion.catRoot must be wired");
            Assert.IsNotNull(cat.animator, "CatCompanion.animator must be wired");
            Assert.IsNotNull(cat.animator.runtimeAnimatorController, "Cat animator controller missing");
            Assert.IsFalse(cat.IsVisible, "Cat should start hidden until a cat gift appears");

#if UNITY_EDITOR
            var catController = cat.animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            Assert.IsNotNull(catController, "CatAnimator controller must be an AnimatorController");
            var catStates = catController.layers[0].stateMachine.states;
            foreach (string s in new[] { "Idle_Angry", "Cat_Walking", "Alert", "Angry_Reaction" })
            {
                var found = catStates.FirstOrDefault(x => x.state.name == s);
                Assert.IsNotNull(found.state, "CatAnimator state missing: " + s);
                var clip = found.state.motion as AnimationClip;
                Assert.IsNotNull(clip, "CatAnimator motion missing for: " + s);
                Assert.IsTrue(clip.isLooping, "Cat clip must loop: " + clip.name);
                Assert.AreNotEqual("Scene", clip.name, "Cat clip must keep its meaningful name");
            }
#else
            foreach (string s in new[] { "Idle_Angry", "Cat_Walking", "Alert", "Angry_Reaction" })
                Assert.IsTrue(cat.animator.runtimeAnimatorController.animationClips.Any(c => c.name == s || c.name.Contains(s)),
                    "Cat clip missing in player build: " + s);
#endif
            foreach (var clip in cat.animator.runtimeAnimatorController.animationClips)
                // Phase 15: planted gait clips are 28 frames (0.933 s walk) and 16 frames (0.533 s run) at 30 fps;
                // the idle/alert/reaction/curious clips keep their authored 1.4 s+ lengths.
                Assert.Greater(clip.length, 0.5f, "Unexpectedly short cat clip: " + clip.name);
            cat.Show();
            yield return null;
            yield return WaitReal(0.2f);
            Assert.IsTrue(cat.IsVisible, "Cat becomes visible on Show()");
            Assert.AreEqual("Cat_Walking", cat.LastPlayedState, "Cat reveals with Walking animation");
            Assert.IsTrue(cat.animator.GetCurrentAnimatorStateInfo(0).IsName("Cat_Walking"), "Animator state should be Cat_Walking, got " + CurrentClip(cat.animator));
            Transform catSpine = FindDeep(cat.catRoot.transform, "Spine");
            Assert.IsNotNull(catSpine, "Cat spine bone missing");
            yield return WaitReal(0.6f);
            var catInfo = cat.animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(catInfo.IsName("Cat_Walking"), "Animator state should remain Cat_Walking, got " + CurrentClip(cat.animator));
            Assert.Greater(catInfo.normalizedTime, 0.05f, "Cat Walking animation must play (normalizedTime=" + catInfo.normalizedTime + ")");

            yield return WaitReal(1.0f);
            Assert.AreEqual("Idle_Angry", cat.LastPlayedState, "Cat settles into Idle_Angry after walking");
            yield return WaitReal(0.6f);
            var catIdleInfo = cat.animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(catIdleInfo.IsName("Idle_Angry"), "Cat should remain in Idle_Angry, got " + CurrentClip(cat.animator));
            Assert.Greater(catIdleInfo.normalizedTime, 0.05f, "Cat Idle_Angry animation must play (normalizedTime=" + catIdleInfo.normalizedTime + ")");

            // Phase 10 mapping: calming a cat is the Angry_Reaction (auto-returns to Idle_Angry).
            cat.ReactToCalming(1);
            yield return null;
            yield return WaitReal(0.1f);
            Assert.AreEqual("Angry_Reaction", cat.LastPlayedState);
            Assert.IsTrue(cat.animator.GetCurrentAnimatorStateInfo(0).IsName("Angry_Reaction"), "Cat Angry_Reaction state playback, got " + CurrentClip(cat.animator));
            cat.SetCalm();
            yield return null;
            Assert.AreEqual("Alert", cat.LastPlayedState);
            cat.Escape();
            yield return null;
            yield return WaitReal(0.1f);
            Assert.AreEqual("Angry_Reaction", cat.LastPlayedState);
            Assert.IsTrue(cat.animator.GetCurrentAnimatorStateInfo(0).IsName("Angry_Reaction"), "Cat Angry_Reaction state playback, got " + CurrentClip(cat.animator));
            cat.Hide();
            yield return null;
            Assert.IsFalse(cat.IsVisible, "Cat hides after Hide()");
        }

        [UnityTest]
        public IEnumerator WorkshopVisuals_MaterialsLightingAndPostProcessingArePolished()
        {
            // --- no missing scripts anywhere in the loaded scene
            foreach (var root in gameScene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    foreach (var c in t.GetComponents<Component>())
                        Assert.IsNotNull(c, "Missing script/component on " + t.name);
                }
            }

            // --- lighting: only the designed rig is active, no blown-out intensities
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.LessOrEqual(lights.Length, 4, "Too many active realtime lights: " + lights.Length);
            foreach (var l in lights)
            {
                Assert.LessOrEqual(l.intensity, 4.0f, $"Light too intense: {l.name} = {l.intensity}");
                Assert.Greater(l.intensity, 0.2f, $"Light too dim: {l.name} = {l.intensity}");
            }
            var key = lights.FirstOrDefault(l => l.type == LightType.Directional);
            Assert.IsNotNull(key, "Key directional light missing");
            Assert.AreEqual(LightShadows.Soft, key.shadows, "Key light should cast soft shadows");
            Assert.IsTrue(lights.Any(l => l.type == LightType.Point && l.name == "InteriorLight_A"));
            Assert.IsTrue(lights.Any(l => l.type == LightType.Point && l.name == "InteriorLight_B"));
            foreach (string disabled in new[] { "Sun_Main", "Accent_Light", "Fill_Light" })
            {
                var go = FindDeepTransform(gameScene, disabled);
                if (go != null) Assert.IsFalse(go.gameObject.activeInHierarchy, "Imported overbright light must be disabled: " + disabled);
                var l = go != null ? go.GetComponent<Light>() : null;
                if (l != null) Assert.IsFalse(l.enabled && l.gameObject.activeInHierarchy);
            }
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode, "Ambient should be a controlled trilight rig");
            Assert.IsFalse(RenderSettings.fog);

            // --- post-processing
            var pp = Object.FindAnyObjectByType<Phase07PostProcessing>();
            Assert.IsNotNull(pp, "Phase07PostProcessing missing");
            yield return null; // Awake has built the runtime profile
            Assert.IsNotNull(pp.RuntimeProfile, "Runtime post-processing profile should be built at runtime");
            Assert.IsTrue(pp.volume != null && pp.volume.isGlobal && pp.volume.weight > 0.99f, "Global volume enabled");
            string desc = pp.Describe();
            Assert.IsTrue(desc.Contains("ACES"), desc);
            var camData = Camera.main.GetComponent<UniversalAdditionalCameraData>();
            Assert.IsTrue(camData.renderPostProcessing, "Camera post-processing enabled");
            Assert.AreNotEqual(AntialiasingMode.None, camData.antialiasing, "Camera anti-aliasing enabled");
            Assert.AreEqual(1f, Time.timeScale);

            // --- materials: restored Meshy textures, no washed-out lost material_* defaults
            var elfRenderer = GameObject.Find("Elf/Mesh_0").GetComponent<Renderer>();
            Assert.AreEqual("Phase07_Elf", elfRenderer.sharedMaterial.name);
            Assert.IsNotNull(elfRenderer.sharedMaterial.GetTexture("_BaseMap"), "Elf must use its restored base-colour texture");
            // Phase 08 D8 fix: the stray workshop-FBX cat preview is disabled; the visible cat is
            // the animated CatCompanion/CatModel and must carry the restored Meshy cat material.
            var strayCat = GameObject.Find("ChristmasWorkshop/Mesh_0.001");
            Assert.IsTrue(strayCat == null || !strayCat.activeInHierarchy, "Stray workshop FBX cat preview must be disabled (D8)");
            var catRenderer = cat != null && cat.catRoot != null ? cat.catRoot.GetComponentInChildren<Renderer>(true) : null;
            Assert.IsNotNull(catRenderer, "CatCompanion cat renderer missing");
            Assert.AreEqual("Phase07_Cat", catRenderer.sharedMaterial.name);
            Assert.IsNotNull(catRenderer.sharedMaterial.GetTexture("_BaseMap"), "Cat must use its restored base-colour texture");

            bool cactusTexture = false, wrappingTexture = false, giftTexture = false;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, "Null material on " + r.name);
                    Assert.IsFalse(m.name.StartsWith("material_", System.StringComparison.OrdinalIgnoreCase), "Lost default material still in use: " + m.name + " on " + r.name);
                    Assert.IsTrue(m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline"), "Non-URP shader in use: " + (m.shader != null ? m.shader.name : "null") + " on " + m.name);
                    if (m.name == "Phase07_Cactus_Mat1" && m.GetTexture("_BaseMap") != null) cactusTexture = true;
                    if (m.name == "Phase07_WrappingMachine_Mat1" && m.GetTexture("_BaseMap") != null) wrappingTexture = true;
                    if (m.name == "Phase07_Gift_Mat1" && m.GetTexture("_BaseMap") != null) giftTexture = true;
                }
            }
            Assert.IsTrue(cactusTexture, "Cactus texture restored");
            Assert.IsTrue(wrappingTexture, "Wrapping machine texture restored");
            Assert.IsTrue(giftTexture, "Gift box texture restored");

            // Rich festive colours instead of near-white default grey
            var red = GameObject.Find("ChristmasWorkshop/GiftBox_Table_2").GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual("Phase07_Mat_Red", red.name);
            Color rc = red.GetColor("_BaseColor");
            Assert.Less(rc.g, 0.2f, "Christmas red should be saturated, not pastel: " + rc);
            var green = GameObject.Find("ChristmasWorkshop/GiftBox_Table_1").GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual("Phase07_Mat_Green", green.name);
            Assert.Less(green.GetColor("_BaseColor").r, 0.2f, "Christmas green should be saturated");
            var fairy = GameObject.Find("ChristmasWorkshop/FairyLight_0").GetComponent<Renderer>().sharedMaterial;
            Assert.IsTrue(fairy.IsKeywordEnabled("_EMISSION"), "Fairy lights should glow via emission");
            var star = GameObject.Find("ChristmasWorkshop/TreeTopper").GetComponent<Renderer>().sharedMaterial;
            Assert.IsTrue(star.IsKeywordEnabled("_EMISSION"), "Star topper should glow via emission");

            // Floor and ceiling cover the whole 12x12 m room (Phase 06 floor mesh only covered half the room)
            var floor = GameObject.Find("ChristmasWorkshop/Floor").GetComponent<Renderer>();
            Assert.GreaterOrEqual(floor.bounds.size.x, 11.9f, "Floor visual must cover the room");
            Assert.GreaterOrEqual(floor.bounds.size.z, 11.9f, "Floor visual must cover the room");
            var ceiling = GameObject.Find("ChristmasWorkshop/Ceiling").GetComponent<Renderer>();
            Assert.GreaterOrEqual(ceiling.bounds.size.x, 11.9f);
        }

        // ------------------------------------------------------------- helpers
        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        private static Transform FindDeepTransform(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var r = FindDeep(root.transform, name);
                if (r != null) return r;
            }
            return null;
        }

        private static string CurrentClip(Animator a)
        {
            var infos = a.GetCurrentAnimatorClipInfo(0);
            return infos.Length > 0 && infos[0].clip != null ? infos[0].clip.name : "(none)";
        }
    }
}
