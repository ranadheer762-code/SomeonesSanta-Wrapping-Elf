using NUnit.Framework;
using UnityEngine;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay.Tests
{
    /// <summary>
    /// Logic tests for Phase 06 systems: scoring, difficulty, game states and
    /// special-gift handlers. These run in Play Mode context but need no frames.
    /// </summary>
    public class Phase06LogicTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("LogicTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root);
            Time.timeScale = 1f;
        }

        private T Create<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform);
            return go.AddComponent<T>();
        }

        private Gift CreateGift(int id)
        {
            var go = new GameObject("Gift");
            go.transform.SetParent(root.transform);
            var gift = go.AddComponent<Gift>();
            gift.SetId(id);
            return gift;
        }

        // ------------------------------------------------------------------
        // Scoring
        // ------------------------------------------------------------------
        [Test]
        public void Score_NormalGift_Awards100()
        {
            var score = Create<ScoreSystem>("Score");
            var gift = CreateGift(1);

            Assert.IsTrue(score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped));
            Assert.AreEqual(100, score.TotalScore);
            Assert.AreEqual(1, score.SuccessCount);
        }

        [Test]
        public void Score_DuplicateAward_Prevented()
        {
            var score = Create<ScoreSystem>("Score");
            var gift = CreateGift(2);

            Assert.IsTrue(score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped));
            Assert.IsFalse(score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped), "Second award for the same gift+event must be rejected");
            Assert.AreEqual(100, score.TotalScore);
        }

        [Test]
        public void Score_DifferentEventsOnSameGift_BothCount()
        {
            var score = Create<ScoreSystem>("Score");
            var gift = CreateGift(3);

            Assert.IsTrue(score.AwardForGift(gift, ScoreEvent.IncorrectWrapping));
            Assert.IsTrue(score.AwardForGift(gift, ScoreEvent.CactusHandled));
            Assert.AreEqual(-50 + 200, score.TotalScore);
        }

        [Test]
        public void Score_Penalties_Applied()
        {
            var score = Create<ScoreSystem>("Score");
            score.Penalize(ScoreEvent.IncorrectWrapping, "wrong");
            score.Penalize(ScoreEvent.MissedGift, "missed");
            score.Penalize(ScoreEvent.CatEscape, "escape");

            Assert.AreEqual(-50 - 100 - 150, score.TotalScore);
            Assert.AreEqual(3, score.PenaltyCount);
            Assert.AreEqual(1, score.MissedCount);
        }

        [Test]
        public void Score_CustomConfig_Used()
        {
            var score = Create<ScoreSystem>("Score");
            score.Configure(new ScoreConfig { normalGift = 250 });
            var gift = CreateGift(4);

            score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped);
            Assert.AreEqual(250, score.TotalScore);
        }

        [Test]
        public void Score_ResetClearsEverything()
        {
            var score = Create<ScoreSystem>("Score");
            var gift = CreateGift(5);
            score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped);
            score.ResetScore();

            Assert.AreEqual(0, score.TotalScore);
            Assert.IsTrue(score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped), "After reset the gift can be awarded again");
        }

        // ------------------------------------------------------------------
        // Difficulty
        // ------------------------------------------------------------------
        [Test]
        public void Difficulty_Progresses_AppliesSpeedAndSpawning()
        {
            var conveyor = Create<ConveyorSystem>("Conveyor");
            var lineGO = new GameObject("Line");
            lineGO.transform.SetParent(root.transform);
            var line = lineGO.AddComponent<WrappingLineManager>();
            var difficulty = Create<DifficultyManager>("Difficulty");
            difficulty.conveyor = conveyor;
            difficulty.line = line;

            difficulty.Evaluate(0f);
            Assert.AreEqual(0, difficulty.CurrentLevel);
            Assert.AreEqual(1.2f, conveyor.Speed, 0.001f);

            difficulty.Evaluate(50f);
            Assert.AreEqual(1, difficulty.CurrentLevel);
            Assert.AreEqual(1.5f, conveyor.Speed, 0.001f);
            Assert.AreEqual(4.5f, line.SpawnInterval, 0.001f);

            difficulty.Evaluate(160f);
            Assert.AreEqual(3, difficulty.CurrentLevel);
            Assert.AreEqual(2.0f, conveyor.Speed, 0.001f);
        }

        [Test]
        public void Difficulty_LevelChangeEvent_Fires()
        {
            var conveyor = Create<ConveyorSystem>("Conveyor");
            var difficulty = Create<DifficultyManager>("Difficulty");
            difficulty.conveyor = conveyor;

            int fired = 0;
            difficulty.LevelChanged += (idx, lvl) => fired++;
            difficulty.Evaluate(0f);
            difficulty.Evaluate(50f);
            difficulty.Evaluate(101f);

            Assert.AreEqual(3, fired, "One event per level change");
        }

        // ------------------------------------------------------------------
        // Game states
        // ------------------------------------------------------------------
        [Test]
        public void GameStates_FullTransitionChain()
        {
            var manager = Create<GameStateManager>("GameState");
            Assert.AreEqual(GameState.MainMenu, manager.State);

            manager.StartGame();
            Assert.AreEqual(GameState.Playing, manager.State);

            manager.Pause();
            Assert.AreEqual(GameState.Paused, manager.State);

            manager.Resume();
            Assert.AreEqual(GameState.Playing, manager.State);

            manager.Win();
            Assert.AreEqual(GameState.Victory, manager.State);

            manager.Restart();
            Assert.AreEqual(GameState.Ready, manager.State);

            manager.StartGame();
            Assert.AreEqual(GameState.Playing, manager.State);

            manager.Lose();
            Assert.AreEqual(GameState.GameOver, manager.State);
        }

        [Test]
        public void GameStates_InvalidTransitionsIgnored()
        {
            var manager = Create<GameStateManager>("GameState");
            manager.Pause();   // not playing
            Assert.AreEqual(GameState.MainMenu, manager.State);
            manager.Resume();  // not paused
            Assert.AreEqual(GameState.MainMenu, manager.State);
        }

        // ------------------------------------------------------------------
        // Special gift handlers
        // ------------------------------------------------------------------
        private (CactusHandler, GiftInteractable, ScoreSystem) CreateCactus()
        {
            var score = Create<ScoreSystem>("Score");
            var giftGO = new GameObject("CactusGift");
            giftGO.transform.SetParent(root.transform);
            var handler = giftGO.AddComponent<CactusHandler>();
            var inter = giftGO.AddComponent<GiftInteractable>();
            handler.Score = score;
            handler.Interactable = inter;
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.transform.SetParent(giftGO.transform);
            pad.SetActive(false);
            handler.paddingVisual = pad;
            return (handler, inter, score);
        }

        [Test]
        public void Cactus_RequiresPadding()
        {
            var (handler, _, _) = CreateCactus();
            Assert.IsFalse(handler.IsReady);

            handler.Interact();
            Assert.IsTrue(handler.IsReady, "Cactus is ready after padding");
            Assert.IsTrue(handler.paddingVisual.activeSelf, "Padding visual must be shown");
        }

        [Test]
        public void Cactus_WrongWrap_Penalty()
        {
            var (handler, _, score) = CreateCactus();
            handler.OnWrongWrap();
            Assert.AreEqual(-50, score.TotalScore);
            Assert.IsFalse(handler.IsReady);
        }

        [Test]
        public void Trumpet_RequiresLongBox()
        {
            var score = Create<ScoreSystem>("Score");
            var giftGO = new GameObject("TrumpetGift");
            giftGO.transform.SetParent(root.transform);
            var handler = giftGO.AddComponent<TrumpetHandler>();
            handler.Score = score;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(giftGO.transform);
            box.SetActive(false);
            handler.longBoxVisual = box;

            Assert.IsFalse(handler.IsReady);
            handler.Interact();
            Assert.IsTrue(handler.IsReady);
            Assert.IsTrue(box.activeSelf);

            handler.OnWrongWrap();   // even after ready, a direct wrong-wrap call is a penalty path
            Assert.AreEqual(-50, score.TotalScore);
        }

        [Test]
        public void Cat_RequiresCalmingHits()
        {
            var giftGO = new GameObject("CatGift");
            giftGO.transform.SetParent(root.transform);
            var handler = giftGO.AddComponent<CatHandler>();
            handler.calmHitsRequired = 3;

            handler.Interact();
            handler.Interact();
            Assert.IsFalse(handler.IsReady);
            handler.Interact();
            Assert.IsTrue(handler.IsReady, "Cat is calm after 3 interactions");
            Assert.AreEqual(3, handler.CalmHits);
        }

        [Test]
        public void Cat_WrongWrap_EscapePenaltyAndFailure()
        {
            var score = Create<ScoreSystem>("Score");
            var giftGO = new GameObject("CatGift");
            giftGO.transform.SetParent(root.transform);
            var handler = giftGO.AddComponent<CatHandler>();
            var inter = giftGO.AddComponent<GiftInteractable>();
            handler.Score = score;
            handler.Interactable = inter;

            handler.OnWrongWrap();
            Assert.AreEqual(-150, score.TotalScore);
            Assert.IsTrue(inter.Failed, "Gift must be marked failed after the cat escapes");
        }
    }
}
