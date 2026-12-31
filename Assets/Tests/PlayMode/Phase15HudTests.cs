using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SomeoneSanta.Gameplay;
using SomeoneSanta.WrappingLine;
using SomeoneSanta.Phase07;

namespace SomeoneSanta.Phase15.Tests
{
    /// <summary>
    /// Phase 15 HUD verification in the real scene:
    ///  - the top-right progress block (GIFTS WRAPPED label + count) sits inside its panel
    ///    (previously drawn ~208 px to the left of the panel over the gameplay view),
    ///  - the wrap prompt row stays inside the GiftCard and on screen when a gift is in reach
    ///    (previously pushed to y = -152 off-screen by the Phase 14C prompt layout),
    ///  - the Gifts Wrapped number shows the wrapped count, not the 1,200 score target.
    /// </summary>
    public class Phase15HudTests
    {
        private Scene testScene;
        private Scene gameScene;
        private GameDirector director;
        private GameUI ui;
        private ElfPlayerController player;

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
            ui = Object.FindAnyObjectByType<GameUI>();
            player = Object.FindAnyObjectByType<ElfPlayerController>();
            Assert.IsNotNull(director, "GameDirector missing");
            Assert.IsNotNull(ui, "GameUI missing");
            Assert.IsNotNull(player, "ElfPlayerController missing");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (player != null) player.InputEnabled = true;
            yield return null;
            if (testScene.IsValid() && testScene.isLoaded) SceneManager.SetActiveScene(testScene);
            if (gameScene.IsValid() && gameScene.isLoaded) yield return SceneManager.UnloadSceneAsync(gameScene);
            yield return null;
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

        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static RectTransform FindHudRect(string name)
        {
            foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rt.name == name) return rt;
            return null;
        }

        [UnityTest]
        public IEnumerator A_ProgressBlock_LabelAndCount_SitInsideThePanel()
        {
            director.line.SpawnInterval = 999f;
            director.gameState.StartGame();
            yield return null;
            yield return null;

            var panel = FindHudRect("ProgressPanel");
            var label = FindHudRect("ProgressLabel");
            var value = FindHudRect("GiftsValue");
            var icon = FindHudRect("ProgressIcon");
            var bar = FindHudRect("ProgressBarBg");
            var goal = FindHudRect("ProgressText");
            Assert.IsNotNull(panel, "ProgressPanel missing");
            Assert.IsNotNull(label, "ProgressLabel missing");
            Assert.IsNotNull(value, "GiftsValue missing");
            Rect p = ScreenRect(panel);
            Assert.IsTrue(p.width > 10f && p.height > 10f, "ProgressPanel must be laid out");
            // rect containment (the text is drawn from the rect's left/top edge, so the rect itself must be inside)
            foreach (var rt in new[] { label, value, icon, bar, goal })
            {
                Assert.IsNotNull(rt, "HUD element missing");
                Rect r = ScreenRect(rt);
                Assert.GreaterOrEqual(r.xMin, p.xMin - 0.5f, rt.name + " must not start left of the progress panel (rect " + r + " panel " + p + ")");
                Assert.LessOrEqual(r.xMax, p.xMax + 0.5f, rt.name + " must not extend right of the progress panel");
                Assert.GreaterOrEqual(r.yMin, p.yMin - 0.5f, rt.name + " must not extend below the progress panel");
                Assert.LessOrEqual(r.yMax, p.yMax + 0.5f, rt.name + " must not extend above the progress panel");
            }
            // label/value must not overlap the icon on the right side of the panel
            Rect lr = ScreenRect(label), vr = ScreenRect(value), ir = ScreenRect(icon);
            Assert.IsFalse(lr.Overlaps(ir), "GIFTS WRAPPED label must not overlap the gift icon");
            Assert.IsFalse(vr.Overlaps(ir), "Gift count must not overlap the gift icon");

            // The count shows the wrapped-gift count, never the 1,200 score target
            Assert.AreEqual("0", ui.GiftsTextDisplayed, "Gifts Wrapped starts at 0");
            director.score.Penalize(ScoreEvent.CactusHandled, "phase15 hud test"); // positive award -> SuccessCount +1
            yield return null;
            yield return null;
            Assert.AreEqual("1", ui.GiftsTextDisplayed, "Gifts Wrapped must show the wrapped count (1), not the target");
            Assert.AreNotEqual("1,200", ui.GiftsTextDisplayed, "Gifts Wrapped must not show the 1,200 target");
            Assert.AreNotEqual("1200", ui.GiftsTextDisplayed, "Gifts Wrapped must not show the 1200 target");
        }

        [UnityTest]
        public IEnumerator B_PromptRows_StayOnScreenInsideTheGiftCard_WhenAGiftIsInReach()
        {
            director.line.SpawnInterval = 999f;
            director.gameState.StartGame();
            yield return null;
            player.InputEnabled = false;

            director.ForcedNextType = GiftType.Puppy;
            Gift gift = director.line.SpawnGift();
            yield return WaitUntil(() => gift != null && gift.GetComponent<GiftInteractable>() != null && gift.GetComponent<GiftInteractable>().handler != null, 6f, "puppy handler");
            yield return WaitUntil(() => gift.State == GiftState.ReadyToWrap, 30f, "puppy at the station");

            // put the elf next to the gift so PlayerInteraction picks it and the HUD shows both prompt rows
            player.transform.position = new Vector3(gift.transform.position.x + 0.9f, 0f, gift.transform.position.z + 1.0f);
            yield return null;
            yield return null;
            yield return null;

            var inter = gift.GetComponent<GiftInteractable>();
            var pi = player.GetComponent<PlayerInteraction>();
            Assert.IsNotNull(pi, "PlayerInteraction missing");
            Assert.AreEqual(inter, pi.Current, "PlayerInteraction must target the puppy beside the elf");

            var card = FindHudRect("GiftCard");
            var primary = FindHudRect("PrimaryPromptRow");
            var wrap = FindHudRect("WrapPromptRow");
            Assert.IsNotNull(card, "GiftCard missing");
            Assert.IsNotNull(primary, "PrimaryPromptRow missing");
            Assert.IsNotNull(wrap, "WrapPromptRow missing");
            Assert.IsTrue(primary.gameObject.activeInHierarchy, "Primary prompt row must be active for an unsettled puppy");
            Assert.IsTrue(wrap.gameObject.activeInHierarchy, "Wrap prompt row must be active for a gift in reach");

            Rect c = ScreenRect(card);
            foreach (var rt in new[] { primary, wrap })
            {
                Rect r = ScreenRect(rt);
                Assert.Greater(r.width, 100f, rt.name + " must have a real on-screen width");
                Assert.GreaterOrEqual(r.yMin, 0f, rt.name + " must not be pushed off the bottom of the screen (rect y " + r.yMin.ToString("F0") + ")");
                Assert.GreaterOrEqual(r.yMin, c.yMin - 0.5f, rt.name + " must sit inside the GiftCard (row bottom " + r.yMin.ToString("F0") + ", card bottom " + c.yMin.ToString("F0") + ")");
                Assert.LessOrEqual(r.yMax, c.yMax + 0.5f, rt.name + " must sit inside the GiftCard (row top " + r.yMax.ToString("F0") + ", card top " + c.yMax.ToString("F0") + ")");
                Assert.GreaterOrEqual(r.xMin, c.xMin - 0.5f, rt.name + " must not start left of the GiftCard");
                Assert.LessOrEqual(r.xMax, c.xMax + 0.5f, rt.name + " must not extend right of the GiftCard");
            }
            Rect pr = ScreenRect(primary), wr = ScreenRect(wrap);
            Assert.IsFalse(pr.Overlaps(wr), "Primary and wrap prompt rows must not overlap each other");
        }
    }
}
