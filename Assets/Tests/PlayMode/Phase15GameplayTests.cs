using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay.Tests
{
    /// <summary>
    /// Phase 15 gameplay interaction tests for the rebellious gifts added in Phase 14C:
    /// Wiggly Puppy (E x3 combo, bolt on wrong wrap), Bouncing Ball (E only when low, twice),
    /// Melting Snowman (quick bonus / melt penalty) and the score table for those events.
    /// Uses the same self-contained gameplay harness as the Phase 08 completion tests.
    /// </summary>
    public class Phase15GameplayTests
    {
        private GameObject root;
        private WrappingLineManager line;
        private ConveyorSystem conveyor;
        private WrappingMachine machine;
        private GiftStorage storage;
        private ScoreSystem score;
        private GameTimer timer;
        private DifficultyManager difficulty;
        private GameStateManager gameState;
        private GameplayFeedback feedback;
        private GameDirector director;
        private Gift giftPrefab;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            root = new GameObject("Phase15GameplayTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root);
            Time.timeScale = 1f;
        }

        private static IEnumerator WaitUntilReal(System.Func<bool> condition, float timeout, string what)
        {
            float start = Time.unscaledTime;
            while (!condition())
            {
                if (Time.unscaledTime - start > timeout) Assert.Fail("Timed out after " + timeout + "s waiting for: " + what);
                yield return null;
            }
        }

        private static IEnumerator WaitReal(float seconds)
        {
            float t = Time.unscaledTime;
            while (Time.unscaledTime - t < seconds) yield return null;
        }

        private Gift CreateGiftPrefab()
        {
            var prefabGO = new GameObject("GiftPrefab");
            prefabGO.transform.SetParent(root.transform);
            var gift = prefabGO.AddComponent<Gift>();
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(prefabGO.transform);
            body.transform.localScale = Vector3.one * 0.45f;
            prefabGO.AddComponent<BoxCollider>();
            var rb = prefabGO.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "PaperLayer";
            Object.Destroy(paper.GetComponent<Collider>());
            paper.transform.SetParent(prefabGO.transform);
            paper.transform.localScale = Vector3.one * 0.5f;
            paper.SetActive(false);
            var ribbon = new GameObject("RibbonRoot");
            ribbon.transform.SetParent(prefabGO.transform);
            var stripA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(stripA.GetComponent<Collider>());
            stripA.transform.SetParent(ribbon.transform);
            stripA.transform.localScale = new Vector3(1.1f, 0.1f, 1.1f);
            var stripB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(stripB.GetComponent<Collider>());
            stripB.transform.SetParent(ribbon.transform);
            stripB.transform.localScale = new Vector3(0.1f, 1.1f, 1.1f);
            ribbon.SetActive(false);
            gift.SetupVisuals(paper, ribbon);
            prefabGO.SetActive(false);
            return gift;
        }

        private void BuildGame()
        {
            var conveyorGO = new GameObject("Conveyor");
            conveyorGO.transform.SetParent(root.transform);
            conveyor = conveyorGO.AddComponent<ConveyorSystem>();
            conveyor.Speed = 3f;

            var machineGO = new GameObject("Machine");
            machineGO.transform.SetParent(root.transform);
            machine = machineGO.AddComponent<WrappingMachine>();
            var arm = new GameObject("Arm"); arm.transform.SetParent(machineGO.transform);
            var roller = new GameObject("Roller"); roller.transform.SetParent(machineGO.transform);
            machine.Configure(arm.transform, roller.transform);
            machine.ConfigureTimings(0.05f, 0.1f, 0.05f);

            var storageGO = new GameObject("Storage");
            storageGO.transform.SetParent(root.transform);
            storage = storageGO.AddComponent<GiftStorage>();
            var slots = new Transform[6];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new GameObject("Slot_" + i);
                slot.transform.SetParent(storageGO.transform);
                slot.transform.position = new Vector3(9f + i, 0f, 0f);
                slots[i] = slot.transform;
            }
            storage.Configure(slots);

            Transform entry = new GameObject("Entry").transform; entry.SetParent(root.transform); entry.position = Vector3.zero;
            Transform wrap = new GameObject("Wrap").transform; wrap.SetParent(root.transform); wrap.position = new Vector3(3f, 0f, 0f);
            Transform exit = new GameObject("Exit").transform; exit.SetParent(root.transform); exit.position = new Vector3(6f, 0f, 0f);

            giftPrefab = CreateGiftPrefab();
            var lineGO = new GameObject("Line");
            lineGO.transform.SetParent(root.transform);
            line = lineGO.AddComponent<WrappingLineManager>();
            line.Configure(conveyor, machine, storage, giftPrefab, entry, wrap, exit);
            line.SpawnInterval = 999f;
            line.MaxGifts = 6;
            conveyor.StartBelt();

            var scoreGO = new GameObject("Score"); scoreGO.transform.SetParent(root.transform); score = scoreGO.AddComponent<ScoreSystem>();
            var timerGO = new GameObject("Timer"); timerGO.transform.SetParent(root.transform); timer = timerGO.AddComponent<GameTimer>();
            var difficultyGO = new GameObject("Difficulty"); difficultyGO.transform.SetParent(root.transform); difficulty = difficultyGO.AddComponent<DifficultyManager>();
            difficulty.conveyor = conveyor; difficulty.line = line;
            var stateGO = new GameObject("GameState"); stateGO.transform.SetParent(root.transform); gameState = stateGO.AddComponent<GameStateManager>();
            var feedbackGO = new GameObject("Feedback"); feedbackGO.transform.SetParent(root.transform); feedback = feedbackGO.AddComponent<GameplayFeedback>();
            var directorGO = new GameObject("Director"); directorGO.transform.SetParent(root.transform); director = directorGO.AddComponent<GameDirector>();
            director.line = line; director.conveyor = conveyor; director.machine = machine; director.storage = storage;
            director.gameState = gameState; director.timer = timer; director.score = score; director.difficulty = difficulty; director.feedback = feedback;
            director.Wire();
        }

        private IEnumerator SpawnAndReachStation(GiftType type, System.Action<Gift, GiftInteractable, SpecialGiftHandler> onReady)
        {
            director.ForcedNextType = type;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift != null && gift.GetComponent<GiftInteractable>() != null, 5f, type + " initialized");
            var inter = gift.GetComponent<GiftInteractable>();
            var handler = inter.handler;
            Assert.IsNotNull(handler, type + " handler must be attached");
            Assert.AreEqual(type, handler.Type, type + " handler type");
            yield return WaitUntilReal(() => gift.State == GiftState.ReadyToWrap, 25f, type + " reaches the wrapping station");
            onReady(gift, inter, handler);
        }

        [Test]
        public void ScoreTable_RebelliousGiftValues()
        {
            var cfg = new ScoreConfig();
            Assert.AreEqual(300, cfg.PointsFor(ScoreEvent.PuppyHandled), "Puppy handled");
            Assert.AreEqual(250, cfg.PointsFor(ScoreEvent.BallHandled), "Ball handled");
            Assert.AreEqual(200, cfg.PointsFor(ScoreEvent.SnowmanHandled), "Snowman handled (slow)");
            Assert.AreEqual(250, cfg.PointsFor(ScoreEvent.SnowmanQuickHandled), "Snowman handled (quick bonus)");
            Assert.AreEqual(-100, cfg.PointsFor(ScoreEvent.SnowmanMelted), "Snowman melted penalty");
            Assert.AreEqual(-150, cfg.PointsFor(ScoreEvent.RebelEscape), "Rebellious gift escape penalty");
        }

        [UnityTest]
        public IEnumerator Puppy_ThreeQuickPets_Settle_ThenWrapAwards300()
        {
            BuildGame(); gameState.StartGame(); yield return null;
            Gift gift = null; GiftInteractable inter = null; PuppyHandler h = null;
            yield return SpawnAndReachStation(GiftType.Puppy, (g, i, hh) => { gift = g; inter = i; h = (PuppyHandler)hh; });
            Assert.AreEqual(0, h.Hits, "Puppy starts unsettled");
            Assert.IsTrue(inter.CanPrimary, "Unsettled puppy offers the primary (E) interaction");
            Assert.IsNotNull(h.visual, "Procedural rebellious-gift visual must be attached");

            // wrong wrap before settling: the puppy bolts (+ penalty, gift failed)
            Assert.AreEqual(0, score.TotalScore);
            inter.WrapInteract();
            yield return null;
            Assert.AreEqual(-150, score.TotalScore, "Wrapping the puppy before it is settled must penalise RebelEscape (-150)");
            Assert.IsTrue(inter.Failed, "Puppy gift must fail after bolting");
            // GameDirector.OnGiftFailed destroys the bolted gift object (0.1 s delay)
            yield return WaitUntilReal(() => gift == null, 3f, "a bolted puppy is removed from the line");
            Assert.IsTrue(gift == null, "A bolted puppy is removed from the line");
            Assert.AreEqual(0, score.SuccessCount, "No success counted for the escape");

            // second puppy: settle with three quick E presses and wrap cleanly
            yield return SpawnAndReachStation(GiftType.Puppy, (g, i, hh) => { gift = g; inter = i; h = (PuppyHandler)hh; });
            int before = score.TotalScore;
            inter.PrimaryInteract(); yield return null;
            Assert.AreEqual(1, h.Hits, "One pet");
            inter.PrimaryInteract(); yield return null;
            Assert.AreEqual(2, h.Hits, "Two pets");
            Assert.IsFalse(h.IsReady, "Two pets are not enough");
            inter.PrimaryInteract(); yield return null;
            Assert.AreEqual(3, h.Hits, "Three pets");
            Assert.IsTrue(h.IsReady, "Three quick pets settle the puppy");
            Assert.IsFalse(inter.CanPrimary, "Settled puppy has no further primary step");

            inter.WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "puppy stored");
            yield return WaitReal(0.2f);
            Assert.AreEqual(before + 300, score.TotalScore, "Settled puppy wrap awards +300");
            Assert.AreEqual(1, score.SuccessCount, "One successful wrap counted");
        }

        [UnityTest]
        public IEnumerator Puppy_SlowPetting_ComboResets()
        {
            BuildGame(); gameState.StartGame(); yield return null;
            Gift gift = null; GiftInteractable inter = null; PuppyHandler h = null;
            yield return SpawnAndReachStation(GiftType.Puppy, (g, i, hh) => { gift = g; inter = i; h = (PuppyHandler)hh; });
            h.comboWindow = 0.3f; // speed up the test (documented production value is 1.8 s)
            inter.PrimaryInteract(); yield return null;
            inter.PrimaryInteract(); yield return null;
            Assert.AreEqual(2, h.Hits, "Two quick pets");
            yield return WaitReal(0.5f);
            Assert.AreEqual(0, h.Hits, "Pets outside the combo window reset the puppy");
            Assert.IsFalse(h.IsReady, "Reset puppy is not settled");
            // now three within the (short) window
            inter.PrimaryInteract(); yield return null;
            inter.PrimaryInteract(); yield return null;
            inter.PrimaryInteract(); yield return null;
            Assert.IsTrue(h.IsReady, "Three quick pets after a reset settle the puppy");
        }

        [UnityTest]
        public IEnumerator Ball_CountsOnlyLowCatches_ThenWrapAwards250()
        {
            BuildGame(); gameState.StartGame(); yield return null;
            Gift gift = null; GiftInteractable inter = null; BallHandler h = null;
            yield return SpawnAndReachStation(GiftType.Ball, (g, i, hh) => { gift = g; inter = i; h = (BallHandler)hh; });
            Assert.IsNotNull(h.visual, "Ball visual must be attached");
            Assert.AreEqual(0, h.Catches, "Ball starts uncaught");

            // Wait for a high point of the bounce: pressing E there must NOT count
            yield return WaitUntilReal(() => h.visual.BallHeightNorm > h.lowThreshold + 0.05f, 4f, "ball at the top of its bounce");
            inter.PrimaryInteract();
            yield return null;
            Assert.AreEqual(0, h.Catches, "E while the ball is high must not count");

            // Catch twice at the low part of the bounce
            for (int c = 1; c <= 2; c++)
            {
                yield return WaitUntilReal(() => h.visual.BallHeightNorm <= h.lowThreshold, 4f, "ball low (" + c + ")");
                inter.PrimaryInteract();
                yield return null;
                Assert.AreEqual(c, h.Catches, "Low catch " + c + " counted");
            }
            Assert.IsTrue(h.IsReady, "Two low catches stabilise the ball");

            // wrapping the ball before it is stable bolts it
            // (checked on a second ball below)
            inter.WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "ball stored");
            yield return WaitReal(0.2f);
            Assert.AreEqual(250, score.TotalScore, "Stabilised ball wrap awards +250");

            int before = score.TotalScore;
            Gift gift2 = null; GiftInteractable inter2 = null; BallHandler h2 = null;
            yield return SpawnAndReachStation(GiftType.Ball, (g, i, hh) => { gift2 = g; inter2 = i; h2 = (BallHandler)hh; });
            inter2.WrapInteract();
            yield return null;
            Assert.AreEqual(before - 150, score.TotalScore, "Wrapping a loose ball penalises RebelEscape (-150)");
            Assert.IsTrue(inter2.Failed, "Loose ball bounces out of play");
        }

        [UnityTest]
        public IEnumerator Snowman_QuickWrap_Awards250_AndSlowWrapAwards200()
        {
            BuildGame(); gameState.StartGame(); yield return null;

            // Quick wrap: snowman is ready immediately and wrapped inside the first half of the melt time
            Gift gift = null; GiftInteractable inter = null; SnowmanHandler h = null;
            yield return SpawnAndReachStation(GiftType.Snowman, (g, i, hh) => { gift = g; inter = i; h = (SnowmanHandler)hh; });
            Assert.IsTrue(h.IsReady, "Snowman is ready to wrap at once");
            Assert.IsTrue(h.IsQuick, "Just arrived -> still in the quick window");
            inter.WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "snowman stored");
            yield return WaitReal(0.2f);
            Assert.AreEqual(250, score.TotalScore, "Quick snowman wrap awards the +250 quick bonus");

            // Slow wrap: let the melt pass the quick half, then wrap inside the melt time -> +200
            int before = score.TotalScore;
            Gift gift2 = null; GiftInteractable inter2 = null; SnowmanHandler h2 = null;
            yield return SpawnAndReachStation(GiftType.Snowman, (g, i, hh) => { gift2 = g; inter2 = i; h2 = (SnowmanHandler)hh; });
            h2.meltDuration = 2.0f; // documented production value 16 s; shortened so the test covers the slow half
            yield return WaitUntilReal(() => h2.MeltFraction > 0.6f && h2.MeltFraction < 0.95f, 4f, "snowman past the quick half");
            inter2.WrapInteract();
            yield return WaitUntilReal(() => gift2.State == GiftState.Stored, 25f, "slow snowman stored");
            yield return WaitReal(0.2f);
            Assert.AreEqual(before + 200, score.TotalScore, "Slow snowman wrap awards +200");
        }

        [UnityTest]
        public IEnumerator Snowman_MeltsCompletely_PenaltyMinus100_AndFails()
        {
            BuildGame(); gameState.StartGame(); yield return null;
            Gift gift = null; GiftInteractable inter = null; SnowmanHandler h = null;
            yield return SpawnAndReachStation(GiftType.Snowman, (g, i, hh) => { gift = g; inter = i; h = (SnowmanHandler)hh; });
            h.meltDuration = 0.8f; // shortened for the test (production value 16 s)
            yield return WaitUntilReal(() => inter.Failed, 4f, "snowman melts into a puddle");
            yield return null;
            Assert.AreEqual(-100, score.TotalScore, "Melting completely penalises SnowmanMelted (-100)");
            // GameDirector.OnGiftFailed destroys the melted snowman object (0.1 s delay)
            yield return WaitUntilReal(() => gift == null, 3f, "the melted snowman is removed from the line");
            Assert.IsTrue(gift == null, "Melted snowman is removed from the line");
            Assert.AreEqual(0, score.SuccessCount, "No success counted for the melted snowman");
            Assert.GreaterOrEqual(h.MeltFraction, 0.999f, "Melt fraction reaches 1");
        }
    }
}
