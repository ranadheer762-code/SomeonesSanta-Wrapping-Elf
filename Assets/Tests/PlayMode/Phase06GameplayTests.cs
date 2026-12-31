using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Gameplay.Tests
{
    /// <summary>
    /// PlayMode integration tests for Phase 06: player controller, interaction
    /// detection, the complete gift loop through GameDirector, special gifts,
    /// timer expiry, difficulty progression, victory/restart and animations.
    /// </summary>
    public class Phase06GameplayTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("GameplayTestRoot");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root);
            Time.timeScale = 1f;
        }

        private IEnumerator WaitUntil(System.Func<bool> condition, float timeout, string what)
        {
            float start = Time.time;
            while (!condition())
            {
                if (Time.time - start > timeout) Assert.Fail($"Timed out after {timeout}s waiting for: {what}");
                yield return null;
            }
        }

        // ------------------------------------------------------------------
        // Player controller
        // ------------------------------------------------------------------
        private ElfPlayerController CreatePlayer(Vector3 position)
        {
            var go = new GameObject("PlayerElf");
            go.transform.SetParent(root.transform);
            go.transform.position = position;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.6f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            return go.AddComponent<ElfPlayerController>();
        }

        [UnityTest]
        public IEnumerator Player_MovesForward()
        {
            var player = CreatePlayer(Vector3.zero);
            Vector3 start = player.transform.position;
            float elapsed = 0f;
            // Phase 08 repair: in player-based test runs a scene camera may exist, making
            // "forward" camera-relative; assert the travelled DISTANCE (direction-agnostic)
            // and log the camera yaw so the run context is documented.
            float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : -1f;
            while (elapsed < 0.6f)
            {
                player.Move(new Vector2(0f, 1f));
                elapsed += Time.deltaTime;
                yield return null;
            }
            float travelled = Vector3.Distance(start, player.transform.position);
            Assert.Greater(travelled, 0.5f,
                $"Player must move at walk speed (travelled {travelled:F3}m in {elapsed:F2}s, cameraYaw={yaw:F0})");
        }

        [UnityTest]
        public IEnumerator Player_BlockedByWall()
        {
            var player = CreatePlayer(Vector3.zero);
            // Phase 08 repair: place the wall along the ACTUAL camera-relative forward
            // direction so the test is meaningful in editor and player runs alike.
            float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 1f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(root.transform);
            wall.transform.position = forward * 1.5f + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(6f, 3f, 0.5f);
            wall.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            for (int i = 0; i < 60; i++)
            {
                player.Move(new Vector2(0f, 1f));
                yield return null;
            }
            float travelled = Vector3.Distance(Vector3.zero, player.transform.position);
            Assert.Less(travelled, 1.3f, "Player must be stopped by the wall");
        }

        [UnityTest]
        public IEnumerator Interaction_DetectsNearestGift()
        {
            var playerGO = new GameObject("Player");
            playerGO.transform.SetParent(root.transform);
            var interaction = playerGO.AddComponent<PlayerInteraction>();

            var giftGO = new GameObject("GiftInteractable");
            giftGO.transform.SetParent(root.transform);
            giftGO.transform.position = new Vector3(1f, 0f, 0f);
            giftGO.AddComponent<BoxCollider>();
            var giftInter = giftGO.AddComponent<GiftInteractable>();

            yield return null;
            interaction.Refresh();
            Assert.AreEqual(giftInter, interaction.Current, "Nearest gift must be detected");

            giftGO.SetActive(false);
            interaction.Refresh();
            Assert.IsNull(interaction.Current, "Inactive gift must not be detected");
        }

        // ------------------------------------------------------------------
        // Full game loop setup
        // ------------------------------------------------------------------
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

        private void BuildGame()
        {
            var conveyorGO = new GameObject("Conveyor");
            conveyorGO.transform.SetParent(root.transform);
            conveyor = conveyorGO.AddComponent<ConveyorSystem>();
            conveyor.Speed = 2f;

            var machineGO = new GameObject("Machine");
            machineGO.transform.SetParent(root.transform);
            machine = machineGO.AddComponent<WrappingMachine>();
            var arm = new GameObject("Arm");
            arm.transform.SetParent(machineGO.transform);
            var roller = new GameObject("Roller");
            roller.transform.SetParent(machineGO.transform);
            machine.Configure(arm.transform, roller.transform);
            machine.ConfigureTimings(0.1f, 0.2f, 0.1f);

            var storageGO = new GameObject("Storage");
            storageGO.transform.SetParent(root.transform);
            storage = storageGO.AddComponent<GiftStorage>();
            var slots = new Transform[4];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new GameObject($"Slot_{i}");
                slot.transform.SetParent(storageGO.transform);
                slot.transform.position = new Vector3(6.5f + i, 0f, 0f);
                slots[i] = slot.transform;
            }
            storage.Configure(slots);

            Transform entry = new GameObject("Entry").transform;
            entry.SetParent(root.transform);
            entry.position = Vector3.zero;
            Transform wrap = new GameObject("Wrap").transform;
            wrap.SetParent(root.transform);
            wrap.position = new Vector3(3f, 0f, 0f);
            Transform exit = new GameObject("Exit").transform;
            exit.SetParent(root.transform);
            exit.position = new Vector3(6f, 0f, 0f);

            Gift giftPrefab = CreateGiftPrefab();

            var lineGO = new GameObject("Line");
            lineGO.transform.SetParent(root.transform);
            line = lineGO.AddComponent<WrappingLineManager>();
            line.Configure(conveyor, machine, storage, giftPrefab, entry, wrap, exit);
            line.SpawnInterval = 999f;
            line.MaxGifts = 6;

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
            ribbon.SetActive(false);

            gift.SetupVisuals(paper, ribbon);
            prefabGO.SetActive(false);
            return gift;
        }

        // ------------------------------------------------------------------
        // Normal gift loop
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator NormalGift_FullLoop_Scores100()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntil(() => gift.GetComponent<GiftInteractable>() != null, 5f, "gift initialization");
            yield return WaitUntil(() => gift.State == GiftState.ReadyToWrap || gift.State == GiftState.Wrapping, 20f, "gift at station");

            Assert.IsFalse(gift.Processed, "Machine must wait for the player's wrap request");

            gift.GetComponent<GiftInteractable>().WrapInteract();
            yield return WaitUntil(() => gift.IsWrapped, 15f, "gift wrapped");
            yield return WaitUntil(() => gift.State == GiftState.Stored, 25f, "gift stored");

            Assert.AreEqual(100, score.TotalScore, "Normal gift must award 100 points");
            Assert.AreEqual(1, storage.Count);
        }

        // ------------------------------------------------------------------
        // Cactus flow with penalty then bonus
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator Cactus_WrongWrapPenalty_ThenCorrectWrap()
        {
            BuildGame();
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Cactus;
            Gift gift = line.SpawnGift();
            yield return WaitUntil(() => gift.GetComponent<CactusHandler>() != null, 5f, "cactus handler");

            GiftInteractable inter = gift.GetComponent<GiftInteractable>();
            inter.WrapInteract();   // not padded yet
            Assert.AreEqual(-50, score.TotalScore, "Wrong wrap must apply the -50 penalty");
            Assert.IsFalse(inter.WrapRequested, "Wrap must stay blocked while unprepared");

            inter.PrimaryInteract();   // apply padding
            Assert.IsTrue(gift.GetComponent<CactusHandler>().IsReady);

            inter.WrapInteract();
            yield return WaitUntil(() => gift.IsWrapped, 20f, "cactus wrapped");
            yield return WaitUntil(() => gift.State == GiftState.Stored, 25f, "cactus stored");
            Assert.AreEqual(-50 + 200, score.TotalScore, "Correct handling must add the 200 bonus");
        }

        // ------------------------------------------------------------------
        // Timer expiry
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator Timer_Expires_GameOver()
        {
            BuildGame();
            timer.Configure(0.3f);
            gameState.StartGame();
            yield return WaitUntil(() => gameState.State == GameState.GameOver, 5f, "game over after timer expiry");
            Assert.AreEqual(GameState.GameOver, gameState.State);
            Assert.AreEqual(0f, timer.Remaining, 0.001f);
        }

        [UnityTest]
        public IEnumerator Timer_PauseStopsCountdown()
        {
            BuildGame();
            timer.Configure(30f);
            gameState.StartGame();
            yield return null;
            yield return null;
            gameState.Pause();
            float atPause = timer.Remaining;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(atPause, timer.Remaining, 0.01f, "Timer must not run while paused");
            gameState.Resume();
            yield return null;
            yield return null;
            Assert.Less(timer.Remaining, atPause, "Timer must continue after resume");
        }

        // ------------------------------------------------------------------
        // Difficulty progression in-game
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator Difficulty_Progresses_DuringPlay()
        {
            BuildGame();
            difficulty.Configure(new[]
            {
                new DifficultyLevel { name = "L1", startTime = 0f, conveyorSpeed = 1.2f, spawnInterval = 6f, maxGifts = 2, specialChance = 0f },
                new DifficultyLevel { name = "L2", startTime = 0.3f, conveyorSpeed = 2.0f, spawnInterval = 3f, maxGifts = 3, specialChance = 0f },
            });
            gameState.StartGame();

            yield return WaitUntil(() => difficulty.CurrentLevel == 1, 5f, "level 2 reached");
            Assert.AreEqual(2.0f, conveyor.Speed, 0.01f, "Conveyor speed must increase");
            Assert.AreEqual(3f, line.SpawnInterval, 0.01f, "Spawn interval must shrink");
        }

        // ------------------------------------------------------------------
        // Victory and restart
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator Victory_And_Restart_ResetsRound()
        {
            BuildGame();
            director.victoryScore = 100f;
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntil(() => gift.GetComponent<GiftInteractable>() != null, 5f, "gift initialization");
            gift.GetComponent<GiftInteractable>().WrapInteract();

            yield return WaitUntil(() => gameState.State == GameState.Victory, 30f, "victory reached");
            Assert.AreEqual(100, score.TotalScore);

            gameState.Restart();
            Assert.AreEqual(GameState.Ready, gameState.State);

            gameState.StartGame();
            yield return null;
            Assert.AreEqual(GameState.Playing, gameState.State);
            Assert.AreEqual(0, score.TotalScore, "Score must be reset for a new round");
            Assert.AreEqual(0, storage.Count, "Storage must be empty after restart");
        }

        // ------------------------------------------------------------------
        // Missed gift patience
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator MissedGift_PatienceTimeout_Minus100()
        {
            BuildGame();
            director.stationPatience = 0.4f;
            gameState.StartGame();
            yield return null;

            director.ForcedNextType = GiftType.Normal;
            Gift gift = line.SpawnGift();
            yield return WaitUntil(() => gift == null || gift.State == GiftState.Positioning || gift.State == GiftState.ReadyToWrap,
                20f, "gift at station");
            // never wrap it: patience must expire
            yield return WaitUntil(() => score.MissedCount == 1, 10f, "missed gift penalty");
            Assert.AreEqual(-100, score.TotalScore);
        }

        // ------------------------------------------------------------------
        // Animation transitions
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator Animator_Transitions_IdleToWalking()
        {
            var prefab = Resources.Load<GameObject>("ElfAnimated");
            Assert.IsNotNull(prefab, "ElfAnimated prefab must exist in Resources");

            var elf = Object.Instantiate(prefab, root.transform);
            var animator = elf.GetComponentInChildren<Animator>();
            var player = elf.GetComponentInChildren<ElfPlayerController>();
            Assert.IsNotNull(animator, "Animator must exist");
            Assert.IsNotNull(animator.runtimeAnimatorController, "Animator controller must be assigned");
            Assert.IsNotNull(player, "Player controller must exist");

            player.InputEnabled = false;   // the test drives Move() directly
            player.Move(new Vector2(0f, 1f));
            Assert.AreEqual(1f, player.MoveInput.magnitude, 0.001f, "MoveInput must be set by Move()");
            yield return null;

            yield return null;
            yield return null;
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "Elf must start in Idle");

            float elapsed = 0f;
            while (elapsed < 2f && !animator.GetCurrentAnimatorStateInfo(0).IsName("Walking"))
            {
                player.Move(new Vector2(0f, 1f));
                elapsed += Time.deltaTime;
                yield return null;
            }

            var autoState = animator.GetCurrentAnimatorStateInfo(0);
            float autoSpeed = animator.GetFloat("Speed");
            string autoName = autoState.IsName("Walking") ? "Walking" : (autoState.IsName("Idle") ? "Idle" : autoState.shortNameHash.ToString());

            // Diagnostic: drive the parameter directly to distinguish a controller bug
            // from an animator/parameter bug.
            string directName = "n/a";
            if (!autoState.IsName("Walking"))
            {
                animator.SetFloat("Speed", 1f);
                for (int i = 0; i < 15; i++) yield return null;
                var directState = animator.GetCurrentAnimatorStateInfo(0);
                directName = directState.IsName("Walking") ? "Walking" : (directState.IsName("Idle") ? "Idle" : directState.shortNameHash.ToString());
            }

            Assert.IsTrue(autoState.IsName("Walking"),
                $"Elf must transition to Walking (auto: {autoName}, Speed param: {autoSpeed}, MoveInput: {player.MoveInput}, direct: {directName})");
        }
    }
}
