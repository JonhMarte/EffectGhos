using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageDashAndEventTests
    {
        private const float Dt = 1f / 60f;

        private TestRig _rig;
        private Material _ghostMat;
        private AfterimageProfile _profile;
        private AfterimageProfile _dashProfile;
        private AfterimageController _controller;
        private AfterimageDashTrigger _dash;
        private GameObject _extra;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Dt;
            _rig = TestRig.Create();
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profile = TestProfiles.Create(_ghostMat, duration: 0.5f, spawnInterval: 0.05f, maxActiveGhosts: 20);
            _dashProfile = TestProfiles.Create(_ghostMat, duration: 0.3f, spawnInterval: 0.05f, maxActiveGhosts: 20);

            _controller = _rig.Root.AddComponent<AfterimageController>();
            _controller.TargetRenderer = _rig.Renderer;
            _controller.SetProfile(_profile);

            _dash = _rig.Root.AddComponent<AfterimageDashTrigger>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_extra != null)
            {
                Object.DestroyImmediate(_extra);
            }

            _rig.Destroy();
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_dashProfile);
            Object.DestroyImmediate(_ghostMat);
        }

        private int Spawned => _controller.SpawnCount;

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        // ---- dash trigger ----------------------------------------------------------

        [UnityTest]
        public IEnumerator BeginDash_SpawnsUntilEndDash()
        {
            int changes = 0;
            _dash.DashChanged += _ => changes++;

            _dash.BeginDash();
            Assert.IsTrue(_dash.IsDashing);
            yield return Frames(30);
            Assert.IsTrue(_dash.IsDashing);
            Assert.Greater(Spawned, 5);
            Assert.IsFalse(_controller.IsPlaying, "dash spawns directly, it does not call Play");

            _dash.EndDash();
            Assert.IsFalse(_dash.IsDashing);
            int before = Spawned;
            yield return Frames(15);
            Assert.AreEqual(before, Spawned, "no ghosts after EndDash");
            Assert.AreEqual(2, changes);
        }

        [UnityTest]
        public IEnumerator FirstGhost_SpawnsInSameFrame()
        {
            _dash.BeginDash();
            Assert.AreEqual(0, Spawned);
            yield return null; // LateUpdate of the frame BeginDash was called in
            Assert.AreEqual(1, Spawned);
        }

        [UnityTest]
        public IEnumerator TimedDash_EndsByItself()
        {
            _dash.Dash(0.2f);
            yield return Frames(5);
            Assert.IsTrue(_dash.IsDashing);
            yield return Frames(20);
            Assert.IsFalse(_dash.IsDashing);
        }

        [Test]
        public void TimedDash_InvalidDuration_Ignored()
        {
            _dash.Dash(0f);
            _dash.Dash(-1f);
            _dash.Dash(float.NaN);
            Assert.IsFalse(_dash.IsDashing);
        }

        [UnityTest]
        public IEnumerator MaxDashDuration_EndsForgottenDash()
        {
            _dash.MaxDashDuration = 0.3f;
            _dash.BeginDash();
            yield return Frames(10);
            Assert.IsTrue(_dash.IsDashing);
            yield return Frames(20);
            Assert.IsFalse(_dash.IsDashing, "EndDash was never called; the safety limit ended it");
        }

        [UnityTest]
        public IEnumerator BeginDash_WhileDashing_RestartsSafetyTimer()
        {
            _dash.MaxDashDuration = 0.3f;
            int changes = 0;
            _dash.DashChanged += _ => changes++;

            _dash.BeginDash();
            yield return Frames(12); // 0.2 s
            _dash.BeginDash();
            yield return Frames(12); // 0.4 s since first Begin, 0.2 s since the second
            Assert.IsTrue(_dash.IsDashing);
            Assert.AreEqual(1, changes, "dashes do not nest");
        }

        [Test]
        public void DashProfile_SwappedDuringDash_RestoredAfter()
        {
            _dash.DashProfile = _dashProfile;
            _dash.BeginDash();
            Assert.AreSame(_dashProfile, _controller.Profile);
            _dash.EndDash();
            Assert.AreSame(_profile, _controller.Profile);
        }

        [Test]
        public void DashProfile_RestoresDefaultProfile()
        {
            _controller.SetProfile(null);
            Assert.IsTrue(_controller.UsesDefaultProfile);
            _dash.DashProfile = _dashProfile;
            _dash.BeginDash();
            Assert.AreSame(_dashProfile, _controller.Profile);
            _dash.EndDash();
            Assert.IsTrue(_controller.UsesDefaultProfile);
        }

        [Test]
        public void DashProfile_ChangedElsewhereDuringDash_NotOverwritten()
        {
            var other = TestProfiles.Create(_ghostMat);
            try
            {
                _dash.DashProfile = _dashProfile;
                _dash.BeginDash();
                _controller.SetProfile(other);
                _dash.EndDash();
                Assert.AreSame(other, _controller.Profile);
            }
            finally
            {
                _controller.SetProfile(_profile);
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void DisablingTrigger_EndsDash_AndRestoresProfile()
        {
            _dash.DashProfile = _dashProfile;
            _dash.BeginDash();
            _dash.enabled = false;
            Assert.IsFalse(_dash.IsDashing);
            Assert.AreSame(_profile, _controller.Profile);
        }

        [Test]
        public void BeginDash_WhenDisabled_IsIgnored()
        {
            _dash.enabled = false;
            _dash.BeginDash();
            Assert.IsFalse(_dash.IsDashing);
        }

        [UnityTest]
        public IEnumerator Dash_CombinedWithSpeedTrigger_AtMostOneGhostPerFrame()
        {
            var speed = _rig.Root.AddComponent<SpeedAfterimageTrigger>();
            speed.Source = SpeedAfterimageTrigger.SpeedSource.External;
            TestProfiles.Overwrite(speed, "{\"startSpeed\":6,\"stopSpeed\":4,\"minActiveTime\":0.1,\"smoothingTime\":0.05,\"externalTimeout\":0.2}");
            _controller.Play();
            _dash.BeginDash();

            for (int i = 0; i < 40; i++)
            {
                speed.SetSpeed(10f);
                int before = Spawned;
                yield return null;
                Assert.LessOrEqual(Spawned - before, 1, $"frame {i}");
            }

            Assert.IsTrue(speed.IsActive);
            Assert.IsTrue(_dash.IsDashing);
            Assert.Greater(Spawned, 5);
        }

        // ---- Animation Event bridge -----------------------------------------------

        [UnityTest]
        public IEnumerator Bridge_Spawn_IsDeferredToLateUpdate()
        {
            var bridge = _rig.Root.AddComponent<AfterimageAnimationEventBridge>();
            bridge.SpawnFromAnimationEvent();
            Assert.IsTrue(bridge.HasPendingSpawn);
            Assert.AreEqual(0, Spawned, "nothing captured inside the event itself");

            yield return null;
            Assert.IsFalse(bridge.HasPendingSpawn);
            Assert.AreEqual(1, Spawned);
        }

        [UnityTest]
        public IEnumerator Bridge_OnChild_FindsControllerAndDashTriggerInParent()
        {
            var child = new GameObject("Animator Child");
            child.transform.SetParent(_rig.Root.transform, false);
            var bridge = child.AddComponent<AfterimageAnimationEventBridge>();

            Assert.AreSame(_controller, bridge.Controller);
            Assert.AreSame(_dash, bridge.DashTrigger);

            bridge.BeginDashFromAnimationEvent();
            Assert.IsTrue(_dash.IsDashing);
            yield return Frames(3);
            bridge.EndDashFromAnimationEvent();
            Assert.IsFalse(_dash.IsDashing);

            bridge.DashFromAnimationEvent(0.1f);
            Assert.IsTrue(_dash.IsDashing);
        }

        [Test]
        public void Bridge_ControllerEvents_ForwardToController()
        {
            var bridge = _rig.Root.AddComponent<AfterimageAnimationEventBridge>();
            bridge.PlayFromAnimationEvent();
            Assert.IsTrue(_controller.IsPlaying);
            bridge.StopFromAnimationEvent();
            Assert.IsFalse(_controller.IsPlaying);
            bridge.SetIntensityFromAnimationEvent(0.25f);
            Assert.AreEqual(0.25f, _controller.Intensity, 1e-5f);
            bridge.SetProfileFromAnimationEvent(_dashProfile);
            Assert.AreSame(_dashProfile, _controller.Profile);
        }

        [Test]
        public void Bridge_SetProfileWithWrongObject_WarnsAndKeepsProfile()
        {
            var bridge = _rig.Root.AddComponent<AfterimageAnimationEventBridge>();
            LogAssert.Expect(LogType.Warning, new Regex("needs an AfterimageProfile"));
            bridge.SetProfileFromAnimationEvent(_ghostMat);
            Assert.AreSame(_profile, _controller.Profile);
        }

        [Test]
        public void Bridge_WithoutDashTrigger_WarnsOnce()
        {
            Object.DestroyImmediate(_dash);
            var bridge = _rig.Root.AddComponent<AfterimageAnimationEventBridge>();

            LogAssert.Expect(LogType.Warning, new Regex("no AfterimageDashTrigger found"));
            bridge.BeginDashFromAnimationEvent();
            bridge.EndDashFromAnimationEvent();
            bridge.DashFromAnimationEvent(1f);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Bridge_WithoutController_WarnsOnce()
        {
            _extra = new GameObject("Lonely Bridge");
            var bridge = _extra.AddComponent<AfterimageAnimationEventBridge>();

            LogAssert.Expect(LogType.Warning, new Regex("no AfterimageController found"));
            bridge.SpawnFromAnimationEvent();
            bridge.PlayFromAnimationEvent();
            Assert.IsFalse(bridge.HasPendingSpawn);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LegacyAnimation_EventCallsBridge_SpawnsGhost()
        {
            _rig.Root.AddComponent<AfterimageAnimationEventBridge>();

            // A dummy child gives the clip a curve (and a length); the event is what matters.
            var dummy = new GameObject("Dummy");
            dummy.transform.SetParent(_rig.Root.transform, false);

            var clip = new AnimationClip { legacy = true, name = "EventClip", wrapMode = WrapMode.Once };
            clip.SetCurve("Dummy", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 0.5f, 1f));
            clip.AddEvent(new AnimationEvent
            {
                time = 0.1f,
                functionName = nameof(AfterimageAnimationEventBridge.SpawnFromAnimationEvent),
            });

            try
            {
                var animation = _rig.Root.AddComponent<Animation>();
                animation.AddClip(clip, clip.name);
                animation.Play(clip.name);

                yield return Frames(3); // 0.05 s: event not reached yet
                Assert.AreEqual(0, Spawned);

                yield return Frames(15); // past 0.1 s
                Assert.AreEqual(1, Spawned, "the clip's Animation Event spawned exactly one ghost");
            }
            finally
            {
                Object.Destroy(clip);
            }
        }
    }
}
