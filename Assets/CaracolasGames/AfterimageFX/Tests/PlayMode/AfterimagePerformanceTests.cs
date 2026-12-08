using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>
    /// Phase 16: measurable guarantees (no managed allocations in steady state, prewarm with the right
    /// limit, global capture budget, interval multiplier). These are counts, not timings: no FPS here.
    /// </summary>
    public class AfterimagePerformanceTests
    {
        private TestRig _body;
        private TestRig _cape;
        private GameObject _helmet;
        private Material _ghostMat;
        private AfterimageProfile _profile;
        private AfterimageController _controller;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            AfterimageQuality.ResetToDefaults();
            _body = TestRig.Create("Perf Body");
            _cape = TestRig.Create("Perf Cape");
            _cape.Root.transform.SetParent(_body.Root.transform, false);
            _helmet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _helmet.transform.SetParent(_body.Bone1, false);

            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _profile = TestProfiles.Create(_ghostMat, duration: 0.5f, spawnInterval: 0.05f, maxActiveGhosts: 4);

            _controller = _body.Root.AddComponent<AfterimageController>();
            _controller.TargetRenderer = _body.Renderer;
            _controller.SetAdditionalRenderers(new[] { _cape.Renderer });
            _controller.SetStaticRenderers(new[] { _helmet.GetComponent<MeshRenderer>() });
            _controller.SetProfile(_profile);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            AfterimageQuality.ResetToDefaults();
            if (_helmet != null)
            {
                Object.DestroyImmediate(_helmet);
            }

            _cape.Destroy();
            _body.Destroy();
            Object.DestroyImmediate(_profile);
            Object.DestroyImmediate(_ghostMat);
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Spawn_SteadyState_DoesNotAllocate()
        {
            // Warm up: every pooled ghost created and every piece built once.
            for (int i = 0; i < 8; i++)
            {
                _controller.Spawn();
                yield return null;
            }

            for (int i = 0; i < 10; i++)
            {
                Assert.That(() => { _controller.Spawn(); }, Is.Not.AllocatingGCMemory(), $"frame {i}");
                Assert.That(_controller.LastSpawnResult, NUnit.Framework.Is.EqualTo(AfterimageSpawnResult.Spawned));
                Assert.That(_controller.LastCapturedPieceCount, NUnit.Framework.Is.EqualTo(3));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ControlCalls_DoNotAllocate()
        {
            var speed = _body.Root.AddComponent<SpeedAfterimageTrigger>();
            var dash = _body.Root.AddComponent<AfterimageDashTrigger>();
            yield return Frames(3);

            Assert.That(() =>
            {
                _controller.SetIntensity(0.5f);
                _controller.SetProfile(_profile);
                _controller.Play();
                _controller.Stop();
                _controller.ClearGhosts();
                speed.SetVelocity(new Vector3(3f, 1f, 0f));
                speed.SetSpeed(2f);
                dash.BeginDash();
                dash.EndDash();
            }, Is.Not.AllocatingGCMemory());
        }

        [UnityTest]
        public IEnumerator Prewarm_ControllerAddedFromCode_UsesAssignedProfileLimit()
        {
            yield return null; // Start runs after SetProfile, which happened right after AddComponent
            Assert.That(_controller.Stats.Created, NUnit.Framework.Is.EqualTo(4), "max of the assigned profile, not the default");
            Assert.That(_controller.Stats.Destroyed, NUnit.Framework.Is.Zero, "nothing built and trimmed");
        }

        [UnityTest]
        public IEnumerator FrameBudget_LimitsCapturesAcrossControllers_AndPlayingRetriesNextFrame()
        {
            TestRig other = TestRig.Create("Perf Other");
            var second = other.Root.AddComponent<AfterimageController>();
            second.TargetRenderer = other.Renderer;
            second.SetProfile(_profile);
            try
            {
                yield return null;
                AfterimageQuality.MaxCapturesPerFrame = 1;

                Assert.That(_controller.Spawn(), NUnit.Framework.Is.True);
                Assert.That(second.Spawn(), NUnit.Framework.Is.False);
                Assert.That(second.LastSpawnResult, NUnit.Framework.Is.EqualTo(AfterimageSpawnResult.FrameBudgetExceeded));
                Assert.That(AfterimageQuality.CapturesThisFrame, NUnit.Framework.Is.EqualTo(1));
                yield return null;

                Assert.That(second.Spawn(), NUnit.Framework.Is.True, "budget resets every frame");

                // Both playing: captures alternate, never two in one frame, and neither starves.
                _controller.ClearGhosts();
                second.ClearGhosts();
                int a = _controller.SpawnCount, b = second.SpawnCount;
                _controller.Play();
                second.Play();
                for (int i = 0; i < 30; i++)
                {
                    yield return null;
                    Assert.That(AfterimageQuality.CapturesThisFrame, NUnit.Framework.Is.LessThanOrEqualTo(1));
                }

                Assert.That(_controller.SpawnCount - a, NUnit.Framework.Is.GreaterThan(3));
                Assert.That(second.SpawnCount - b, NUnit.Framework.Is.GreaterThan(3));
            }
            finally
            {
                other.Destroy();
            }
        }

        [UnityTest]
        public IEnumerator SpawnIntervalMultiplier_ReducesContinuousSpawns()
        {
            yield return null;
            int before = _controller.SpawnCount;
            _controller.Play();
            yield return Frames(60);
            _controller.Stop();
            int normal = _controller.SpawnCount - before;

            AfterimageQuality.SpawnIntervalMultiplier = 2f;
            yield return null;
            before = _controller.SpawnCount;
            _controller.Play();
            yield return Frames(60);
            _controller.Stop();
            int halved = _controller.SpawnCount - before;

            // 1 s at a 0.05 s interval with 1/60 s frames: 15–20 spawns (float accumulation gives some 4-frame gaps).
            Assert.That(normal, NUnit.Framework.Is.InRange(15, 21));
            Assert.That(halved, NUnit.Framework.Is.InRange(normal * 0.4f, normal * 0.65f), $"normal {normal}, x2 {halved}");
        }

        [Test]
        public void Quality_ValuesAreClamped_AndResettable()
        {
            AfterimageQuality.MaxCapturesPerFrame = -5;
            Assert.That(AfterimageQuality.MaxCapturesPerFrame, NUnit.Framework.Is.Zero);
            AfterimageQuality.SpawnIntervalMultiplier = 0.1f;
            Assert.That(AfterimageQuality.SpawnIntervalMultiplier, NUnit.Framework.Is.EqualTo(1f));
            AfterimageQuality.SpawnIntervalMultiplier = float.NaN;
            Assert.That(AfterimageQuality.SpawnIntervalMultiplier, NUnit.Framework.Is.EqualTo(1f));
            AfterimageQuality.SpawnIntervalMultiplier = 1000f;
            Assert.That(AfterimageQuality.SpawnIntervalMultiplier, NUnit.Framework.Is.EqualTo(100f));
            AfterimageQuality.ResetToDefaults();
            Assert.That(AfterimageQuality.SpawnIntervalMultiplier, NUnit.Framework.Is.EqualTo(1f));
            Assert.That(AfterimageQuality.HasCaptureBudget, NUnit.Framework.Is.True);
        }
    }
}
