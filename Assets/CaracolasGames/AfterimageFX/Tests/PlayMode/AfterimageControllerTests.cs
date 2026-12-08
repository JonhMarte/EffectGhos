using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageControllerTests
    {
        private TestRig _rig;
        private Material _ghostMat;
        private AfterimageProfile _profile;
        private AfterimageController _controller;

        [SetUp]
        public void SetUp()
        {
            _rig = TestRig.Create();
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profile = TestProfiles.Create(_ghostMat, duration: 1f, spawnInterval: 0.05f, maxActiveGhosts: 10);
            Assert.AreSame(_ghostMat, _profile.Material, "test profile material");
        }

        [TearDown]
        public void TearDown()
        {
            if (_controller != null)
            {
                Object.DestroyImmediate(_controller.gameObject);
            }

            _rig.Destroy();
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_ghostMat);
        }

        private AfterimageController NewController(bool withRenderer = true, bool withProfile = true)
        {
            var go = new GameObject("Controller");
            _controller = go.AddComponent<AfterimageController>();
            if (withRenderer)
            {
                _controller.TargetRenderer = _rig.Renderer;
            }

            if (withProfile)
            {
                _controller.SetProfile(_profile);
            }

            return _controller;
        }

        private static int LiveGhostObjects()
        {
            return Object.FindObjectsByType<AfterimageInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        }

        // ---- configuration ---------------------------------------------------------

        [Test]
        public void NoRenderer_SpawnReturnsNotConfigured_AndWarnsOnce()
        {
            NewController(withRenderer: false);
            LogAssert.Expect(LogType.Warning, new Regex("no Target Renderer"));

            Assert.IsFalse(_controller.Spawn());
            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.NotConfigured, _controller.LastSpawnResult);
            Assert.IsFalse(_controller.IsConfigured);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void NoProfile_UsesDefault_SpawnsAndWarnsOnce()
        {
            NewController(withProfile: false);
            LogAssert.Expect(LogType.Warning, new Regex("no Profile assigned"));

            Assert.IsTrue(_controller.UsesDefaultProfile);
            Assert.IsNotNull(_controller.Profile);
            Assert.IsTrue(_controller.Spawn());
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void DestroyedRenderer_IsNotConfigured()
        {
            NewController();
            Object.DestroyImmediate(_rig.Renderer);
            LogAssert.Expect(LogType.Warning, new Regex("no Target Renderer"));
            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.NotConfigured, _controller.LastSpawnResult);
        }

        [Test]
        public void DisabledRenderer_ReportsCaptureFailure()
        {
            NewController();
            _rig.Renderer.enabled = false;

            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.CaptureFailed, _controller.LastSpawnResult);
            Assert.AreEqual(CaptureStatus.RendererDisabled, _controller.LastCaptureStatus);
            Assert.AreEqual(0, _controller.ActiveGhostCount);
        }

        [Test]
        public void DisabledController_DoesNotSpawn()
        {
            NewController();
            _controller.enabled = false;
            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.ControllerDisabled, _controller.LastSpawnResult);
        }

        [Test]
        public void ZeroDurationProfile_DoesNotSpawn()
        {
            NewController();
            AfterimageProfile zero = TestProfiles.Create(_ghostMat, duration: 0f);
            try
            {
                _controller.SetProfile(zero);
                Assert.IsFalse(_controller.Spawn());
                Assert.AreEqual(AfterimageSpawnResult.ZeroDuration, _controller.LastSpawnResult);
            }
            finally
            {
                _controller.SetProfile(_profile);
                Object.DestroyImmediate(zero);
            }
        }

        // ---- spawn and intensity ---------------------------------------------------

        [Test]
        public void Spawn_CreatesOneGhost_InStoppedState()
        {
            NewController();
            Assert.IsFalse(_controller.IsPlaying);
            Assert.IsTrue(_controller.Spawn());
            Assert.AreEqual(1, _controller.ActiveGhostCount);
            Assert.IsFalse(_controller.IsPlaying);
        }

        [Test]
        public void SetIntensity_ScalesOpacityOfNewGhosts_AndClamps()
        {
            NewController();
            _controller.SetIntensity(0.5f);
            _controller.Spawn();
            AfterimageInstance ghost = FindNewestGhost();
            Assert.AreEqual(0.5f, ghost.CurrentColor.a, 1e-3f);

            _controller.SetIntensity(7f);
            Assert.AreEqual(1f, _controller.Intensity);
            _controller.SetIntensity(-2f);
            Assert.AreEqual(0f, _controller.Intensity);
            _controller.SetIntensity(float.NaN);
            Assert.AreEqual(0f, _controller.Intensity);
        }

        [Test]
        public void ZeroIntensity_SkipsCapture()
        {
            NewController();
            _controller.SetIntensity(0f);
            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.ZeroIntensity, _controller.LastSpawnResult);
            Assert.AreEqual(0, _controller.Stats.Active);
        }

        [UnityTest]
        public IEnumerator SetProfile_AppliesLimitImmediately()
        {
            NewController();
            for (int i = 0; i < 6; i++)
            {
                _controller.Spawn();
                yield return null; // one ghost per frame
            }

            Assert.AreEqual(6, _controller.ActiveGhostCount);

            AfterimageProfile small = TestProfiles.Create(_ghostMat, maxActiveGhosts: 2);
            try
            {
                _controller.SetProfile(small);
                Assert.AreEqual(2, _controller.ActiveGhostCount);
                Assert.AreSame(small, _controller.Profile);
            }
            finally
            {
                _controller.SetProfile(_profile);
                Object.DestroyImmediate(small);
            }
        }

        [UnityTest]
        public IEnumerator SecondSpawnInSameFrame_IsSkipped()
        {
            NewController();
            Assert.IsTrue(_controller.Spawn());
            Assert.IsFalse(_controller.Spawn());
            Assert.AreEqual(AfterimageSpawnResult.AlreadySpawnedThisFrame, _controller.LastSpawnResult);
            Assert.AreEqual(1, _controller.ActiveGhostCount);

            yield return null;
            Assert.IsTrue(_controller.Spawn(), "next frame spawns again");
        }

        [Test]
        public void SetProfileNull_ReturnsToDefault()
        {
            NewController();
            LogAssert.Expect(LogType.Warning, new Regex("no Profile assigned"));
            _controller.SetProfile(null);
            Assert.IsTrue(_controller.UsesDefaultProfile);
            Assert.IsTrue(_controller.Spawn());
        }

        // ---- play / stop -----------------------------------------------------------

        [UnityTest]
        public IEnumerator Play_SpawnsContinuously_StopLetsGhostsFade()
        {
            NewController();
            _controller.Play();
            Assert.IsTrue(_controller.IsPlaying);

            float end = Time.time + 0.3f;
            while (Time.time < end)
            {
                yield return null;
            }

            int created = _controller.Stats.Active;
            Assert.Greater(created, 1, "several ghosts while playing");

            _controller.Stop(AfterimageStopMode.LetGhostsFade);
            Assert.IsFalse(_controller.IsPlaying);
            yield return null;
            Assert.Greater(_controller.ActiveGhostCount, 0, "ghosts keep fading after Stop");

            end = Time.time + 1.2f;
            while (Time.time < end)
            {
                yield return null;
            }

            Assert.AreEqual(0, _controller.ActiveGhostCount, "all ghosts finished");
        }

        [UnityTest]
        public IEnumerator StopClearImmediately_HidesAllGhosts()
        {
            NewController();
            _controller.Play();
            yield return null;
            yield return null;
            Assert.Greater(_controller.ActiveGhostCount, 0);

            _controller.Stop(AfterimageStopMode.ClearImmediately);
            Assert.AreEqual(0, _controller.ActiveGhostCount);
            Assert.IsFalse(_controller.IsPlaying);
        }

        [UnityTest]
        public IEnumerator Play_IsIdempotent_AndStopModePropertyIsUsed()
        {
            NewController();
            _controller.StopMode = AfterimageStopMode.ClearImmediately;
            _controller.Play();
            _controller.Play();
            yield return null;
            _controller.Stop();
            Assert.AreEqual(0, _controller.ActiveGhostCount);
        }

        [UnityTest]
        public IEnumerator Disable_StopsAndHides_EnableResumesOnlyWithPlayOnEnable()
        {
            NewController();
            _controller.Play();
            yield return null;
            Assert.Greater(_controller.ActiveGhostCount, 0);

            _controller.enabled = false;
            Assert.IsFalse(_controller.IsPlaying);
            Assert.AreEqual(0, _controller.ActiveGhostCount);

            _controller.enabled = true;
            Assert.IsFalse(_controller.IsPlaying, "playOnEnable is off");

            _controller.enabled = false;
            TestProfiles.Overwrite(_controller, "{\"playOnEnable\":true}");
            _controller.enabled = true;
            Assert.IsTrue(_controller.IsPlaying);
        }

        // ---- cleanup ---------------------------------------------------------------

        [UnityTest]
        public IEnumerator DestroyingController_LeavesNoGhosts()
        {
            NewController();
            _controller.Play();
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            Assert.Greater(LiveGhostObjects(), 0);
            Object.Destroy(_controller.gameObject);
            _controller = null;
            yield return null;
            yield return null;

            Assert.AreEqual(0, LiveGhostObjects());
        }

        [UnityTest]
        public IEnumerator DestroyingCharacter_ControllerKeepsRunningSafely()
        {
            NewController();
            _controller.Play();
            yield return null;
            LogAssert.Expect(LogType.Warning, new Regex("no Target Renderer"));
            Object.Destroy(_rig.Root);

            // Wait longer than the spawn interval so the controller tries to spawn again.
            float end = Time.time + 0.2f;
            while (Time.time < end)
            {
                yield return null;
            }

            Assert.AreEqual(AfterimageSpawnResult.NotConfigured, _controller.LastSpawnResult);
        }

        private AfterimageInstance FindNewestGhost()
        {
            AfterimageInstance newest = null;
            foreach (AfterimageInstance g in Object.FindObjectsByType<AfterimageInstance>(FindObjectsSortMode.None))
            {
                if (g.IsPlaying)
                {
                    newest = g;
                }
            }

            Assert.IsNotNull(newest);
            return newest;
        }
    }
}
