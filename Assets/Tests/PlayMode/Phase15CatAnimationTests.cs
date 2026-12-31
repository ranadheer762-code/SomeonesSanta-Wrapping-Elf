using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SomeoneSanta.Gameplay;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
#endif

namespace SomeoneSanta.Phase15.Tests
{
    /// <summary>
    /// Phase 15 focused cat animation tests:
    ///  - Cat_Walking / Cat_Running are the planted 28-frame / 16-frame clips wired into CatAnimator.
    ///  - Genuine runtime paw-contact measurement: the companion cat walks and runs at full cadence
    ///    in the real scene while CompanionCat records every paw stance; slip must meet the Phase 15
    ///    targets (walk mean <= 5 mm / max <= 10 mm, run mean <= 8 mm / max <= 15 mm).
    /// </summary>
    public class Phase15CatAnimationTests
    {
        private Scene testScene;
        private Scene gameScene;
        private CatCompanion cat;
        private CatGaitMeter meter;

        private sealed class CatGaitMeter
        {
            public readonly List<string> rows = new List<string>();
            public void Add(string line) { lock (rows) rows.Add(line); }
        }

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
            cat = UnityEngine.Object.FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            CompanionCat.StopGaitEvidence();
            CompanionCat.VerboseFootLog = false;
            Time.timeScale = 1f;
            if (cat != null) cat.Hide();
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

        [UnityTest]
        public IEnumerator A_PlantedClips_AreWired_TimingsAndSpeedsMatchDesign()
        {
            Assert.IsNotNull(cat, "CatCompanion missing from the game scene");
            var animator = cat.animator;
            Assert.IsNotNull(animator, "Cat Animator missing");
            var clips = animator.runtimeAnimatorController.animationClips;
            AnimationClip walk = clips.FirstOrDefault(c => c.name == "Cat_Walking");
            AnimationClip run = clips.FirstOrDefault(c => c.name == "Cat_Running");
            Assert.IsNotNull(walk, "Cat_Walking clip missing from CatAnimator");
            Assert.IsNotNull(run, "Cat_Running clip missing from CatAnimator");
            Assert.AreEqual(CatGait.WalkFrames / CatGait.Fps, walk.length, 0.01f, "Cat_Walking must be the 28-frame (0.933 s) planted clip");
            Assert.AreEqual(CatGait.RunFrames / CatGait.Fps, run.length, 0.01f, "Cat_Running must be the 16-frame (0.533 s) planted clip");
            Assert.AreEqual(30f, walk.frameRate, 0.1f, "Cat_Walking frame rate");
            Assert.AreEqual(30f, run.frameRate, 0.1f, "Cat_Running frame rate");
            Assert.IsTrue(walk.isLooping, "Cat_Walking must loop");
            Assert.IsTrue(run.isLooping, "Cat_Running must loop");

            float expWalk = 0.52f * 0.36f / (28f / 30f);
            float expRun = 0.52f * 0.36f / (16f / 30f);
            Assert.AreEqual(expWalk, CatGait.WalkSpeed, 0.001f, "WalkSpeed must equal the planted paw speed of the 28-frame clip");
            Assert.AreEqual(expRun, CatGait.RunSpeed, 0.001f, "RunSpeed must equal the planted paw speed of the 16-frame clip");
            Assert.Greater(CatGait.RunSpeed, CatGait.WalkSpeed * 1.5f, "The run must be visibly faster than the walk");

#if UNITY_EDITOR
            var ctrl = animator.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(ctrl, "CatAnimator must be an AnimatorController in the editor");
            var walkState = ctrl.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Cat_Walking");
            var runState = ctrl.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Cat_Running");
            Assert.IsNotNull(walkState, "Cat_Walking state");
            Assert.IsNotNull(runState, "Cat_Running state");
            Assert.AreEqual("Assets/Animations/Cat_Walking.anim", AssetDatabase.GetAssetPath(walkState.motion), "Cat_Walking state must use the planted clip");
            Assert.AreEqual("Assets/Animations/Cat_Running.anim", AssetDatabase.GetAssetPath(runState.motion), "Cat_Running state must use the planted clip");
#endif
            yield return null;
        }

        private IEnumerator RunEvidence(bool running, float seconds)
        {
            // wait for the persistent companion rig to find the scene's cat + director
            float t0 = Time.realtimeSinceStartup;
            while (CompanionCat.DebugState() == "not-ready" && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            Assert.AreNotEqual("not-ready", CompanionCat.DebugState(), "CompanionCat rig did not become ready");

            meter = new CatGaitMeter();
            Action<string> handler = meter.Add;
            CompanionCat.VerboseFootLog = true;
            CompanionCat.FootStanceRecorded += handler;
            yield return null;
            bool started = CompanionCat.StartGaitEvidence(running, new Vector3(-1.0f, 0f, -1.6f), new Vector3(1f, 0f, 0.12f));
            Assert.IsTrue(started, "CompanionCat.StartGaitEvidence must accept the request");
            yield return WaitReal(seconds);
            CompanionCat.StopGaitEvidence();
            CompanionCat.VerboseFootLog = false;
            CompanionCat.FootStanceRecorded -= handler;
            yield return WaitReal(0.3f);
        }

        private void AssertTargets(string state, float meanTarget, float maxTarget, int minPerPaw)
        {
            var rows = meter.rows.Select(r => r.Split(',')).Where(p => p.Length >= 8 && p[0] == state).ToList();
            Assert.IsNotEmpty(rows, "No runtime stance records were collected for " + state);
            var paws = rows.Select(p => p[1]).Distinct().ToList();
            Assert.AreEqual(4, paws.Count, "All four paws must be sampled in " + state + " (got " + string.Join(",", paws) + ")");
            var report = new List<string>();
            float worstMean = 0f, worstMax = 0f;
            foreach (var paw in paws)
            {
                var slips = rows.Where(p => p[1] == paw).Select(p => float.Parse(p[7], CultureInfo.InvariantCulture)).ToList();
                Assert.GreaterOrEqual(slips.Count, minPerPaw, state + " " + paw + ": not enough stance samples (" + slips.Count + ")");
                float mean = slips.Average();
                float max = slips.Max();
                report.Add(string.Format(CultureInfo.InvariantCulture, "{0}: n={1} mean={2:F2}mm max={3:F2}mm", paw, slips.Count, mean, max));
                Assert.LessOrEqual(mean, meanTarget, state + " " + paw + " mean paw slip " + mean.ToString("F2") + "mm exceeds " + meanTarget + "mm");
                Assert.LessOrEqual(max, maxTarget, state + " " + paw + " max paw slip " + max.ToString("F2") + "mm exceeds " + maxTarget + "mm");
                worstMean = Mathf.Max(worstMean, mean);
                worstMax = Mathf.Max(worstMax, max);
            }
            Debug.Log("[Phase15Cat] " + state + " runtime paw contact: " + string.Join(" | ", report) + string.Format(CultureInfo.InvariantCulture, " || worst mean {0:F2}mm (target <= {1}), worst max {2:F2}mm (target <= {3})", worstMean, meanTarget, worstMax, maxTarget));
        }

        [UnityTest]
        public IEnumerator B_Walk_PawContact_MeetsPhase15Targets()
        {
            yield return RunEvidence(false, 10f);
            AssertTargets("Cat_Walking", 5f, 10f, 8);
        }

        [UnityTest]
        public IEnumerator C_Run_PawContact_MeetsPhase15Targets_AndIsFaster()
        {
            yield return RunEvidence(true, 9f);
            AssertTargets("Cat_Running", 8f, 15f, 10);

            // Run cadence must be faster than walk: compare char displacement per stance window at full cadence
            var runRows = meter.rows.Select(r => r.Split(',')).Where(p => p.Length >= 10 && p[0] == "Cat_Running").ToList();
            float runSpeed = runRows.Average(p => float.Parse(p[9], CultureInfo.InvariantCulture));
            Assert.Greater(runSpeed, CatGait.WalkSpeed * 1.5f, "Runtime run speed must be visibly faster than walk speed");
            Assert.AreEqual(CatGait.RunSpeed, runSpeed, 0.02f, "Runtime run speed must match the planted RunSpeed");
        }
    }
}
