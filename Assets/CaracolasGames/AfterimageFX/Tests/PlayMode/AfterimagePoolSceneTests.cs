using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>Play Mode checks that need real scene loading and deferred Destroy.</summary>
    public class AfterimagePoolSceneTests
    {
        private Material _ghostMat;

        [SetUp]
        public void SetUp()
        {
            _ghostMat = new Material(Shader.Find("Caracolas Games/Afterimage FX/Ghost Unlit"));
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_ghostMat);
        }

        private static bool Spawn(AfterimagePool pool, TestRig rig, Material mat, float duration = 5f)
        {
            if (!pool.TryAcquire(out AfterimageInstance ghost))
            {
                return false;
            }

            ghost.CaptureFrom(rig.Renderer, mat);
            ghost.Begin(new AfterimageFadeSettings(duration, 1f, 0f, Color.white));
            pool.Activate(ghost);
            return true;
        }

        [UnityTest]
        public IEnumerator UnloadingScene_DestroysGhostsAndMeshes_PoolRecovers()
        {
            Scene original = SceneManager.GetActiveScene();
            Scene temp = SceneManager.CreateScene("Afterimage Temp Scene");
            SceneManager.SetActiveScene(temp);

            TestRig rig = TestRig.Create();
            var pool = new AfterimagePool(4, AfterimageSaturationPolicy.DiscardNew, "Scene Afterimages");
            for (int i = 0; i < 4; i++)
            {
                Spawn(pool, rig, _ghostMat);
            }

            pool.Prewarm(4);
            var meshes = new List<Mesh>();
            foreach (AfterimageInstance g in pool.Active)
            {
                meshes.Add(g.Mesh);
            }

            Assert.AreEqual(temp, pool.Container.gameObject.scene);

            SceneManager.SetActiveScene(original);
            yield return SceneManager.UnloadSceneAsync(temp);
            yield return null; // let deferred Destroy run

            foreach (Mesh m in meshes)
            {
                Assert.IsTrue(m == null, "ghost meshes are released with their scene");
            }

            // The pool keeps working in the remaining scene.
            TestRig rig2 = TestRig.Create("Rig 2");
            Assert.IsTrue(Spawn(pool, rig2, _ghostMat), "destroyed ghosts no longer count towards the limit");
            Assert.AreEqual(original, pool.Container.gameObject.scene);

            pool.Dispose();
            rig2.Destroy();
            rig.Destroy(); // its objects were already unloaded; only the mesh is left to destroy
            yield return null;
        }

        [UnityTest]
        public IEnumerator Dispose_InPlayMode_LeavesNoGhostObjects()
        {
            TestRig rig = TestRig.Create();
            var pool = new AfterimagePool(6, AfterimageSaturationPolicy.RecycleOldest, "Dispose Afterimages");
            for (int i = 0; i < 10; i++)
            {
                Spawn(pool, rig, _ghostMat);
                yield return null;
                pool.Tick();
            }

            int before = Object.FindObjectsByType<AfterimageInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Assert.Greater(before, 0);

            pool.Dispose();
            yield return null;

            int after = Object.FindObjectsByType<AfterimageInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Assert.AreEqual(0, after);
            rig.Destroy();
        }

        [UnityTest]
        public IEnumerator Fade_RunsWithRealTime_AndRecycles()
        {
            TestRig rig = TestRig.Create();
            var pool = new AfterimagePool(3, AfterimageSaturationPolicy.RecycleOldest, "Fade Afterimages");
            Spawn(pool, rig, _ghostMat, 0.1f);
            Assert.AreEqual(1, pool.ActiveCount);

            float end = Time.time + 0.3f;
            while (Time.time < end)
            {
                pool.Tick();
                yield return null;
            }

            Assert.AreEqual(0, pool.ActiveCount);
            Assert.AreEqual(1, pool.InactiveCount);

            pool.Dispose();
            rig.Destroy();
        }
    }
}
