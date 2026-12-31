using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Phase08.Tests
{
    /// <summary>
    /// Phase 08 gameplay-completion PlayMode tests.
    /// Red/green design: the D1/D2/D3/D9 tests FAIL against the unfixed Phase 07 gameplay
    /// code and PASS after the Phase 08 repairs (spawn continuation, storage reset,
    /// rack recycling / exit cleanup, restart-during-wrap machine abort).
    /// Harness mirrors Phase06GameplayTests.BuildGame so both suites coexist.
    /// Automatic spawning is disabled (SpawnInterval=999) unless a test explicitly needs it.
    /// </summary>
    public class Phase08GameplayCompletionTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Phase08TestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root);
            Time.timeScale = 1f;
        }

        private IEnumerator WaitUntilReal(System.Func<bool> condition, float timeout, string what)
        {
            float start = Time.unscaledTime;
            while (!condition())
            {
                if (Time.unscaledTime - start > timeout)
                    Assert.Fail($"Timed out after {timeout}s waiting for: {what}");
                yield return null;
            }
        }

        private IEnumerator WaitReal(float seconds)
        {
            float t = Time.unscaledTime;
            while (Time.unscaledTime - t < seconds) yield return null;
        }

        // ------------------------------------------------------------------ harness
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

        private void BuildLineOnly(bool withStorage = true, float spawnInterval = 999f, int maxGifts = 2, int slotCount = 4)
        {
            var conveyorGO = new GameObject("Conveyor");
            conveyorGO.transform.SetParent(root.transform);
            conveyor = conveyorGO.AddComponent<ConveyorSystem>();
            conveyor.Speed = 3f;

            var machineGO = new GameObject("Machine");
            machineGO.transform.SetParent(root.transform);
            machine = machineGO.AddComponent<WrappingMachine>();
            var arm = new GameObject("Arm");
            arm.transform.SetParent(machineGO.transform);
            var roller = new GameObject("Roller");
            roller.transform.SetParent(machineGO.transform);
            machine.Configure(arm.transform, roller.transform);
            machine.ConfigureTimings(0.05f, 0.1f, 0.05f);

            var storageGO = new GameObject("Storage");
            storageGO.transform.SetParent(root.transform);
            storage = storageGO.AddComponent<GiftStorage>();
            if (withStorage)
            {
                var slots = new Transform[slotCount];
                for (int i = 0; i < slotCount; i++)
                {
                    var slot = new GameObject($"Slot_{i}");
                    slot.transform.SetParent(storageGO.transform);
                    slot.transform.position = new Vector3(9f + i, 0f, 0f);
                    slots[i] = slot.transform;
                }
                storage.Configure(slots);
            }
            else
            {
                storage.Configure(new Transform[0]);   // no slots: Store always fails
            }

            Transform entry = new GameObject("Entry").transform;
            entry.SetParent(root.transform);
            entry.position = Vector3.zero;
            Transform wrap = new GameObject("Wrap").transform;
            wrap.SetParent(root.transform);
            wrap.position = new Vector3(3f, 0f, 0f);
            Transform exit = new GameObject("Exit").transform;
            exit.SetParent(root.transform);
            exit.position = new Vector3(6f, 0f, 0f);

            giftPrefab = CreateGiftPrefab();

            var lineGO = new GameObject("Line");
            lineGO.transform.SetParent(root.transform);
            line = lineGO.AddComponent<WrappingLineManager>();
            line.Configure(conveyor, machine, storage, giftPrefab, entry, wrap, exit);
            line.SpawnInterval = spawnInterval;
            line.MaxGifts = maxGifts;
            conveyor.StartBelt();
        }

        private void BuildGame()
        {
            BuildLineOnly(true, 999f, 6);

            var scoreGO = new GameObject("Score");
            scoreGO.transform.SetParent(root.transform);
            score = scoreGO.AddComponent<ScoreSystem>();

            var timerGO = new GameObject("Timer");
            timerGO.transform.SetParent(root.transform);
            timer = timerGO.AddComponent<GameTimer>();

            var difficultyGO = new GameObject("Difficulty");
            difficultyGO.transform.SetParent(root.transform);
            difficulty = difficultyGO.AddComponent<DifficultyManager>();
            difficulty.conveyor = conveyor;
            difficulty.line = line;

            var stateGO = new GameObject("GameState");
            stateGO.transform.SetParent(root.transform);
            gameState = stateGO.AddComponent<GameStateManager>();

            var feedbackGO = new GameObject("Feedback");
            feedbackGO.transform.SetParent(root.transform);
            feedback = feedbackGO.AddComponent<GameplayFeedback>();

            var directorGO = new GameObject("Director");
            directorGO.transform.SetParent(root.transform);
            director = directorGO.AddComponent<GameDirector>();
            director.line = line;
            director.conveyor = conveyor;
            director.machine = machine;
            director.storage = storage;
            director.gameState = gameState;
            director.timer = timer;
            director.score = score;
            director.difficulty = difficulty;
            director.feedback = feedback;
            director.Wire();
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

        // ==================================================================
        // D1 — spawn continuation (RED before fix, GREEN after)
        // Uses NATURAL spawning: manual SpawnGift() bypasses the buggy gate.
        // ==================================================================
        [UnityTest]
        public IEnumerator D1_SpawningContinuesAfterMaxGiftsStored()
        {
            BuildLineOnly(true, 0.4f, 2);   // natural spawning every 0.4s, concurrent cap 2

            // more than maxGifts(2) gifts must reach storage over time
            yield return WaitUntilReal(() => storage.Count >= 3, 40f,
                "spawning to continue past the maxGifts cap (D1)");
            Assert.GreaterOrEqual(storage.Count, 3, "Storage must receive gifts from more than maxGifts spawns (D1)");
        }

        // ==================================================================
        // D2 — storage reset between rounds (RED before fix, GREEN after)
        // ==================================================================
        [UnityTest]
        public IEnumerator D2_StorageResetsWhenRoundRestarts()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<GiftInteractable>() != null, 5f, "gift init");
            yield return WaitUntilReal(() => gift.State == GiftState.ReadyToWrap || gift.State == GiftState.Wrapping, 20f, "gift at station");
            gift.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "gift stored");
            Assert.AreEqual(1, storage.Count, "One gift stored in round 1");

            gameState.Restart();
            gameState.StartGame();
            yield return null;
            yield return null;

            Assert.AreEqual(0, storage.Count, "Storage must be empty after restart (D2)");
            Assert.AreEqual(0, score.TotalScore, "Score reset");

            // and the rack must accept a new gift again
            director.ForcedNextType = GiftType.Normal;
            Gift gift2 = line.SpawnGift();
            yield return WaitUntilReal(() => gift2.GetComponent<GiftInteractable>() != null, 5f, "gift2 init");
            yield return WaitUntilReal(() => gift2.State == GiftState.ReadyToWrap || gift2.State == GiftState.Wrapping, 20f, "gift2 at station");
            gift2.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntilReal(() => gift2.State == GiftState.Stored, 25f, "gift2 stored");
            Assert.AreEqual(1, storage.Count, "Storage must accept a new gift after restart (D2)");
            Assert.AreEqual(100, score.TotalScore, "Second round scores normally");
        }

        // ==================================================================
        // D3 — rack recycling when full (RED before fix, GREEN after)
        // ==================================================================
        [UnityTest]
        public IEnumerator D3_RackRecyclesOldestGiftWhenFull()
        {
            BuildLineOnly(true, 999f, 2);

            var kept = new List<Gift>();
            for (int i = 0; i < 5; i++)
            {
                Gift g = line.SpawnGift();
                kept.Add(g);
                float t = Time.unscaledTime;
                while (g != null && g.State != GiftState.Stored)
                {
                    if (Time.unscaledTime - t > 20f) Assert.Fail($"Gift #{g.GiftId} never stored (state={g.State})");
                    yield return null;
                }
                yield return WaitReal(0.15f);
            }

            Assert.AreEqual(4, storage.Count, "Rack capacity is 4 - oldest must have been delivered");
            Assert.IsNull(kept[0], "Oldest stored gift must have been delivered (destroyed) after recycle (D3)");
            Assert.IsNotNull(kept[4], "Newest gift must exist");
            Assert.IsTrue(storage.Stored.ContainsKey(kept[4].GiftId), "Newest gift must occupy the rack");
            // Every gift must be accounted for: either delivered (oldest, destroyed) or
            // stored in the rack. A released gift left sliding down the belt would be neither.
            foreach (Gift g in kept)
            {
                Assert.IsTrue(g == null || g.State == GiftState.Stored,
                    "Gift must be delivered or stored - nothing may slide away (D3)");
            }
        }

        // ==================================================================
        // D3 fallback — storage unavailable: released gift is destroyed at exit
        // ==================================================================
        [UnityTest]
        public IEnumerator D3_ReleasedGiftDestroyedWhenStorageUnavailable()
        {
            BuildLineOnly(false, 999f, 2);   // storage configured with zero slots

            Gift g = line.SpawnGift();
            float t0 = Time.unscaledTime;
            while (g != null && g.State != GiftState.Released)
            {
                if (Time.unscaledTime - t0 > 20f) Assert.Fail("Gift never released");
                yield return null;
            }
            yield return WaitUntilReal(() => g == null, 10f, "released gift destroyed at exit when storage unavailable (D3)");
            Assert.IsNull(g, "Gift must be destroyed at the exit when storage cannot take it");
        }

        // ==================================================================
        // D9 — restart during wrapping aborts the machine cleanly
        // ==================================================================
        [UnityTest]
        public IEnumerator D9_RestartDuringWrapping_UnjamsMachine()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<GiftInteractable>() != null, 5f, "gift init");
            yield return WaitUntilReal(() => gift.State == GiftState.ReadyToWrap || gift.State == GiftState.Wrapping, 20f, "gift at station");
            gift.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntilReal(() => machine.Busy, 10f, "machine started wrapping");

            // restart mid-wrap
            gameState.Restart();
            gameState.StartGame();
            yield return null;
            yield return null;

            Assert.IsFalse(machine.Busy, "Machine must not stay busy after a mid-wrap restart (D9)");
            Assert.AreEqual(0, score.TotalScore, "Score reset after restart");
            Assert.AreEqual(0, storage.Count, "Storage reset after restart");

            // the machine must be usable again in the new round
            director.ForcedNextType = GiftType.Normal;
            Gift gift2 = line.SpawnGift();
            yield return WaitUntilReal(() => gift2.GetComponent<GiftInteractable>() != null, 5f, "gift2 init");
            yield return WaitUntilReal(() => gift2.State == GiftState.ReadyToWrap || gift2.State == GiftState.Wrapping, 20f, "gift2 at station");
            gift2.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntilReal(() => gift2.State == GiftState.Stored, 25f, "gift2 stored - machine recovered");
            Assert.AreEqual(100, score.TotalScore, "Machine wraps again after mid-wrap restart");
        }

        // ==================================================================
        // Duplicate scoring protection (integration)
        // ==================================================================
        [UnityTest]
        public IEnumerator Scoring_NoDuplicateAward_ForOneWrap()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<GiftInteractable>() != null, 5f, "gift init");
            yield return WaitUntilReal(() => gift.State == GiftState.ReadyToWrap || gift.State == GiftState.Wrapping, 20f, "gift at station");
            gift.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "gift stored");

            Assert.AreEqual(100, score.TotalScore, "Exactly one normal-wrap award");
            bool second = score.AwardForGift(gift, ScoreEvent.NormalGiftWrapped);
            Assert.IsFalse(second, "Duplicate award must be rejected");
            Assert.AreEqual(100, score.TotalScore, "Score unchanged after duplicate attempt");
            yield return WaitReal(0.5f);
            Assert.AreEqual(100, score.TotalScore, "Score still stable");
        }

        // ==================================================================
        // Repeated preparation presses are idempotent (no repeated penalty)
        // ==================================================================
        [UnityTest]
        public IEnumerator SpecialGift_RepeatedPrimaryPresses_Idempotent()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Cactus;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<CactusHandler>() != null, 5f, "cactus handler");
            var inter = gift.GetComponent<GiftInteractable>();
            var handler = gift.GetComponent<CactusHandler>();

            for (int i = 0; i < 5; i++)
            {
                inter.PrimaryInteract();
                yield return null;
            }
            Assert.IsTrue(handler.IsReady, "Cactus prepared");
            Assert.AreEqual(0, score.TotalScore, "Repeated E presses must not score or penalise");

            inter.WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "cactus stored");
            inter.WrapInteract();   // second press on the same (already wrapped) gift
            yield return WaitReal(0.5f);
            Assert.AreEqual(200, score.TotalScore, "Cactus wrapped exactly once (+200)");
        }

        // ==================================================================
        // Unprepared special wrap attempt is blocked and penalised once
        // ==================================================================
        [UnityTest]
        public IEnumerator SpecialGift_UnpreparedWrap_BlockedThenAllowed()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Trumpet;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<TrumpetHandler>() != null, 5f, "trumpet handler");
            var inter = gift.GetComponent<GiftInteractable>();
            var handler = gift.GetComponent<TrumpetHandler>();

            yield return WaitUntilReal(() => gift.State == GiftState.Positioning || gift.State == GiftState.ReadyToWrap, 20f, "trumpet at station");

            inter.WrapInteract();   // wrong: no long box yet
            Assert.AreEqual(-50, score.TotalScore, "Wrong wrap penalised");
            Assert.IsFalse(inter.WrapRequested, "Wrap must stay blocked");
            Assert.IsFalse(machine.Busy, "Machine must not start");
            Assert.IsFalse(gift.Processed, "Gift must not be processed");

            inter.PrimaryInteract();  // long box
            Assert.IsTrue(handler.IsReady);
            inter.WrapInteract();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "trumpet stored");
            Assert.AreEqual(-50 + 200, score.TotalScore, "Penalty then correct bonus");
        }

        // ==================================================================
        // Pause during wrapping freezes the machine and resumes cleanly
        // ==================================================================
        [UnityTest]
        public IEnumerator PauseDuringWrapping_FreezesThenCompletes()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<GiftInteractable>() != null, 5f, "gift init");
            yield return WaitUntilReal(() => gift.State == GiftState.ReadyToWrap || gift.State == GiftState.Wrapping, 20f, "gift at station");
            gift.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntilReal(() => machine.Busy, 10f, "wrapping started");

            float progressAtPause = machine.Progress;
            gameState.Pause();
            yield return WaitReal(0.5f);
            Assert.AreEqual(progressAtPause, machine.Progress, 0.0001f, "Machine progress frozen while paused");
            Assert.AreEqual(GiftState.Wrapping, gift.State, "Gift stays in Wrapping while paused");

            gameState.Resume();
            yield return WaitUntilReal(() => gift.State == GiftState.Stored, 25f, "wrap completes after resume");
            Assert.AreEqual(100, score.TotalScore, "Score awarded exactly once after pause/resume");
        }

        // ==================================================================
        // Game Over during a special interaction
        // ==================================================================
        [UnityTest]
        public IEnumerator GameOverDuringSpecialInteraction_NoCrash()
        {
            BuildGame();
            timer.Configure(30f);
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Cat;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<CatHandler>() != null, 5f, "cat handler");
            var inter = gift.GetComponent<GiftInteractable>();
            var handler = gift.GetComponent<CatHandler>();

            yield return WaitUntilReal(() => gift.State == GiftState.Positioning || gift.State == GiftState.ReadyToWrap, 20f, "cat at station");
            inter.PrimaryInteract();
            inter.PrimaryInteract();   // 2/3 hits - cat still angry
            Assert.AreEqual(2, handler.CalmHits);

            timer.Configure(0.3f);     // expire now, mid-calming
            yield return WaitUntilReal(() => gameState.State == GameState.GameOver, 10f, "game over");
            Assert.AreEqual(GameState.GameOver, gameState.State);

            // restart must work cleanly afterwards
            gameState.Restart();
            gameState.StartGame();
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Playing, gameState.State, "Playing again after Game Over");
            Assert.AreEqual(0, score.TotalScore);
            Assert.AreEqual(0, storage.Count);
            director.ForcedNextType = GiftType.Normal;
            Gift g2 = line.SpawnGift();
            yield return WaitUntilReal(() => g2.GetComponent<GiftInteractable>() != null, 5f, "post-gameover spawn");
            Assert.IsNotNull(g2, "Line still spawns after Game Over during special interaction");
        }

        // ==================================================================
        // Multiple gifts: each initialised exactly once (no duplicate detection)
        // ==================================================================
        [UnityTest]
        public IEnumerator MultipleGifts_EachInitialisedExactlyOnce()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            int initEvents = 0;
            director.GiftInitialized += (g, t) => initEvents++;

            var spawned = new List<Gift>();
            for (int i = 0; i < 3; i++)
            {
                director.ForcedNextType = GiftType.Normal;
                spawned.Add(line.SpawnGift());
                yield return null;
            }

            yield return WaitUntilReal(() =>
            {
                int ready = 0;
                foreach (var g in spawned) if (g != null && g.GetComponent<GiftInteractable>() != null) ready++;
                return ready == 3;
            }, 10f, "three gifts initialised");

            Assert.AreEqual(3, initEvents, "Exactly one GiftInitialized event per gift");
            var ids = new HashSet<int>();
            foreach (var g in spawned) Assert.IsTrue(ids.Add(g.GiftId), "Gift ids unique");
            yield return WaitReal(0.3f);
            Assert.AreEqual(3, initEvents, "No gift initialised twice");
        }

        // ==================================================================
        // Missed special gift: patience penalty, cleanup, no crash
        // ==================================================================
        [UnityTest]
        public IEnumerator MissedSpecialGift_PenaltyAndCleanup()
        {
            BuildGame();
            director.stationPatience = 0.4f;
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Cactus;
            Gift gift = line.SpawnGift();
            yield return WaitUntilReal(() => gift.GetComponent<CactusHandler>() != null, 5f, "cactus handler");
            yield return WaitUntilReal(() => gift.State == GiftState.Positioning || gift.State == GiftState.ReadyToWrap, 20f, "cactus at station");

            // never prepare, never wrap: patience must expire
            yield return WaitUntilReal(() => gift == null || gift.State == GiftState.Stored, 15f, "missed cactus removed");
            Assert.AreEqual(-100, score.TotalScore, "Missed gift penalty applied once");
            Assert.AreEqual(1, score.MissedCount);
            yield return WaitReal(0.5f);
            Assert.IsFalse(machine.Busy, "Machine unaffected by missed gift");
        }

        // ==================================================================
        // Difficulty: all four levels are meaningfully different
        // ==================================================================
        [UnityTest]
        public IEnumerator Difficulty_AllFourLevels_MeaningfullyDifferent()
        {
            BuildGame();
            difficulty.Configure(new[]
            {
                new DifficultyLevel { name = "L1", startTime = 0f, conveyorSpeed = 1.2f, spawnInterval = 6f, maxGifts = 2, specialChance = 0.10f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
                new DifficultyLevel { name = "L2", startTime = 1f, conveyorSpeed = 1.5f, spawnInterval = 4.5f, maxGifts = 3, specialChance = 0.25f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
                new DifficultyLevel { name = "L3", startTime = 2f, conveyorSpeed = 1.8f, spawnInterval = 3.5f, maxGifts = 4, specialChance = 0.35f, catShare = 0.3f, cactusShare = 0.35f, trumpetShare = 0.35f },
                new DifficultyLevel { name = "L4", startTime = 3f, conveyorSpeed = 2.0f, spawnInterval = 3f, maxGifts = 4, specialChance = 0.45f, catShare = 0.35f, cactusShare = 0.35f, trumpetShare = 0.30f },
            });
            gameState.StartGame();

            var seen = new List<float>();
            difficulty.LevelChanged += (idx, lvl) => seen.Add(lvl.conveyorSpeed);

            yield return WaitUntilReal(() => difficulty.CurrentLevel == 3, 15f, "all four levels applied");
            Assert.AreEqual(3, difficulty.CurrentLevel, "Reached level 4");
            Assert.AreEqual(4, seen.Count, "Initial apply + three transitions fired");
            Assert.AreEqual(2.0f, conveyor.Speed, 0.001f, "L4 speed applied");
            Assert.Greater(line.MaxGifts, 2, "Max active gifts grows");
            Assert.Less(line.SpawnInterval, 6f, "Spawn interval shrinks");
            Assert.AreNotEqual(seen[0], seen[seen.Count - 1], "First and last level speeds differ");
        }

        // ==================================================================
        // Timer: expiry, no negative, restart resets
        // ==================================================================
        [UnityTest]
        public IEnumerator Timer_ExpiryRestart_NeverNegative()
        {
            BuildGame();
            timer.Configure(0.5f);
            gameState.StartGame();
            yield return WaitUntilReal(() => gameState.State == GameState.GameOver, 10f, "timer expiry");
            Assert.AreEqual(0f, timer.Remaining, 0.001f, "Timer clamps at zero");
            Assert.IsFalse(timer.Remaining < 0f, "Timer never negative");

            gameState.Restart();
            gameState.StartGame();
            yield return null;
            Assert.Greater(timer.Remaining, 0.4f, "Timer reset on restart");
            Assert.AreEqual(GameState.Playing, gameState.State);
        }

        // ==================================================================
        // Cat full flow: calm x3 then wrap; wrong wrap escapes with penalty
        // ==================================================================
        [UnityTest]
        public IEnumerator Cat_CalmThenWrap_Scores300_EscapePenalises150()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            // --- first cat: wrong wrap -> escape penalty, gift removed
            director.ForcedNextType = GiftType.Cat;
            Gift cat1 = line.SpawnGift();
            yield return WaitUntilReal(() => cat1.GetComponent<CatHandler>() != null, 5f, "cat1 handler");
            var inter1 = cat1.GetComponent<GiftInteractable>();
            yield return WaitUntilReal(() => cat1.State == GiftState.Positioning || cat1.State == GiftState.ReadyToWrap, 20f, "cat1 at station");
            inter1.WrapInteract();   // unprepared wrap attempt
            Assert.AreEqual(-150, score.TotalScore, "Cat escape penalty");
            yield return WaitUntilReal(() => cat1 == null, 10f, "escaped cat gift destroyed");

            // --- second cat: calm 3x then wrap -> +300
            director.ForcedNextType = GiftType.Cat;
            Gift cat2 = line.SpawnGift();
            yield return WaitUntilReal(() => cat2.GetComponent<CatHandler>() != null, 5f, "cat2 handler");
            var handler2 = cat2.GetComponent<CatHandler>();
            var inter2 = cat2.GetComponent<GiftInteractable>();
            // Phase 08 diagnostics: log the wait context so a station timeout is explainable.
            float diag = 0f;
            yield return WaitUntilReal(() =>
            {
                if (Time.unscaledTime - diag > 2f)
                {
                    diag = Time.unscaledTime;
                    Debug.Log($"[P08diag] cat2 state={cat2.State} x={(cat2 != null ? cat2.transform.position.x : -99f)} " +
                              $"belt={conveyor.IsRunning} speed={conveyor.Speed} ts={Time.timeScale} busy={machine.Busy} live={line.CountLiveGifts()}");
                }
                return cat2.State == GiftState.Positioning || cat2.State == GiftState.ReadyToWrap;
            }, 20f, "cat2 at station");

            Assert.IsFalse(handler2.IsReady);
            inter2.PrimaryInteract();
            Assert.AreEqual(1, handler2.CalmHits);
            Assert.IsFalse(handler2.IsReady, "Cat not calm after 1 hit");
            inter2.PrimaryInteract();
            inter2.PrimaryInteract();
            Assert.IsTrue(handler2.IsReady, "Cat calm after 3 hits");

            inter2.WrapInteract();
            yield return WaitUntilReal(() => cat2.State == GiftState.Stored, 25f, "cat2 stored");
            Assert.AreEqual(-150 + 300, score.TotalScore, "Escape penalty then calm-wrap bonus");
        }

        // ==================================================================
        // D1 integration: full round flow keeps spawning and wrapping (RED before fix)
        // ==================================================================
        [UnityTest]
        public IEnumerator D1_FullRoundFlow_SpawnsAndWrapsContinuously()
        {
            BuildGame();
            // flat, all-normal difficulty with continuous spawning
            difficulty.Configure(new[]
            {
                new DifficultyLevel { name = "Flat", startTime = 0f, conveyorSpeed = 2.0f, spawnInterval = 0.4f, maxGifts = 2, specialChance = 0f, catShare = 0f, cactusShare = 0.5f, trumpetShare = 0.5f },
            });
            gameState.StartGame();
            yield return null;

            int wrappedTarget = 6;
            int initCount = 0;
            director.GiftInitialized += (g, t) => initCount++;
            float t0 = Time.unscaledTime;
            while (score.SuccessCount < wrappedTarget)
            {
                if (Time.unscaledTime - t0 > 45f)
                    Assert.Fail($"Only wrapped {score.SuccessCount}/{wrappedTarget} before timeout - spawning stopped (D1). (initCount={initCount})");
                foreach (Gift g in line.Gifts)
                {
                    if (g == null || g.Processed) continue;
                    var inter = g.GetComponent<GiftInteractable>();
                    if (inter == null) continue;
                    if (g.State == GiftState.Positioning || g.State == GiftState.ReadyToWrap)
                        inter.WrapInteract();
                }
                yield return null;
            }

            Assert.GreaterOrEqual(initCount, wrappedTarget, "Line kept spawning past the maxGifts cap (D1)");
            Assert.AreEqual(600, score.TotalScore, "Six normal wraps = 600");
            Assert.LessOrEqual(storage.Count, 4, "Rack never exceeds capacity (recycling, D3)");
            Assert.GreaterOrEqual(storage.Count, 1, "Rack received gifts");
        }
    }
}
