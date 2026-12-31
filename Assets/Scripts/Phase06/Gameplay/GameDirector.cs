using System.Collections.Generic;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay
{
    /// <summary>
    /// Orchestrates the playable loop: wires the Phase 05 line to the game
    /// systems (score, timer, difficulty, states), assigns gift types at spawn,
    /// creates special-gift handlers and reacts to wrapping events.
    /// </summary>
    public class GameDirector : MonoBehaviour
    {
        [Header("Phase 05 line")]
        public WrappingLineManager line;
        public ConveyorSystem conveyor;
        public WrappingMachine machine;
        public GiftStorage storage;

        [Header("Game systems")]
        public GameStateManager gameState;
        public GameTimer timer;
        public ScoreSystem score;
        public DifficultyManager difficulty;
        public GameplayFeedback feedback;
        public PlayerInteraction playerInteraction;
        public ElfPlayerController player;
        public ElfAnimationController elfAnimation;
        public CatCompanion catCompanion;

        [Header("Rules")]
        public float victoryScore = 1200f;
        public float stationPatience = 30f;
        public int randomSeed = 12345;
        [Header("Phase 14C rebellious gifts")]
        [Range(0f, 1f)] public float rebelShare = 0.35f;

        private System.Random rng;
        private float roundElapsed;
        private readonly HashSet<int> initializedGifts = new HashSet<int>();
        private readonly Dictionary<int, GiftInteractable> interactables = new Dictionary<int, GiftInteractable>();
        private readonly Dictionary<int, float> stationArrival = new Dictionary<int, float>();

        /// <summary>Test hook: forces the next spawned gift's type.</summary>
        public GiftType? ForcedNextType { get; set; }

        /// <summary>Raised once when a newly spawned gift is initialised with its type (Phase 07 audio hook).</summary>
        public event System.Action<Gift, GiftType> GiftInitialized;

        public bool RoundActive => gameState != null && gameState.IsPlaying;
        public System.Random Rng => rng;

        private void Awake()
        {
            rng = new System.Random(randomSeed);
            Wire();
        }

        private void Start()
        {
            // The scene opens directly in MainMenu, so the initial state never passes through
            // OnGameStateChanged. Apply the same non-playing setup here (Phase 07 fix: the elf
            // must not walk around or collide with the scene behind the main menu).
            if (gameState == null) return;
            Time.timeScale = gameState.State == GameState.Paused ? 0f : 1f;
            if (gameState.State != GameState.Playing)
            {
                if (player != null) player.ControlEnabled = false;
                if (playerInteraction != null) playerInteraction.InputEnabled = false;
            }
            if (gameState.State == GameState.MainMenu || gameState.State == GameState.Ready)
            {
                conveyor?.StopBelt();
                timer?.Stop();
            }
        }

        /// <summary>
        /// (Re)connects events and the wrap gate. Safe to call again after
        /// references are assigned at runtime (used by tests and the builder).
        /// </summary>
        public void Wire()
        {
            if (machine != null)
            {
                machine.WrappingStarted -= OnWrappingStarted;
                machine.WrappingCompleted -= OnWrappingCompleted;
                machine.WrappingStarted += OnWrappingStarted;
                machine.WrappingCompleted += OnWrappingCompleted;
            }
            if (gameState != null)
            {
                gameState.StateChanged -= OnGameStateChanged;
                gameState.StateChanged += OnGameStateChanged;
            }
            if (timer != null)
            {
                timer.Expired -= OnTimerExpired;
                timer.Expired += OnTimerExpired;
            }
            if (score != null)
            {
                score.Penalized -= OnScorePenalized;
                score.Penalized += OnScorePenalized;
            }
            if (line != null) line.WrapGate = GateForGift;
        }

        /// <summary>Phase 15: rebellious-gift escape events (puppy/ball bolt, cat escape, snowman melt) play Elf_Reaction.</summary>
        private void OnScorePenalized(ScoreEvent evt)
        {
            if (evt == ScoreEvent.RebelEscape || evt == ScoreEvent.CatEscape || evt == ScoreEvent.SnowmanMelted)
                elfAnimation?.PlayReaction();
        }

        private void OnDestroy()
        {
            if (machine != null)
            {
                machine.WrappingStarted -= OnWrappingStarted;
                machine.WrappingCompleted -= OnWrappingCompleted;
            }
            if (gameState != null) gameState.StateChanged -= OnGameStateChanged;
            if (timer != null) timer.Expired -= OnTimerExpired;
            if (score != null) score.Penalized -= OnScorePenalized;
            if (line != null) line.WrapGate = null;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (gameState != null)
            {
                if (gameState.State == GameState.Playing && InputCompat.PausePressed()) gameState.Pause();
                else if (gameState.State == GameState.Paused && InputCompat.PausePressed()) gameState.Resume();
            }

            if (!RoundActive) return;

            roundElapsed += Time.deltaTime;
            if (difficulty != null) difficulty.Evaluate(roundElapsed);

            InitializeNewGifts();
            CheckStationPatience();
            CheckVictory();
        }

        // ------------------------------------------------------------------
        // Gift initialisation
        // ------------------------------------------------------------------
        private void InitializeNewGifts()
        {
            if (line == null) return;
            foreach (Gift gift in line.Gifts)
            {
                if (gift == null || initializedGifts.Contains(gift.GiftId)) continue;
                initializedGifts.Add(gift.GiftId);
                InitializeGift(gift);
            }
        }

        private void InitializeGift(Gift gift)
        {
            GiftType type = ForcedNextType ?? RollGiftType();
            ForcedNextType = null;

            var visuals = gift.gameObject.AddComponent<GiftVisuals>();
            visuals.bodyRenderer = FindBodyRenderer(gift);
            visuals.Apply(type);

            var interactable = gift.gameObject.AddComponent<GiftInteractable>();
            interactable.gift = gift;
            interactable.director = this;
            interactables[gift.GiftId] = interactable;

            SpecialGiftHandler handler = CreateHandler(gift, type);
            interactable.handler = handler;

            if (handler != null)
            {
                handler.Score = score;
                handler.Interactable = interactable;
                handler.Message += OnHandlerMessage;
                feedback?.Show($"Special gift incoming: {handler.GiftName}!");
            }

            GiftInitialized?.Invoke(gift, type);
        }

        private SpecialGiftHandler CreateHandler(Gift gift, GiftType type)
        {
            switch (type)
            {
                case GiftType.Cactus:
                {
                    var handler = gift.gameObject.AddComponent<CactusHandler>();
                    handler.paddingVisual = GiftVisuals.CreateMarker(gift.transform, "Padding",
                        Vector3.zero, Vector3.one * 0.6f, new Color(0.6f, 0.4f, 0.2f));
                    return handler;
                }
                case GiftType.Trumpet:
                {
                    var handler = gift.gameObject.AddComponent<TrumpetHandler>();
                    handler.longBoxVisual = GiftVisuals.CreateMarker(gift.transform, "LongBox",
                        Vector3.zero, new Vector3(0.32f, 0.32f, 1.0f), new Color(0.85f, 0.15f, 0.15f));
                    return handler;
                }
                case GiftType.Cat:
                {
                    var handler = gift.gameObject.AddComponent<CatHandler>();
                    handler.companion = catCompanion;
                    catCompanion?.Show();
                    return handler;
                }
                case GiftType.Puppy:
                {
                    var handler = gift.gameObject.AddComponent<PuppyHandler>();
                    handler.visual = RebelliousGiftVisual.Attach(gift, RebelKind.Puppy);
                    return handler;
                }
                case GiftType.Ball:
                {
                    var handler = gift.gameObject.AddComponent<BallHandler>();
                    handler.visual = RebelliousGiftVisual.Attach(gift, RebelKind.Ball);
                    return handler;
                }
                case GiftType.Snowman:
                {
                    var handler = gift.gameObject.AddComponent<SnowmanHandler>();
                    handler.visual = RebelliousGiftVisual.Attach(gift, RebelKind.Snowman);
                    return handler;
                }
                default:
                    return null;
            }
        }

        private GiftType RollGiftType()
        {
            DifficultyLevel level = difficulty != null ? difficulty.Current : null;
            if (level == null || rng.NextDouble() > level.specialChance) return GiftType.Normal;

            double r = rng.NextDouble();
            // Phase 14C: the three new rebellious gifts take a slice of the special roll; the original
            // cat / cactus / trumpet shares keep their relative proportions inside the rest.
            double rebel = Mathf.Clamp01(rebelShare);
            if (r < rebel)
            {
                double k = rng.NextDouble();
                if (k < 1.0 / 3.0) return GiftType.Puppy;
                if (k < 2.0 / 3.0) return GiftType.Ball;
                return GiftType.Snowman;
            }
            double rest = Mathf.Max(0.0001f, 1f - (float)rebel);
            double old = (r - rebel) / rest * (level.catShare + level.cactusShare + level.trumpetShare);
            double catEdge = level.catShare;
            double cactusEdge = catEdge + level.cactusShare;
            if (old < catEdge) return GiftType.Cat;
            if (old < cactusEdge) return GiftType.Cactus;
            return GiftType.Trumpet;
        }

        private static Renderer FindBodyRenderer(Gift gift)
        {
            Transform body = gift.transform.Find("Body");
            return body != null ? body.GetComponent<Renderer>() : null;
        }

        private void OnHandlerMessage(string message) => feedback?.Show(message);

        // ------------------------------------------------------------------
        // Wrapping gate / events
        // ------------------------------------------------------------------
        /// <summary>The wrapping machine may only take a gift the player asked to wrap.</summary>
        private bool GateForGift(Gift gift)
        {
            if (gift == null) return true;
            if (!interactables.TryGetValue(gift.GiftId, out GiftInteractable interactable)) return true;
            // Phase 08 (D11): a failed gift (e.g. an escaped cat) must never be accepted by the
            // machine during its short destroy delay.
            return interactable.WrapRequested && !interactable.Failed;
        }

        private void OnWrappingStarted(Gift gift)
        {
            elfAnimation?.PlayWrap();
            feedback?.Show("Wrapping started...");
        }

        private void OnWrappingCompleted(Gift gift)
        {
            if (gift == null) return;

            GiftType type = GiftType.Normal;
            GiftInteractable interactable = null;
            if (interactables.TryGetValue(gift.GiftId, out interactable) && interactable.handler != null)
                type = interactable.handler.Type;

            SpecialGiftHandler wrapHandler = interactable != null ? interactable.handler : null;
            ScoreEvent evt = type switch
            {
                GiftType.Cactus => ScoreEvent.CactusHandled,
                GiftType.Trumpet => ScoreEvent.TrumpetHandled,
                GiftType.Cat => ScoreEvent.CatHandled,
                GiftType.Puppy => ScoreEvent.PuppyHandled,
                GiftType.Ball => ScoreEvent.BallHandled,
                GiftType.Snowman => (wrapHandler is SnowmanHandler sm && sm.IsQuick) ? ScoreEvent.SnowmanQuickHandled : ScoreEvent.SnowmanHandled,
                _ => ScoreEvent.NormalGiftWrapped
            };

            if (score != null && score.AwardForGift(gift, evt))
                feedback?.Show($"+{score.Config.PointsFor(evt)} - {type} gift wrapped!");

            if (interactable != null && interactable.handler != null)
            {
                interactable.handler.Message -= OnHandlerMessage;
                interactable.handler.OnWrapped();
            }

            elfAnimation?.PlayHappy();
            stationArrival.Remove(gift.GiftId);
        }

        /// <summary>Called by CatHandler when the player wraps an uncalmed cat.</summary>
        public void OnGiftFailed(GiftInteractable interactable)
        {
            if (interactable == null || interactable.gift == null) return;
            Gift gift = interactable.gift;
            stationArrival.Remove(gift.GiftId);
            // Phase 08 (D11): keep the failed interactable registered (Failed=true) until the
            // object is destroyed, so GateForGift cannot default-open for it. Cleared on restart.
            feedback?.Show("The gift was ruined and removed from the line.");
            Destroy(gift.gameObject, 0.1f);
        }

        // ------------------------------------------------------------------
        // Patience / victory / timer
        // ------------------------------------------------------------------
        private void CheckStationPatience()
        {
            if (line == null) return;
            foreach (Gift gift in line.Gifts)
            {
                if (gift == null || gift.State == GiftState.Stored || gift.Processed)
                {
                    if (gift != null) stationArrival.Remove(gift.GiftId);
                    continue;
                }

                bool atStation = gift.State == GiftState.Positioning || gift.State == GiftState.ReadyToWrap;
                if (!atStation)
                {
                    stationArrival.Remove(gift.GiftId);
                    continue;
                }

                if (!stationArrival.ContainsKey(gift.GiftId))
                {
                    stationArrival[gift.GiftId] = Time.time;
                }
                else if (Time.time - stationArrival[gift.GiftId] > stationPatience)
                {
                    score?.AwardForGift(gift, ScoreEvent.MissedGift);
                    feedback?.Show("Gift missed - it fell off the line! (-100)");
                    if (interactables.TryGetValue(gift.GiftId, out GiftInteractable inter) && inter.handler != null)
                        inter.handler.OnMissed();
                    stationArrival.Remove(gift.GiftId);
                    interactables.Remove(gift.GiftId);
                    Destroy(gift.gameObject);
                }
            }
        }

        private void CheckVictory()
        {
            if (score != null && score.TotalScore >= victoryScore) gameState.Win();
        }

        private void OnTimerExpired()
        {
            feedback?.Show("Time is up!");
            gameState?.Lose();
        }

        // ------------------------------------------------------------------
        // Overall game state
        // ------------------------------------------------------------------
        private void OnGameStateChanged(GameState previous, GameState next)
        {
            bool freshRound = previous == GameState.MainMenu || previous == GameState.Ready
                              || previous == GameState.Victory || previous == GameState.GameOver;

            switch (next)
            {
                case GameState.Playing:
                    Time.timeScale = 1f;
                    if (freshRound) StartRound();
                    if (conveyor != null) conveyor.StartBelt();
                    if (timer != null)
                    {
                        if (freshRound) timer.StartTimer();
                        else timer.Resume();
                    }
                    if (playerInteraction != null) playerInteraction.InputEnabled = true;
                    if (player != null) player.ControlEnabled = true;
                    break;

                case GameState.Paused:
                    Time.timeScale = 0f;
                    timer?.Stop();
                    if (playerInteraction != null) playerInteraction.InputEnabled = false;
                    if (player != null) player.ControlEnabled = false;
                    break;

                case GameState.Victory:
                case GameState.GameOver:
                    conveyor?.StopBelt();
                    timer?.Stop();
                    if (playerInteraction != null) playerInteraction.InputEnabled = false;
                    if (player != null) player.ControlEnabled = false;
                    feedback?.Show(next == GameState.Victory
                        ? $"Victory! Final score: {(score != null ? score.TotalScore : 0)}"
                        : $"Game over. Final score: {(score != null ? score.TotalScore : 0)}");
                    break;

                case GameState.Ready:
                case GameState.MainMenu:
                    // Leaving Paused / Victory / GameOver must never leave time frozen.
                    Time.timeScale = 1f;
                    conveyor?.StopBelt();
                    timer?.Stop();
                    if (playerInteraction != null) playerInteraction.InputEnabled = false;
                    if (player != null) player.ControlEnabled = false;
                    break;
            }
        }

        private void StartRound()
        {
            roundElapsed = 0f;
            initializedGifts.Clear();
            interactables.Clear();
            stationArrival.Clear();
            score?.ResetScore();
            difficulty?.ResetDifficulty();
            catCompanion?.Hide();          // Phase 10: also resets cat animation state + rest position
            elfAnimation?.ResetForNewRound(); // Phase 10: restart from Victory/GameOver/Pause always returns the elf to Idle
            player?.ResetMotion();            // Phase 13: clear residual planar velocity on a fresh round
            machine?.AbortWrap();     // Phase 08 (D9): a mid-wrap restart must leave the machine idle
            storage?.ResetStorage();  // Phase 08 (D2): the rack must not stay occupied across rounds
            ClearAllGifts();
            feedback?.Show("Round started - wrap the gifts!");
        }

        private void ClearAllGifts()
        {
            if (line == null) return;
            line.ClearGifts();   // Phase 08 (D1): also empties the line's tracking list
        }
    }
}
