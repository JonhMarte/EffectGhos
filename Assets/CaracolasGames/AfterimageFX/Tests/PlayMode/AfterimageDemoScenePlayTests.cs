#if UNITY_EDITOR
using System.Collections;
using CaracolasGames.AfterimageFX.Samples;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CaracolasGames.AfterimageFX.Tests
{
    /// <summary>Smoke test: the buyer demo scene runs and every on-screen control does what it says.</summary>
    public sealed class AfterimageDemoScenePlayTests
    {
        private const string DemoScenePath = "Assets/CaracolasGames/AfterimageFX/Samples/Scenes/AfterimageFX_Demo.unity";

        private AfterimageDemoUI _ui;
        private AfterimageController _hero;

        [UnitySetUp]
        public IEnumerator Load()
        {
            AsyncOperation op = EditorSceneManager.LoadSceneAsyncInPlayMode(DemoScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;
            _ui = Object.FindFirstObjectByType<AfterimageDemoUI>();
            Assert.That(_ui, Is.Not.Null);
            _hero = GameObject.Find("Hero").GetComponent<AfterimageController>();
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Scene demo = SceneManager.GetSceneByPath(DemoScenePath);
            if (demo.IsValid() && demo.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(demo);
            }
        }

        [UnityTest]
        public IEnumerator Spawn_CapturesSixPieces()
        {
            _ui.SpawnOne();
            yield return null;
            Assert.That(_hero.SpawnCount, Is.EqualTo(1));
            Assert.That(_hero.LastCapturedPieceCount, Is.EqualTo(6), "torso + 2 legs + 2 arms + static head");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator HighSpeed_ActivatesSpeedTrigger()
        {
            var trigger = _hero.GetComponent<SpeedAfterimageTrigger>();
            Assert.That(trigger.IsActive, Is.False, "default demo speed (4) is under the threshold");
            _ui.Speed = 11f;
            yield return new WaitForSeconds(0.5f);

            Assert.That(trigger.IsActive, Is.True, $"measured {trigger.CurrentSpeed:F2} m/s, mover {_hero.GetComponent<DemoMover>().Speed}, x={_hero.transform.position.x:F2}, dt={Time.deltaTime}");
            Assert.That(_hero.SpawnCount, Is.GreaterThan(0), "the speed trigger spawns ghosts directly");
            _ui.Speed = 2f;
            yield return new WaitForSeconds(0.5f);

            Assert.That(trigger.IsActive, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Dash_SwapsProfileAndRestores()
        {
            var dash = _hero.GetComponent<AfterimageDashTrigger>();
            AfterimageProfile before = _hero.Profile;
            _ui.Dash();
            yield return null;
            Assert.That(dash.IsDashing, Is.True);
            Assert.That(_hero.Profile, Is.SameAs(dash.DashProfile));
            yield return new WaitForSeconds(0.6f);
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(_hero.Profile, Is.SameAs(before));
            Assert.That(_hero.SpawnCount, Is.GreaterThan(0));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SelectPreset_ChangesHeroProfile()
        {
            AfterimageProfile first = _hero.Profile;
            _ui.SelectPreset(1);
            yield return null;
            Assert.That(_ui.PresetIndex, Is.EqualTo(1));
            Assert.That(_hero.Profile, Is.Not.SameAs(first));
            _ui.SelectPreset(0);
            Assert.That(_hero.Profile, Is.SameAs(first));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Compare_ShowsFourPlayingMannequins()
        {
            _ui.SetCompare(true);
            yield return null;
            yield return null;
            Assert.That(_ui.Comparing, Is.True);
            AfterimageController[] all = Object.FindObjectsByType<AfterimageController>(FindObjectsSortMode.None);
            int playing = 0;
            foreach (AfterimageController c in all)
            {
                if (c != _hero && c.IsPlaying)
                {
                    playing++;
                }
            }

            Assert.That(playing, Is.EqualTo(4));
            _ui.SetCompare(false);
            Assert.That(_ui.Comparing, Is.False);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
