using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SomeoneSanta.Gameplay;
using SomeoneSanta.Phase07;

namespace SomeoneSanta.Phase08.Tests
{
    /// <summary>
    /// Phase 08 D7-D10 critical visual defect regression tests on the real game scene.
    /// D7 elf visibility/grounding, D8 cat orientation/grounding, D9 URP gift marker
    /// materials (no magenta), D10 workshop lighting/enclosure and machine presentation.
    /// </summary>
    public class Phase08VisualRegressionTests
    {
        private Scene testScene;
        private Scene gameScene;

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
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (testScene.IsValid() && testScene.isLoaded) SceneManager.SetActiveScene(testScene);
            if (gameScene.IsValid() && gameScene.isLoaded) yield return SceneManager.UnloadSceneAsync(gameScene);
            yield return null;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        [UnityTest]
        public IEnumerator D7_ElfStandsOnFloorFullyVisible_SpawnOnCameraSideOfConveyor()
        {
            yield return new WaitForSecondsRealtime(0.5f);

            var elf = GameObject.Find("Elf");
            Assert.IsNotNull(elf, "Elf missing");
            var cc = elf.GetComponent<CharacterController>();
            Assert.IsNotNull(cc, "Elf CharacterController missing");

            // Spawn must be on the camera side of the conveyor (belt occupies z -3.4..-2.6).
            Assert.Greater(elf.transform.position.z, -2.6f, "Elf spawn must be on the camera side of the conveyor (D7)");
            Assert.Less(elf.transform.position.z, -1.35f, "Elf spawn must stay inside the near play strip");
            Assert.Greater(elf.transform.position.y, -0.1f, "Elf must not fall through the floor");
            Assert.Less(Mathf.Abs(elf.transform.position.y), 0.1f, "Elf feet at floor height");
            Assert.IsTrue(Physics.Raycast(new Vector3(elf.transform.position.x, 0.5f, elf.transform.position.z), Vector3.down, out RaycastHit floorHit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(floorHit.point.y) < 0.05f,
                "Workshop floor collider must exist directly under the elf spawn");

            var smr = elf.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "Elf renderer missing");
            Bounds b = smr.bounds;
            Assert.Greater(b.min.y, -0.10f, "Elf mesh must not sink into the floor, minY=" + b.min.y);
            Assert.Less(b.min.y, 0.10f, "Elf mesh must stand on the floor, minY=" + b.min.y);
            Assert.Greater(b.size.y, 1.45f, "Elf full body must be rendered, height=" + b.size.y);

            // Head and feet both inside the gameplay camera frame.
            var cam = Camera.main;
            Assert.IsNotNull(cam, "Main camera missing");
            Vector3 feet = new Vector3(b.center.x, b.min.y, b.center.z);
            Vector3 head = new Vector3(b.center.x, b.max.y, b.center.z);
            Vector3 vf = cam.WorldToViewportPoint(feet);
            Vector3 vh = cam.WorldToViewportPoint(head);
            Assert.Greater(vf.z, 0.1f, "Elf feet behind camera");
            Assert.Greater(vh.z, 0.1f, "Elf head behind camera");
            Assert.IsTrue(WorkshopCameraRig.InFrame(vf), $"Elf feet outside frame: ({vf.x:F2},{vf.y:F2})");
            Assert.IsTrue(WorkshopCameraRig.InFrame(vh), $"Elf head outside frame: ({vh.x:F2},{vh.y:F2})");

            // The conveyor / belt must not occlude the elf body.
            Vector3 dir = b.center - cam.transform.position;
            if (Physics.Raycast(cam.transform.position, dir.normalized, out RaycastHit hit, dir.magnitude - 0.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Assert.IsTrue(hit.collider.transform.IsChildOf(elf.transform),
                    "Elf occluded by " + hit.collider.name + " at distance " + hit.distance.ToString("F2"));
            }

            // Spawn is inside the wrapping-station interaction radius.
            var wrap = GameObject.Find("WrapPoint");
            Assert.IsNotNull(wrap, "WrapPoint missing");
            var interaction = Object.FindAnyObjectByType<PlayerInteraction>();
            Assert.IsNotNull(interaction, "PlayerInteraction missing");
            float d = Vector3.Distance(elf.transform.position, wrap.transform.position);
            Assert.Less(d, interaction.InteractionRadius,
                $"Elf spawn must be in reach of the wrapping station: distance={d:F2} radius={interaction.InteractionRadius:F2}");
        }

        [UnityTest]
        public IEnumerator D8_CatUprightGroundedAndAnimated_StrayWorkshopPreviewDisabled()
        {
            yield return new WaitForSecondsRealtime(0.2f);

            // The stray imported workshop-FBX cat preview (sideways, floating) must be gone.
            var stray = GameObject.Find("ChristmasWorkshop/Mesh_0.001");
            Assert.IsTrue(stray == null || !stray.activeInHierarchy, "Stray workshop FBX cat preview must be disabled (D8)");

            var cat = Object.FindAnyObjectByType<CatCompanion>(FindObjectsInactive.Include);
            Assert.IsNotNull(cat, "CatCompanion missing");
            Assert.IsNotNull(cat.catRoot, "CatCompanion.catRoot missing");
            Assert.IsFalse(cat.IsVisible, "Cat companion must start hidden");

            cat.Show();
            yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(cat.IsVisible, "Cat companion visible after Show()");

            var smr = cat.catRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(smr, "Cat skinned renderer missing");
            var head = FindDeep(cat.catRoot.transform, "Head");
            var spine = FindDeep(cat.catRoot.transform, "Spine");
            var paw = FindDeep(cat.catRoot.transform, "L_FrontPaw_end");
            var pawR = FindDeep(cat.catRoot.transform, "R_FrontPaw_end");
            var rear = FindDeep(cat.catRoot.transform, "L_RearPaw_end");
            Assert.IsNotNull(head, "Cat Head bone missing");
            Assert.IsNotNull(spine, "Cat Spine bone missing");
            Assert.IsNotNull(paw, "Cat L_FrontPaw_end bone missing");
            Assert.IsNotNull(pawR, "Cat R_FrontPaw_end bone missing");
            Assert.IsNotNull(rear, "Cat L_RearPaw_end bone missing");

            // Upright: head above spine, spine above all four paws (no sideways/flipped root).
            Assert.Greater(head.position.y, spine.position.y, "Cat head must be above the spine (upright)");
            Assert.Greater(spine.position.y, paw.position.y, "Cat spine must be above front-left paw");
            Assert.Greater(spine.position.y, pawR.position.y, "Cat spine must be above front-right paw");
            Assert.Greater(spine.position.y, rear.position.y, "Cat spine must be above rear paw");
            // Phase 10: paw-level checks run after the reveal walk settles into Idle_Angry (below);
            // while Cat_Walking really animates its legs, one front paw is legitimately raised mid-stride.

            // Grounded: rendered skinned bounds touch the workshop floor (no floating/sinking).
            Bounds b = smr.bounds;
            Assert.Greater(b.min.y, -0.06f, "Cat must not sink below the floor, minY=" + b.min.y);
            Assert.Less(b.min.y, 0.08f, "Cat must not float above the floor, minY=" + b.min.y);
            Assert.Less(b.max.y, 1.0f, "Cat must be cat-sized, maxY=" + b.max.y);

            // Cat is inside the gameplay camera frame.
            var cam = Camera.main;
            Vector3 vp = cam.WorldToViewportPoint(b.center);
            Assert.Greater(vp.z, 0.1f, "Cat behind camera");
            Assert.IsTrue(WorkshopCameraRig.InFrame(vp), $"Cat outside frame: ({vp.x:F2},{vp.y:F2})");

            // Phase 15: the reveal walk uses the planted Cat_Walking clip at CatGait.WalkSpeed
            // (walkDistance 0.30 m -> 1.496 s of game time), so wait for the settle with a game-time deadline
            // instead of a fixed wall-clock delay (a backgrounded player test window can throttle game time).
            float settleUntil = Time.time + 5f;
            while (Time.time < settleUntil && cat.LastPlayedState != cat.angryState) yield return null;
            yield return null;
            // Root stable while animations play (no root motion drift/rotation).
            Vector3 pos0 = cat.transform.position;
            Quaternion rot0 = cat.transform.rotation;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.Less(Vector3.Distance(pos0, cat.transform.position), 0.005f, "Cat root must not drift/floating");
            Assert.Less(Quaternion.Angle(rot0, cat.transform.rotation), 0.5f, "Cat root must not rotate unexpectedly");
            Assert.AreEqual("Idle_Angry", cat.LastPlayedState, "Cat settles into Idle_Angry");

            // Phase 10: in the resting Idle_Angry state the legs are at rest -> paws must be level.
            Assert.Less(Mathf.Abs(paw.position.y - rear.position.y), 0.15f, "Front and rear paws at the same floor level (Idle_Angry)");
            Assert.Less(Mathf.Abs(paw.position.y - pawR.position.y), 0.08f, "Left/right front paws at the same level (Idle_Angry)");

            // Phase 10 mapping: calming triggers the Angry_Reaction (auto-returns to Idle_Angry).
            cat.ReactToCalming(1);
            yield return null;
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual("Angry_Reaction", cat.LastPlayedState, "Angry reaction state plays");
            Assert.IsTrue(cat.animator.GetCurrentAnimatorStateInfo(0).IsName("Angry_Reaction"));
            cat.Escape();
            yield return null;
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual("Angry_Reaction", cat.LastPlayedState, "Angry_Reaction state plays");
            Assert.IsTrue(cat.animator.GetCurrentAnimatorStateInfo(0).IsName("Angry_Reaction"));
            cat.Hide();
            yield return null;
            Assert.IsFalse(cat.IsVisible, "Cat hides");
        }

        [Test]
        public void D9_GiftMarkersUseUrpLitMaterial()
        {
            var root = new GameObject("Phase08MarkerProbe");
            try
            {
                var padding = GiftVisuals.CreateMarker(root.transform, "PaddingProbe", Vector3.zero, Vector3.one * 0.6f, new Color(0.6f, 0.4f, 0.2f));
                var longBox = GiftVisuals.CreateMarker(root.transform, "LongBoxProbe", Vector3.zero, new Vector3(0.32f, 0.32f, 1f), new Color(0.85f, 0.15f, 0.15f));
                foreach (var marker in new[] { padding, longBox })
                {
                    Assert.IsNotNull(marker, "marker missing");
                    var r = marker.GetComponent<Renderer>();
                    Assert.IsNotNull(r, "marker renderer missing");
                    Assert.IsNotNull(r.sharedMaterial, "marker material missing");
                    Assert.IsNotNull(r.sharedMaterial.shader, "marker shader missing");
                    Assert.IsTrue(r.sharedMaterial.shader.name.StartsWith("Universal Render Pipeline"),
                        "Gift marker material must use URP, got: " + r.sharedMaterial.shader.name);
                    Assert.IsFalse(r.sharedMaterial.shader.name.Contains("InternalError"), "Gift marker shader is an error shader");
                    Assert.IsTrue(r.sharedMaterial.HasProperty("_BaseColor"), "URP Lit marker must expose _BaseColor");
                }
                Assert.Greater(padding.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").r, 0.4f, "Padding material keeps its brown tint");
                Assert.Greater(longBox.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").r, 0.6f, "Long box material keeps its red tint");
                Assert.Less(longBox.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").g, 0.3f, "Long box is red, not magenta");
                Assert.AreEqual(0, root.GetComponentsInChildren<Collider>().Length, "Markers must stay collider-free");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator D9_AllActiveRenderersUseUrpCompatibleMaterials_NoMagenta()
        {
            yield return new WaitForSecondsRealtime(0.2f);
            int nonUrp = 0;
            string offenders = "";
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { nonUrp++; offenders += r.name + ":NULL "; continue; }
                    string sn = m.shader != null ? m.shader.name : "NULL";
                    if (sn.StartsWith("Universal Render Pipeline") || sn.StartsWith("TextMeshPro") || sn.StartsWith("UI/")
                        || sn.StartsWith("Sprites/") || sn.StartsWith("Hidden/")) continue;
                    nonUrp++;
                    offenders += r.name + ":" + m.name + "[" + sn + "] ";
                }
            }
            Assert.AreEqual(0, nonUrp, "Non-URP/missing material shaders (render magenta): " + offenders);
        }

        [UnityTest]
        public IEnumerator D10_WorkshopEnclosedLit_MachineRecognisableAtStation()
        {
            yield return new WaitForSecondsRealtime(0.2f);

            // --- room enclosure: full-size backdrop behind the imported 6x2 m wall panels
            var backdrop = GameObject.Find("Phase08_RoomBackdrop");
            Assert.IsNotNull(backdrop, "Room backdrop missing (black void behind walls)");
            var back = backdrop.transform.Find("Backdrop_Back");
            Assert.IsNotNull(back, "Backdrop_Back missing");
            var br = back.GetComponent<Renderer>();
            Assert.IsNotNull(br, "Backdrop renderer missing");
            Assert.GreaterOrEqual(br.bounds.size.x, 12.0f, "Backdrop must span the room width: " + br.bounds.size.x);
            Assert.GreaterOrEqual(br.bounds.size.y, 4.0f, "Backdrop must span the wall height: " + br.bounds.size.y);
            Assert.IsTrue(br.sharedMaterial.shader.name.StartsWith("Universal Render Pipeline"), "Backdrop material must be URP");

            // --- lighting: designed 4-light rig, readable ambient, no black crush / overbright
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.LessOrEqual(lights.Length, 4, "Too many active lights: " + lights.Length);
            var key = lights.FirstOrDefault(l => l.type == LightType.Directional);
            Assert.IsNotNull(key, "Directional key light missing");
            Assert.LessOrEqual(key.intensity, 4.0f, "Key light overbright");
            Assert.Greater(key.intensity, 0.5f, "Key light too dim");
            foreach (var l in lights)
            {
                Assert.LessOrEqual(l.intensity, 4.0f, "Light too intense: " + l.name);
                Assert.Greater(l.intensity, 0.2f, "Light too dim: " + l.name);
            }
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            Assert.Greater(RenderSettings.ambientIntensity, 0.9f, "Ambient intensity too low");
            Assert.Greater(RenderSettings.ambientEquatorColor.grayscale, 0.25f, "Ambient equator too dark: " + RenderSettings.ambientEquatorColor);
            // Key light must shine toward the back wall (negative Z) so the back wall is lit.
            Assert.Less(key.transform.forward.z, -0.2f, "Key light must not back-light the workshop back wall; forward=" + key.transform.forward);

            // --- post-processing: exposure lifted, no heavy vignette
            var pp = Object.FindAnyObjectByType<Phase07PostProcessing>();
            Assert.IsNotNull(pp, "Phase07PostProcessing missing");
            Assert.Greater(pp.postExposure, 0.05f, "Post exposure should lift the dark workshop");
            Assert.Less(pp.postExposure, 0.9f, "Post exposure too high (overexposure risk)");
            Assert.Less(pp.vignetteIntensity, 0.2f, "Vignette too heavy (dark corners)");

            // --- wrapping machine: imported Meshy machine parts at the wrapping station, recognisable size
            var cw = GameObject.Find("ChristmasWorkshop");
            Assert.IsNotNull(cw, "ChristmasWorkshop missing");
            Bounds machine = new Bounds();
            bool first = true;
            int parts = 0;
            foreach (Transform t in cw.transform)
            {
                if (!t.name.StartsWith("part_")) continue;
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Vector3 p = t.position;
                if (Mathf.Abs(p.x - 0.62f) > 1.6f || Mathf.Abs(p.z + 4.05f) > 1.6f) continue;
                if (first) { machine = r.bounds; first = false; } else machine.Encapsulate(r.bounds);
                parts++;
            }
            Assert.GreaterOrEqual(parts, 10, "Wrapping machine parts must be grouped at the wrapping station, found=" + parts);
            Assert.Greater(machine.size.y, 1.0f, "Wrapping machine must be recognisable size: " + machine.size);
            Assert.Less(machine.size.y, 1.9f, "Wrapping machine too tall: " + machine.size.y);
            Assert.Greater(machine.size.x, 0.9f, "Wrapping machine too narrow: " + machine.size.x);
            Assert.Less(machine.min.y, 0.12f, "Wrapping machine must stand on the floor, minY=" + machine.min.y);
            Assert.Greater(machine.max.y, 1.1f, "Wrapping machine must be visible above the belt, maxY=" + machine.max.y);
            // The machine body sits behind the conveyor gift path (no clipping with travelling gifts).
            Assert.Less(machine.max.z, -3.30f, "Wrapping machine must stay behind the gift path (z <= -3.30): " + machine.max.z);

            // --- conveyor is visually distinct from the storage rack
            var belt = GameObject.Find("BeltSurface").GetComponent<Renderer>();
            Assert.IsNotNull(belt, "BeltSurface renderer missing");
            Assert.AreNotEqual("Belt", GameObject.Find("StorageRack").GetComponent<Renderer>().sharedMaterial.name,
                "Storage rack must not reuse the conveyor belt material");
            Color beltColor = belt.sharedMaterial.GetColor("_BaseColor");
            Assert.Greater(beltColor.maxColorComponent, 0.2f, "Belt material too dark: " + beltColor);
            var roller = GameObject.Find("Roller_0").GetComponent<Renderer>();
            Assert.IsNotNull(roller, "Roller_0 missing");
            Assert.Less(roller.sharedMaterial.GetFloat("_Metallic"), 0.6f, "Roller metal without reflections renders black");
        }
    }
}
