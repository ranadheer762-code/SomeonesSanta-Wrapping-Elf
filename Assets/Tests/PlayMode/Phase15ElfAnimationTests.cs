using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
#endif

namespace SomeoneSanta.Phase15.Tests
{
    /// <summary>
    /// Phase 15 focused elf animation tests (real game scene):
    ///  - Elf_Running is an independent clip and is reached through the Shift-sprint flow, then
    ///    returns to Walking / Idle.
    ///  - Elf_Reaction is a one-shot clip played on rebellious-gift escape penalties
    ///    (RebelEscape / CatEscape / SnowmanMelted), never conflicts with wrapping, and wrapping
    ///    can still interrupt the reaction.
    /// </summary>
    public class Phase15ElfAnimationTests
    {
        private Scene testScene;
        private Scene gameScene;
        private GameDirector director;
        private ElfPlayerController player;
        private ElfAnimationController elfAnim;
        private Animator animator;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            testScene = SceneManager.GetActiveScene();
            yield return SceneManager.LoadSceneAsync("ChristmasWorkshopGame", LoadSceneMode.Additive);
            gameScene = SceneManager.GetSceneByName("ChristmasWorkshopGame");
            SceneManager.SetActiveScene(gameScene);
            yield return null;
            yield return null;
            director = Object.FindAnyObjectByType<GameDirector>();
            player = Object.FindAnyObjectByType<ElfPlayerController>();
            elfAnim = player != null ? player.GetComponent<ElfAnimationController>() : null;
            if (elfAnim == null) elfAnim = Object.FindAnyObjectByType<ElfAnimationController>();
            animator = elfAnim != null ? elfAnim.animator : null;
            Assert.IsNotNull(director, "GameDirector missing");
            Assert.IsNotNull(player, "ElfPlayerController missing");
            Assert.IsNotNull(elfAnim, "ElfAnimationController missing");
            Assert.IsNotNull(animator, "Elf Animator missing");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (director != null && director.gameState != null && director.gameState.State == GameState.Paused) director.gameState.Resume();
            if (player != null)
            {
                player.InputEnabled = true;
                player.ResetMotion();
            }
            if (elfAnim != null) elfAnim.ResetForNewRound();
            yield return null;
            if (testScene.IsValid() && testScene.isLoaded) SceneManager.SetActiveScene(testScene);
            if (gameScene.IsValid() && gameScene.isLoaded) yield return SceneManager.UnloadSceneAsync(gameScene);
            yield return null;
        }

        private static IEnumerator WaitReal(float seconds)
        {
            float t = Time.unscaledTime;
            while (Time.unscaledTime - t < seconds) yield return null;
        }

        private static IEnumerator WaitUntil(System.Func<bool> cond, float timeout, string what)
        {
            float t = Time.unscaledTime;
            while (!cond())
            {
                if (Time.unscaledTime - t > timeout) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        private string CurrentClipName()
        {
            var info = animator.GetCurrentAnimatorClipInfo(0);
            return info != null && info.Length > 0 && info[0].clip != null ? info[0].clip.name : "";
        }

        private bool InState(string name) => animator.GetCurrentAnimatorStateInfo(0).IsName(name);

        [UnityTest]
        public IEnumerator A_ElfAnimator_HasSixStatesWithIndependentRunningAndReactionClips()
        {
            var clips = animator.runtimeAnimatorController.animationClips;
            var names = clips.Select(c => c.name).ToList();
            foreach (var required in new[] { "Elf_Idle", "Elf_Walking", "Elf_Wrapping", "Elf_Happy_Reaction", "Elf_Running", "Elf_Reaction" })
                Assert.Contains(required, names, "ElfAnimator must reference clip " + required);
            var walk = clips.First(c => c.name == "Elf_Walking");
            var run = clips.First(c => c.name == "Elf_Running");
            var reaction = clips.First(c => c.name == "Elf_Reaction");
            Assert.Greater(Mathf.Abs(walk.length - run.length), 0.001f, "Elf_Running must be an independent clip, not the walking clip");
            Assert.Less(run.length, walk.length, "The run cycle must be shorter than the walk cycle (0.667 s vs 1.967 s)");
            Assert.IsTrue(run.isLooping, "Elf_Running must loop");
            Assert.IsFalse(reaction.isLooping, "Elf_Reaction is a one-shot reaction clip");
            Assert.Greater(reaction.length, 0.8f, "Elf_Reaction length");
            Assert.Less(reaction.length, 1.6f, "Elf_Reaction length");

            var prm = animator.parameters.Select(p => p.name).ToList();
            foreach (var p in new[] { "Speed", "Wrap", "Happy", "WalkAnimSpeed", "RunAnimSpeed", "Running", "Reaction" })
                Assert.Contains(p, prm, "ElfAnimator parameter missing: " + p);

#if UNITY_EDITOR
            var ctrl = animator.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(ctrl);
            var states = ctrl.layers[0].stateMachine.states.Select(s => s.state).ToList();
            foreach (var st in new[] { "Idle", "Walking", "Running", "Wrapping", "Happy", "Reaction" })
                Assert.IsTrue(states.Any(s => s.name == st), "ElfAnimator state missing: " + st);
            Assert.AreEqual("Assets/Animations/Elf_Running.anim", AssetDatabase.GetAssetPath(states.First(s => s.name == "Running").motion), "Running state must use Elf_Running.anim");
            Assert.AreEqual("Assets/Animations/Elf_Reaction.anim", AssetDatabase.GetAssetPath(states.First(s => s.name == "Reaction").motion), "Reaction state must use Elf_Reaction.anim");
            var sm = ctrl.layers[0].stateMachine;
            Assert.IsTrue(sm.anyStateTransitions.Any(t => t.destinationState != null && t.destinationState.name == "Reaction" && t.conditions.Any(c => c.parameter == "Reaction")), "AnyState -> Reaction trigger transition missing");
            var reactionState = states.First(s => s.name == "Reaction");
            Assert.IsTrue(reactionState.transitions.Any(t => t.destinationState != null && t.destinationState.name == "Idle" && t.hasExitTime), "Reaction must return to Idle after its exit time");
            var runState = states.First(s => s.name == "Running");
            Assert.IsTrue(runState.speedParameterActive && runState.speedParameter == "RunAnimSpeed", "Running state speed must be driven by RunAnimSpeed");
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator B_Sprint_PlaysElfRunning_ThenWalkingThenIdle()
        {
            player.InputEnabled = false;
            player.ControlEnabled = true;
            player.transform.position = new Vector3(-0.5f, 0f, -1.2f);
            yield return null;
            float camYaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;
            Vector2 fwd = new Vector2(0f, 1f);
            // ensure movement stays inside the workshop: use a short sprint burst, then turn around with the opposite input
            Transform leg = player.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "L_Thigh");

            // Sprint
            float t = 0f;
            while (t < 0.9f) { player.Move(fwd, true); t += Time.deltaTime; yield return null; }
            Assert.IsTrue(player.IsSprinting, "Player must report sprinting");
            Assert.Greater(player.CurrentSpeed, player.MoveSpeed * 1.4f, "Sprint speed must be clearly above walk speed (got " + player.CurrentSpeed.ToString("F2") + ")");
            yield return WaitUntil(() => InState("Running"), 1.0f, "Running state while sprinting");
            Assert.AreEqual("Elf_Running", CurrentClipName(), "Running state must play the Elf_Running clip");
            yield return WaitReal(0.15f);
            Assert.IsTrue(InState("Running"), "Sprint must hold the Running state");
            Assert.IsTrue(elfAnim.IsWrappingAnimationActive == false, "No wrapping while running");

            // Ease off sprint -> Walking
            t = 0f;
            while (t < 1.0f) { player.Move(fwd, false); t += Time.deltaTime; yield return null; }
            Assert.IsFalse(player.IsSprinting, "Sprinting must stop when Shift is released");
            yield return WaitUntil(() => InState("Walking"), 1.0f, "Walking state after sprint");
            Assert.AreEqual("Elf_Walking", CurrentClipName(), "Walking state must play the Elf_Walking clip");
            yield return WaitReal(0.2f);

            // Stop -> Idle
            t = 0f;
            while (t < 0.7f) { player.Move(Vector2.zero, false); t += Time.deltaTime; yield return null; }
            yield return WaitUntil(() => InState("Idle"), 1.0f, "Idle state after stopping");
            Assert.AreEqual(0f, player.CurrentSpeed, 0.01f, "Elf must stop");
            Assert.IsNotNull(leg, "Elf rig leg bone L_Thigh missing");
        }

        [UnityTest]
        public IEnumerator C_Reaction_PlaysOnRebelEscapeEvents_ReturnsToIdle()
        {
            player.InputEnabled = false;
            player.Move(Vector2.zero, false);
            yield return WaitUntil(() => InState("Idle"), 2.0f, "Idle state before reaction test");

            // Escape events from the score system must trigger the reaction
            var escapeEvents = new[] { ScoreEvent.RebelEscape, ScoreEvent.CatEscape, ScoreEvent.SnowmanMelted };
            foreach (var evt in escapeEvents)
            {
                yield return WaitUntil(() => InState("Idle"), 3.0f, "Idle before " + evt);
                director.score.Penalize(evt, "phase15 test " + evt);
                yield return null;
                yield return WaitUntil(() => InState("Reaction"), 0.6f, "Reaction after " + evt);
                Assert.AreEqual("Elf_Reaction", CurrentClipName(), "Reaction state must play Elf_Reaction for " + evt);
                yield return WaitUntil(() => InState("Idle"), 2.5f, "Idle after Reaction for " + evt);
            }

            // Non-escape penalties must NOT trigger the reaction
            director.score.Penalize(ScoreEvent.MissedGift, "phase15 non-escape");
            yield return WaitReal(0.35f);
            Assert.IsFalse(InState("Reaction"), "MissedGift must not play the escape reaction");
            yield return WaitUntil(() => InState("Idle"), 2.0f, "Idle after missed gift");
        }

        [UnityTest]
        public IEnumerator D_Reaction_DoesNotConflictWithWrapping()
        {
            player.InputEnabled = false;
            player.Move(Vector2.zero, false);
            yield return WaitUntil(() => InState("Idle"), 2.0f, "Idle at start");

            // While wrapping: a reaction request is refused and the wrapping animation keeps playing
            elfAnim.PlayWrap();
            yield return null;
            yield return WaitUntil(() => InState("Wrapping"), 0.6f, "Wrapping state");
            Assert.IsTrue(elfAnim.IsWrappingAnimationActive, "Wrapping animation must be reported active");
            Assert.IsFalse(elfAnim.PlayReaction(), "PlayReaction must be refused while wrapping");
            yield return WaitReal(0.2f);
            Assert.IsTrue(InState("Wrapping"), "Wrapping must not be interrupted by a refused reaction");
            Assert.IsFalse(elfAnim.LastReactionRequested, "LastReactionRequested must be false when refused");

            // Wrapping can still interrupt an in-progress reaction
            yield return WaitUntil(() => InState("Idle"), 4.0f, "Idle after wrapping animation");
            Assert.IsTrue(elfAnim.PlayReaction(), "PlayReaction from Idle must be accepted");
            yield return null;
            yield return WaitUntil(() => InState("Reaction"), 0.6f, "Reaction state");
            elfAnim.PlayWrap();
            yield return null;
            yield return WaitUntil(() => InState("Wrapping"), 0.6f, "Wrapping must interrupt the reaction");
            Assert.IsFalse(InState("Reaction"), "Reaction must not keep playing once wrapping starts");
            yield return WaitUntil(() => InState("Idle"), 4.0f, "Idle after wrap");

            // And after wrapping completes a reaction is allowed again
            yield return WaitReal(0.5f);
            Assert.IsTrue(elfAnim.PlayReaction(), "PlayReaction must be accepted again after wrapping");
            yield return null;
            yield return WaitUntil(() => InState("Reaction"), 0.6f, "Reaction state after wrap");
            yield return WaitUntil(() => InState("Idle"), 2.5f, "Idle after final reaction");
        }

        [UnityTest]
        public IEnumerator E_RealGame_PuppyEscapePenalty_PlaysReactionEndToEnd()
        {
            player.InputEnabled = false;
            director.line.SpawnInterval = 999f;
            director.gameState.StartGame();
            yield return null;
            yield return WaitUntil(() => InState("Idle"), 3.0f, "Idle at round start");

            director.ForcedNextType = GiftType.Puppy;
            Gift gift = director.line.SpawnGift();
            yield return WaitUntil(() => gift != null && gift.GetComponent<GiftInteractable>() != null && gift.GetComponent<GiftInteractable>().handler != null, 6f, "puppy handler in the real scene");
            var inter = gift.GetComponent<GiftInteractable>();
            Assert.AreEqual(GiftType.Puppy, inter.handler.Type, "Forced puppy must spawn in the real scene");
            yield return WaitUntil(() => gift.State == GiftState.ReadyToWrap, 30f, "puppy reaches the real wrapping station");

            int before = director.score.TotalScore;
            inter.WrapInteract(); // wrong wrap: the puppy bolts -> Score.Penalize(RebelEscape) -> GameDirector -> ElfAnimationController.PlayReaction
            yield return null;
            Assert.AreEqual(before - 150, director.score.TotalScore, "Real-scene puppy escape must penalise RebelEscape (-150)");
            Assert.IsTrue(inter.Failed, "Puppy gift failed after bolting");
            yield return WaitUntil(() => InState("Reaction"), 0.8f, "Reaction state from the real escape event");
            Assert.AreEqual("Elf_Reaction", CurrentClipName(), "Real escape event must play the Elf_Reaction clip");
            yield return WaitUntil(() => InState("Idle"), 3.0f, "Idle after the real escape reaction");
        }
    }
}
