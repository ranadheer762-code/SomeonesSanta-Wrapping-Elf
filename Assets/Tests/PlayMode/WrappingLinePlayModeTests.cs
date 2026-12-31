using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SomeoneSanta.WrappingLine.Tests
{
    /// <summary>
    /// PlayMode tests for the conveyor / gift detection / wrapping machine line.
    /// Each test builds a minimal running line and drives it in real Play Mode frames.
    /// </summary>
    public class WrappingLinePlayModeTests
    {
        private GameObject root;
        private ConveyorSystem conveyor;
        private WrappingMachine machine;
        private GiftStorage storage;
        private WrappingLineManager manager;
        private Gift giftPrefab;
        private Transform entry;
        private Transform wrap;
        private Transform exit;
        private readonly Dictionary<int, int> wrappingStartedCounts = new Dictionary<int, int>();

        [SetUp]
        public void SetUp()
        {
            wrappingStartedCounts.Clear();
            root = new GameObject("TestRoot");

            // Conveyor
            var conveyorGO = new GameObject("Conveyor");
            conveyorGO.transform.SetParent(root.transform);
            conveyor = conveyorGO.AddComponent<ConveyorSystem>();
            conveyor.Speed = 2f;
            conveyor.StartBelt();

            // Wrapping machine
            var machineGO = new GameObject("Machine");
            machineGO.transform.SetParent(root.transform);
            machine = machineGO.AddComponent<WrappingMachine>();
            var arm = new GameObject("Arm");
            arm.transform.SetParent(machineGO.transform);
            var roller = new GameObject("Roller");
            roller.transform.SetParent(machineGO.transform);
            machine.Configure(arm.transform, roller.transform);
            machine.ConfigureTimings(0.1f, 0.2f, 0.1f);

            // Storage with four slots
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

            // Line markers
            entry = new GameObject("Entry").transform;
            entry.SetParent(root.transform);
            entry.position = Vector3.zero;

            wrap = new GameObject("WrapPoint").transform;
            wrap.SetParent(root.transform);
            wrap.position = new Vector3(3f, 0f, 0f);

            exit = new GameObject("Exit").transform;
            exit.SetParent(root.transform);
            exit.position = new Vector3(6f, 0f, 0f);

            // Gift prefab with collider, kinematic rigidbody and wrap visuals
            var prefabGO = new GameObject("GiftPrefab");
            var gift = prefabGO.AddComponent<Gift>();
            prefabGO.AddComponent<BoxCollider>();
            var rb = prefabGO.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "PaperLayer";
            Object.Destroy(paper.GetComponent<Collider>());
            paper.transform.SetParent(prefabGO.transform);
            paper.transform.localScale = Vector3.one * 1.05f;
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
            giftPrefab = gift;
            prefabGO.SetActive(false);
            prefabGO.transform.SetParent(root.transform);

            // Manager
            var managerGO = new GameObject("Manager");
            managerGO.transform.SetParent(root.transform);
            manager = managerGO.AddComponent<WrappingLineManager>();
            manager.Configure(conveyor, machine, storage, giftPrefab, entry, wrap, exit);
            manager.MaxGifts = 6;
            manager.SpawnInterval = 5f;   // no automatic spawn unless a test asks for it

            machine.WrappingStarted += giftArg =>
            {
                int id = giftArg.GiftId;
                wrappingStartedCounts[id] = wrappingStartedCounts.TryGetValue(id, out int c) ? c + 1 : 1;
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------
        private IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds, string what)
        {
            float startTime = Time.time;
            while (!condition())
            {
                if (Time.time - startTime > timeoutSeconds)
                    Assert.Fail($"Timed out after {timeoutSeconds}s waiting for: {what}");
                yield return null;
            }
        }

        private GiftDetector CreateDetectionZone()
        {
            var zoneGO = new GameObject("DetectionZone");
            zoneGO.transform.SetParent(root.transform);
            zoneGO.transform.position = new Vector3(1f, 0f, 0f);
            var box = zoneGO.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1f, 2f, 2f);
            var detector = zoneGO.AddComponent<GiftDetector>();
            detector.SetZoneType(GiftDetector.ZoneType.Detection);
            return detector;
        }

        // ------------------------------------------------------------------
        // 1. Conveyor starts -> belt moves
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T01_ConveyorStarts_BeltMoves()
        {
            conveyor.StopBelt();
            float before = conveyor.BeltOffset;
            conveyor.StartBelt();
            yield return null;
            yield return null;
            yield return null;
            Assert.Greater(conveyor.BeltOffset, before, "Belt offset must advance while the conveyor runs");
        }

        // ------------------------------------------------------------------
        // 2. Conveyor stops -> belt stops
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T02_ConveyorStops_BeltStops()
        {
            conveyor.StartBelt();
            yield return null;
            yield return null;
            conveyor.StopBelt();
            float stopped = conveyor.BeltOffset;
            yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual(stopped, conveyor.BeltOffset, 0.0001f, "Belt offset must not change while stopped");
        }

        // ------------------------------------------------------------------
        // 3. Gift enters detection area -> gift detected
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T03_GiftEntersDetection_IsDetected()
        {
            CreateDetectionZone();
            Gift gift = manager.SpawnGift();
            Assert.IsNotNull(gift, "Gift should spawn");
            yield return WaitUntil(() => (int)gift.State >= (int)GiftState.Detected, 10f, "gift detection");
            Assert.GreaterOrEqual((int)gift.State, (int)GiftState.Detected);
        }

        // ------------------------------------------------------------------
        // 4. Gift reaches wrapping position -> correct positioning
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T04_GiftReachesWrappingPosition_IsPositioned()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.State == GiftState.Wrapping || gift.State == GiftState.ReadyToWrap,
                10f, "gift at station");
            float distance = Vector3.Distance(gift.transform.position, wrap.position);
            Assert.Less(distance, 0.1f, $"Gift must be positioned at the station (distance {distance})");
        }

        // ------------------------------------------------------------------
        // 5. Wrapping begins -> machine activates
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T05_WrappingBegins_MachineActivates()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.State == GiftState.Wrapping, 10f, "wrapping start");
            Assert.IsTrue(machine.Busy, "Machine must be busy while wrapping");
            Assert.IsTrue(gift.Processed, "Gift must be marked processed when wrapping starts");
        }

        // ------------------------------------------------------------------
        // 6. Wrapping completes -> wrapped gift produced
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T06_WrappingCompletes_GiftWrapped()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.State == GiftState.Completed || gift.State == GiftState.Released
                                        || gift.State == GiftState.Stored, 15f, "wrapping completion");
            Assert.IsTrue(gift.IsWrapped, "Gift must be marked wrapped");
            Assert.IsTrue(gift.PaperLayer.activeSelf, "Paper layer must be visible");
            Assert.IsFalse(machine.Busy, "Machine must be free after completion");
        }

        // ------------------------------------------------------------------
        // 7. Ribbon applied -> ribbon visible
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T07_RibbonApplied_RibbonVisible()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.HasRibbon, 15f, "ribbon application");
            Assert.IsTrue(gift.RibbonRoot.activeSelf, "Ribbon root must be visible");
            Assert.Greater(gift.RibbonRoot.transform.localScale.x, 0.9f, "Ribbon must be fully grown");
        }

        // ------------------------------------------------------------------
        // 8. Gift released -> gift moves forward
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T08_GiftReleased_MovesForward()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.State == GiftState.Released || gift.State == GiftState.Stored,
                15f, "gift release");
            float xAtRelease = gift.transform.position.x;
            yield return null;
            yield return null;
            yield return null;
            Assert.Greater(gift.transform.position.x, xAtRelease, "Released gift must move forward on the belt");
        }

        // ------------------------------------------------------------------
        // 9. Storage receives gift -> stored correctly
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T09_StorageReceivesGift_IsStored()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.State == GiftState.Stored, 20f, "gift stored");
            Assert.AreEqual(1, storage.Count, "Storage must contain exactly one gift");
            Assert.IsTrue(storage.Stored.ContainsKey(gift.GiftId), "Stored gift must be registered by id");
            Assert.GreaterOrEqual(gift.transform.position.x, 6.4f, "Gift must sit in a storage slot");
        }

        // ------------------------------------------------------------------
        // 10. Multiple gifts processed -> no overlap, no duplicate processing
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T10_MultipleGifts_NoOverlapNoDuplicates()
        {
            manager.SpawnInterval = 0.6f;
            yield return WaitUntil(() => storage.Count == 3, 90f, "three gifts stored");

            Assert.AreEqual(3, storage.Count);
            var positions = new List<Vector3>();
            foreach (var kv in storage.Stored)
            {
                Assert.IsTrue(kv.Value.Processed, $"Gift {kv.Key} must be processed");
                Assert.AreEqual(1, wrappingStartedCounts[kv.Key], $"Gift {kv.Key} must be wrapped exactly once");
                positions.Add(kv.Value.transform.position);
            }

            for (int i = 0; i < positions.Count; i++)
                for (int j = i + 1; j < positions.Count; j++)
                    Assert.Greater(Vector3.Distance(positions[i], positions[j]), 0.5f, "Stored gifts must not overlap");
        }

        // ------------------------------------------------------------------
        // 11. Machine interruption -> safe recovery
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T11_MachineInterruption_SafeRecovery()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.State == GiftState.Wrapping && machine.Progress > 0.05f,
                10f, "wrapping in progress");

            machine.Pause();
            Assert.IsTrue(machine.Paused, "Machine must report paused");
            float progressAtPause = machine.Progress;
            for (int i = 0; i < 15; i++) yield return null;
            Assert.AreEqual(progressAtPause, machine.Progress, 0.001f, "Progress must not advance while paused");
            Assert.AreEqual(GiftState.Paused, gift.State, "Gift must be in the Paused state while the machine is paused");

            machine.Resume();
            Assert.AreEqual(GiftState.Wrapping, gift.State, "Gift must return to Wrapping on resume");
            yield return WaitUntil(() => gift.State == GiftState.Completed || gift.State == GiftState.Released
                                        || gift.State == GiftState.Stored, 15f, "recovery completion");
            Assert.IsTrue(gift.IsWrapped, "Wrapped gift must be produced after resume");
            Assert.AreNotEqual(GiftState.Error, gift.State, "Gift must not end in an error state");
        }

        // ------------------------------------------------------------------
        // 12. Conveyor interruption -> safe recovery
        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator T12_ConveyorInterruption_SafeRecovery()
        {
            Gift gift = manager.SpawnGift();
            yield return WaitUntil(() => gift.transform.position.x > 0.2f, 10f, "gift on belt");

            conveyor.StopBelt();
            float stoppedX = gift.transform.position.x;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(stoppedX, gift.transform.position.x, 0.001f, "Gift must not move while the belt is stopped");

            conveyor.StartBelt();
            yield return WaitUntil(() => gift.State == GiftState.Stored, 30f, "gift stored after restart");
            Assert.AreEqual(1, storage.Count, "Gift must still be delivered after interruption");
        }
    }
}
