using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageActiveSetTests
    {
        private TestRig _rig;
        private Material _ghostMat;
        private readonly List<AfterimageInstance> _created = new List<AfterimageInstance>();
        private readonly List<AfterimageInstance> _released = new List<AfterimageInstance>();

        [SetUp]
        public void SetUp()
        {
            _rig = TestRig.Create();
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (AfterimageInstance g in _created)
            {
                if (g != null)
                {
                    Object.DestroyImmediate(g.gameObject);
                }
            }

            _created.Clear();
            _released.Clear();
            _rig.Destroy();
            Object.DestroyImmediate(_ghostMat);
        }

        private AfterimageInstance Spawn(float duration, float startTime)
        {
            AfterimageInstance g = AfterimageInstance.Create();
            _created.Add(g);
            g.CaptureFrom(_rig.Renderer, _ghostMat);
            g.Begin(new AfterimageFadeSettings(duration, 1f, 0f, Color.white), startTime);
            return g;
        }

        private AfterimageActiveSet RecordingSet()
        {
            return new AfterimageActiveSet(g => _released.Add(g));
        }

        [Test]
        public void Tick_ReleasesOnlyFinishedGhosts_InOrder()
        {
            AfterimageActiveSet set = RecordingSet();
            AfterimageInstance shortLived = Spawn(1f, 0f);
            AfterimageInstance longLived = Spawn(3f, 0f);
            set.Add(shortLived);
            set.Add(longLived);

            set.Tick(0.5f);
            Assert.AreEqual(2, set.Count);
            Assert.IsEmpty(_released);

            set.Tick(1.5f);
            Assert.AreEqual(1, set.Count);
            CollectionAssert.AreEqual(new[] { shortLived }, _released);
            Assert.AreSame(longLived, set.Active[0]);

            set.Tick(3f);
            Assert.AreEqual(0, set.Count);
            CollectionAssert.AreEqual(new[] { shortLived, longLived }, _released);
        }

        [Test]
        public void Add_NotPlayingGhost_IsReleasedImmediately()
        {
            AfterimageActiveSet set = RecordingSet();
            AfterimageInstance zero = Spawn(0f, 0f);
            set.Add(zero);

            Assert.AreEqual(0, set.Count);
            CollectionAssert.AreEqual(new[] { zero }, _released);
        }

        [Test]
        public void Add_SameGhostTwice_IsOwnedOnce()
        {
            AfterimageActiveSet set = RecordingSet();
            AfterimageInstance g = Spawn(1f, 0f);
            set.Add(g);
            set.Add(g);
            set.ReleaseAll();

            Assert.AreEqual(1, _released.Count, "a ghost must never be released twice");
        }

        [Test]
        public void Add_Null_IsIgnored()
        {
            AfterimageActiveSet set = RecordingSet();
            set.Add(null);
            Assert.AreEqual(0, set.Count);
            Assert.IsEmpty(_released);
        }

        [Test]
        public void ReleaseAll_HidesAndReleasesEveryGhostOnce()
        {
            AfterimageActiveSet set = RecordingSet();
            AfterimageInstance a = Spawn(5f, 0f);
            AfterimageInstance b = Spawn(5f, 0f);
            set.Add(a);
            set.Add(b);

            set.ReleaseAll();
            set.ReleaseAll();

            Assert.AreEqual(0, set.Count);
            CollectionAssert.AreEqual(new[] { a, b }, _released);
            Assert.IsFalse(a.IsVisible);
            Assert.IsFalse(b.IsVisible);
        }

        [Test]
        public void GhostDestroyedFromOutside_IsDroppedWithoutRelease()
        {
            AfterimageActiveSet set = RecordingSet();
            AfterimageInstance g = Spawn(5f, 0f);
            set.Add(g);
            Object.DestroyImmediate(g.gameObject);

            Assert.DoesNotThrow(() => set.Tick(1f));
            Assert.AreEqual(0, set.Count);
            Assert.IsEmpty(_released);
            Assert.DoesNotThrow(() => set.ReleaseAll());
        }

        [Test]
        public void Dispose_ReleasesAll_IsIdempotent_AndRejectsAdds()
        {
            AfterimageActiveSet set = RecordingSet();
            set.Add(Spawn(5f, 0f));

            set.Dispose();
            set.Dispose();

            Assert.AreEqual(1, _released.Count);
            Assert.Throws<ObjectDisposedException>(() => set.Add(Spawn(5f, 0f)));
        }

        [Test]
        public void DefaultRelease_DestroysGhostAndItsMesh()
        {
            var set = new AfterimageActiveSet();
            AfterimageInstance g = Spawn(1f, 0f);
            Mesh mesh = g.Mesh;
            set.Add(g);

            set.Tick(2f);

            Assert.IsTrue(g == null, "ghost GameObject destroyed");
            Assert.IsTrue(mesh == null, "ghost mesh destroyed");
        }

        [Test]
        public void DefaultRelease_OnDispose_LeavesNoGhosts()
        {
            var set = new AfterimageActiveSet();
            var meshes = new List<Mesh>();
            for (int i = 0; i < 5; i++)
            {
                AfterimageInstance g = Spawn(10f, 0f);
                meshes.Add(g.Mesh);
                set.Add(g);
            }

            set.Dispose();

            foreach (AfterimageInstance g in _created)
            {
                Assert.IsTrue(g == null);
            }

            foreach (Mesh m in meshes)
            {
                Assert.IsTrue(m == null);
            }
        }
    }
}
