#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>Checks that the benchmark runs end to end and writes a report. It asserts no timings.</summary>
    public class AfterimageBenchmarkSmokeTests
    {
        [UnityTest]
        public IEnumerator Benchmark_ShortRun_ProducesReport_WithinGhostLimits()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_DevTools/Benchmark/BenchmarkMannequin.prefab");
            var preset = AssetDatabase.LoadAssetAtPath<AfterimageProfile>("Assets/CaracolasGames/AfterimageFX/Presets/AfterimageProfile_SpeedDash.asset");
            Assert.That(prefab, Is.Not.Null, "run DevSetup first");
            Assert.That(preset, Is.Not.Null);

            var go = new GameObject("Benchmark (test)");
            go.SetActive(false);
            var bench = go.AddComponent<AfterimageBenchmark>();
            bench.Configure(prefab, new[] { preset }, 4, 0.2f, 0.5f);
            go.SetActive(true);

            float timeout = Time.realtimeSinceStartup + 10f;
            while (!bench.Finished && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
            }

            try
            {
                Assert.That(bench.Finished, Is.True);
                Assert.That(bench.SampleCount, Is.GreaterThan(0));
                Assert.That(bench.Report, Does.Contain(",4,5,True,6,"), "characters, skinned parts, static head, pieces");
                int alive = 0;
                foreach (AfterimageController c in Object.FindObjectsByType<AfterimageController>(FindObjectsSortMode.None))
                {
                    Assert.That(c.LastCapturedPieceCount, Is.EqualTo(6));
                    Assert.That(c.ActiveGhostCount, Is.LessThanOrEqualTo(preset.MaxActiveGhosts));
                    alive++;
                }

                Assert.That(alive, Is.EqualTo(4));
            }
            finally
            {
                foreach (AfterimageController c in Object.FindObjectsByType<AfterimageController>(FindObjectsSortMode.None))
                {
                    Object.Destroy(c.gameObject);
                }

                Object.Destroy(go);
            }
        }
    }
}
#endif
