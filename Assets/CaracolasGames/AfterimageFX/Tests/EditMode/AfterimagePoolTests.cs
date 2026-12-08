using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimagePoolTests
    {
        private TestRig _rig;
        private Material _ghostMat;
        private AfterimagePool _pool;
        private float _now;

        [SetUp]
        public void SetUp()
        {
            _rig = TestRig.Create();
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
            _now = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            _pool?.Dispose();
            _pool = null;
            _rig.Destroy();
            Object.DestroyImmediate(_ghostMat);
        }

        private AfterimagePool NewPool(int max, AfterimageSaturationPolicy policy)
        {
            _pool = new AfterimagePool(max, policy, "Test Afterimages");
            return _pool;
        }

        /// <summary>Acquire, capture, begin and activate, like a controller would.</summary>
        private bool Spawn(float duration = 1f)
        {
            if (!_pool.TryAcquire(out AfterimageInstance ghost))
            {
                return false;
            }

            ghost.CaptureFrom(_rig.Renderer, _ghostMat);
            ghost.Begin(new AfterimageFadeSettings(duration, 1f, 0f, Color.white), _now);
            _pool.Activate(ghost);
            return true;
        }

        private static void AssertDistinctMeshes(IReadOnlyList<AfterimageInstance> ghosts)
        {
            var seen = new HashSet<Mesh>();
            foreach (AfterimageInstance g in ghosts)
            {
                Assert.IsTrue(seen.Add(g.Mesh), "two active ghosts share a mesh");
            }
        }

        // ---- reuse -----------------------------------------------------------------

        [Test]
        public void FinishedGhosts_AreReused_NotRecreated()
        {
            NewPool(4, AfterimageSaturationPolicy.RecycleOldest);
            Spawn(); Spawn();
            Assert.AreEqual(2, _pool.Stats.Created);

            _now = 2f;
            _pool.Tick(_now);
            Assert.AreEqual(0, _pool.ActiveCount);
            Assert.AreEqual(2, _pool.InactiveCount);

            Spawn(); Spawn();
            Assert.AreEqual(2, _pool.Stats.Created, "no new ghosts after warm-up");
            Assert.AreEqual(0, _pool.Stats.Destroyed);
        }

        [Test]
        public void Prewarm_CreatesUpToMax_Once()
        {
            NewPool(5, AfterimageSaturationPolicy.RecycleOldest);
            _pool.Prewarm(50);
            Assert.AreEqual(5, _pool.InactiveCount);
            _pool.Prewarm(5);
            Assert.AreEqual(5, _pool.Stats.Created);

            for (int i = 0; i < 5; i++)
            {
                Spawn();
            }

            Assert.AreEqual(5, _pool.Stats.Created);
        }

        [Test]
        public void Ghosts_LiveUnderContainer_AtSceneRoot()
        {
            NewPool(2, AfterimageSaturationPolicy.RecycleOldest);
            Spawn();
            Transform container = _pool.Container;
            Assert.IsNull(container.parent);
            Assert.AreSame(container, _pool.Active[0].transform.parent);
            Assert.AreNotSame(_rig.Root.transform, _pool.Active[0].transform.root);
        }

        // ---- saturation ------------------------------------------------------------

        [Test]
        public void RecycleOldest_ReusesOldestGhost_AndKeepsLimit()
        {
            NewPool(3, AfterimageSaturationPolicy.RecycleOldest);
            Spawn(); Spawn(); Spawn();
            AfterimageInstance oldest = _pool.Active[0];

            Assert.IsTrue(Spawn());
            Assert.AreEqual(3, _pool.ActiveCount);
            Assert.AreEqual(3, _pool.Stats.Created);
            Assert.AreEqual(1, _pool.Stats.Recycled);
            Assert.AreSame(oldest, _pool.Active[2], "the oldest ghost became the newest");
            AssertDistinctMeshes(_pool.Active);
        }

        [Test]
        public void DiscardNew_DropsRequest_AndKeepsOldGhosts()
        {
            NewPool(3, AfterimageSaturationPolicy.DiscardNew);
            Spawn(); Spawn(); Spawn();
            var before = new List<AfterimageInstance>(_pool.Active);

            Assert.IsFalse(Spawn());
            Assert.AreEqual(1, _pool.Stats.Discarded);
            CollectionAssert.AreEqual(before, _pool.Active);

            _now = 2f;
            _pool.Tick(_now);
            Assert.IsTrue(Spawn(), "spawning resumes once ghosts finish");
        }

        [Test]
        public void FailedCapture_ReturnsGhostToPool()
        {
            NewPool(3, AfterimageSaturationPolicy.RecycleOldest);
            _rig.Renderer.enabled = false;

            Assert.IsTrue(Spawn());
            Assert.AreEqual(0, _pool.ActiveCount);
            Assert.AreEqual(1, _pool.InactiveCount);
        }

        [Test]
        public void ZeroDuration_ReturnsGhostToPool()
        {
            NewPool(3, AfterimageSaturationPolicy.RecycleOldest);
            Spawn(0f);
            Assert.AreEqual(0, _pool.ActiveCount);
            Assert.AreEqual(1, _pool.InactiveCount);
        }

        // ---- limits ----------------------------------------------------------------

        [Test]
        public void LoweringMax_TrimsActiveAndInactive()
        {
            NewPool(6, AfterimageSaturationPolicy.RecycleOldest);
            for (int i = 0; i < 6; i++)
            {
                Spawn();
            }

            AfterimageInstance newest = _pool.Active[5];
            _pool.MaxActive = 2;

            Assert.AreEqual(2, _pool.ActiveCount);
            Assert.AreEqual(0, _pool.InactiveCount);
            Assert.AreEqual(4, _pool.Stats.Destroyed);
            Assert.AreSame(newest, _pool.Active[1], "newest ghosts survive");
        }

        [Test]
        public void RaisingMax_AllowsMoreGhosts()
        {
            NewPool(2, AfterimageSaturationPolicy.DiscardNew);
            Spawn(); Spawn();
            Assert.IsFalse(Spawn());
            _pool.MaxActive = 3;
            Assert.IsTrue(Spawn());
            Assert.AreEqual(3, _pool.ActiveCount);
        }

        [Test]
        public void MaxActive_IsAtLeastOne()
        {
            NewPool(0, AfterimageSaturationPolicy.RecycleOldest);
            Assert.AreEqual(1, _pool.MaxActive);
            _pool.MaxActive = -3;
            Assert.AreEqual(1, _pool.MaxActive);
        }

        // ---- cleanup ---------------------------------------------------------------

        [Test]
        public void ReleaseAll_HidesButKeepsGhosts()
        {
            NewPool(3, AfterimageSaturationPolicy.RecycleOldest);
            Spawn(); Spawn();
            _pool.ReleaseAll();

            Assert.AreEqual(0, _pool.ActiveCount);
            Assert.AreEqual(2, _pool.InactiveCount);
            Assert.AreEqual(0, _pool.Stats.Destroyed);
        }

        [Test]
        public void Dispose_DestroysGhostsMeshesAndContainer_AndIsIdempotent()
        {
            NewPool(4, AfterimageSaturationPolicy.RecycleOldest);
            Spawn(); Spawn();
            _now = 2f;
            _pool.Tick(_now);
            Spawn();

            var meshes = new List<Mesh>();
            var gos = new List<GameObject>();
            foreach (Transform child in _pool.Container)
            {
                gos.Add(child.gameObject);
                meshes.Add(child.GetComponent<AfterimageInstance>().Mesh);
            }

            GameObject container = _pool.Container.gameObject;
            _pool.Dispose();
            _pool.Dispose();

            Assert.IsTrue(container == null);
            foreach (GameObject go in gos)
            {
                Assert.IsTrue(go == null);
            }

            foreach (Mesh m in meshes)
            {
                Assert.IsTrue(m == null);
            }

            Assert.Throws<ObjectDisposedException>(() => _pool.TryAcquire(out _));
            _pool = null;
        }

        [Test]
        public void Clear_DestroysEverything_ButPoolStaysUsable()
        {
            NewPool(3, AfterimageSaturationPolicy.RecycleOldest);
            Spawn(); Spawn();
            _pool.Clear();

            Assert.AreEqual(0, _pool.ActiveCount);
            Assert.AreEqual(0, _pool.InactiveCount);
            Assert.AreEqual(2, _pool.Stats.Destroyed);
            Assert.IsTrue(Spawn());
        }

        [Test]
        public void ContainerDestroyedFromOutside_PoolRecovers()
        {
            NewPool(3, AfterimageSaturationPolicy.DiscardNew);
            Spawn(); Spawn(); Spawn();
            _pool.Tick(5f);
            Spawn();
            Object.DestroyImmediate(_pool.Container.gameObject); // like a scene unload

            Assert.IsTrue(Spawn(), "destroyed ghosts no longer count towards the limit");
            Assert.IsNotNull(_pool.Container);
            Assert.AreSame(_pool.Container, _pool.Active[0].transform.parent);
        }

        // ---- stress ----------------------------------------------------------------

        [TestCase(AfterimageSaturationPolicy.RecycleOldest)]
        [TestCase(AfterimageSaturationPolicy.DiscardNew)]
        public void Stress_ThousandsOfSpawns_StayBounded(AfterimageSaturationPolicy policy)
        {
            const int max = 10;
            NewPool(max, policy);
            var allMeshes = new HashSet<Mesh>();

            // 3000 spawns at 120 Hz with 0.25 s life ≈ 30 wanted alive, limit 10.
            for (int frame = 0; frame < 3000; frame++)
            {
                _now = frame / 120f;
                _rig.Bone1.localRotation = Quaternion.Euler(0f, 0f, frame % 90);
                _pool.Tick(_now);
                Spawn(0.25f);

                Assert.LessOrEqual(_pool.ActiveCount, max);
                Assert.LessOrEqual(_pool.ActiveCount + _pool.InactiveCount, max);
                foreach (AfterimageInstance g in _pool.Active)
                {
                    allMeshes.Add(g.Mesh);
                }
            }

            AfterimagePoolStats s = _pool.Stats;
            Assert.LessOrEqual(s.Created, max, "pool never grows beyond the limit");
            Assert.AreEqual(0, s.Destroyed);
            Assert.LessOrEqual(allMeshes.Count, max, "meshes are reused, not reallocated");
            AssertDistinctMeshes(_pool.Active);

            if (policy == AfterimageSaturationPolicy.RecycleOldest)
            {
                Assert.Greater(s.Recycled, 0);
                Assert.AreEqual(0, s.Discarded);
            }
            else
            {
                Assert.Greater(s.Discarded, 0);
                Assert.AreEqual(0, s.Recycled);
            }

            TestContext.WriteLine($"{policy}: created {s.Created}, recycled {s.Recycled}, discarded {s.Discarded}");
        }
    }
}
