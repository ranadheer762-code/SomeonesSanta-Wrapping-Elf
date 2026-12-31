using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;

namespace SomeoneSanta.Phase08.Tests
{
    /// <summary>
    /// Phase 08 scene-level integration test (real ChristmasWorkshopGame wiring, not a code-built
    /// harness). Catches defects that only exist with serialized scene references — notably D10:
    /// WrappingLineManager never subscribed to machine.WrappingCompleted at runtime, so the first
    /// wrapped gift stayed pinned at the station and jammed the whole line in the real game.
    /// The test drives the front-most live gift (the line spawns naturally from round start and
    /// queues behind the station with minSpacing, so fixed gift references are order-dependent).
    /// </summary>
    public class Phase08SceneIntegrationTests
    {
        private Scene testScene;
        private Scene gameScene;
        private GameObject eventSystemHolder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            testScene = SceneManager.GetActiveScene();
            var existing = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var holder = new GameObject("Phase08TestEventSystemHolder");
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
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (testScene.IsValid() && testScene.isLoaded) SceneManager.SetActiveScene(testScene);
            if (gameScene.IsValid() && gameScene.isLoaded) yield return SceneManager.UnloadSceneAsync(gameScene);
            if (eventSystemHolder != null) Object.Destroy(eventSystemHolder);
            yield return null;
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

        private static Gift FrontLiveGift(WrappingLineManager line)
        {
            Gift best = null;
            float bestX = float.MinValue;
            foreach (Gift g in line.Gifts)
            {
                if (g == null || g.Processed || g.State == GiftState.Stored) continue;
                if (g.State != GiftState.Waiting && g.State != GiftState.Detected
                    && g.State != GiftState.Positioning && g.State != GiftState.ReadyToWrap) continue;
                if (g.transform.position.x > bestX) { bestX = g.transform.position.x; best = g; }
            }
            return best;
        }

        private IEnumerator WrapFrontGift(WrappingLineManager line, WrappingMachine machine, string label)
        {
            // The round starts spawning immediately; wait for a live gift at the front of the line.
            yield return WaitUntilReal(() => FrontLiveGift(line) != null, 20f, label + " live gift appears");
            Gift g = FrontLiveGift(line);
            yield return WaitUntilReal(() => g != null && (g.State == GiftState.ReadyToWrap || g.State == GiftState.Wrapping),
                25f, label + " at station (gift #" + (g != null ? g.GiftId : -1) + ")");
            var inter = g.GetComponent<GiftInteractable>();
            Assert.IsNotNull(inter, label + " has GiftInteractable");
            // The seeded RNG may spawn a special gift; prepare it (E) so the wrap is accepted.
            int presses = 0;
            while (inter.handler != null && !inter.handler.IsReady && presses < 10 && g != null)
            {
                inter.PrimaryInteract();
                presses++;
                yield return null;
            }
            if (inter.handler != null) Assert.IsTrue(inter.handler.IsReady, label + " special gift prepared");
            inter.WrapInteract();
            yield return WaitUntilReal(() => g != null && (g.State == GiftState.Released || g.State == GiftState.Stored),
                20f, label + " released after wrap (D10: line must react to WrappingCompleted)");
            yield return WaitUntilReal(() => g != null && g.State == GiftState.Stored, 20f,
                label + " stored (line must keep flowing; no station jam)");
            yield return null;
            Assert.IsFalse(machine.Busy, label + " machine idle after wrap");
        }

        [UnityTest]
        public IEnumerator RealScene_WrapCompletesReleasesAndLineKeepsFlowing()
        {
            var director = Object.FindAnyObjectByType<GameDirector>();
            Assert.IsNotNull(director, "GameDirector must exist in the real scene");
            Assert.IsNotNull(director.line, "line wired");
            Assert.IsNotNull(director.machine, "machine wired");
            Assert.IsNotNull(director.storage, "storage wired");

            // Force normal gifts for deterministic scoring (the round auto-spawns at t=0).
            director.ForcedNextType = GiftType.Normal;
            director.gameState.StartGame();
            yield return null;

            // --- gift 1: full real-scene round trip
            yield return WrapFrontGift(director.line, director.machine, "gift1");
            Assert.AreEqual(1, director.storage.Count, "storage received gift1");
            Assert.AreEqual(100, director.score.TotalScore, "gift1 scored 100");

            // --- gift 2: proves the line is not jammed (activeGift cleared, hand-off works)
            director.ForcedNextType = GiftType.Normal;
            int scoreAfterGift1 = director.score.TotalScore;
            yield return WrapFrontGift(director.line, director.machine, "gift2");
            Assert.AreEqual(2, director.storage.Count, "storage received gift2");
            Assert.Greater(director.score.TotalScore, scoreAfterGift1, "gift2 awarded points");

            // --- natural spawning: the line delivers further gifts on its own (D1)
            yield return WaitUntilReal(() => director.line.SpawnedTotal >= 3, 25f,
                "line keeps spawning in the real scene (SpawnedTotal=" + director.line.SpawnedTotal + ")");
        }
    }
}
