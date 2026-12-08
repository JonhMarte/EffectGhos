using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class SpeedAfterimageTriggerTests
    {
        private const float Dt = 1f / 60f;

        private TestRig _rig;
        private Material _ghostMat;
        private AfterimageProfile _profile;
        private AfterimageController _controller;
        private SpeedAfterimageTrigger _trigger;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Dt; // deterministic deltaTime in Play Mode tests
            _rig = TestRig.Create();
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profile = TestProfiles.Create(_ghostMat, duration: 0.5f, spawnInterval: 0.05f, maxActiveGhosts: 20);

            _controller = _rig.Root.AddComponent<AfterimageController>();
            _controller.TargetRenderer = _rig.Renderer;
            _controller.SetProfile(_profile);

            _trigger = _rig.Root.AddComponent<SpeedAfterimageTrigger>();
            TestProfiles.Overwrite(_trigger, "{\"startSpeed\":6,\"stopSpeed\":4,\"minActiveTime\":0.1,\"smoothingTime\":0.05,\"externalTimeout\":0.2}");
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            _rig.Destroy();
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_ghostMat);
        }

        private IEnumerator Frames(int count, System.Action eachFrame = null)
        {
            for (int i = 0; i < count; i++)
            {
                eachFrame?.Invoke();
                yield return null;
            }
        }

        private void MoveRig(float speed)
        {
            _rig.Root.transform.position += new Vector3(speed * Dt, 0f, 0f);
        }

        // ---- external speed --------------------------------------------------------

        [UnityTest]
        public IEnumerator External_AboveThreshold_SpawnsGhosts_BelowStops()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            int changes = 0;
            _trigger.ActiveChanged += _ => changes++;

            yield return Frames(30, () => _trigger.SetSpeed(10f));
            Assert.IsTrue(_trigger.IsActive);
            Assert.Greater(_controller.Stats.Active, 3);
            Assert.IsFalse(_controller.IsPlaying, "trigger spawns directly, it does not call Play");

            yield return Frames(40, () => _trigger.SetSpeed(0f));
            Assert.IsFalse(_trigger.IsActive);
            Assert.AreEqual(2, changes);

            int spawnedSoFar = _controller.Stats.Created + _controller.Stats.Recycled;
            yield return Frames(20, () => _trigger.SetSpeed(0f));
            Assert.AreEqual(spawnedSoFar, _controller.Stats.Created + _controller.Stats.Recycled, "no new ghosts");
        }

        [UnityTest]
        public IEnumerator External_StaleSpeed_TimesOut()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            yield return Frames(20, () => _trigger.SetSpeed(10f));
            Assert.IsTrue(_trigger.IsActive);

            yield return Frames(60); // nobody calls SetSpeed any more
            Assert.IsFalse(_trigger.IsActive);
            Assert.AreEqual(0f, _trigger.CurrentSpeed, 0.01f);
        }

        [UnityTest]
        public IEnumerator SetVelocity_IgnoresVerticalByDefault()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            yield return Frames(30, () => _trigger.SetVelocity(new Vector3(0f, -50f, 0f))); // falling
            Assert.IsFalse(_trigger.IsActive);

            yield return Frames(30, () => _trigger.SetVelocity(new Vector3(8f, -50f, 0f)));
            Assert.IsTrue(_trigger.IsActive);
        }

        // ---- transform measurement -------------------------------------------------

        [UnityTest]
        public IEnumerator MeasureTransform_FollowsMovement()
        {
            _trigger.Source = SpeedSource();
            yield return Frames(30, () => MoveRig(12f));
            Assert.IsTrue(_trigger.IsActive);
            Assert.AreEqual(12f, _trigger.CurrentSpeed, 1f);

            yield return Frames(40, () => MoveRig(1f));
            Assert.IsFalse(_trigger.IsActive);
        }

        [UnityTest]
        public IEnumerator Teleport_DoesNotTriggerGhosts()
        {
            _trigger.Source = SpeedSource();
            yield return Frames(5);
            _rig.Root.transform.position += new Vector3(1000f, 0f, 0f);
            yield return Frames(10);

            Assert.IsFalse(_trigger.IsActive);
            Assert.AreEqual(1, _trigger.RejectedTeleports);
            Assert.AreEqual(0, _controller.Stats.Active);
        }

        [UnityTest]
        public IEnumerator ResetMeasurement_AfterManualTeleport_NoSpike()
        {
            _trigger.Source = SpeedSource();
            _trigger.Overwrite("{\"maxPlausibleSpeed\":0}"); // no automatic teleport filter
            yield return Frames(5);
            _rig.Root.transform.position += new Vector3(30f, 0f, 0f);
            _trigger.ResetMeasurement();
            yield return Frames(10);
            Assert.IsFalse(_trigger.IsActive);
        }

        [UnityTest]
        public IEnumerator Paused_ZeroDeltaTime_IsHandled()
        {
            _trigger.Source = SpeedSource();
            yield return Frames(20, () => MoveRig(12f));
            Assert.IsTrue(_trigger.IsActive);

            Time.captureDeltaTime = 0f;
            float oldScale = Time.timeScale;
            Time.timeScale = 0f;
            try
            {
                yield return Frames(5);
                Assert.IsTrue(_trigger.IsActive, "paused frames neither crash nor drop the state");
            }
            finally
            {
                Time.timeScale = oldScale;
                Time.captureDeltaTime = Dt;
            }
        }

        // ---- independence and composition -----------------------------------------

        [UnityTest]
        public IEnumerator DisabledTrigger_SpawnsNothing_ControllerStillWorks()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            _trigger.enabled = false;
            yield return Frames(20, () => _trigger.SetSpeed(10f));
            Assert.IsFalse(_trigger.IsActive);
            Assert.AreEqual(0, _controller.Stats.Active);

            Assert.IsTrue(_controller.Spawn());
        }

        [UnityTest]
        public IEnumerator DisablingWhileActive_StopsAndReports()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            bool? last = null;
            _trigger.ActiveChanged += a => last = a;
            yield return Frames(20, () => _trigger.SetSpeed(10f));
            Assert.IsTrue(_trigger.IsActive);

            _trigger.enabled = false;
            Assert.IsFalse(_trigger.IsActive);
            Assert.AreEqual(false, last);
        }

        [UnityTest]
        public IEnumerator CombinedWithPlay_AtMostOneGhostPerFrame()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            TestProfiles.Overwrite(_trigger, "{\"useProfileInterval\":false,\"customInterval\":0.01}");
            AfterimageProfile fast = TestProfiles.Create(_ghostMat, duration: 2f, spawnInterval: 0.01f, maxActiveGhosts: 100);
            try
            {
                _controller.SetProfile(fast);
                _controller.Play();
                const int frames = 30;
                yield return Frames(frames, () => _trigger.SetSpeed(10f));

                Assert.LessOrEqual(_controller.Stats.Active, frames + 1);
                Assert.Greater(_controller.Stats.Active, frames / 2);
            }
            finally
            {
                _controller.Stop(AfterimageStopMode.ClearImmediately);
                _controller.SetProfile(_profile);
                Object.DestroyImmediate(fast);
            }
        }

        [UnityTest]
        public IEnumerator DisabledController_TriggerFailsHarmlessly()
        {
            _trigger.Source = SpeedAfterimageTrigger.SpeedSource.External;
            _controller.enabled = false;
            yield return Frames(20, () => _trigger.SetSpeed(10f));
            Assert.IsTrue(_trigger.IsActive);
            Assert.AreEqual(AfterimageSpawnResult.ControllerDisabled, _controller.LastSpawnResult);
            Assert.AreEqual(0, _controller.Stats.Active);
        }

        private static SpeedAfterimageTrigger.SpeedSource SpeedSource()
        {
            return SpeedAfterimageTrigger.SpeedSource.MeasureTransform;
        }
    }

    internal static class TriggerTestExtensions
    {
        public static void Overwrite(this SpeedAfterimageTrigger trigger, string json)
        {
            TestProfiles.Overwrite(trigger, json);
        }
    }
}
