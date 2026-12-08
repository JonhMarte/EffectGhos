using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>
    /// Phase 15 QA: end-to-end lifecycle scenarios on a full character (3 skinned parts + 1 static part)
    /// that the unit tests only cover piece by piece. The leak checks compare live Mesh / ghost objects
    /// against a snapshot taken before the controller existed.
    /// </summary>
    public class AfterimageLifecycleQATests
    {
        private TestRig _body;
        private TestRig _cape;
        private TestRig _hair;
        private GameObject _helmet;
        private Material _ghostMat;
        private AfterimageProfile _profileA;
        private AfterimageProfile _profileB;
        private AfterimageController _controller;
        private HashSet<int> _meshesBefore;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _body = TestRig.Create("QA Body");
            _cape = TestRig.Create("QA Cape");
            _cape.Root.transform.SetParent(_body.Root.transform, false);
            _hair = TestRig.Create("QA Hair");
            _hair.Root.transform.SetParent(_body.Root.transform, false);
            _helmet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _helmet.name = "QA Helmet";
            _helmet.transform.SetParent(_body.Bone1, false);

            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profileA = TestProfiles.Create(_ghostMat, duration: 0.3f, spawnInterval: 0.05f, maxActiveGhosts: 5);
            _profileB = TestProfiles.Create(_ghostMat, duration: 0.6f, spawnInterval: 0.02f, maxActiveGhosts: 2);

            _meshesBefore = LiveMeshIds();

            _controller = _body.Root.AddComponent<AfterimageController>();
            _controller.TargetRenderer = _body.Renderer;
            _controller.SetAdditionalRenderers(new[] { _cape.Renderer, _hair.Renderer });
            _controller.SetStaticRenderers(new[] { _helmet.GetComponent<MeshRenderer>() });
            _controller.SetProfile(_profileA);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_helmet != null)
            {
                Object.DestroyImmediate(_helmet);
            }

            _hair.Destroy();
            _cape.Destroy();
            _body.Destroy();
            Object.DestroyImmediate(_profileA);
            Object.DestroyImmediate(_profileB);
            Object.DestroyImmediate(_ghostMat);
        }

        private static HashSet<int> LiveMeshIds()
        {
            var ids = new HashSet<int>();
            foreach (Mesh m in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                ids.Add(m.GetInstanceID());
            }

            return ids;
        }

        private List<string> NewMeshes()
        {
            var leaked = new List<string>();
            foreach (Mesh m in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                if (!_meshesBefore.Contains(m.GetInstanceID()))
                {
                    leaked.Add(m.name);
                }
            }

            return leaked;
        }

        private int Live() => _controller.Stats.Created - _controller.Stats.Destroyed;

        private static int GhostObjectCount() =>
            Resources.FindObjectsOfTypeAll<AfterimageInstance>().Length;

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator FullLifecycle_DestroyCharacter_LeavesNoMeshesOrGhosts()
        {
            _controller.Play();
            yield return Frames(20);
            _controller.SetProfile(_profileB);
            yield return Frames(20);
            _controller.Stop();
            _controller.Play();
            yield return Frames(10);
            Assert.That(_controller.LastCapturedPieceCount, Is.EqualTo(4));
            Assert.That(NewMeshes().Count, Is.GreaterThan(0), "sanity: ghosts own meshes while alive");

            Object.Destroy(_body.Root); // character (and its controller) destroyed mid-trail
            yield return Frames(2);

            Assert.That(GhostObjectCount(), Is.Zero);
            Assert.That(NewMeshes(), Is.Empty, "every ghost-owned mesh is released");
        }

        [UnityTest]
        public IEnumerator PlayStop_ManyCycles_PoolStaysBounded_NoLeaks()
        {
            for (int i = 0; i < 100; i++)
            {
                _controller.Play();
                yield return null;
                _controller.Stop(i % 2 == 0 ? AfterimageStopMode.LetGhostsFade : AfterimageStopMode.ClearImmediately);
            }

            // Stats.Created is cumulative and includes the default-profile prewarm done when the component is added by code.
            Assert.That(Live(), Is.LessThanOrEqualTo(5), "never more live ghosts than the profile limit");
            Assert.That(_controller.Stats.Active + _controller.Stats.Inactive, Is.LessThanOrEqualTo(5));
            Assert.That(_controller.IsPlaying, Is.False);

            Object.DestroyImmediate(_controller);
            yield return null;
            Assert.That(GhostObjectCount(), Is.Zero);
            Assert.That(NewMeshes(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator SetProfile_WhilePlaying_KeepsPlaying_AndAppliesNewLimit()
        {
            _controller.Play();
            yield return Frames(30);
            Assert.That(_controller.ActiveGhostCount, Is.GreaterThan(2));

            _controller.SetProfile(_profileB);
            Assert.That(_controller.IsPlaying, Is.True);
            Assert.That(_controller.ActiveGhostCount, Is.LessThanOrEqualTo(2), "limit applied immediately");

            yield return Frames(30);
            Assert.That(_controller.IsPlaying, Is.True);
            Assert.That(_controller.ActiveGhostCount, Is.InRange(1, 2));
        }

        [UnityTest]
        public IEnumerator PoolFull_DiscardNew_RejectsSpawns_WithoutGrowing()
        {
            AfterimageProfile discard = TestProfiles.Create(_ghostMat, duration: 5f, maxActiveGhosts: 2,
                policy: AfterimageSaturationPolicy.DiscardNew);
            try
            {
                _controller.SetProfile(discard);
                Assert.That(_controller.Spawn(), Is.True);
                yield return null;
                Assert.That(_controller.Spawn(), Is.True);
                yield return null;

                for (int i = 0; i < 10; i++)
                {
                    Assert.That(_controller.Spawn(), Is.False);
                    Assert.That(_controller.LastSpawnResult, Is.EqualTo(AfterimageSpawnResult.PoolFull));
                    yield return null;
                }

                Assert.That(_controller.ActiveGhostCount, Is.EqualTo(2));
                Assert.That(Live(), Is.EqualTo(2));
                Assert.That(_controller.Stats.Discarded, Is.EqualTo(10));
            }
            finally
            {
                Object.DestroyImmediate(_controller);
                Object.DestroyImmediate(discard);
            }
        }

        [UnityTest]
        public IEnumerator PartDestroyedMidTrail_ControllerContinuesWithRemainingParts()
        {
            _controller.Play();
            yield return Frames(10);

            Object.Destroy(_cape.Root);
            Object.Destroy(_helmet);
            yield return Frames(10);

            Assert.That(_controller.IsPlaying, Is.True);
            Assert.That(_controller.LastSpawnResult, Is.EqualTo(AfterimageSpawnResult.Spawned));
            Assert.That(_controller.LastCapturedPieceCount, Is.EqualTo(2), "body + hair");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator DeactivatingCharacter_HidesGhosts_ReactivatingDoesNotLeak()
        {
            _controller.Play();
            yield return Frames(15);
            int created = _controller.Stats.Created;
            int recycledBefore = _controller.Stats.Created - _controller.Stats.Destroyed;

            _body.Root.SetActive(false);
            yield return null;
            Assert.That(_controller.ActiveGhostCount, Is.Zero, "disable hides every ghost");
            Assert.That(_controller.IsPlaying, Is.False);

            _body.Root.SetActive(true);
            _controller.Play();
            yield return Frames(15);
            Assert.That(Live(), Is.LessThanOrEqualTo(5));
            Assert.That(_controller.Stats.Created, Is.EqualTo(created), "ghosts are reused, not recreated");
            Assert.That(recycledBefore, Is.LessThanOrEqualTo(5));
        }

        [Test]
        public void Triggers_WithoutAnyController_DoNotThrow()
        {
            var go = new GameObject("QA Orphan Triggers");
            try
            {
                var speed = go.AddComponent<SpeedAfterimageTrigger>();
                var dash = go.AddComponent<AfterimageDashTrigger>();
                var bridge = go.AddComponent<AfterimageAnimationEventBridge>();

                Assert.DoesNotThrow(() =>
                {
                    speed.SetSpeed(50f);
                    speed.SetVelocity(Vector3.forward * 50f);
                    speed.ResetMeasurement();
                    dash.BeginDash();
                    dash.EndDash();
                    dash.Dash(0.2f);
                    bridge.SpawnFromAnimationEvent();
                    bridge.PlayFromAnimationEvent();
                    bridge.StopFromAnimationEvent();
                    bridge.SetIntensityFromAnimationEvent(0.5f);
                    bridge.BeginDashFromAnimationEvent();
                    bridge.EndDashFromAnimationEvent();
                });
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
