using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SomeoneSanta.Phase07
{
    public enum GameScreen
    {
        None,
        MainMenu,
        Hud,
        Pause,
        Victory,
        GameOver,
        Instructions,
        Settings
    }

    /// <summary>
    /// Phase 07 professional UGUI front-end. Builds the complete Christmas-themed UI at
    /// runtime (Canvas 1920x1080 reference, scaling with screen size) and binds it to the
    /// Phase 06 state machine without changing gameplay rules.
    /// Screens: Main Menu, HUD, Pause, Victory, Game Over, Instructions, Settings.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public GameDirector director;
        public GameStateManager gameState;
        public GameAudio audioManager;

        // ------------------------------------------------------------ palette
        private static readonly Color Cream = Hex("#FFF2D8");
        private static readonly Color Gold = Hex("#F4C95D");
        private static readonly Color BrightGold = Hex("#FFD466");
        private static readonly Color Muted = Hex("#E6D6BC");
        private static readonly Color Ink = Hex("#2A1608");
        private static readonly Color Good = Hex("#9BE8A8");
        private static readonly Color Bad = Hex("#FF9F8F");
        private static readonly Color PanelNavy = new Color(0.050f, 0.065f, 0.095f, 0.90f);
        private static readonly Color PanelWarm = new Color(0.120f, 0.050f, 0.070f, 0.94f);
        private static readonly Color PanelSoft = new Color(1f, 1f, 1f, 0.10f);
        private static readonly Color ButtonGold = new Color(1.00f, 0.80f, 0.36f, 1f);
        private static readonly Color ButtonGreen = new Color(0.22f, 0.55f, 0.36f, 1f);
        private static readonly Color ButtonRed = new Color(0.74f, 0.18f, 0.21f, 1f);
        private static readonly Color ButtonDark = new Color(0.16f, 0.32f, 0.27f, 1f);

        // ------------------------------------------------------------- assets
        private Font titleFont;
        private Font headingFont;
        private Font bodyFont;
        private Font bodyBoldFont;
        private readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

        // --------------------------------------------------------------- canvas
        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform canvasRect;

        // -------------------------------------------------------------- screens
        private GameObject mainMenuScreen;
        private GameObject hudScreen;
        private GameObject pauseScreen;
        private GameObject victoryScreen;
        private GameObject gameOverScreen;
        private GameObject instructionsScreen;
        private GameObject settingsScreen;
        private CanvasGroup hudCanvasGroup;
        private GameScreen overlay = GameScreen.None;

        // ------------------------------------------------------------- bindings
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Text> texts = new Dictionary<string, Text>();

        // HUD dynamic widgets
        private Text scoreValueText;
        private Text targetText;
        private Text timerValueText;
        private Text levelText;
        private Text giftsValueText;
        private Text progressText;
        private RectTransform progressFill;
        private Text giftNameText;
        private Text giftInstructionText;
        private RectTransform primaryPromptRow;
        private RectTransform wrapPromptRow;
        private Text primaryPromptKeyText;
        private Text primaryPromptLabelText;
        private Text wrapPromptKeyText;
        private Text wrapPromptLabelText;
        private GameObject feedbackPanel;
        private readonly Text[] feedbackLines = new Text[3];
        private string feedbackSignature = "";
        private string lastPromptDisplayed = "";

        // End screens
        private Text victoryScoreText;
        private Text victoryStatsText;
        private Text gameOverScoreText;
        private Text gameOverStatsText;

        // Settings
        private Slider musicSlider;
        private Slider sfxSlider;
        private Toggle muteToggle;
        private Text musicValueText;
        private Text sfxValueText;
        private Text muteStatusText;
        private bool syncingSettings;
        private Text instructionsGoalText;

        // --------------------------------------------------------------- state
        public GameScreen Overlay => overlay;
        public bool IsBuilt => canvas != null;
        public string TitleText => texts.TryGetValue("MenuTitle", out var t) ? t.text : "";
        public string CurrentGiftInstruction => giftInstructionText != null ? giftInstructionText.text : "";
        public string CurrentFeedbackText => feedbackLines[0] != null ? feedbackLines[0].text : "";
        public string LastPromptDisplayed => lastPromptDisplayed;
        public string ScoreTextDisplayed => scoreValueText != null ? scoreValueText.text : "";
        public string TimerTextDisplayed => timerValueText != null ? timerValueText.text : "";
        public string GiftsTextDisplayed => giftsValueText != null ? giftsValueText.text : "";
        public string LevelTextDisplayed => levelText != null ? levelText.text : "";
        public string VictoryScoreDisplayed => victoryScoreText != null ? victoryScoreText.text : "";
        public string GameOverScoreDisplayed => gameOverScoreText != null ? gameOverScoreText.text : "";
        public string GoalTextDisplayed => instructionsGoalText != null ? instructionsGoalText.text : "";

        public GameScreen CurrentScreen
        {
            get
            {
                GameState s = gameState != null ? gameState.State : GameState.MainMenu;
                if (s == GameState.MainMenu)
                {
                    if (overlay == GameScreen.Instructions) return GameScreen.Instructions;
                    if (overlay == GameScreen.Settings) return GameScreen.Settings;
                    return GameScreen.MainMenu;
                }
                switch (s)
                {
                    case GameState.Paused: return GameScreen.Pause;
                    case GameState.Victory: return GameScreen.Victory;
                    case GameState.GameOver: return GameScreen.GameOver;
                    default: return GameScreen.Hud;
                }
            }
        }

        // ================================================================ lifecycle
        private void Awake()
        {
            ResolveRefs();
            LoadAssets();
            BuildCanvas();
            BuildAllScreens();
        }

        private void Start()
        {
            ResolveRefs();
            Bind();
            SyncSettingsUi();
            RefreshForState(gameState != null ? gameState.State : GameState.MainMenu, true);
        }

        private void OnDestroy()
        {
            if (gameState != null) gameState.StateChanged -= OnStateChanged;
            if (audioManager != null) audioManager.SettingsChanged -= SyncSettingsUi;
        }

        private void ResolveRefs()
        {
            if (director == null) director = FindAnyObjectByType<GameDirector>();
            if (gameState == null && director != null) gameState = director.gameState;
            if (gameState == null) gameState = FindAnyObjectByType<GameStateManager>();
            if (audioManager == null) audioManager = GameAudio.Instance;
            if (audioManager == null) audioManager = FindAnyObjectByType<GameAudio>();
        }

        private void Bind()
        {
            if (gameState != null) gameState.StateChanged += OnStateChanged;
            if (audioManager != null) audioManager.SettingsChanged += SyncSettingsUi;

            // Initial button selection for keyboard navigation.
            RefreshForState(gameState != null ? gameState.State : GameState.MainMenu, true);
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            overlay = GameScreen.None;
            RefreshForState(next, false);
        }

        public void RefreshForState(GameState state, bool initial)
        {
            if (canvas == null) return;
            bool menu = state == GameState.MainMenu;
            bool paused = state == GameState.Paused;
            bool victory = state == GameState.Victory;
            bool gameOver = state == GameState.GameOver;
            bool hud = state == GameState.Playing || paused || state == GameState.Ready;

            bool overlayOpen = menu && (overlay == GameScreen.Instructions || overlay == GameScreen.Settings);
            if (!menu) overlay = GameScreen.None;

            mainMenuScreen.SetActive(menu && !overlayOpen);
            instructionsScreen.SetActive(menu && overlay == GameScreen.Instructions);
            settingsScreen.SetActive(menu && overlay == GameScreen.Settings);
            hudScreen.SetActive(hud);
            pauseScreen.SetActive(paused);
            victoryScreen.SetActive(victory);
            gameOverScreen.SetActive(gameOver);

            if (hudCanvasGroup != null) hudCanvasGroup.alpha = paused ? 0.22f : 1f;
            if (paused) SyncSettingsUi();

            RefreshEndScreens(state);
            RefreshInstructionsGoal();
            UpdateHud(force: true);

            if (overlayOpen)
            {
                if (overlay == GameScreen.Instructions) Select(GetButton("InstructionsBack"));
                else Select(GetButton("SettingsBack"));
            }
            else if (menu) Select(GetButton("Play"));
            else if (paused) Select(GetButton("PauseResume"));
            else if (victory) Select(GetButton("VictoryPlayAgain"));
            else if (gameOver) Select(GetButton("GameOverRetry"));
        }

        private void Update()
        {
            if (canvas == null) return;

            // Escape closes the menu overlays (Playing/Paused Esc is handled by GameDirector).
            if (overlay != GameScreen.None && gameState != null && gameState.State == GameState.MainMenu && InputCompat.PausePressed())
            {
                CloseOverlay();
                return;
            }

            // Enter starts the game from the main menu when no overlay is open.
            if (overlay == GameScreen.None && gameState != null && gameState.State == GameState.MainMenu && Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                OnPlayClicked();
                return;
            }

            if (hudScreen != null && hudScreen.activeInHierarchy)
                UpdateHud(force: false);
        }

        // ============================================================ navigation
        private void Click()
        {
            if (audioManager == null) audioManager = GameAudio.Instance;
            audioManager?.PlayUiClick();
        }

        public void OnPlayClicked()
        {
            Click();
            if (gameState == null) return;
            if (gameState.State == GameState.MainMenu || gameState.State == GameState.Ready)
                gameState.StartGame();
            else
                RestartRound();
        }

        public void OnInstructionsClicked()
        {
            Click();
            OpenOverlay(GameScreen.Instructions);
        }

        public void OnSettingsClicked()
        {
            Click();
            SyncSettingsUi();
            OpenOverlay(GameScreen.Settings);
        }

        public void OnExitClicked()
        {
            Click();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OnPauseClicked()
        {
            Click();
            gameState?.Pause();
        }

        public void OnResumeClicked()
        {
            Click();
            gameState?.Resume();
        }

        public void OnRestartClicked()
        {
            Click();
            RestartRound();
        }

        public void OnMainMenuClicked()
        {
            Click();
            overlay = GameScreen.None;
            if (gameState != null && gameState.State != GameState.MainMenu)
                gameState.SetState(GameState.MainMenu);
            else
                RefreshForState(GameState.MainMenu, false);
        }

        public void OnBackClicked()
        {
            Click();
            CloseOverlay();
        }

        public void OnTestSoundClicked()
        {
            if (audioManager == null) audioManager = GameAudio.Instance;
            if (audioManager != null)
            {
                audioManager.PlayUiClick();
                audioManager.PlaySfx(GameSfx.WrapSuccess, 1f);
            }
        }

        public void RestartRound()
        {
            if (gameState == null) return;
            overlay = GameScreen.None;
            if (gameState.State == GameState.Paused || gameState.State == GameState.Victory || gameState.State == GameState.GameOver || gameState.State == GameState.Playing)
                gameState.Restart();
            gameState.StartGame();
        }

        private void OpenOverlay(GameScreen screen)
        {
            overlay = screen;
            RefreshForState(GameState.MainMenu, false);
        }

        private void CloseOverlay()
        {
            overlay = GameScreen.None;
            RefreshForState(gameState != null ? gameState.State : GameState.MainMenu, false);
        }

        private void Select(Selectable selectable)
        {
            if (selectable == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }

        // ============================================================== HUD data
        private void RefreshEndScreens(GameState state)
        {
            if (director == null) return;
            int total = director.score != null ? director.score.TotalScore : 0;
            int wrapped = director.score != null ? director.score.SuccessCount : 0;
            float remaining = director.timer != null ? Mathf.Max(0f, director.timer.Remaining) : 0f;
            string stats = $"Gifts wrapped: {wrapped}   •   Time left: {FormatTime(remaining)}";
            if (victoryScoreText != null) victoryScoreText.text = FormatScore(total);
            if (victoryStatsText != null) victoryStatsText.text = stats;
            if (gameOverScoreText != null) gameOverScoreText.text = FormatScore(total);
            if (gameOverStatsText != null) gameOverStatsText.text = stats;
        }

        private void UpdateHud(bool force)
        {
            if (director == null) return;

            int total = director.score != null ? director.score.TotalScore : 0;
            int wrapped = director.score != null ? director.score.SuccessCount : 0;
            float target = Mathf.Max(1f, director.victoryScore);
            float remaining = director.timer != null ? Mathf.Max(0f, director.timer.Remaining) : 0f;

            if (scoreValueText != null) scoreValueText.text = FormatScore(total);
            if (targetText != null) targetText.text = "Target: " + FormatScore(Mathf.RoundToInt(target));
            if (timerValueText != null)
            {
                timerValueText.text = FormatTime(remaining);
                timerValueText.color = remaining <= 15f && gameState != null && gameState.State == GameState.Playing ? Bad : Cream;
            }

            string levelName = null;
            if (director.difficulty != null)
            {
                var current = director.difficulty.Current;
                if (current != null) levelName = current.name;
                else if (director.difficulty.Levels != null && director.difficulty.Levels.Length > 0) levelName = director.difficulty.Levels[0].name;
            }
            if (levelText != null)
                levelText.text = string.IsNullOrEmpty(levelName) ? "LEVEL 1" : levelName.ToUpperInvariant().Replace(" - ", "  •  ");

            if (giftsValueText != null) giftsValueText.text = wrapped.ToString();
            if (progressText != null) progressText.text = FormatScore(total) + " / " + FormatScore(Mathf.RoundToInt(target));
            if (progressFill != null)
            {
                float fill = Mathf.Clamp01(total / target);
                progressFill.anchorMax = new Vector2(Mathf.Max(0.02f, fill), 1f);
            }

            UpdateCurrentGiftPanel();
            UpdateFeedbackPanel();
        }

        private void UpdateCurrentGiftPanel()
        {
            IInteractable current = director != null && director.playerInteraction != null ? director.playerInteraction.Current : null;
            GiftInteractable gift = current as GiftInteractable;

            string giftName;
            string instruction;
            string primary = null;
            string wrap = null;

            if (gift == null)
            {
                giftName = "No gift in reach";
                instruction = "Walk up to a gift on the belt. Special gifts need preparation before wrapping.";
            }
            else
            {
                SpecialGiftHandler handler = gift.handler;
                if (handler == null)
                {
                    giftName = "Plain Gift";
                    instruction = "A normal present — press F at the wrapping station to wrap it.";
                }
                else if (handler is CactusHandler)
                {
                    giftName = "Christmas Cactus";
                    instruction = handler.IsReady
                        ? "Padded and safe — press F to wrap it."
                        : "Spiky cactus! Press E to apply protective padding before wrapping.";
                }
                else if (handler is TrumpetHandler)
                {
                    giftName = "Golden Trumpet";
                    instruction = handler.IsReady
                        ? "Fitted in its long box — press F to wrap it."
                        : "Too long for the normal box! Press E to apply the long gift box.";
                }
                else if (handler is CatHandler cat)
                {
                    giftName = "Angry Christmas Cat";
                    instruction = handler.IsReady
                        ? "Calm and cozy — press F to wrap it."
                        : $"Angry cat! Press E to calm it ({cat.CalmHits}/{cat.calmHitsRequired}), then F to wrap.";
                }
                else if (handler is PuppyHandler puppy)
                {
                    giftName = "Wiggly Puppy";
                    instruction = handler.IsReady
                        ? "Settled and still — press F to wrap it."
                        : $"Wiggly puppy! Press E quickly {puppy.calmHitsRequired}× in a row to settle it ({puppy.Hits}/{puppy.calmHitsRequired}), then F.";
                }
                else if (handler is BallHandler ball)
                {
                    giftName = "Bouncing Ball";
                    instruction = handler.IsReady
                        ? "Steady on the belt — press F to wrap it."
                        : $"Bouncing ball! Press E when it is low to catch it ({ball.Catches}/{ball.catchesRequired}), then F.";
                }
                else if (handler is SnowmanHandler sm)
                {
                    giftName = "Melting Snowman";
                    instruction = "Melting snowman! Press F to wrap it FAST — wrap it early for the quick bonus (+250).";
                }
                else
                {
                    giftName = handler.GiftName;
                    instruction = "Prepare the gift with E, then wrap it with F.";
                }
                primary = gift.PrimaryPrompt;
                wrap = gift.WrapPrompt;
            }

            if (giftNameText != null) giftNameText.text = giftName;
            if (giftInstructionText != null) giftInstructionText.text = instruction;

            SplitPrompt(primary, out string pKey, out string pLabel);
            SplitPrompt(wrap, out string wKey, out string wLabel);

            bool hasPrimary = !string.IsNullOrEmpty(pLabel);
            bool hasWrap = !string.IsNullOrEmpty(wLabel);
            ApplyPromptRow(primaryPromptRow, primaryPromptKeyText, primaryPromptLabelText, hasPrimary, pKey, pLabel);
            ApplyPromptRow(wrapPromptRow, wrapPromptKeyText, wrapPromptLabelText, hasWrap, wKey, wLabel);

            // When there is no primary prompt, move the wrap row up so the card stays compact.
            // Phase 15 fix: the rows live in the bottom-left HUD root (pivot bottom-left), so the
            // wrap row must stay inside the GiftCard (y 24..250): below the primary row (66) when both
            // are shown, or in the primary row's slot (66) when it is the only prompt.
            if (primaryPromptRow != null && wrapPromptRow != null)
                wrapPromptRow.anchoredPosition = new Vector2(44f, hasPrimary ? 28f : 66f);

            lastPromptDisplayed = (hasPrimary ? pKey + ": " + pLabel + " | " : "") + (hasWrap ? wKey + ": " + wLabel : "");
        }

        private void ApplyPromptRow(RectTransform row, Text keyText, Text labelText, bool active, string key, string label)
        {
            if (row == null) return;
            row.gameObject.SetActive(active);
            if (!active) return;
            if (keyText != null) keyText.text = key;
            if (labelText != null) labelText.text = label;
        }

        /// <summary>Splits prompts like "E: Apply protective padding" into a keycap key and a label, so the HUD never shows "E: E: ...".</summary>
        public static void SplitPrompt(string prompt, out string key, out string label)
        {
            key = "";
            label = "";
            if (string.IsNullOrEmpty(prompt)) return;
            int idx = prompt.IndexOf(": ", StringComparison.Ordinal);
            if (idx >= 1 && idx <= 3)
            {
                string prefix = prompt.Substring(0, idx).Trim();
                if (prefix.Length <= 3 && !prefix.Contains(" "))
                {
                    key = prefix;
                    label = prompt.Substring(idx + 2).Trim();
                    return;
                }
            }
            key = "!";
            label = prompt.Trim();
        }

        private void UpdateFeedbackPanel()
        {
            if (feedbackPanel == null) return;
            var messages = director != null && director.feedback != null ? director.feedback.Messages : null;
            if (messages == null || messages.Count == 0)
            {
                if (feedbackSignature != "")
                {
                    feedbackSignature = "";
                    feedbackPanel.SetActive(false);
                    for (int i = 0; i < feedbackLines.Length; i++) feedbackLines[i].text = "";
                }
                return;
            }

            int n = Mathf.Min(3, messages.Count);
            var sb = new StringBuilder();
            for (int i = 0; i < n; i++)
            {
                string text = messages[messages.Count - 1 - i].text; // newest first
                sb.Append(n).Append('|').Append(text).Append('\n');
            }
            string sig = sb.ToString();
            if (sig == feedbackSignature) return;
            feedbackSignature = sig;

            feedbackPanel.SetActive(true);
            for (int i = 0; i < feedbackLines.Length; i++)
            {
                if (i < n)
                {
                    string text = messages[messages.Count - 1 - i].text;
                    feedbackLines[i].text = text;
                    feedbackLines[i].color = ClassifyFeedback(text);
                    feedbackLines[i].gameObject.SetActive(true);
                }
                else
                {
                    feedbackLines[i].text = "";
                    feedbackLines[i].gameObject.SetActive(false);
                }
            }
        }

        private static Color ClassifyFeedback(string text)
        {
            if (string.IsNullOrEmpty(text)) return Cream;
            string t = text.ToLowerInvariant();
            bool bad = t.Contains("-50") || t.Contains("-100") || t.Contains("-150") || t.Contains("ouch") || t.Contains("escaped")
                       || t.Contains("ruined") || t.Contains("missed") || t.Contains("does not fit") || t.Contains("game over") || t.Contains("time is up");
            if (bad) return Bad;
            bool good = t.Contains("padding applied") || t.Contains("long box applied") || t.Contains("wrapped") || t.Contains("calm")
                        || t.Contains("round started") || t.Contains("wrapping started") || t.Contains("victory") || text.StartsWith("+");
            if (good) return Good;
            return Cream;
        }

        private static string FormatScore(int score) => score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        // ============================================================= settings
        private void SyncSettingsUi()
        {
            if (audioManager == null) audioManager = GameAudio.Instance;
            if (audioManager == null) return;
            syncingSettings = true;
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(audioManager.MusicVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(audioManager.SfxVolume);
            if (muteToggle != null) muteToggle.SetIsOnWithoutNotify(audioManager.Muted);
            syncingSettings = false;
            UpdateSettingsLabels();
        }

        private void UpdateSettingsLabels()
        {
            if (audioManager == null) return;
            if (musicValueText != null) musicValueText.text = Mathf.RoundToInt(audioManager.MusicVolume * 100f) + "%";
            if (sfxValueText != null) sfxValueText.text = Mathf.RoundToInt(audioManager.SfxVolume * 100f) + "%";
            if (muteStatusText != null) muteStatusText.text = audioManager.Muted ? "ON" : "OFF";
        }

        private void OnMusicSliderChanged(float value)
        {
            if (syncingSettings) return;
            if (audioManager == null) audioManager = GameAudio.Instance;
            if (audioManager == null) return;
            audioManager.SetMusicVolume(value);
            UpdateSettingsLabels();
        }

        private void OnSfxSliderChanged(float value)
        {
            if (syncingSettings) return;
            if (audioManager == null) audioManager = GameAudio.Instance;
            if (audioManager == null) return;
            audioManager.SetSfxVolume(value);
            UpdateSettingsLabels();
        }

        private void OnMuteToggleChanged(bool value)
        {
            if (syncingSettings) return;
            if (audioManager == null) audioManager = GameAudio.Instance;
            if (audioManager == null) return;
            audioManager.SetMuted(value);
            UpdateSettingsLabels();
            audioManager.PlayUiClick();
        }

        // ============================================================== building
        private void LoadAssets()
        {
            titleFont = LoadFont("Fonts/BerkshireSwash-Regular");
            headingFont = LoadFont("Fonts/Boogaloo-Regular");
            bodyFont = LoadFont("Fonts/Overlock-Regular");
            bodyBoldFont = LoadFont("Fonts/Overlock-Bold");
            if (titleFont == null || headingFont == null || bodyFont == null || bodyBoldFont == null)
                Debug.LogWarning("[GameUI] One or more custom fonts failed to load; falling back to the built-in font.");
        }

        private static Font LoadFont(string resourcePath)
        {
            Font f = Resources.Load<Font>(resourcePath);
            if (f == null)
            {
                f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return f;
        }

        private Sprite GetSprite(string name, int border = 0)
        {
            string key = name + "#" + border;
            if (spriteCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Texture2D tex = Resources.Load<Texture2D>("UI/" + name);
            if (tex == null)
            {
                Debug.LogWarning("[GameUI] Missing UI sprite: " + name);
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = name;
            spriteCache[key] = sprite;
            return sprite;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        private void BuildCanvas()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("Phase07EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
                var module = es.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }

            var canvasGo = new GameObject("Phase07Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvas.pixelPerfect = false;
            scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasRect = (RectTransform)canvasGo.transform;
        }

        private void BuildAllScreens()
        {
            mainMenuScreen = NewStretch("MainMenu", canvasRect).gameObject;
            hudScreen = NewStretch("Hud", canvasRect).gameObject;
            pauseScreen = NewStretch("Pause", canvasRect).gameObject;
            victoryScreen = NewStretch("Victory", canvasRect).gameObject;
            gameOverScreen = NewStretch("GameOver", canvasRect).gameObject;
            instructionsScreen = NewStretch("Instructions", canvasRect).gameObject;
            settingsScreen = NewStretch("Settings", canvasRect).gameObject;

            BuildMainMenu();
            BuildHud();
            BuildPause();
            BuildVictory();
            BuildGameOver();
            BuildInstructions();
            BuildSettings();

            // Only the main menu starts active; Start()/RefreshForState resolves the real state.
            pauseScreen.SetActive(false);
            victoryScreen.SetActive(false);
            gameOverScreen.SetActive(false);
            instructionsScreen.SetActive(false);
            settingsScreen.SetActive(false);
            hudScreen.SetActive(false);
            mainMenuScreen.SetActive(true);
        }

        // ----------------------------------------------------------- primitives
        private RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
            return rt;
        }

        private RectTransform NewStretch(string name, Transform parent, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        private Image NewImage(string name, Transform parent, string spriteName, Color color, bool sliced, bool raycastTarget, RectTransform rect)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rect.anchorMin;
            rt.anchorMax = rect.anchorMax;
            rt.pivot = rect.pivot;
            rt.anchoredPosition = rect.anchoredPosition;
            rt.sizeDelta = rect.sizeDelta;
            Destroy(rect.gameObject);
            var img = go.AddComponent<Image>();
            img.sprite = GetSprite(spriteName, BorderFor(spriteName));
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycastTarget;
            img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        private static int BorderFor(string spriteName)
        {
            switch (spriteName)
            {
                case "panel_rounded":
                case "panel_glass":
                    return 64;
                case "button_rounded":
                case "button_rounded_flat":
                    return 56;
                case "keycap":
                    return 28;
                case "pill":
                    return 24;
                default:
                    return 0;
            }
        }

        /// <summary>Creates a simple positioned image (anchored within parent).</summary>
        private Image AddImage(Transform parent, string name, string spriteName, Color color, bool sliced,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool raycastTarget = false)
        {
            var rt = NewRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetSprite(spriteName, BorderFor(spriteName));
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycastTarget;
            img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        private Image AddStretchImage(Transform parent, string name, string spriteName, Color color, float l = 0, float b = 0, float r = 0, float t = 0, bool raycast = false)
        {
            var rt = NewStretch(name, parent, l, b, r, t);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetSprite(spriteName, BorderFor(spriteName));
            img.type = BorderFor(spriteName) > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        private Text AddText(Transform parent, string id, string name, string content, Font font, int fontSize, Color color, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, bool wrap = false, bool shadow = false, float lineSpacing = 1f)
        {
            var rt = NewRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            return SetupText(rt, id, content, font, fontSize, color, align, wrap, shadow, lineSpacing);
        }

        private Text SetupText(RectTransform rt, string id, string content, Font font, int fontSize, Color color, TextAnchor align, bool wrap, bool shadow, float lineSpacing)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : headingFont;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.text = content;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = wrap ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            t.lineSpacing = lineSpacing;
            t.alignByGeometry = false;
            if (shadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
                sh.effectDistance = new Vector2(0f, -2f);
                sh.useGraphicAlpha = true;
            }
            if (!string.IsNullOrEmpty(id)) texts[id] = t;
            return t;
        }

        private Button AddButton(Transform parent, string id, string label, Color baseColor, Color labelColor, int fontSize,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Action onClick, string icon = null)
        {
            var rt = NewRect("Btn_" + id, parent, anchorMin, anchorMax, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetSprite("button_rounded", 56);
            img.type = Image.Type.Sliced;
            img.color = baseColor;
            img.raycastTarget = true;
            img.pixelsPerUnitMultiplier = 1f;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.selectedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            colors.fadeDuration = 0.08f;
            colors.colorMultiplier = 1f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.Automatic };

            float textLeft = 12f, textRight = 12f;
            if (!string.IsNullOrEmpty(icon))
            {
                AddImage(rt, "Icon", icon, labelColor, false, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(34f, 0f), new Vector2(32f, 32f));
                textLeft = 72f;
            }
            var labelText = AddText(rt, id + "Label", "Label", label, headingFont, fontSize, labelColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, false, false);
            var lrt = labelText.rectTransform;
            lrt.offsetMin = new Vector2(textLeft, 6f);
            lrt.offsetMax = new Vector2(-textRight, -4f);

            btn.onClick.AddListener(() => onClick?.Invoke());
            buttons[id] = btn;
            return btn;
        }

        private Image AddPanel(Transform parent, string name, Vector2 pivot, Vector2 pos, Vector2 size, Color color, string spriteName = "panel_glass", float anchorX = 0.5f, float anchorY = 0.5f)
        {
            return AddImage(parent, name, spriteName, color, true, new Vector2(anchorX, anchorY), new Vector2(anchorX, anchorY), pivot, pos, size);
        }

        private static Sprite solidOverlaySprite;
        private static Sprite SolidOverlaySprite()
        {
            if (solidOverlaySprite != null) return solidOverlaySprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            tex.name = "Phase07SolidOverlay";
            tex.wrapMode = TextureWrapMode.Clamp;
            solidOverlaySprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            return solidOverlaySprite;
        }

        private Image AddFullDim(Transform parent, Color color)
        {
            var rt = NewStretch("Dim", parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SolidOverlaySprite();
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = true;
            return img;
        }

        // ------------------------------------------------------------ main menu
        private void BuildMainMenu()
        {
            var root = (RectTransform)mainMenuScreen.transform;

            var backdrop = AddStretchImage(root, "Backdrop", "menu_backdrop", Color.white, 0, 0, 0, 0, true);
            backdrop.type = Image.Type.Simple;

            // Decorative snowflakes on the left column
            AddImage(root, "Snowflake1", "snowflake", new Color(1f, 0.95f, 0.85f, 0.20f), false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(640f, -92f), new Vector2(150f, 150f));
            AddImage(root, "Snowflake2", "snowflake", new Color(1f, 0.95f, 0.85f, 0.14f), false, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -820f), new Vector2(96f, 96f));

            Vector2 tlMin = new Vector2(0f, 1f), tlMax = new Vector2(0f, 1f), tlPivot = new Vector2(0f, 1f);

            AddText(root, "MenuKicker", "Kicker", "SOMEONE'S SANTA  •  WISH #3", bodyBoldFont, 22, BrightGold, TextAnchor.UpperLeft, tlMin, tlMax, tlPivot, new Vector2(112f, -96f), new Vector2(760f, 30f), false, true);

            var title = AddText(root, "MenuTitle", "Title", "SANTA'S NEWEST\nWRAPPING ELF", titleFont, 86, Cream, TextAnchor.UpperLeft, tlMin, tlMax, tlPivot,
                new Vector2(106f, -134f), new Vector2(840f, 210f), false, true, 0.92f);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Gold divider + ribbon ornament
            AddImage(root, "Divider", "bar_fill", BrightGold, true, tlMin, tlMax, tlPivot, new Vector2(112f, -352f), new Vector2(390f, 7f));
            AddImage(root, "DividerStar", "icon_star", BrightGold, false, tlMin, tlMax, tlPivot, new Vector2(516f, -374f), new Vector2(44f, 44f));

            AddText(root, "MenuSubtitle", "Subtitle", "Wrap, prepare and save Christmas before the sleigh leaves!", bodyFont, 25, Muted, TextAnchor.UpperLeft, tlMin, tlMax, tlPivot,
                new Vector2(112f, -388f), new Vector2(700f, 62f), true, true);

            AddButton(root, "Play", "PLAY", ButtonGold, Ink, 38, tlMin, tlMax, tlPivot, new Vector2(112f, -470f), new Vector2(440f, 90f), OnPlayClicked, "icon_play");
            AddButton(root, "Instructions", "INSTRUCTIONS", ButtonGreen, Cream, 34, tlMin, tlMax, tlPivot, new Vector2(112f, -576f), new Vector2(440f, 90f), OnInstructionsClicked);
            AddButton(root, "Settings", "SETTINGS", ButtonDark, Cream, 34, tlMin, tlMax, tlPivot, new Vector2(112f, -682f), new Vector2(440f, 90f), OnSettingsClicked);
            AddButton(root, "Exit", "EXIT", ButtonRed, Cream, 34, tlMin, tlMax, tlPivot, new Vector2(112f, -788f), new Vector2(440f, 90f), OnExitClicked);

            AddText(root, "MenuFooter", "Footer", "WASD — Move   •   E — Prepare   •   F — Wrap   •   Esc — Pause", bodyBoldFont, 19, new Color(0.90f, 0.84f, 0.74f, 0.82f), TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 40f), new Vector2(900f, 28f), false, false);
            AddText(root, "MenuCredit", "Credit", "A free Christmas game demo", bodyFont, 18, new Color(0.90f, 0.84f, 0.74f, 0.62f), TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f, 40f), new Vector2(520f, 26f), false, false);
        }

        // ------------------------------------------------------------------ HUD
        private void BuildHud()
        {
            var root = (RectTransform)hudScreen.transform;
            hudCanvasGroup = hudScreen.AddComponent<CanvasGroup>();
            hudCanvasGroup.alpha = 1f;
            hudCanvasGroup.interactable = true;
            hudCanvasGroup.blocksRaycasts = true;

            Vector2 topLeftMin = new Vector2(0f, 1f), topLeftMax = new Vector2(0f, 1f), topLeftPivot = new Vector2(0f, 1f);
            Vector2 topCenterMin = new Vector2(0.5f, 1f), topCenterMax = new Vector2(0.5f, 1f), topCenterPivot = new Vector2(0.5f, 1f);
            Vector2 topRightMin = new Vector2(1f, 1f), topRightMax = new Vector2(1f, 1f), topRightPivot = new Vector2(1f, 1f);
            Vector2 bottomLeftMin = new Vector2(0f, 0f), bottomLeftMax = new Vector2(0f, 0f), bottomLeftPivot = new Vector2(0f, 0f);
            Vector2 bottomRightMin = new Vector2(1f, 0f), bottomRightMax = new Vector2(1f, 0f), bottomRightPivot = new Vector2(1f, 0f);
            Vector2 bottomCenterMin = new Vector2(0.5f, 0f), bottomCenterMax = new Vector2(0.5f, 0f), bottomCenterPivot = new Vector2(0.5f, 0f);

            // --- Score panel (top-left)
            AddPanel(root, "ScorePanel", topLeftPivot, new Vector2(32f, -24f), new Vector2(336f, 106f), PanelNavy, "panel_glass", 0f, 1f);
            AddImage(root, "ScoreIcon", "icon_star", BrightGold, false, topLeftMin, topLeftMax, topLeftPivot, new Vector2(46f, -52f), new Vector2(46f, 46f));
            AddText(root, "ScoreLabel", "ScoreLabel", "SCORE", bodyBoldFont, 18, BrightGold, TextAnchor.UpperLeft, topLeftMin, topLeftMax, topLeftPivot, new Vector2(106f, -32f), new Vector2(240f, 22f), false, false);
            scoreValueText = AddText(root, null, "ScoreValue", "0", headingFont, 44, Cream, TextAnchor.UpperLeft, topLeftMin, topLeftMax, topLeftPivot, new Vector2(106f, -54f), new Vector2(200f, 66f), false, true);
            targetText = AddText(root, null, "ScoreTarget", "Target: 1,200", bodyBoldFont, 17, Muted, TextAnchor.UpperLeft, topLeftMin, topLeftMax, topLeftPivot, new Vector2(106f, -102f), new Vector2(230f, 22f), false, false);

            // --- Timer panel (top-center)
            AddPanel(root, "TimerPanel", topCenterPivot, new Vector2(0f, -20f), new Vector2(304f, 118f), PanelNavy, "panel_glass", 0.5f, 1f);
            AddImage(root, "TimerIcon", "icon_clock", BrightGold, false, topCenterMin, topCenterMax, topCenterPivot, new Vector2(-90f, -64f), new Vector2(44f, 44f));
            AddText(root, "TimerLabel", "TimerLabel", "TIME LEFT", bodyBoldFont, 18, BrightGold, TextAnchor.UpperCenter, topCenterMin, topCenterMax, topCenterPivot, new Vector2(22f, -30f), new Vector2(200f, 24f), false, false);
            timerValueText = AddText(root, null, "TimerValue", "03:00", headingFont, 50, Cream, TextAnchor.UpperCenter, topCenterMin, topCenterMax, topCenterPivot, new Vector2(22f, -52f), new Vector2(210f, 58f), false, true);

            var levelPill = AddImage(root, "LevelPill", "pill", new Color(0.10f, 0.29f, 0.21f, 0.95f), true, topCenterMin, topCenterMax, topCenterPivot, new Vector2(0f, -146f), new Vector2(380f, 46f));
            levelText = AddText(levelPill.transform, null, "LevelText", "LEVEL 1  •  WARM-UP", headingFont, 25, Cream, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero, false, true);
            var lrt = levelText.rectTransform;
            lrt.offsetMin = new Vector2(10f, 2f); lrt.offsetMax = new Vector2(-10f, -2f);

            // --- Gift progress panel (top-right) --- Phase 14C layout: big count on the left, icon on the
            // right, goal bar + goal line below — nothing overlaps the icon any more.
            // Phase 15 fix: the label/value rects use a TOP-LEFT pivot so they start at the panel's left
            // inner padding (x = 1536 at 1920) instead of being drawn 208 px left of the panel.
            AddPanel(root, "ProgressPanel", topRightPivot, new Vector2(-32f, -24f), new Vector2(372f, 150f), PanelNavy, "panel_glass", 1f, 1f);
            AddText(root, "ProgressLabel", "ProgressLabel", "GIFTS WRAPPED", bodyBoldFont, 18, BrightGold, TextAnchor.UpperLeft, topRightMin, topRightMax, topLeftPivot, new Vector2(-384f, -30f), new Vector2(260f, 24f), false, false);
            giftsValueText = AddText(root, null, "GiftsValue", "0", headingFont, 46, Cream, TextAnchor.UpperLeft, topRightMin, topRightMax, topLeftPivot, new Vector2(-384f, -52f), new Vector2(180f, 62f), false, true);
            AddImage(root, "ProgressIcon", "icon_gift", BrightGold, false, topRightMin, topRightMax, topRightPivot, new Vector2(-40f, -38f), new Vector2(46f, 46f));

            var barBg = AddImage(root, "ProgressBarBg", "bar_bg", new Color(1f, 1f, 1f, 0.16f), true, topRightMin, topRightMax, topRightPivot, new Vector2(-40f, -110f), new Vector2(300f, 16f));
            var fill = AddImage(barBg.transform, "ProgressFill", "bar_fill", BrightGold, true, new Vector2(0f, 0f), new Vector2(0.02f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            progressFill = fill.rectTransform;
            progressText = AddText(root, null, "ProgressText", "Score goal: 0 / 1,200", bodyBoldFont, 17, Muted, TextAnchor.UpperRight, topRightMin, topRightMax, topRightPivot, new Vector2(-40f, -128f), new Vector2(300f, 22f), false, false);

            // --- Pause button (top-right, below the progress panel)
            var pauseBtn = AddButton(root, "HudPause", "", new Color(0.10f, 0.20f, 0.18f, 0.92f), Cream, 28, topRightMin, topRightMax, topRightPivot, new Vector2(-32f, -186f), new Vector2(64f, 64f), OnPauseClicked);
            AddImage(pauseBtn.transform, "PauseIcon", "icon_pause", Cream, false, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            AddText(root, null, "PauseHint", "PAUSE (ESC)", bodyBoldFont, 16, new Color(0.93f, 0.87f, 0.76f, 0.78f), TextAnchor.UpperRight, topRightMin, topRightMax, topRightPivot, new Vector2(-32f, -256f), new Vector2(180f, 22f), false, true);

            // --- Current gift card (bottom-left) — Phase 14C: compact panel so the incoming gift stays the focus
            AddPanel(root, "GiftCard", bottomLeftPivot, new Vector2(28f, 24f), new Vector2(516f, 226f), PanelNavy, "panel_glass", 0f, 0f);
            AddImage(root, "GiftCardIcon", "icon_gift", BrightGold, false, bottomLeftMin, bottomLeftMax, bottomLeftPivot, new Vector2(44f, 214f), new Vector2(30f, 30f));
            AddText(root, "GiftCardLabel", "GiftCardLabel", "CURRENT GIFT", bodyBoldFont, 16, BrightGold, TextAnchor.LowerLeft, bottomLeftMin, bottomLeftMax, bottomLeftPivot, new Vector2(84f, 216f), new Vector2(320f, 24f), false, false);
            giftNameText = AddText(root, null, "GiftName", "No gift in reach", headingFont, 27, Cream, TextAnchor.LowerLeft, bottomLeftMin, bottomLeftMax, bottomLeftPivot, new Vector2(44f, 172f), new Vector2(436f, 36f), false, true);
            giftInstructionText = AddText(root, null, "GiftInstruction", "Walk up to a gift on the belt. Special gifts need preparation before wrapping.", bodyFont, 18, Muted, TextAnchor.UpperLeft, bottomLeftMin, bottomLeftMax, bottomLeftPivot, new Vector2(44f, 116f), new Vector2(436f, 52f), true, false, 0.94f);

            // Primary prompt row
            primaryPromptRow = NewRect("PrimaryPromptRow", root, bottomLeftMin, bottomLeftMax, bottomLeftPivot, new Vector2(44f, 66f), new Vector2(436f, 36f));
            var pKeyBg = AddImage(primaryPromptRow, "Keycap", "keycap", ButtonGold, true, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(42f, 34f));
            primaryPromptKeyText = AddText(pKeyBg.transform, null, "Key", "E", headingFont, 22, Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero, false, false);
            primaryPromptLabelText = AddText(primaryPromptRow, null, "Label", "", bodyBoldFont, 19, Cream, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(380f, 32f), false, false);

            // Wrap prompt row
            wrapPromptRow = NewRect("WrapPromptRow", root, bottomLeftMin, bottomLeftMax, bottomLeftPivot, new Vector2(44f, 26f), new Vector2(436f, 36f));
            var wKeyBg = AddImage(wrapPromptRow, "Keycap", "keycap", ButtonGreen, true, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(42f, 34f));
            wrapPromptKeyText = AddText(wKeyBg.transform, null, "Key", "F", headingFont, 22, Cream, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero, false, false);
            wrapPromptLabelText = AddText(wrapPromptRow, null, "Label", "", bodyBoldFont, 19, Cream, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(380f, 32f), false, false);

            // --- Feedback panel (bottom-center)
            var fb = AddPanel(root, "FeedbackPanel", bottomCenterPivot, new Vector2(0f, 30f), new Vector2(640f, 150f), new Color(0.035f, 0.045f, 0.060f, 0.80f), "panel_glass", 0.5f, 0f);
            feedbackPanel = fb.gameObject;
            feedbackLines[0] = AddText(feedbackPanel.transform, null, "Feedback0", "", bodyBoldFont, 21, Cream, TextAnchor.UpperCenter, bottomCenterMin, bottomCenterMax, bottomCenterPivot, new Vector2(0f, 98f), new Vector2(600f, 50f), true, true, 0.95f);
            feedbackLines[1] = AddText(feedbackPanel.transform, null, "Feedback1", "", bodyFont, 20, Muted, TextAnchor.UpperCenter, bottomCenterMin, bottomCenterMax, bottomCenterPivot, new Vector2(0f, 64f), new Vector2(600f, 30f), false, true);
            feedbackLines[2] = AddText(feedbackPanel.transform, null, "Feedback2", "", bodyFont, 20, Muted, TextAnchor.UpperCenter, bottomCenterMin, bottomCenterMax, bottomCenterPivot, new Vector2(0f, 32f), new Vector2(600f, 30f), false, true);
            feedbackPanel.SetActive(false);

            // --- Controls legend (bottom-right)
            AddPanel(root, "ControlsPanel", bottomRightPivot, new Vector2(-32f, 28f), new Vector2(280f, 160f), PanelNavy, "panel_glass", 1f, 0f);
            AddText(root, "ControlsTitle", "ControlsTitle", "CONTROLS", bodyBoldFont, 18, BrightGold, TextAnchor.LowerRight, bottomRightMin, bottomRightMax, bottomRightPivot, new Vector2(-20f, 156f), new Vector2(240f, 24f), false, false);
            AddText(root, "Controls1", "Controls1", "WASD — Move", bodyBoldFont, 19, Cream, TextAnchor.LowerRight, bottomRightMin, bottomRightMax, bottomRightPivot, new Vector2(-20f, 126f), new Vector2(240f, 26f), false, false);
            AddText(root, "Controls2", "Controls2", "E — Prepare special gift", bodyBoldFont, 19, Cream, TextAnchor.LowerRight, bottomRightMin, bottomRightMax, bottomRightPivot, new Vector2(-20f, 98f), new Vector2(240f, 26f), false, false);
            AddText(root, "Controls3", "Controls3", "F — Wrap gift", bodyBoldFont, 19, Cream, TextAnchor.LowerRight, bottomRightMin, bottomRightMax, bottomRightPivot, new Vector2(-20f, 70f), new Vector2(240f, 26f), false, false);
            AddText(root, "Controls4", "Controls4", "Esc — Pause", bodyBoldFont, 19, Cream, TextAnchor.LowerRight, bottomRightMin, bottomRightMax, bottomRightPivot, new Vector2(-20f, 42f), new Vector2(240f, 26f), false, false);
        }

        // ---------------------------------------------------------------- pause
        private void BuildPause()
        {
            var root = (RectTransform)pauseScreen.transform;
            AddFullDim(root, new Color(0.02f, 0.02f, 0.035f, 0.72f));

            var panel = AddPanel(root, "PausePanel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 600f), PanelWarm, "panel_glass");
            var pt = panel.transform;
            AddImage(pt, "TopSnow", "icon_snowflake", new Color(0.96f, 0.80f, 0.45f, 0.9f), false, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 246f), new Vector2(44f, 44f));
            AddText(pt, "PauseTitle", "Title", "PAUSED", headingFont, 66, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 186f), new Vector2(600f, 78f), false, true);
            AddText(pt, "PauseSubtitle", "Subtitle", "Take a breath — the sleigh can wait.", bodyFont, 23, Muted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 126f), new Vector2(600f, 34f), false, false);

            AddButton(pt, "PauseResume", "RESUME", ButtonGold, Ink, 36, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(460f, 86f), OnResumeClicked, "icon_play");
            AddButton(pt, "PauseRestart", "RESTART", ButtonGreen, Cream, 34, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(460f, 86f), OnRestartClicked);
            AddButton(pt, "PauseMainMenu", "MAIN MENU", ButtonRed, Cream, 34, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -158f), new Vector2(460f, 86f), OnMainMenuClicked);
            AddText(pt, "PauseHint", "Hint", "Esc to resume", bodyBoldFont, 19, new Color(0.92f, 0.86f, 0.76f, 0.72f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -232f), new Vector2(400f, 26f), false, false);
        }

        // -------------------------------------------------------------- victory
        private void BuildVictory()
        {
            var root = (RectTransform)victoryScreen.transform;
            AddFullDim(root, new Color(0.02f, 0.02f, 0.035f, 0.74f));

            var panel = AddPanel(root, "VictoryPanel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 740f), PanelNavy, "panel_glass");
            var pt = panel.transform;
            AddImage(pt, "VictoryGlow", "glow", new Color(1f, 0.80f, 0.35f, 0.35f), false, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(420f, 300f));
            AddImage(pt, "VictoryIcon", "icon_trophy", BrightGold, false, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(86f, 86f));
            AddText(pt, "VictoryKicker", "Kicker", "SLEIGH'S READY!", bodyBoldFont, 21, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 238f), new Vector2(600f, 28f), false, true);
            AddText(pt, "VictoryTitle", "Title", "VICTORY!", headingFont, 78, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 172f), new Vector2(760f, 106f), false, true);
            AddText(pt, "VictoryMessage", "Message", "Santa's sleigh is packed — amazing work, elf!", bodyFont, 25, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 106f), new Vector2(760f, 36f), false, false);
            AddImage(pt, "VictoryDivider", "bar_fill", BrightGold, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 74f), new Vector2(320f, 5f));
            AddText(pt, "VictoryFinalLabel", "FinalLabel", "FINAL SCORE", bodyBoldFont, 20, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(500f, 26f), false, false);
            victoryScoreText = AddText(pt, "VictoryScore", "Score", "0", headingFont, 80, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(600f, 106f), false, true);
            victoryStatsText = AddText(pt, "VictoryStats", "Stats", "Gifts wrapped: 0   •   Time left: 00:00", bodyBoldFont, 22, Muted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -84f), new Vector2(700f, 32f), false, false);

            AddButton(pt, "VictoryPlayAgain", "PLAY AGAIN", ButtonGold, Ink, 32, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-175f, -166f), new Vector2(320f, 84f), OnRestartClicked, "icon_play");
            AddButton(pt, "VictoryMainMenu", "MAIN MENU", ButtonGreen, Cream, 32, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(175f, -166f), new Vector2(320f, 84f), OnMainMenuClicked);
            AddText(pt, "VictoryHint", "Hint", "Enter to play again", bodyBoldFont, 18, new Color(0.92f, 0.86f, 0.76f, 0.70f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -236f), new Vector2(400f, 24f), false, false);
        }

        // ------------------------------------------------------------- game over
        private void BuildGameOver()
        {
            var root = (RectTransform)gameOverScreen.transform;
            AddFullDim(root, new Color(0.02f, 0.018f, 0.03f, 0.78f));

            var panel = AddPanel(root, "GameOverPanel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 740f), PanelWarm, "panel_glass");
            var pt = panel.transform;
            AddImage(pt, "GameOverGlow", "glow", new Color(0.75f, 0.30f, 0.25f, 0.28f), false, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(420f, 300f));
            AddImage(pt, "GameOverIcon", "icon_clock", new Color(1f, 0.82f, 0.55f, 1f), false, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(86f, 86f));
            AddText(pt, "GameOverKicker", "Kicker", "THE SLEIGH HAS LEFT", bodyBoldFont, 21, Bad, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 238f), new Vector2(600f, 28f), false, true);
            AddText(pt, "GameOverTitle", "Title", "TIME'S UP!", headingFont, 78, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 172f), new Vector2(760f, 106f), false, true);
            AddText(pt, "GameOverMessage", "Message", "The gifts were not ready in time — try again, elf!", bodyFont, 25, Muted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 106f), new Vector2(760f, 36f), false, false);
            AddImage(pt, "GameOverDivider", "bar_fill", new Color(0.92f, 0.55f, 0.42f, 1f), true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 74f), new Vector2(320f, 5f));
            AddText(pt, "GameOverFinalLabel", "FinalLabel", "FINAL SCORE", bodyBoldFont, 20, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(500f, 26f), false, false);
            gameOverScoreText = AddText(pt, "GameOverScore", "Score", "0", headingFont, 80, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(600f, 106f), false, true);
            gameOverStatsText = AddText(pt, "GameOverStats", "Stats", "Gifts wrapped: 0   •   Time left: 00:00", bodyBoldFont, 22, Muted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -84f), new Vector2(700f, 32f), false, false);

            AddButton(pt, "GameOverRetry", "TRY AGAIN", ButtonGold, Ink, 32, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-175f, -166f), new Vector2(320f, 84f), OnRestartClicked, "icon_play");
            AddButton(pt, "GameOverMainMenu", "MAIN MENU", ButtonGreen, Cream, 32, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(175f, -166f), new Vector2(320f, 84f), OnMainMenuClicked);
            AddText(pt, "GameOverHint", "Hint", "Enter to try again", bodyBoldFont, 18, new Color(0.92f, 0.86f, 0.76f, 0.70f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -236f), new Vector2(400f, 24f), false, false);
        }

        // ---------------------------------------------------------- instructions
        private void BuildInstructions()
        {
            var root = (RectTransform)instructionsScreen.transform;
            AddFullDim(root, new Color(0.02f, 0.02f, 0.035f, 0.80f));

            var panel = AddPanel(root, "InstructionsPanel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1260f, 900f), PanelNavy, "panel_glass");
            var pt = panel.transform;

            AddText(pt, "InstructionsTitle", "Title", "HOW TO PLAY", headingFont, 60, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 384f), new Vector2(900f, 70f), false, true);
            AddText(pt, "InstructionsKicker", "Kicker", "SANTA'S NEWEST WRAPPING ELF  •  WORKSHOP GUIDE", bodyBoldFont, 21, Muted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 334f), new Vector2(1000f, 28f), false, false);

            // Left column: controls
            AddText(pt, "ControlsHeader", "ControlsHeader", "CONTROLS", headingFont, 31, BrightGold, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-574f, 276f), new Vector2(520f, 38f), false, true);
            AddControlRow(pt, "WASD", 108f, "Move around the workshop", "WASD / arrows — move  •  Shift — run", 212f);
            AddControlRow(pt, "E", 64f, "Prepare special gifts", "Padding, long box or calm the cat", 140f);
            AddControlRow(pt, "F", 64f, "Wrap the gift", "Wrap when the gift is ready at the station", 68f);
            AddControlRow(pt, "Esc", 84f, "Pause / resume", "Pauses the timer, belt and wrapping machine", -4f);

            // Right column: special gifts
            AddText(pt, "SpecialHeader", "SpecialHeader", "SPECIAL GIFTS", headingFont, 31, BrightGold, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 276f), new Vector2(520f, 38f), false, true);
            AddSpecialRow(pt, "Cactus", "CHRISTMAS CACTUS", "Spiky! Press E to add protective padding before wrapping with F. Wrapping it bare costs 50 points.", 206f);
            AddSpecialRow(pt, "Trumpet", "GOLDEN TRUMPET", "Too long for a normal box. Press E to fit the long gift box, then F to wrap it.", 80f);
            AddSpecialRow(pt, "Cat", "ANGRY CHRISTMAS CAT", "Press E three times to calm the cat, then F to wrap it. An uncalmed cat escapes and costs 150 points.", -46f);

            AddText(pt, "RebelNote", "RebelNote", "REBEL GIFTS: Puppy — press E quickly 3× in a row to settle it. Bouncing Ball — press E when it is low (catch it 2×). Melting Snowman — wrap it fast before it melts (+250 quick bonus, −100 if it melts).", bodyFont, 17, Muted, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -186f), new Vector2(572f, 74f), true, false, 0.95f);
            instructionsGoalText = AddText(pt, "InstructionsGoal", "Goal", "", bodyBoldFont, 21, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1120f, 58f), true, false, 1f);
            AddButton(pt, "InstructionsBack", "BACK", ButtonGold, Ink, 34, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -342f), new Vector2(380f, 80f), OnBackClicked);
        }

        private void AddControlRow(Transform parent, string key, float keyWidth, string title, string detail, float y)
        {
            var row = NewRect("ControlRow_" + key, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-574f, y), new Vector2(570f, 62f));
            var keyBg = AddImage(row, "Keycap", "keycap", Cream, true, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(keyWidth, 52f));
            AddText(keyBg.transform, null, "Key", key, headingFont, 25, Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero, false, false);
            AddText(row, null, "Title", title, bodyBoldFont, 23, Cream, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(keyWidth + 18f, 12f), new Vector2(570f - keyWidth - 18f, 30f), false, false);
            AddText(row, null, "Detail", detail, bodyFont, 18, Muted, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(keyWidth + 18f, -16f), new Vector2(570f - keyWidth - 18f, 26f), false, false);
            AddImage(row, "RowLine", "bar_bg", new Color(1f, 1f, 1f, 0.08f), true, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(0f, 2f));
        }

        private void AddSpecialRow(Transform parent, string key, string title, string detail, float y)
        {
            var row = NewRect("SpecialRow_" + key, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, y), new Vector2(572f, 112f));
            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = GetSprite("panel_glass", 64);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 1f, 1f, 0.075f);
            bg.raycastTarget = false;
            bg.pixelsPerUnitMultiplier = 1f;

            string iconName = key == "Cactus" ? "icon_star" : key == "Trumpet" ? "icon_trophy" : "icon_cat";
            AddImage(row, "Icon", iconName, BrightGold, false, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 12f), new Vector2(42f, 42f));
            AddText(row, null, "Title", title, headingFont, 26, BrightGold, TextAnchor.UpperLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(76f, 32f), new Vector2(480f, 32f), false, true);
            AddText(row, null, "Detail", detail, bodyFont, 19, Cream, TextAnchor.UpperLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(76f, -18f), new Vector2(476f, 56f), true, false, 0.95f);
        }

        // -------------------------------------------------------------- settings
        private void BuildSettings()
        {
            var root = (RectTransform)settingsScreen.transform;
            AddFullDim(root, new Color(0.02f, 0.02f, 0.035f, 0.80f));

            var panel = AddPanel(root, "SettingsPanel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 800f), PanelNavy, "panel_glass");
            var pt = panel.transform;

            AddText(pt, "SettingsTitle", "Title", "SETTINGS", headingFont, 60, BrightGold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(700f, 70f), false, true);
            AddText(pt, "SettingsKicker", "Kicker", "AUDIO", bodyBoldFont, 21, Muted, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 282f), new Vector2(500f, 28f), false, false);
            AddImage(pt, "SettingsDivider", "bar_fill", BrightGold, true, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 254f), new Vector2(300f, 5f));

            AddText(pt, "MusicLabel", "MusicLabel", "MUSIC VOLUME", headingFont, 27, Cream, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-340f, 190f), new Vector2(380f, 36f), false, false);
            musicValueText = AddText(pt, null, "MusicValue", "55%", headingFont, 27, BrightGold, TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(340f, 190f), new Vector2(140f, 36f), false, false);
            musicSlider = AddSlider(pt, "MusicSlider", new Vector2(0f, 136f), 640f, OnMusicSliderChanged);

            AddText(pt, "SfxLabel", "SfxLabel", "SFX VOLUME", headingFont, 27, Cream, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-340f, 58f), new Vector2(380f, 36f), false, false);
            sfxValueText = AddText(pt, null, "SfxValue", "80%", headingFont, 27, BrightGold, TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(340f, 58f), new Vector2(140f, 36f), false, false);
            sfxSlider = AddSlider(pt, "SfxSlider", new Vector2(0f, 4f), 640f, OnSfxSliderChanged);

            AddText(pt, "MuteLabel", "MuteLabel", "MUTE ALL AUDIO", headingFont, 27, Cream, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-340f, -92f), new Vector2(380f, 36f), false, false);
            muteStatusText = AddText(pt, null, "MuteStatus", "OFF", bodyBoldFont, 24, Muted, TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(214f, -92f), new Vector2(90f, 32f), false, false);
            muteToggle = AddToggle(pt, "MuteToggle", new Vector2(246f, -92f), OnMuteToggleChanged);

            AddButton(pt, "SettingsTestSound", "PLAY TEST SOUND", ButtonGreen, Cream, 27, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -178f), new Vector2(400f, 70f), OnTestSoundClicked, "icon_speaker");
            AddText(pt, "SettingsSaved", "Saved", "Settings are saved automatically.", bodyFont, 19, new Color(0.92f, 0.86f, 0.76f, 0.72f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -238f), new Vector2(600f, 26f), false, false);
            AddButton(pt, "SettingsBack", "BACK", ButtonGold, Ink, 34, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -316f), new Vector2(360f, 78f), OnBackClicked);
        }

        private Slider AddSlider(Transform parent, string id, Vector2 pos, float width, Action<float> onChanged)
        {
            var rt = NewRect("Slider_" + id, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(width, 46f));
            var slider = rt.gameObject.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.transition = Selectable.Transition.ColorTint;
            slider.navigation = new Navigation { mode = Navigation.Mode.Automatic };

            var bgRt = NewRect("Background", rt, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 22f));
            var bg = bgRt.gameObject.AddComponent<Image>();
            bg.sprite = GetSprite("bar_bg", 24);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 1f, 1f, 0.18f);
            bg.raycastTarget = true;
            bg.pixelsPerUnitMultiplier = 1f;

            var fillArea = NewRect("Fill Area", rt, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 22f));
            fillArea.offsetMin = new Vector2(10f, -11f);
            fillArea.offsetMax = new Vector2(-10f, 11f);
            var fillRt = NewRect("Fill", fillArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fill = fillRt.gameObject.AddComponent<Image>();
            fill.sprite = GetSprite("bar_fill", 24);
            fill.type = Image.Type.Sliced;
            fill.color = BrightGold;
            fill.raycastTarget = false;
            fill.pixelsPerUnitMultiplier = 1f;

            var handleArea = NewRect("Handle Slide Area", rt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            handleArea.offsetMin = new Vector2(18f, 0f);
            handleArea.offsetMax = new Vector2(-18f, 0f);
            var handleRt = NewRect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 0f));
            var handle = handleRt.gameObject.AddComponent<Image>();
            handle.sprite = GetSprite("circle", 0);
            handle.type = Image.Type.Simple;
            handle.color = Cream;
            handle.raycastTarget = true;
            var handleShade = handleRt.gameObject.AddComponent<Shadow>();
            handleShade.effectColor = new Color(0f, 0f, 0f, 0.45f);
            handleShade.effectDistance = new Vector2(0f, -2f);

            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handle;
            var colors = slider.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.92f, 0.75f, 1f);
            colors.selectedColor = new Color(1f, 0.95f, 0.82f, 1f);
            colors.pressedColor = new Color(0.85f, 0.78f, 0.65f, 1f);
            colors.fadeDuration = 0.06f;
            slider.colors = colors;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        private Toggle AddToggle(Transform parent, string id, Vector2 pos, Action<bool> onChanged)
        {
            var rt = NewRect("Toggle_" + id, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(56f, 56f));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = GetSprite("panel_rounded", 64);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 1f, 1f, 0.16f);
            bg.raycastTarget = true;
            bg.pixelsPerUnitMultiplier = 1f;

            var checkRt = NewRect("Checkmark", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
            var check = checkRt.gameObject.AddComponent<Image>();
            check.sprite = GetSprite("icon_check", 0);
            check.type = Image.Type.Simple;
            check.color = BrightGold;
            check.raycastTarget = false;

            var toggle = rt.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = bg;
            toggle.graphic = check;
            toggle.isOn = false;
            toggle.transition = Selectable.Transition.ColorTint;
            toggle.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            var colors = toggle.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.selectedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.fadeDuration = 0.06f;
            toggle.colors = colors;
            toggle.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return toggle;
        }

        // ============================================================ accessors
        public Button GetButton(string id) => buttons.TryGetValue(id, out var b) ? b : null;
        public Text GetText(string id) => texts.TryGetValue(id, out var t) ? t : null;
        public Slider MusicSlider => musicSlider;
        public Slider SfxSlider => sfxSlider;
        public Toggle MuteToggle => muteToggle;
        public Canvas Canvas => canvas;
        public bool IsScreenActive(GameScreen screen)
        {
            switch (screen)
            {
                case GameScreen.MainMenu: return mainMenuScreen != null && mainMenuScreen.activeInHierarchy;
                case GameScreen.Hud: return hudScreen != null && hudScreen.activeInHierarchy;
                case GameScreen.Pause: return pauseScreen != null && pauseScreen.activeInHierarchy;
                case GameScreen.Victory: return victoryScreen != null && victoryScreen.activeInHierarchy;
                case GameScreen.GameOver: return gameOverScreen != null && gameOverScreen.activeInHierarchy;
                case GameScreen.Instructions: return instructionsScreen != null && instructionsScreen.activeInHierarchy;
                case GameScreen.Settings: return settingsScreen != null && settingsScreen.activeInHierarchy;
                default: return false;
            }
        }

        public void RefreshInstructionsGoal()
        {
            if (instructionsGoalText == null) return;
            int target = director != null ? Mathf.RoundToInt(director.victoryScore) : 1200;
            float duration = director != null && director.timer != null ? director.timer.Duration : 180f;
            instructionsGoalText.text = $"Reach {FormatScore(target)} points before the {FormatTime(duration)} countdown ends. Missed gifts cost 100 points. Change audio in Settings.";
        }

        // =================================================== layout validation
        /// <summary>
        /// Objective layout check used by the Phase 07 UI tests and reports:
        ///  - no visible Text overflows its rect (clipped/truncated text)
        ///  - every visible Selectable stays inside the 1920x1080 canvas
        ///  - no two visible Selectables overlap
        ///  - no duplicated key prefixes in prompts
        ///  - every visible button has a non-empty label
        /// </summary>
        public List<string> ValidateLayout()
        {
            var issues = new List<string>();
            if (canvas == null) { issues.Add("UI canvas not built"); return issues; }
            RefreshInstructionsGoal();
            Canvas.ForceUpdateCanvases();

            string[] screens = { "MainMenu", "Instructions", "Settings", "Hud", "Pause", "Victory", "GameOver" };
            var selectables = new List<(string name, Rect rect)>();

            foreach (Transform screen in canvasRect)
            {
                if (!screen.gameObject.activeInHierarchy) continue;
                // Skip hidden child rows.
                foreach (Text t in screen.GetComponentsInChildren<Text>(false))
                {
                    if (t == null || !t.gameObject.activeInHierarchy || !t.enabled) continue;
                    if (string.IsNullOrEmpty(t.text)) continue;
                    var rt = t.rectTransform;
                    string label = t.text.Replace("\n", " ");
                    if (label.Length > 34) label = label.Substring(0, 34) + "…";
                    string path = PathOf(t.transform, screen);
                    Rect r = rt.rect;
                    if (r.width <= 0.5f || r.height <= 0.5f) { issues.Add($"Zero-size text rect: {path}"); continue; }

                    Vector2 pref;
                    if (t.horizontalOverflow == HorizontalWrapMode.Wrap)
                    {
                        var settings = t.GetGenerationSettings(new Vector2(r.width, 0f));
                        settings.generateOutOfBounds = true;
                        float ph = t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / Mathf.Max(0.0001f, t.pixelsPerUnit);
                        pref = new Vector2(r.width, ph);
                    }
                    else
                    {
                        pref = new Vector2(t.preferredWidth, t.preferredHeight);
                    }
                    if (pref.x > r.width + 3f || pref.y > r.height + 3f)
                        issues.Add($"Text overflow in {path}: needs {pref.x:F0}x{pref.y:F0}, rect {r.width:F0}x{r.height:F0} [{label}]");

                    // Duplicate key prefixes like "E: E:" or "F: F:" are not allowed.
                    string trimmed = t.text.TrimStart();
                    if (trimmed.Length >= 5 && (trimmed.StartsWith("E: ") || trimmed.StartsWith("F: ")))
                    {
                        string tail = trimmed.Substring(3);
                        if (tail.StartsWith("E: ") || tail.StartsWith("F: ")) issues.Add($"Duplicate key prefix in {path}: [{label}]");
                    }
                }

                foreach (Selectable s in screen.GetComponentsInChildren<Selectable>(false))
                {
                    if (s == null || !s.gameObject.activeInHierarchy) continue;
                    var rt = (RectTransform)s.transform;
                    Vector3[] corners = new Vector3[4];
                    rt.GetWorldCorners(corners);
                    Vector2 c0 = canvasRect.InverseTransformPoint(corners[0]);
                    Vector2 c2 = canvasRect.InverseTransformPoint(corners[2]);
                    Rect rr = Rect.MinMaxRect(c0.x, c0.y, c2.x, c2.y);
                    string name = PathOf(s.transform, screen);
                    selectables.Add((name, rr));
                    Rect canvasBounds = canvasRect.rect;
                    if (rr.xMin < canvasBounds.xMin - 1f || rr.xMax > canvasBounds.xMax + 1f || rr.yMin < canvasBounds.yMin - 1f || rr.yMax > canvasBounds.yMax + 1f)
                        issues.Add($"Interactive control outside canvas: {name} rect={rr}");

                    if (s is Button)
                    {
                        var labelText = s.GetComponentInChildren<Text>(true);
                        if (labelText == null || string.IsNullOrWhiteSpace(labelText.text))
                        {
                            // Icon-only buttons (pause) are allowed if they carry an icon child.
                            if (s.GetComponentInChildren<Image>(true) == null || s.transform.childCount < 2)
                                issues.Add($"Button without label: {name}");
                        }
                    }
                }
            }

            for (int i = 0; i < selectables.Count; i++)
            {
                for (int j = i + 1; j < selectables.Count; j++)
                {
                    Rect a = selectables[i].rect, b = selectables[j].rect;
                    float overlapW = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    float overlapH = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (overlapW > 3f && overlapH > 3f)
                        issues.Add($"Interactive overlap: {selectables[i].name} <-> {selectables[j].name} ({overlapW:F0}x{overlapH:F0})");
                }
            }

            return issues;
        }

        private static string PathOf(Transform t, Transform stop)
        {
            var parts = new List<string>();
            while (t != null && t != stop) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        public string BuildLayoutReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Screen: {CurrentScreen}  Canvas: {canvasRect.rect.width:F0}x{canvasRect.rect.height:F0}");
            foreach (Transform screen in canvasRect)
            {
                if (!screen.gameObject.activeInHierarchy) continue;
                int textsCount = 0, buttonsCount = 0;
                foreach (var t in screen.GetComponentsInChildren<Text>(false)) if (t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text)) textsCount++;
                foreach (var b in screen.GetComponentsInChildren<Button>(false)) if (b.gameObject.activeInHierarchy) buttonsCount++;
                sb.AppendLine($"  Active screen {screen.name}: texts={textsCount} buttons={buttonsCount}");
            }
            var issues = ValidateLayout();
            sb.AppendLine(issues.Count == 0 ? "  Layout issue count: 0" : "  Layout issues:\n    " + string.Join("\n    ", issues));
            return sb.ToString();
        }
    }
}
